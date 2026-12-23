using System;

namespace StickFight.WoofTail
{
    // X is the game's horizontal Z axis; Depth is the game's X axis.
    internal struct TailPoint
    {
        internal float X, Y, Depth;
        internal TailPoint(float x, float y) { X = x; Y = y; Depth = 0; }
        internal TailPoint(float x, float y, float depth) { X = x; Y = y; Depth = depth; }
        internal static TailPoint Add(TailPoint a, TailPoint b) { return new TailPoint(a.X + b.X, a.Y + b.Y, a.Depth + b.Depth); }
        internal static TailPoint Sub(TailPoint a, TailPoint b) { return new TailPoint(a.X - b.X, a.Y - b.Y, a.Depth - b.Depth); }
        internal static TailPoint Scale(TailPoint a, float s) { return new TailPoint(a.X * s, a.Y * s, a.Depth * s); }
        internal static float Dot(TailPoint a, TailPoint b) { return a.X * b.X + a.Y * b.Y + a.Depth * b.Depth; }
        internal static float Distance(TailPoint a, TailPoint b) { TailPoint d = Sub(a, b); return (float)Math.Sqrt(Dot(d, d)); }
    }

    // Read-only interpretation of native contact flags. Walking can briefly
    // lose contact; a native jump explicitly sets sinceGrounded to one second.
    internal sealed class TailGroundState
    {
        private bool airborne;
        private float contactTime;
        internal void Reset() { airborne = false; contactTime = 0; }
        internal bool Update(bool grounded, float sinceGrounded, float sinceJumped, float dt)
        {
            bool jumped = sinceJumped < .2f && sinceGrounded >= .5f;
            if (jumped || (!grounded && sinceGrounded >= .2f)) { airborne = true; contactTime = 0; }
            else if (grounded)
            {
                contactTime += TailMotion.Safe(dt, 0, 0, .05f);
                if (contactTime >= .08f) airborne = false;
            }
            else contactTime = 0;
            return airborne;
        }
    }

    internal sealed class TailMotion
    {
        internal const int Count = 48;
        private const int Controls = 9;
        internal readonly TailPoint[] Points = new TailPoint[Count];
        internal float DepthDirection = 1f;
        internal bool Airborne;
        // 1 preserves the previous spring response; higher values increase
        // rebound, not the maximum permitted extension of the tail.
        internal float Bounce = 1f;
        // NaN means no aiming transform is available; retain movement fallback.
        internal float AimHorizontal = float.NaN;
        private readonly TailPoint[] guide = new TailPoint[Count];
        private readonly float[] bends = new float[Controls], bendSpeeds = new float[Controls];
        private readonly float[] yaw = new float[Controls], yawSpeeds = new float[Controls];
        private readonly float[] airAngles = new float[Controls], airSpeeds = new float[Controls];
        private readonly TailPoint[] tangents = new TailPoint[Count - 1];
        private float airBlend, airHeading, lastUpAngle, airSpinOffset;
        private bool airInitialized;
        private TailPoint lastRoot, elasticTip, elasticVelocity, coneAxis;
        private TailPoint arcOffset;
        private TailPoint trajectoryDirection;
        private float lastLength, clock, movementBend, movementBendSpeed, movementStrength, stretchCharge;
        private bool ready;
        private bool hasFacing;
        private float rememberedFacing = 1f, candidateFacing, candidateTime, candidateDistance;
        private float aimCandidate, aimCandidateTime;
        internal float LastFacing { get { return rememberedFacing; } }
        internal TailMotion(float phase) { clock = phase; }
        internal void Invalidate() { ready = false; }
        internal void Transport(TailPoint root)
        {
            if (!ready) return;
            // A map transition moves the whole character without advancing its
            // physics. Move all world-space history together, retaining springs,
            // velocities, facing and phase for the first normal frame afterwards.
            TailPoint delta = TailPoint.Sub(root, lastRoot);
            for (int i = 0; i < Count; i++)
            {
                Points[i] = TailPoint.Add(Points[i], delta);
                guide[i] = TailPoint.Add(guide[i], delta);
            }
            elasticTip = TailPoint.Add(elasticTip, delta);
            lastRoot = root;
        }
        internal static float Safe(float value, float fallback, float min, float max)
        { return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Math.Max(min, Math.Min(max, value)); }
        private float RestCurve(float t, float sway)
        {
            float phase = clock + .12f * (float)Math.Sin(clock * .43f);
            float envelope = .92f + .08f * (float)Math.Sin(clock * .27f);
            float wave = .13f * envelope * (float)Math.Sin(phase - t * 2.4f) * t
                + .025f * (float)Math.Sin(clock * .55f - t * 1.2f) * t * t;
            float relaxed = .30f * (float)Math.Cos(t * Math.PI * 1.7f) - .12f + wave * sway;
            return relaxed * (1f - movementStrength * .8f) + movementBend * (.3f + .7f * t);
        }
        private static float Curve(float[] values, float t)
        {
            float position = t * (Controls - 1);
            int i = Math.Min(Controls - 2, (int)position);
            float u = position - i;
            float a = values[Math.Max(0, i - 1)], b = values[i];
            float c = values[i + 1], d = values[Math.Min(Controls - 1, i + 2)];
            return Safe(.5f * (2f * b + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * u * u
                + (-a + 3f * b - 3f * c + d) * u * u * u), b, Math.Min(b, c), Math.Max(b, c));
        }
        private static float Wrap(float angle)
        {
            while (angle > Math.PI) angle -= (float)(Math.PI * 2);
            while (angle < -Math.PI) angle += (float)(Math.PI * 2);
            return angle;
        }
        private static TailPoint Unit(TailPoint v)
        { float n = TailPoint.Distance(v, new TailPoint(0, 0)); return n < .00001f ? new TailPoint(1, 0) : TailPoint.Scale(v, 1f / n); }
        private static TailPoint DirectionBlend(TailPoint a, TailPoint b, float t)
        {
            float dot = Safe(TailPoint.Dot(a, b), 1, -1, 1);
            if (dot > .999f) return Unit(TailPoint.Add(TailPoint.Scale(a, 1f - t), TailPoint.Scale(b, t)));
            TailPoint perpendicular = TailPoint.Sub(b, TailPoint.Scale(a, dot));
            if (TailPoint.Distance(perpendicular, new TailPoint(0, 0)) < .0001f)
                perpendicular = Math.Abs(a.Depth) < .9f ? new TailPoint(-a.Y, a.X, 0) : new TailPoint(0, a.Depth, -a.Y);
            perpendicular = Unit(perpendicular);
            float angle = (float)Math.Acos(dot) * t;
            return TailPoint.Add(TailPoint.Scale(a, (float)Math.Cos(angle)), TailPoint.Scale(perpendicular, (float)Math.Sin(angle)));
        }
        private void BuildGuide(TailPoint root, TailPoint up, float length)
        {
            TailPoint back = new TailPoint(-up.Y, up.X, 0);
            float low = yaw[0], high = yaw[0];
            for (int i = 1; i < Controls; i++) { low = Math.Min(low, yaw[i]); high = Math.Max(high, yaw[i]); }
            float mid = (low + high) * .5f;
            coneAxis = new TailPoint(back.X * (float)Math.Cos(mid), back.Y * (float)Math.Cos(mid), DepthDirection * (float)Math.Sin(mid));
            float airLow = airAngles[0], airHigh = airAngles[0];
            for (int i = 1; i < Controls; i++) { airLow = Math.Min(airLow, airAngles[i]); airHigh = Math.Max(airHigh, airAngles[i]); }
            float airMid = (airLow + airHigh) * .5f;
            if (airBlend > 0f) coneAxis = DirectionBlend(coneAxis, new TailPoint((float)Math.Cos(airMid), (float)Math.Sin(airMid)), airBlend);
            guide[0] = root;
            float segment = length / (Count - 1);
            for (int i = 1; i < Count; i++)
            {
                float t = (i - .5f) / (Count - 1);
                float a = Curve(bends, t), y = Curve(yaw, t);
                float side = (float)(Math.Cos(a) * Math.Cos(y));
                float lift = (float)Math.Sin(a), depth = DepthDirection * (float)(Math.Cos(a) * Math.Sin(y));
                TailPoint tangent = new TailPoint(back.X * side + up.X * lift, back.Y * side + up.Y * lift, depth);
                if (airBlend > 0f)
                {
                    float airborneAngle = Curve(airAngles, t);
                    tangent = DirectionBlend(tangent, new TailPoint((float)Math.Cos(airborneAngle), (float)Math.Sin(airborneAngle)), airBlend);
                    // Maintain a forward-progressing curve through the landing
                    // blend as the two sets of directions converge.
                    float projection = TailPoint.Dot(tangent, coneAxis);
                    if (projection < .12f) tangent = Unit(TailPoint.Add(tangent, TailPoint.Scale(coneAxis, .12f - projection)));
                }
                tangents[i - 1] = tangent;
                guide[i] = TailPoint.Add(guide[i - 1], TailPoint.Scale(tangent, segment));
            }
        }
        // C1 soft boundary: retain small displacements, approach the limit
        // without a hard collision. This maps display geometry only.
        private static float SoftLimit(float value, float maximum)
        {
            float knee = maximum * .55f;
            if (value <= knee) return value;
            float reserve = Math.Max(.00001f, maximum - knee);
            return knee + reserve * (1f - (float)Math.Exp(-(value - knee) / reserve));
        }
        private void ApplyElastic(float length)
        {
            TailPoint offset = TailPoint.Sub(elasticTip, guide[Count - 1]);
            float extensionEase = stretchCharge * stretchCharge * (3f - 2f * stretchCharge);
            float allowedOffset = length * (.12f + .18f * extensionEase);
            float projection = TailPoint.Dot(offset, coneAxis);
            TailPoint transverse = TailPoint.Sub(offset, TailPoint.Scale(coneAxis, projection));
            if (projection >= 0)
            {
                projection = SoftLimit(projection, allowedOffset);
            }
            // Length tuning must not remove sideways turn inertia or force
            // compression to release when the extension budget falls.
            float transverseDistance = TailPoint.Distance(transverse, new TailPoint(0, 0));
            float bendReserve = length * (.22f + .33f * movementStrength) * (1f + .15f * (Safe(Bounce, 1, .25f, 3f) - 1f));
            if (transverseDistance > .00001f)
                transverse = TailPoint.Scale(transverse, SoftLimit(transverseDistance, bendReserve) / transverseDistance);
            float forwardReach = Math.Max(length * .05f, TailPoint.Dot(TailPoint.Sub(guide[Count - 1], guide[0]), coneAxis));
            float compression = projection < 0 ? SoftLimit(-projection, forwardReach * .48f) / forwardReach : 0;
            for (int i = 0; i < Count; i++)
            {
                float t = (float)i / (Count - 1);
                TailPoint relative = TailPoint.Sub(guide[i], guide[0]);
                // Squash the whole axial curve. A t^2 compression concentrated
                // all shortening at the tip, pinching it against the anti-fold
                // limit. Positive extension and sideways inertia still lag more
                // toward the tip; compression keeps each segment progressing.
                float axial = projection >= 0 ? projection * t * t
                    : -compression * TailPoint.Dot(relative, coneAxis);
                Points[i] = TailPoint.Add(guide[i], TailPoint.Add(TailPoint.Scale(coneAxis, axial), TailPoint.Scale(transverse, t * t)));
            }
            // Keep the unconstrained spring position and velocity together.
            // Feeding a clipped display position back into only the position
            // repeatedly released/reapplied the limit during backpedalling.
        }
        private void AddFlowArc(float length, TailPoint up, float dt)
        {
            // Bow only the interior of the existing trajectory. Both endpoints
            // and their motion targets stay intact, so extra curvature cannot
            // add another direction-following delay or change the tip's bounce.
            TailPoint chordMiddle = TailPoint.Scale(TailPoint.Add(Points[0], Points[Count - 1]), .5f);
            TailPoint actualMiddle = TailPoint.Scale(TailPoint.Add(Points[Count / 2 - 1], Points[Count / 2]), .5f);
            TailPoint bow = TailPoint.Sub(actualMiddle, chordMiddle);
            bow = TailPoint.Sub(bow, TailPoint.Scale(coneAxis, TailPoint.Dot(bow, coneAxis)));
            float existingBow = TailPoint.Distance(bow, new TailPoint(0, 0));
            TailPoint direction = bow;
            if (existingBow < length * .025f)
            {
                direction = TailPoint.Sub(arcOffset, TailPoint.Scale(coneAxis, TailPoint.Dot(arcOffset, coneAxis)));
                if (TailPoint.Distance(direction, new TailPoint(0, 0)) < length * .01f)
                    direction = TailPoint.Sub(up, TailPoint.Scale(coneAxis, TailPoint.Dot(up, coneAxis)));
            }
            float magnitude = TailPoint.Distance(direction, new TailPoint(0, 0));
            TailPoint target = magnitude < .0001f ? new TailPoint(0, 0)
                : TailPoint.Scale(direction, Math.Min(length * .18f, length * .08f + existingBow * .45f) / magnitude);
            // Extra bow belongs to movement/turning, not quiet idle motion.
            // Otherwise a tiny natural wave can trigger a large, stiff bend.
            float flowWeight = Math.Min(1f, movementStrength * 1.5f + airBlend);
            float arcLength = 0;
            for (int i = 1; i < Count; i++) arcLength += TailPoint.Distance(Points[i], Points[i - 1]);
            float squashRoom = Safe((arcLength / length - .5f) * 2f, 1, 0, 1);
            // A compressed tail has less room for an extra ornamental bow.
            // Keep its existing curl, without creasing a thickened middle.
            flowWeight *= squashRoom * squashRoom;
            target = TailPoint.Scale(target, flowWeight);
            arcOffset = TailPoint.Add(arcOffset, TailPoint.Scale(TailPoint.Sub(target, arcOffset), 1f - (float)Math.Exp(-(4f + 4f * flowWeight) * dt)));
            // A perpendicular bow preserves forward progress through the curve,
            // retaining the anti-loop constraint even during a tight reversal.
            TailPoint offset = TailPoint.Sub(arcOffset, TailPoint.Scale(coneAxis, TailPoint.Dot(arcOffset, coneAxis)));
            float arcScale = 1f, maxSegment = length / (Count - 1) * 2.7f;
            for (int i = 1; i < Count; i++)
            {
                float a = (float)(i - 1) / (Count - 1), b = (float)i / (Count - 1);
                float difference = 16f * (b * b * (1f - b) * (1f - b) - a * a * (1f - a) * (1f - a));
                TailPoint delta = TailPoint.Scale(offset, difference), segment = TailPoint.Sub(Points[i], Points[i - 1]);
                float aa = TailPoint.Dot(delta, delta), bb = 2f * TailPoint.Dot(segment, delta);
                float cc = Math.Min(0f, TailPoint.Dot(segment, segment) - maxSegment * maxSegment);
                if (aa > .000000001f)
                    arcScale = Math.Min(arcScale, (-bb + (float)Math.Sqrt(bb * bb - 4f * aa * cc)) / (2f * aa));
            }
            offset = TailPoint.Scale(offset, Math.Max(0f, arcScale));
            for (int i = 1; i < Count - 1; i++)
            {
                float t = (float)i / (Count - 1), envelope = 16f * t * t * (1f - t) * (1f - t);
                Points[i] = TailPoint.Add(Points[i], TailPoint.Scale(offset, envelope));
            }
        }
        internal bool Step(TailPoint root, TailPoint up, float facing, float length, float sway, float deltaTime)
        {
            length = Safe(length, 1f, .25f, 2.5f); sway = Safe(sway, 1f, 0f, 3f);
            float dt = Safe(deltaTime, 0f, 0f, .05f);
            // Ground turns use the rear horizontal half-circle. In the air,
            // world-space planar angles follow the trajectory and torso spin.
            if (!hasFacing) { rememberedFacing = facing >= 0 ? 1f : -1f; hasFacing = true; }
            bool hasAim = !float.IsNaN(AimHorizontal) && !float.IsInfinity(AimHorizontal);
            if (hasAim)
            {
                // Ignore brief crossings of vertical aim. A deliberate change
                // still starts promptly, without restarting any spring state.
                float direction = Math.Abs(AimHorizontal) > .22f ? (AimHorizontal > 0 ? 1f : -1f) : rememberedFacing;
                if (!ready) rememberedFacing = direction;
                if (direction == rememberedFacing) aimCandidateTime = 0;
                else
                {
                    if (aimCandidate != direction) { aimCandidate = direction; aimCandidateTime = 0; }
                    aimCandidateTime += dt;
                    if (aimCandidateTime >= .045f) { rememberedFacing = direction; aimCandidateTime = 0; }
                }
            }
            else aimCandidateTime = 0;
            float targetYaw = rememberedFacing >= 0 ? 0f : (float)Math.PI;
            float rootTravel = TailPoint.Distance(root, lastRoot);
            // Scripted transport can move the bones even with scaled time at
            // zero. Updating only Points[0] then leaves a long straight span.
            bool reset = !ready || Math.Abs(length - lastLength) > .001f || rootTravel > length * 3f
                || (dt <= 0f && rootTravel > .00001f);
            if (reset)
            {
                movementBend = movementBendSpeed = movementStrength = stretchCharge = 0f;
                candidateTime = candidateDistance = 0;
                airBlend = airSpinOffset = 0f; airInitialized = false;
                arcOffset = new TailPoint(0, 0);
                for (int i = 0; i < Controls; i++)
                {
                    bends[i] = Safe(RestCurve((float)i / (Controls - 1), sway), 0, -1.05f, 1.05f);
                    yaw[i] = targetYaw; bendSpeeds[i] = yawSpeeds[i] = 0f;
                }
                lastRoot = root; ready = true; lastLength = length;
                lastUpAngle = (float)Math.Atan2(up.Y, up.X);
                BuildGuide(root, up, length); elasticTip = guide[Count - 1]; elasticVelocity = new TailPoint(0, 0);
                trajectoryDirection = Unit(TailPoint.Sub(elasticTip, root));
                ApplyElastic(length);
            }
            TailPoint fromRoot = lastRoot;
            float upAngle = (float)Math.Atan2(up.Y, up.X);
            float bodyTurn = Wrap(upAngle - lastUpAngle);
            lastUpAngle = upAngle;
            TailPoint velocity = dt > 0 ? TailPoint.Scale(TailPoint.Sub(root, lastRoot), 1f / dt) : new TailPoint(0, 0);
            float verticalSpeed = TailPoint.Dot(velocity, up);
            float horizontalSpeed = velocity.X * up.Y - velocity.Y * up.X;
            float speed = TailPoint.Distance(velocity, new TailPoint(0, 0));
            float targetStrength = speed / (speed + 1.2f);
            float targetBend = Safe((float)Math.Atan2(-verticalSpeed, Math.Abs(horizontalSpeed) + .6f) * targetStrength, 0f, -1.05f, 1.05f);
            // Aim controls the resting side (including backpedalling). Near-
            // vertical aim holds the last valid side. Movement determines side
            // only when no aiming source exists; inertia still uses full velocity.
            float directionSpeed = velocity.X;
            if (!hasAim && dt > 0 && Math.Abs(directionSpeed) > .65f)
            {
                float direction = directionSpeed > 0 ? 1f : -1f;
                if (direction != candidateFacing) { candidateFacing = direction; candidateTime = candidateDistance = 0; }
                candidateTime += dt; candidateDistance += Math.Abs(root.X - fromRoot.X);
                if (candidateTime >= .06f && candidateDistance >= .04f) rememberedFacing = direction;
            }
            else if (dt > 0) { candidateTime = candidateDistance = 0; }
            targetYaw = rememberedFacing >= 0 ? 0f : (float)Math.PI;
            lastRoot = root;
            if (dt <= 0f) { Points[0] = root; return reset; }
            int steps = Math.Max(1, (int)Math.Ceiling(dt * 120f));
            float h = dt / steps;
            for (int step = 0; step < steps; step++)
            {
                clock += h * 1.05f;
                // Small movements no longer open the full extension budget.
                // Even fast travel needs roughly three continuous seconds;
                // walking builds it more slowly and brief stops discharge it.
                float stretchDrive = Safe((speed - 2f) / 4f, 0, 0, 1);
                stretchCharge = Safe(stretchCharge + (stretchDrive > 0 ? .32f * stretchDrive : -1.8f) * h, 0, 0, 1);
                if (Airborne && !airInitialized)
                {
                    for (int i = 0; i < Controls; i++)
                    {
                        int index = Math.Min(Count - 2, i * (Count - 2) / (Controls - 1));
                        TailPoint tangent = tangents[index];
                        float angle = (float)Math.Atan2(tangent.Y, tangent.X);
                        airAngles[i] = i == 0 ? angle : airAngles[i - 1] + Safe(Wrap(angle - airAngles[i - 1]), 0, -.29f, .29f);
                        airSpeeds[i] = 0;
                    }
                    airHeading = airAngles[0]; airSpinOffset = 0; airInitialized = true;
                }
                airBlend += ((Airborne ? 1f : 0f) - airBlend) * (1f - (float)Math.Exp(-(Airborne ? 12f : 7f) * h));
                if (airInitialized)
                {
                    // Flight direction is the immediate target. Torso spin adds
                    // bounded curl, rather than accumulating an old heading that
                    // fights a mid-air reversal for a second or more.
                    airSpinOffset = Safe(airSpinOffset * (float)Math.Exp(-4f * h) + bodyTurn / steps * .9f, 0, -.65f, .65f);
                    if (speed > .6f)
                        airHeading += Wrap((float)Math.Atan2(-velocity.Y, -velocity.X * 1.35f) + airSpinOffset - airHeading);
                    else
                    {
                        airHeading += bodyTurn / steps * .5f;
                        if (hasAim)
                        {
                            float resting = (float)Math.Atan2(up.X * rememberedFacing, -up.Y * rememberedFacing);
                            airHeading += Wrap(resting - airHeading) * (1f - (float)Math.Exp(-4f * h));
                        }
                    }
                    for (int i = 0; i < Controls; i++)
                    {
                        float t = (float)i / (Controls - 1), k = 40f + 220f * (1f - t) * (1f - t);
                        // Parallel springs give a fast root and a slower tip,
                        // without the accumulated delay of nine serial filters.
                        float target = airHeading - airSpinOffset * .8f * t;
                        airSpeeds[i] += ((target - airAngles[i]) * k - airSpeeds[i] * 1.6f * (float)Math.Sqrt(k)) * h;
                        airSpeeds[i] = Safe(airSpeeds[i], 0, -10f, 10f);
                        airAngles[i] += airSpeeds[i] * h;
                        if (i > 0)
                        {
                            float delta = airAngles[i] - airAngles[i - 1];
                            float limited = Safe(delta, 0, -.29f, .29f);
                            if (limited != delta)
                            {
                                airAngles[i] = airAngles[i - 1] + limited;
                                if ((airSpeeds[i] - airSpeeds[i - 1]) * delta > 0) airSpeeds[i] = airSpeeds[i - 1];
                            }
                        }
                    }
                    if (Math.Abs(airHeading) > 20f)
                    { float shift = airHeading - Wrap(airHeading); airHeading -= shift; for (int i = 0; i < Controls; i++) airAngles[i] -= shift; }
                    if (!Airborne && airBlend < .001f) { airBlend = 0; airInitialized = false; }
                }
                movementStrength += (targetStrength - movementStrength) * (1f - (float)Math.Exp(-9f * h));
                movementBendSpeed += ((targetBend - movementBend) * 65f - movementBendSpeed * 9f) * h;
                movementBend += movementBendSpeed * h;
                for (int i = 0; i < Controls; i++)
                {
                    float t = (float)i / (Controls - 1);
                    float stiffness = i == 0 ? 35f + 80f * movementStrength : (160f - 100f * t) * (.8f - .35f * t);
                    float damping = 1.45f * (float)Math.Sqrt(stiffness) / (float)Math.Pow(Safe(Bounce, 1, .25f, 3f), .16f);
                    float bendGoal = i == 0 ? RestCurve(0f, sway)
                        : bends[i - 1] + RestCurve(t, sway) - RestCurve(t - 1f / (Controls - 1), sway);
                    bendSpeeds[i] += ((bendGoal - bends[i]) * stiffness - bendSpeeds[i] * damping) * h;
                    bends[i] = Safe(bends[i] + bendSpeeds[i] * h, 0, -1.05f, 1.05f);
                    float yawGoal = i == 0 ? targetYaw : yaw[i - 1];
                    yawSpeeds[i] += ((yawGoal - yaw[i]) * stiffness - yawSpeeds[i] * damping) * h;
                    yaw[i] += yawSpeeds[i] * h;
                    float low = i == 0 ? 0f : Math.Max(0f, yaw[i - 1] - .34f);
                    float high = i == 0 ? (float)Math.PI : Math.Min((float)Math.PI, yaw[i - 1] + .34f);
                    float limited = Safe(yaw[i], targetYaw, low, high);
                    if (limited != yaw[i])
                    {
                        float overshoot = yaw[i] - limited;
                        yaw[i] = limited;
                        float boundarySpeed = i == 0 || limited <= 0f || limited >= (float)Math.PI ? 0f : yawSpeeds[i - 1];
                        if ((yawSpeeds[i] - boundarySpeed) * overshoot > 0f) yawSpeeds[i] = boundarySpeed;
                    }
                }
                float fraction = (float)(step + 1) / steps;
                BuildGuide(TailPoint.Add(fromRoot, TailPoint.Scale(TailPoint.Sub(root, fromRoot), fraction)), up, length);
                // Steer the spring's actual target around the root on an arc.
                // Interpolating directions while retaining the current radius
                // avoids cutting straight across a turn. This changes the tip's
                // world-space trajectory, independently of the interior bow.
                TailPoint reach = TailPoint.Sub(guide[Count - 1], guide[0]);
                float radius = TailPoint.Distance(reach, new TailPoint(0, 0));
                TailPoint desiredDirection = Unit(reach);
                trajectoryDirection = DirectionBlend(trajectoryDirection, desiredDirection, 1f - (float)Math.Exp(-12f * h));
                TailPoint curvedDirection = DirectionBlend(desiredDirection, trajectoryDirection, .55f);
                TailPoint curvedGoal = TailPoint.Add(guide[0], TailPoint.Scale(curvedDirection, radius));
                // The endpoint retains its world position/velocity across frames.
                // Underdamping creates extension and rebound on stopping.
                float elasticSpring = 18f + 26f * airBlend, elasticDamping = 4.2f + 3.2f * airBlend;
                elasticDamping /= (float)Math.Sqrt(Safe(Bounce, 1, .25f, 3f));
                TailPoint acceleration = TailPoint.Sub(TailPoint.Scale(TailPoint.Sub(curvedGoal, elasticTip), elasticSpring), TailPoint.Scale(elasticVelocity, elasticDamping));
                elasticVelocity = TailPoint.Add(elasticVelocity, TailPoint.Scale(acceleration, h));
                elasticTip = TailPoint.Add(elasticTip, TailPoint.Scale(elasticVelocity, h));
                ApplyElastic(length);
            }
            AddFlowArc(length, up, dt);
            // Bound the actual curved length as well as axial stretch. A large
            // sideways bow must not bypass the shorter extension range.
            float totalLength = 0;
            for (int i = 1; i < Count; i++) totalLength += TailPoint.Distance(Points[i], Points[i - 1]);
            if (totalLength > length)
            {
                float scale = (length + SoftLimit(totalLength - length, length * .30f)) / totalLength;
                for (int i = 1; i < Count; i++) Points[i] = TailPoint.Add(root, TailPoint.Scale(TailPoint.Sub(Points[i], root), scale));
            }
            return reset;
        }
    }
}

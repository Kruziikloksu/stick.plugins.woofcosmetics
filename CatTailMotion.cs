using System;

namespace StickFight.WoofTail
{
    // An articulated, almost inextensible tail. Springs act on tangent angles,
    // not unconstrained world positions: a quick turn cannot bunch the nodes
    // together or stretch the tail across the map. No Unity physics is involved.
    internal sealed class CatTailMotion
    {
        private const int Controls = 12;
        internal readonly TailPoint[] Points = new TailPoint[TailMotion.Count];
        internal float AimHorizontal = float.NaN, DepthDirection = 1f;
        internal float Curl = 1f, Response = .24f;
        // 0 automatic, 1 relaxed, 2 raised, 3 curious, 4 lively, 5 tucked, 6 low.
        internal int Pose;
        internal float Variation = .65f, Flexibility = 1f;
        internal bool Gestures = true;
        internal float GestureStrength = 2f;
        internal float GesturePauseMin = 2.5f, GesturePauseMax = 8f;
        internal float PosturePauseMin = 4f, PosturePauseMax = 11f, PostureTransition = 2.5f;
        internal bool Airborne;
        internal float LastFacing { get { return facing; } }
        private readonly float[] angles = new float[Controls], speeds = new float[Controls];
        private readonly float[] yaws = new float[Controls], yawSpeeds = new float[Controls];
        private readonly float[] targets = new float[Controls], yawTargets = new float[Controls];
        private readonly float[] accelerationX = new float[Controls], accelerationY = new float[Controls];
        private readonly float[] headings = new float[Controls], headingSpeeds = new float[Controls];
        private readonly float[] depths = new float[Controls];
        private readonly float phase;
        private float facing = 1, clock, lastLength, velocityX, velocityY, bodyAngle, airborneBlend;
        private TailPoint lastRoot;
        private bool ready;
        private float previousBody;
        private uint randomState;
        private float nextPosture, postureStart, postureDuration, nextGesture, gestureStart = -100, gestureDuration;
        private float gestureAmplitude, gestureCycles;
        private int gestureKind;
        private Posture postureFrom = Preset(1), postureTo = Preset(1);
        private int lastPosture = 1;
        private Posture animatedPosture, postureVelocity;
        private bool timingReady;
        private float lastGestureMin, lastGestureMax, lastPostureMin, lastPostureMax;

        internal CatTailMotion(float phase) : this(phase, unchecked((uint)(phase * 104729f) + 1779033703u)) { }
        internal CatTailMotion(float phase, uint seed)
        {
            this.phase = phase; randomState = seed == 0 ? 1u : seed;
        }
        internal void Invalidate() { ready = false; }
        internal void Transport(TailPoint root)
        {
            if (!ready) return;
            TailPoint shift = TailPoint.Sub(root, lastRoot);
            for (int i = 0; i < Points.Length; i++) Points[i] = TailPoint.Add(Points[i], shift);
            lastRoot = root;
        }
        internal bool Step(TailPoint root, TailPoint up, float initialFacing, float length, float sway, float deltaTime)
        {
            length = TailMotion.Safe(length, .9f, .25f, 2.5f);
            sway = TailMotion.Safe(sway, .7f, 0, 3);
            float curl = TailMotion.Safe(Curl, 1, 0, 1.5f);
            float response = TailMotion.Safe(Response, .24f, .1f, .6f);
            float dt = TailMotion.Safe(deltaTime, 0, 0, .05f);
            float travel = TailPoint.Distance(root, lastRoot);
            RefreshTiming();
            bool reset = !ready || Math.Abs(length - lastLength) > .001f || travel > length * 3
                || (dt <= 0 && travel > .00001f);
            if (!ready) facing = initialFacing < 0 ? -1 : 1;
            if (!float.IsNaN(AimHorizontal) && !float.IsInfinity(AimHorizontal))
            { if (Math.Abs(AimHorizontal) > .18f) facing = AimHorizontal > 0 ? 1 : -1; }
            else if (!reset && dt > 0 && Math.Abs(root.X - lastRoot.X) > dt * .25f)
                facing = root.X > lastRoot.X ? 1 : -1;
            // Keep complete rotations. Clamping this to a small lean used to
            // leave the tail horizontal while the character somersaulted.
            float wantedBody = (float)Math.Atan2(-up.X, up.Y);
            if (reset)
            {
                velocityX = velocityY = 0; bodyAngle = wantedBody;
                previousBody = wantedBody;
                airborneBlend = Airborne ? 1 : 0;
                Posture posture = CurrentPosture();
                animatedPosture = posture; postureVelocity = new Posture();
                for (int i = 0; i < Controls; i++)
                {
                    float t = (float)i / (Controls - 1);
                    angles[i] = RestAngle(t, curl, posture);
                    yaws[i] = facing > 0 ? (float)Math.PI : 0;
                    speeds[i] = yawSpeeds[i] = 0;
                    accelerationX[i] = accelerationY[i] = 0;
                    float heading = facing > 0 ? (float)Math.PI - angles[i] : angles[i];
                    headings[i] = heading + (Airborne ? bodyAngle : Clamp(bodyAngle, -1.2f, 1.2f) * .35f);
                    headingSpeeds[i] = depths[i] = 0;
                }
                ready = true;
            }
            else if (dt > 0)
            {
                float blend = 1f - (float)Math.Exp(-dt * 9f);
                float previousX = velocityX, previousY = velocityY;
                velocityX += (Clamp((root.X - lastRoot.X) / dt / length, -7, 7) - velocityX) * blend;
                velocityY += (Clamp((root.Y - lastRoot.Y) / dt / length, -7, 7) - velocityY) * blend;
                float driveX = Clamp((velocityX - previousX) / dt, -40, 40);
                float driveY = Clamp((velocityY - previousY) / dt, -40, 40);
                bodyAngle += Wrap(wantedBody - previousBody); previousBody = wantedBody;
                airborneBlend += ((Airborne ? 1 : 0) - airborneBlend) * (1f - (float)Math.Exp(-dt * 5));
                int steps = Math.Max(1, (int)Math.Ceiling(dt * 120));
                float h = dt / steps;
                for (int step = 0; step < steps; step++)
                {
                    clock += h;
                    UpdateExpressions();
                    // Filtering the posture coefficients preserves position and
                    // velocity even when a manual selection interrupts a blend.
                    // Inertia/aim remain responsive; this only eases expressions.
                    SmoothPosture(CurrentPosture(), h);
                    Posture posture = animatedPosture;
                    float flexibility = TailMotion.Safe(Flexibility, 1, 0, 2);
                    for (int i = 0; i < Controls; i++)
                    {
                        float t = (float)i / (Controls - 1);
                        // Locomotion draws every posture toward a trailing
                        // balancing curve, instead of forcing it farther down.
                        float moving = Math.Min(1, Math.Abs(velocityX) * .35f);
                        float rest = RestAngle(t, curl, posture);
                        // Keep a broad S curve while moving; the previous almost
                        // straight trailing target erased most of the curvature.
                        float trailing = -.20f - .65f * (float)Math.Sin(t * Math.PI)
                            + curl * .8f * t * t;
                        float target = rest + (trailing - rest) * moving * .35f
                            - Clamp(velocityY * .12f, -.5f, .5f) * t * (.35f + .65f * airborneBlend);
                        // Curvature travels along the tail with a delayed tip.
                        // Occasional smooth pulses add small tip flicks rather
                        // than rotating the entire curve like a rigid pendulum.
                        float pulse = .5f + .5f * (float)Math.Sin(clock * .73f + phase);
                        pulse = pulse * pulse * pulse * pulse;
                        float wave = (float)Math.Sin(clock * (1.5f + posture.Activity) - t * 7f + phase);
                        float flick = (float)Math.Sin(clock * 3.7f - t * 6.2f + phase);
                        target += sway * flexibility * ((.30f + .30f * posture.Activity) * t * wave
                            + (.25f + .30f * posture.Activity) * t * t * t * pulse * flick);
                        target += ActiveGesture(t);
                        // Backwards walking bends the base rather than reversing
                        // the whole tail. Aim decides the eventual resting side.
                        target += Clamp(velocityX * facing * .07f, -.30f, .30f) * (1 - t);
                        float yawTarget = (facing > 0 ? (float)Math.PI : 0)
                            + sway * flexibility * (.14f + .24f * posture.Activity) * t * t
                                * (float)Math.Sin(clock * 1.12f - t * 3.5f + phase);
                        targets[i] = target; yawTargets[i] = yawTarget;
                    }
                    // Propagate base acceleration through a chain of delayed
                    // signals. A stop reverses the drive while the distal tail
                    // still carries its previous momentum. Process backwards so
                    // each segment reads its neighbour's previous substep.
                    for (int i = Controls - 1; i >= 0; i--)
                    {
                        float t = (float)i / (Controls - 1);
                        float delayBlend = 1f - (float)Math.Exp(-h * 32f);
                        accelerationX[i] += ((i == 0 ? driveX : accelerationX[i - 1]) - accelerationX[i]) * delayBlend;
                        accelerationY[i] += ((i == 0 ? driveY : accelerationY[i - 1]) - accelerationY[i]) * delayBlend;
                        // Torque is perpendicular to this segment, not a single
                        // rotation applied to the complete tail silhouette.
                        float torque = (float)Math.Sin(angles[i]) * (float)Math.Cos(yaws[i]) * accelerationX[i]
                            - (float)Math.Cos(angles[i]) * accelerationY[i];
                        torque *= (.12f + 1.6f * t * t) * (.65f + .55f * flexibility);
                        float rate = (2.5f / response) / (1 + t * 2f);
                        // Bound inertial deflection through the force, not by
                        // projecting the current angles onto a changing pose.
                        // Hard projection would jump when a user selects a pose.
                        float torqueLimit = Math.Min(32, rate * rate * .95f);
                        torque = Clamp(torque, -torqueLimit, torqueLimit);
                        float propagatedBend = i == 0 ? 0 : Clamp(angles[i - 1] - targets[i - 1], -.9f, .9f) * .35f;
                        float target = targets[i] + propagatedBend;
                        Spring(ref angles[i], ref speeds[i], target, rate, 1.35f - .45f * t, torque, h);
                        // All segments use the same unwrapped half-turn; no
                        // nearest-angle ambiguity at +/- PI during reversal.
                        Spring(ref yaws[i], ref yawSpeeds[i], yawTargets[i], rate * .90f, 1.4f, 0, h);
                    }
                    // Solve the visible direction in the gameplay plane. Air
                    // turns travel through an arc above/below the character,
                    // instead of using the ground tail's depth/yaw sweep.
                    float previousGroundGoal = headings[0], previousAirGoal = headings[0];
                    float airRootGoal = bodyAngle + (facing > 0 ? (float)Math.PI - angles[0] : angles[0]);
                    float travelHeading = airRootGoal + Wrap((float)Math.Atan2(-velocityY, -velocityX) - airRootGoal);
                    for (int i = 0; i < Controls; i++)
                    {
                        float t = (float)i / (Controls - 1);
                        float x = (float)Math.Cos(angles[i]) * (float)Math.Cos(yaws[i]);
                        float y = (float)Math.Sin(angles[i]);
                        float z = (float)Math.Cos(angles[i]) * (float)Math.Sin(yaws[i]);
                        float groundHeading = (float)Math.Atan2(y, x) + Clamp(Wrap(bodyAngle), -1.2f, 1.2f) * .35f;
                        float airHeading = bodyAngle + (facing > 0 ? (float)Math.PI - angles[i] : angles[i]);
                        float travelSpeed = (float)Math.Sqrt(velocityX * velocityX + velocityY * velocityY);
                        if (travelSpeed > .1f)
                        {
                            // Distal sections lag along the actual jump/fall arc;
                            // the root remains more closely tied to the torso.
                            airHeading += (travelHeading - airHeading) * Math.Min(.5f, travelSpeed * .07f) * t;
                        }
                        // Choose a common winding for the whole chain. Letting
                        // every joint choose its own shortest turn made adjacent
                        // sections take opposite full rotations and form a knot.
                        groundHeading = previousGroundGoal + Wrap(groundHeading - previousGroundGoal);
                        airHeading = previousAirGoal + Wrap(airHeading - previousAirGoal);
                        previousGroundGoal = groundHeading; previousAirGoal = airHeading;
                        float headingTarget = groundHeading * (1 - airborneBlend) + airHeading * airborneBlend;
                        Spring(ref headings[i], ref headingSpeeds[i], headingTarget,
                            (18f - 10f * t), 1.7f, 0, h);
                        float depthTarget = z * (1f - .95f * airborneBlend);
                        depths[i] += (depthTarget - depths[i]) * (1f - (float)Math.Exp(-h * 16f));
                    }
                    // A delayed joint may lag, but cannot turn a full loop away
                    // from its neighbour. Bound curvature in the simulated
                    // headings (and outward velocity), not by thinning the mesh.
                    for (int i = 1; i < Controls; i++)
                    {
                        float bend = headings[i] - headings[i - 1];
                        float bendLimit=.72f*Math.Min(1f,length/1.35f);
                        float limited = Clamp(bend, -bendLimit, bendLimit);
                        if (bend != limited)
                        {
                            headings[i] = headings[i - 1] + limited;
                            if ((headingSpeeds[i] - headingSpeeds[i - 1]) * bend > 0)
                                headingSpeeds[i] = headingSpeeds[i - 1];
                        }
                    }
                }
            }
            lastRoot = root; lastLength = length;
            Points[0] = root;
            float span = length / (Points.Length - 1);
            for (int i = 1; i < Points.Length; i++)
            {
                float u = (i - .5f) / (Points.Length - 1) * (Controls - 1);
                int a = Math.Min(Controls - 2, (int)u);
                float f = u - a;
                // Headings keep their continuous winding. Re-wrapping each
                // adjacent pair at PI would flip the interpolation mid-roll.
                float heading = headings[a] + (headings[a + 1] - headings[a]) * f;
                // Keep enough projected arc for a round, continuous tail while
                // retaining the depth sweep of a grounded turn.
                float z = Clamp(depths[a] + (depths[a + 1] - depths[a]) * f, -.80f, .80f);
                float planar = (float)Math.Sqrt(1f - z * z);
                Points[i] = TailPoint.Add(Points[i - 1], new TailPoint(
                    (float)Math.Cos(heading) * planar * span, (float)Math.Sin(heading) * planar * span,
                    z * (DepthDirection < 0 ? -1 : 1) * span));
            }
            return reset;
        }
        private struct Posture
        {
            internal float Root, Bend, Hook, Activity;
            internal Posture(float root, float bend, float hook, float activity)
            { Root = root; Bend = bend; Hook = hook; Activity = activity; }
        }
        private static Posture Preset(int pose)
        {
            switch (pose)
            {
                case 2: return new Posture(.02f, .55f, .50f, .3f);
                case 3: return new Posture(.12f, .90f, 1.20f, .5f);
                case 4: return new Posture(-.08f, .25f, .60f, 1f);
                case 5: return new Posture(-1.1f, -2.1f, -.5f, .08f);
                case 6: return new Posture(-.35f, -.95f, .15f, .10f);
                default: return new Posture(-.30f, -1.05f, 1.15f, .15f);
            }
        }
        private static Posture Mix(Posture a, Posture b, float t)
        { return new Posture(a.Root + (b.Root - a.Root) * t, a.Bend + (b.Bend - a.Bend) * t,
            a.Hook + (b.Hook - a.Hook) * t, a.Activity + (b.Activity - a.Activity) * t); }
        private float Random01()
        {
            // Local PRNG: never consume or reseed Unity's gameplay random state.
            randomState ^= randomState << 13; randomState ^= randomState >> 17; randomState ^= randomState << 5;
            return (randomState & 0x00ffffff) / 16777216f;
        }
        private float RandomPause(float min, float max)
        { return min + (max - min) * Random01(); }
        private void RefreshTiming()
        {
            float gmin=TailMotion.Safe(GesturePauseMin,2.5f,.1f,60), gmax=TailMotion.Safe(GesturePauseMax,8,.1f,60);
            float pmin=TailMotion.Safe(PosturePauseMin,4,.1f,60), pmax=TailMotion.Safe(PosturePauseMax,11,.1f,60);
            if(gmin>gmax){float swap=gmin;gmin=gmax;gmax=swap;}
            if(pmin>pmax){float swap=pmin;pmin=pmax;pmax=swap;}
            if(!timingReady || gmin!=lastGestureMin || gmax!=lastGestureMax)
                nextGesture=Math.Max(clock,gestureStart+gestureDuration)+RandomPause(gmin,gmax);
            if(!timingReady || pmin!=lastPostureMin || pmax!=lastPostureMax)
                nextPosture=Math.Max(clock,postureStart+postureDuration)+RandomPause(pmin,pmax);
            lastGestureMin=gmin;lastGestureMax=gmax;lastPostureMin=pmin;lastPostureMax=pmax;timingReady=true;
        }
        private void SmoothPosture(Posture target, float dt)
        {
            float rate=3.2f/TailMotion.Safe(PostureTransition,2.5f,.5f,8);
            Damp(ref animatedPosture.Root,ref postureVelocity.Root,target.Root,rate,dt);
            Damp(ref animatedPosture.Bend,ref postureVelocity.Bend,target.Bend,rate,dt);
            Damp(ref animatedPosture.Hook,ref postureVelocity.Hook,target.Hook,rate,dt);
            Damp(ref animatedPosture.Activity,ref postureVelocity.Activity,target.Activity,rate,dt);
        }
        private static void Damp(ref float value,ref float velocity,float target,float rate,float dt)
        {
            float error=value-target, term=velocity+rate*error, decay=(float)Math.Exp(-rate*dt);
            value=target+(error+term*dt)*decay;
            velocity=(velocity-rate*term*dt)*decay;
        }
        private Posture BlendedPosture()
        {
            float blend = Clamp((clock - postureStart) / Math.Max(.001f, postureDuration), 0, 1);
            return Mix(postureFrom, postureTo, blend * blend * (3 - 2 * blend));
        }
        private void UpdateExpressions()
        {
            if (Pose == 0 && clock >= nextPosture)
            {
                postureFrom = BlendedPosture();
                float choice = Random01();
                int selected = choice < .30f ? 1 : choice < .48f ? 2 : choice < .62f ? 3 : choice < .76f ? 4 : choice < .87f ? 5 : 6;
                if (selected == lastPosture) selected = lastPosture == 1 ? 2 : 1;
                lastPosture = selected; postureTo = Preset(selected);
                postureStart = clock; postureDuration = TailMotion.Safe(PostureTransition,2.5f,.5f,8);
                nextPosture = clock + postureDuration + RandomPause(lastPostureMin,lastPostureMax);
            }
            if (clock >= nextGesture)
            {
                gestureStart = clock; gestureDuration = 1.5f + Random01() * 1.5f;
                gestureCycles = 1.5f + Random01() * 1.5f;
                gestureAmplitude = .65f + Random01() * .45f;
                gestureKind = (int)(Random01() * 3);
                if (gestureKind != 0 && Random01() < .5f) gestureAmplitude = -gestureAmplitude;
                nextGesture = clock + gestureDuration + RandomPause(lastGestureMin,lastGestureMax);
            }
        }
        private float ActiveGesture(float t)
        {
            if (!Gestures) return 0;
            float u = (clock - gestureStart) / Math.Max(.001f, gestureDuration);
            if (u <= 0 || u >= 1) return 0;
            float envelope = (float)Math.Sin(Math.PI * u); envelope *= envelope;
            float oscillation = (float)Math.Sin(u * Math.PI * 2 * gestureCycles - t * 2.5f);
            float shape;
            if (gestureKind == 0) shape = (.75f + .35f * oscillation) * t * t;
            else if (gestureKind == 1) shape = oscillation * t;
            else shape = (float)Math.Sin(t * Math.PI * 2 - u * Math.PI * 2 * gestureCycles)
                * (float)Math.Sin(t * Math.PI) * 1.15f;
            // A wider setting range increases excursion without forcing several
            // full turns into a tiny section at maximum amplitude.
            float strength=TailMotion.Safe(GestureStrength,2,0,4);
            return 3f * (float)Math.Tanh(shape * envelope * gestureAmplitude * strength / 3f);
        }
        private Posture CurrentPosture()
        {
            if (Pose != 0) return Preset(Pose);
            return Mix(Preset(1), BlendedPosture(), TailMotion.Safe(Variation, .65f, 0, 1));
        }
        private static float RestAngle(float t, float curl, Posture posture)
        {
            float hook = Clamp((t - .57f) / .43f, 0, 1);
            hook = hook * hook * (3 - 2 * hook);
            return posture.Root + posture.Bend * (float)Math.Sin(t * Math.PI * .5) + curl * posture.Hook * hook;
        }
        private static void Spring(ref float value, ref float speed, float target, float rate, float damping, float torque, float dt)
        {
            speed += ((target - value) * rate * rate - damping * rate * speed + torque) * dt;
            speed = Clamp(speed, -6, 6);
            value += speed * dt;
        }
        private static float Clamp(float v, float min, float max) { return Math.Max(min, Math.Min(max, v)); }
        private static float Wrap(float a)
        { a %= (float)(2 * Math.PI); if (a > Math.PI) a -= (float)(2 * Math.PI); if (a < -Math.PI) a += (float)(2 * Math.PI); return a; }
    }
}

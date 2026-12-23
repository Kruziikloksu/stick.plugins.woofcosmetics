using System;
using System.Globalization;
using System.IO;
using StickFight.WoofTail;

internal static class MotionTests
{
    private static int assertions;
    private static readonly TailRibbon testRibbon = new TailRibbon();
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); assertions++; }
    private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
    private static void Inspect(TailMotion tail, TailPoint root, float length)
    {
        Check(TailPoint.Distance(tail.Points[0], root) < .0001f, "Root stays pinned");
        Check(ArcLength(tail) <= length * 1.301f, "Actual curved length remains within the reduced 130% limit");
        testRibbon.Build(tail.Points, length, .3f, new TailPoint(0, 0, 1));
        Check(TailPoint.Distance(testRibbon.Centers[0], root) < .0001f, "Ribbon root stays attached");
        Check(testRibbon.Radii[47] == 0, "Ribbon retains a pointed tip");
        for (int i = 1; i < TailMotion.Count; i++)
        {
            TailPoint p = tail.Points[i];
            Check(Finite(p.X) && Finite(p.Y) && Finite(p.Depth), "Finite tail positions");
            float segmentLength = TailPoint.Distance(p, tail.Points[i - 1]);
            Check(segmentLength > length / (TailMotion.Count - 1) * .01f && segmentLength < length / (TailMotion.Count - 1) * 2.71f + .001f, "Elastic segment length remains bounded");
            Check(TailPoint.Distance(root, p) < length * 1.86f + .002f, "Elastic reach stays bounded after movement/teleport");
            for (int j = 1; j < i - 1; j++)
                Check(!Crosses(tail.Points[i - 1], p, tail.Points[j - 1], tail.Points[j]), "Flexible tail must not self-intersect");
            TailPoint vertex = testRibbon.Vertices[i * 2];
            Check(Finite(vertex.X) && Finite(vertex.Y) && Finite(vertex.Depth), "Finite ribbon geometry through compression and turns");
            Check(testRibbon.Radii[i] >= 0 && testRibbon.Radii[i] <= .17f * Math.Max(1f, testRibbon.WidthScale), "Ribbon width remains bounded including squash expansion");
            Check(Math.Abs(testRibbon.Radii[i] - testRibbon.Radii[i - 1]) < Math.Max(1f, testRibbon.Stretch) * Math.Max(1f, testRibbon.WidthScale) * length / 47 * .36f + .0001f,
                "Ribbon width has no abrupt alternating pinches");
        }
    }
    private static void RibbonAndMovement()
    {
        TailPoint[] points = new TailPoint[48]; TailRibbon ribbon = new TailRibbon();
        for (int i = 0; i < 48; i++) points[i] = new TailPoint(-1.65f * i / 47, 0);
        ribbon.Build(points, 1.65f, .3f, new TailPoint(0, 0, 1));
        float restingWidth = ribbon.Radii[24], rootWidth = ribbon.Radii[0];
        for (int i = 0; i < 48; i++) points[i].X *= 1.6f;
        ribbon.Build(points, 1.65f, .3f, new TailPoint(0, 0, 1));
        Check(ribbon.Radii[24] < restingWidth * .65f, "Stretch to 160% visibly thins the middle by at least 35%");
        Check(ribbon.Radii[0] > rootWidth * .9f, "Thicker root is retained under extension");
        Console.WriteLine("Ribbon stretched width ratio: " + (ribbon.Radii[24] / restingWidth).ToString("F3"));
        for (int i = 0; i < 48; i++) points[i] = new TailPoint(-1.65f * .7f * i / 47, 0);
        ribbon.Build(points, 1.65f, .3f, new TailPoint(0, 0, 1));
        Check(ribbon.Radii[24] > restingWidth * 1.2f, "Squash to 70% visibly thickens the middle by at least 20%");
        Check(ribbon.Radii[24] < restingWidth * 1.41f && ribbon.Radii[47] == 0, "Squash expansion is bounded and retains pointed tip");
        for (int i = 0; i < 48; i++) points[i] = new TailPoint(-1.65f * (float)Math.Pow(i / 47f, 3), 0);
        ribbon.Build(points, 1.65f, .3f, new TailPoint(0, 0, 1));
        for (int i = 1; i < 48; i++) Check(Math.Abs(TailPoint.Distance(ribbon.Centers[i], ribbon.Centers[i - 1]) - 1.65f / 47) < .0001f,
            "Compressed input samples are redistributed evenly");
        TailMotion moving = new TailMotion(0); TailPoint up = new TailPoint(0, 1), root = new TailPoint(0, 0);
        for (int i = 0; i < 180; i++) { root.X -= .08f; moving.Step(root, up, 1, 1.65f, 0, 1f / 60); }
        Check(moving.Points[47].X - root.X > 1f, "Actual velocity overrides contrary resting facing");
        moving.Invalidate(); root = new TailPoint(0, 0);
        for (int i = 0; i < 180; i++) { root.Y += .08f; moving.Step(root, up, 1, 1.65f, 0, 1f / 60); }
        Check(moving.Points[47].Y - root.Y < -1f, "Jumping strongly drags the tail downward");
        Console.WriteLine("Jump vertical trail: " + (moving.Points[47].Y - root.Y).ToString("F3"));
    }
    private static TailPoint Cross(TailPoint a, TailPoint b)
    { return new TailPoint(a.Y * b.Depth - a.Depth * b.Y, a.Depth * b.X - a.X * b.Depth, a.X * b.Y - a.Y * b.X); }
    private static bool Crosses(TailPoint a, TailPoint b, TailPoint c, TailPoint d)
    {
        TailPoint u = TailPoint.Sub(b, a), v = TailPoint.Sub(d, c), w = TailPoint.Sub(c, a), n = Cross(u, v);
        float norm = TailPoint.Dot(n, n); if (norm < 1e-14f) return false;
        float s = TailPoint.Dot(Cross(w, v), n) / norm, t = TailPoint.Dot(Cross(w, u), n) / norm;
        return s > 0 && s < 1 && t > 0 && t < 1 && TailPoint.Distance(TailPoint.Add(a, TailPoint.Scale(u, s)), TailPoint.Add(c, TailPoint.Scale(v, t))) < .00001f;
    }
    private static void TurnMotion(string path, float initialFacing, TailPoint up)
    {
        TailMotion tail = new TailMotion(0);
        TailPoint root = new TailPoint(0, 0);
        for (int i = 0; i < 240; i++) tail.Step(root, up, initialFacing, 1.65f, 0, 1f / 60);
        float largestBend = 0f, maximumJump = 0f, highest = 0f, deepest = 0f;
        TailPoint[] previous = (TailPoint[])tail.Points.Clone();
        using (StreamWriter output = new StreamWriter(path))
        {
            output.WriteLine("state,node,x,y,depth");
            for (int frame = 0; frame < 180; frame++)
            {
                // A real turn is confirmed by displacement, not by changing an
                // initial-facing hint while the character remains stationary.
                if (frame < 8) { root.X -= initialFacing * up.Y * .025f; root.Y += initialFacing * up.X * .025f; }
                tail.Step(root, up, -initialFacing, 1.65f, 0, 1f / 60); Inspect(tail, root, 1.65f);
                TailPoint start = TailPoint.Sub(tail.Points[1], tail.Points[0]), end = TailPoint.Sub(tail.Points[47], tail.Points[46]);
                float cosine = TailPoint.Dot(start, end) / (TailPoint.Distance(start, new TailPoint(0, 0)) * TailPoint.Distance(end, new TailPoint(0, 0)));
                float difference = (float)Math.Acos(Math.Max(-1, Math.Min(1, cosine)));
                largestBend = Math.Max(largestBend, difference);
                for (int i = 0; i < 48; i++) { maximumJump = Math.Max(maximumJump, TailPoint.Distance(previous[i], tail.Points[i])); previous[i] = tail.Points[i]; highest = Math.Max(highest, (tail.Points[i].X - root.X) * up.X + (tail.Points[i].Y - root.Y) * up.Y); deepest = Math.Max(deepest, tail.Points[i].Depth); }
                if (frame % 3 == 0) Save(output, frame.ToString(CultureInfo.InvariantCulture), tail, root);
            }
        }
        Console.WriteLine("Turn bend degrees: " + (largestBend * 180 / Math.PI).ToString("F1") + "; max frame movement: " + maximumJump.ToString("F3") + "; highest point: " + highest.ToString("F3") + "; depth: " + deepest.ToString("F3"));
        Check(largestBend > 1.8f, "Turn propagates through a broad bend instead of a rigid rotation");
        Check(maximumJump < .20f, "No abrupt snap during a 180-degree turn at 60 FPS");
        Check(((tail.Points[47].X - root.X) * up.Y - (tail.Points[47].Y - root.Y) * up.X) * initialFacing > 1f, "Tip eventually follows the new facing");
        Check(highest < .4f, "Horizontal turn does not swing over the head");
        Check(deepest > .6f, "Turn travels around the body in depth");
    }
    private static void Save(StreamWriter output, string name, TailMotion tail, TailPoint root)
    {
        for (int i = 0; i < TailMotion.Count; i++)
            output.WriteLine(name + "," + i + "," + (tail.Points[i].X - root.X).ToString("R", CultureInfo.InvariantCulture) + "," + (tail.Points[i].Y - root.Y).ToString("R", CultureInfo.InvariantCulture) + "," + (tail.Points[i].Depth - root.Depth).ToString("R", CultureInfo.InvariantCulture));
    }
    private static void SoftMotion()
    {
        TailPoint root = new TailPoint(0, 0), up = new TailPoint(0, 1);
        TailMotion tail = new TailMotion(0);
        float low = float.MaxValue, high = float.MinValue;
        float idleFrameMovement = 0;
        TailPoint idlePrevious = new TailPoint(0, 0);
        for (int i = 0; i < 1800; i++)
        {
            tail.Step(root, up, 1, 1.65f, 1, 1f / 60);
            if (i > 120)
            {
                low = Math.Min(low, tail.Points[47].Y); high = Math.Max(high, tail.Points[47].Y);
                idleFrameMovement = Math.Max(idleFrameMovement, TailPoint.Distance(idlePrevious, tail.Points[47]));
            }
            idlePrevious = tail.Points[47];
        }
        Check(high - low > .06f && high - low < .30f, "Default idle sway remains visible but restrained over thirty seconds");
        Check(idleFrameMovement < .01f, "Idle sway has no sharp flicks between frames");
        for (int i = 0; i < 60; i++) { root.Y += .1f; tail.Step(root, up, 1, 1.65f, 0, 1f / 60); }
        TailPoint stoppedTip = tail.Points[47];
        float recovery = 0f, lateTravel = 0f;
        for (int i = 0; i < 90; i++)
        {
            TailPoint before = tail.Points[47];
            tail.Step(root, up, 1, 1.65f, 0, 1f / 60);
            recovery = Math.Max(recovery, TailPoint.Distance(stoppedTip, tail.Points[47]));
            if (i >= 24) lateTravel += TailPoint.Distance(before, tail.Points[47]);
        }
        Check(recovery > .04f, "Tip continues settling after movement stops, without idle wave");
        Check(lateTravel > .04f, "Delayed recovery remains visible beyond the first 0.4 seconds");
        TailMotion slow = new TailMotion(0), fast = new TailMotion(0);
        for (int i = 0; i < 120; i++) slow.Step(new TailPoint(0, i / 30f), up, 1, 1.65f, 1, 1f / 30);
        for (int i = 0; i < 576; i++) fast.Step(new TailPoint(0, i / 144f), up, 1, 1.65f, 1, 1f / 144);
        TailPoint a = slow.Points[47], b = fast.Points[47]; a.Y -= 119f / 30; b.Y -= 575f / 144;
        Check(TailPoint.Distance(a, b) < .08f, "Similar motion at 30 and 144 FPS");
        Console.WriteLine("Idle tip travel: " + (high - low).ToString("F3", CultureInfo.InvariantCulture));
    }
    private static float ArcLength(TailMotion tail)
    {
        float sum = 0;
        for (int i = 1; i < TailMotion.Count; i++) sum += TailPoint.Distance(tail.Points[i], tail.Points[i - 1]);
        return sum;
    }
    private static void ElasticMotion(string path)
    {
        TailMotion tail = new TailMotion(0);
        TailPoint root = new TailPoint(0, 0), up = new TailPoint(0, 1);
        for (int i = 0; i < 120; i++) tail.Step(root, up, 1, 1.65f, 0, 1f / 60);
        TailPoint before = tail.Points[47]; root.X += .2f;
        tail.Step(root, up, 1, 1.65f, 0, 1f / 60);
        float firstMovement = TailPoint.Distance(before, tail.Points[47]);
        Check(firstMovement < .05f, "Tip retains world position when root moves, rather than translating with the body");
        float maximumLength = 0f, minimumRecoveryLength = float.MaxValue;
        using (StreamWriter output = new StreamWriter(path))
        using (StreamWriter meshOutput = new StreamWriter(Path.Combine(Path.GetDirectoryName(path), "ribbon-preview.csv")))
        {
            output.WriteLine("state,node,x,y,depth");
            meshOutput.WriteLine("state,node,lx,ly,rx,ry");
            for (int i = 0; i < 180; i++)
            {
                if (i < 40) root.X += .08f;
                tail.Step(root, up, 1, 1.65f, 0, 1f / 60); Inspect(tail, root, 1.65f);
                float arc = ArcLength(tail);
                maximumLength = Math.Max(maximumLength, arc);
                if (i >= 40) minimumRecoveryLength = Math.Min(minimumRecoveryLength, arc);
                if (i % 3 == 0)
                {
                    Save(output, i.ToString(CultureInfo.InvariantCulture), tail, root);
                    testRibbon.Build(tail.Points, 1.65f, .3f, new TailPoint(0, 0, 1));
                    for (int j = 0; j < 48; j++)
                    {
                        TailPoint l = TailPoint.Sub(testRibbon.Vertices[j * 2], root), r = TailPoint.Sub(testRibbon.Vertices[j * 2 + 1], root);
                        meshOutput.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:R},{3:R},{4:R},{5:R}", i, j, l.X, l.Y, r.X, r.Y));
                    }
                }
            }
        }
        Console.WriteLine("Elastic arc: " + maximumLength.ToString("F3") + " -> " + minimumRecoveryLength.ToString("F3") + "; first tip movement: " + firstMovement.ToString("F3"));
        Check(maximumLength > 1.65f * 1.08f && maximumLength < 1.65f * 1.35f, "Movement creates restrained visible extension");
        Check(minimumRecoveryLength < 1.65f * .98f, "Stopping rebounds past the resting length");
        root = new TailPoint(100, 200, 20); tail.Step(root, up, 1, 1.65f, 0, 1f / 60);
        Check(Math.Abs(ArcLength(tail) - 1.65f) < .01f, "Teleport resets stretch and velocity");
    }
    private static int Main(string[] args)
    {
        try
        {
            MovingAimTurns();
            VisualContinuity();
            BackwardSquash(Path.Combine(Path.GetDirectoryName(args[0]), "squash-preview.csv"));
            AimedBackpedal();
            StretchTiming();
            AirReversal();
            RememberFacing();
            AirMotion(Path.Combine(Path.GetDirectoryName(args[0]), "air-preview.csv"), 1f);
            AirMotion(Path.Combine(Path.GetDirectoryName(args[0]), "air-reverse.csv"), -1f);
            AirMotion(Path.Combine(Path.GetDirectoryName(args[0]), "air-jump.csv"), 0f);
            RibbonAndMovement();
            SoftMotion();
            ElasticMotion(Path.Combine(Path.GetDirectoryName(args[0]), "elastic-preview.csv"));
            TurnMotion(Path.Combine(Path.GetDirectoryName(args[0]), "turn-preview.csv"), 1, new TailPoint(0, 1));
            TurnMotion(Path.Combine(Path.GetDirectoryName(args[0]), "turn-reverse.csv"), -1, new TailPoint(0, 1));
            TurnMotion(Path.Combine(Path.GetDirectoryName(args[0]), "turn-tilted.csv"), 1, new TailPoint(.6f, .8f));
            TailMotion tail = new TailMotion(0); TailPoint up = new TailPoint(0, 1), root = new TailPoint(0, 0);
            using (StreamWriter output = new StreamWriter(args[0]))
            {
                output.WriteLine("state,node,x,y,depth");
                for (int frame = 0; frame < 600; frame++) tail.Step(root, up, 1, 1, 1, 1f / 60);
                Inspect(tail, root, 1); Save(output, "Idle", tail, root);
                TailPoint restingTip = tail.Points[TailMotion.Count - 1];
                for (int frame = 0; frame < 40; frame++) { root.X += .035f; tail.Step(root, up, 1, 1, 1, 1f / 60); }
                Inspect(tail, root, 1); Save(output, "Running", tail, root);
                Check(TailPoint.Distance(TailPoint.Sub(tail.Points[TailMotion.Count - 1], root), restingTip) > .05f, "Travel visibly deforms the tail relative to the body");
                for (int frame = 0; frame < 8; frame++) tail.Step(root, up, 1, 1, 1, 1f / 60);
                Save(output, "Stopping", tail, root);
                for (int frame = 0; frame < 20; frame++) { root.X -= .03f; root.Y += .025f; tail.Step(root, up, -1, 1, 1, 1f / 60); }
                Inspect(tail, root, 1); Save(output, "Turning", tail, root);
                TailPoint paused = tail.Points[10]; tail.Step(root, up, -1, 1, 1, 0);
                Check(TailPoint.Distance(paused, tail.Points[10]) == 0, "Zero elapsed time does not animate");
                root = new TailPoint(-1000, 800); tail.Step(root, up, 1, 1, 1, 1f / 60); Inspect(tail, root, 1);
                tail.Invalidate(); tail.Step(root, up, 1, 2.5f, 3, .5f); Inspect(tail, root, 2.5f);
                Random random = new Random(7);
                for (int frame = 0; frame < 5000; frame++)
                {
                    root.X += (float)(random.NextDouble() - .5) * .3f;
                    root.Y += (float)(random.NextDouble() - .5) * .15f;
                    tail.Step(root, up, frame % 240 < 120 ? 1 : -1, 1, 3, frame % 80 == 0 ? .4f : 1f / 144);
                    Inspect(tail, root, 1);
                }
                Check(TailMotion.Safe(float.NaN, 1, .25f, 2.5f) == 1 && TailMotion.Safe(float.PositiveInfinity, 1, .25f, 2.5f) == 1, "Invalid configuration has safe fallback");
                Check(TailMotion.Safe(-5, 1, .25f, 2.5f) == .25f, "Configuration minimum enforced");
            }
            Console.WriteLine("PASS: " + assertions + " motion assertions; pure numerical simulation, not Unity rendering."); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
    private static void RememberFacing()
    {
        foreach (float direction in new float[] { -1, 1 })
        {
            TailMotion tail = new TailMotion(0);
            TailPoint root = new TailPoint(0, 0), up = new TailPoint(0, 1);
            tail.Step(root, up, -direction, 1.65f, 0, 1f / 60);
            for (int i = 0; i < 12; i++) { root.X += direction * .03f; tail.Step(root, up, -direction, 1.65f, 0, 1f / 60); }
            Check(tail.LastFacing == direction, "Moving overrides the initial facing hint");
            for (int i = 0; i < 600; i++) tail.Step(root, up, -direction, 1.65f, 0, 1f / 60);
            Check(tail.LastFacing == direction && (tail.Points[47].X - root.X) * direction < -1f,
                "Ten seconds at rest retain the last movement side despite a stale facing hint");
            for (int i = 0; i < 240; i++)
            {
                root.X += i % 2 == 0 ? .004f : -.004f;
                root.Y += i % 2 == 0 ? .025f : -.025f;
                tail.Step(root, up, -direction, 1.65f, 0, 1f / 60);
                Check(tail.LastFacing == direction, "Idle horizontal jitter and vertical bobbing do not flip direction");
            }
            for (int i = 0; i < 12; i++) { root.X -= direction * .03f; tail.Step(root, up, direction, 1.65f, 0, 1f / 60); }
            Check(tail.LastFacing == -direction, "A sustained opposite movement updates remembered direction");
            tail.Invalidate(); tail.Step(root, up, direction, 1.65f, 0, 1f / 60);
            Check(tail.LastFacing == -direction, "Visual reset preserves direction memory");
        }
        Console.WriteLine("Remembered facing: left/right stop, jitter, reversal and reset passed.");
    }
    private static void AirMotion(string path, float spin)
    {
        TailMotion tail = new TailMotion(0);
        TailPoint root = new TailPoint(0, 0), up = new TailPoint(0, 1);
        for (int i = 0; i < 120; i++) tail.Step(root, up, 1, 1.65f, 0, 1f / 60);
        TailPoint[] previous = (TailPoint[])tail.Points.Clone();
        float maxSag = 0, maxDepth = 0, maxFrame = 0;
        using (StreamWriter output = new StreamWriter(path))
        {
            output.WriteLine("state,node,x,y,depth,ux,uy,lx,ly,rx,ry");
            for (int frame = 0; frame < 180; frame++)
            {
                float t = (frame + 1) / 60f;
                tail.Airborne = t < 1.2f;
                if (tail.Airborne) { root.X += (t < .45f ? 2.2f : -2.2f) / 60; root.Y = 4.8f * t - 4f * t * t; }
                else root.Y = 0;
                float f = Math.Min(1f, t / 1.05f), angle = spin * (float)(2 * Math.PI) * f * f * (3 - 2 * f);
                up = new TailPoint(-(float)Math.Sin(angle), (float)Math.Cos(angle));
                tail.Step(root, up, 1, 1.65f, 0, 1f / 60); Inspect(tail, root, 1.65f);
                for (int i = 0; i < 48; i++)
                {
                    maxFrame = Math.Max(maxFrame, TailPoint.Distance(tail.Points[i], previous[i])); previous[i] = tail.Points[i];
                    if (frame >= 20 && frame < 70) maxDepth = Math.Max(maxDepth, Math.Abs(tail.Points[i].Depth));
                }
                if (tail.Airborne)
                {
                    TailPoint chord = TailPoint.Sub(tail.Points[47], root), middle = TailPoint.Sub(tail.Points[24], root);
                    float q = TailPoint.Dot(middle, chord) / Math.Max(.0001f, TailPoint.Dot(chord, chord));
                    maxSag = Math.Max(maxSag, TailPoint.Distance(middle, TailPoint.Scale(chord, q)));
                }
                if (frame % 3 == 0)
                    for (int i = 0; i < 48; i++)
                    {
                        TailPoint p = TailPoint.Sub(tail.Points[i], root), l = TailPoint.Sub(testRibbon.Vertices[i * 2], root), r = TailPoint.Sub(testRibbon.Vertices[i * 2 + 1], root);
                        output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:R},{3:R},{4:R},{5:R},{6:R},{7:R},{8:R},{9:R},{10:R}", frame, i, p.X, p.Y, p.Depth, up.X, up.Y, l.X, l.Y, r.X, r.Y));
                    }
            }
        }
        Console.WriteLine("Air spin " + spin + ": arc sag " + maxSag.ToString("F3") + ", depth " + maxDepth.ToString("F3") + ", max frame " + maxFrame.ToString("F3"));
        Check(maxSag > .12f, "Air movement produces an arc instead of a rigid resting shape");
        Check(maxDepth < .35f, "Air reversal favours the somersault plane over horizontal yaw");
        Check(maxFrame < .4f, "Takeoff, flips and landing remain continuous");
        Check(tail.LastFacing == -1, "Landing retains the last air movement facing");
    }
    private static void AirReversal()
    {
        foreach (float direction in new float[] { -1f, 1f })
        foreach (float vertical in new float[] { -2.5f, 0f, 2.5f })
        {
            TailMotion tail = new TailMotion(0); tail.Airborne = true;
            TailPoint root = new TailPoint(0, 0), up = new TailPoint(0, 1);
            for (int i = 0; i < 180; i++)
            { root.X += direction * .05f; root.Y += vertical / 60; tail.Step(root, up, direction, 1.65f, 0, 1f / 60); }
            float rootResponse = -1, tipResponse = -1, maxStep = 0;
            TailPoint lastTip = tail.Points[47];
            TailPoint pathStart = lastTip;
            TailPoint[] tipPath = new TailPoint[120];
            for (int i = 0; i < 120; i++)
            {
                root.X -= direction * .05f; root.Y += vertical / 60;
                tail.Step(root, up, direction, 1.65f, 0, 1f / 60); Inspect(tail, root, 1.65f);
                if (rootResponse < 0 && (tail.Points[2].X - root.X) * direction > .005f) rootResponse = (i + 1) / 60f;
                if (tipResponse < 0 && (tail.Points[47].X - root.X) * direction > .15f) tipResponse = (i + 1) / 60f;
                maxStep = Math.Max(maxStep, TailPoint.Distance(lastTip, tail.Points[47])); lastTip = tail.Points[47];
                tipPath[i] = lastTip;
            }
            Console.WriteLine("Air reversal " + direction + "/" + vertical + ": root " + rootResponse.ToString("F3") + "s, tip " + tipResponse.ToString("F3") + "s, frame " + maxStep.ToString("F3"));
            Check(rootResponse > 0 && rootResponse <= .25f, "Air root reacts to reversed travel within a quarter second");
            Check(tipResponse > rootResponse && tipResponse <= .75f, "Air tip follows later without sticking on the original side");
            Check(maxStep < .3f, "Air reversal does not snap the tip");
            TailPoint pathChord = TailPoint.Sub(lastTip, pathStart);
            float arcDistance = 0;
            foreach (TailPoint point in tipPath)
            {
                TailPoint p = TailPoint.Sub(point, pathStart);
                float projection = TailPoint.Dot(p, pathChord) / Math.Max(.0001f, TailPoint.Dot(pathChord, pathChord));
                arcDistance = Math.Max(arcDistance, TailPoint.Distance(p, TailPoint.Scale(pathChord, projection)));
            }
            Check(arcDistance > .12f, "Tip's world-space trajectory curves through a reversal, not only the silhouette");
        }
    }
    private static void StretchTiming()
    {
        TailPoint up = new TailPoint(0, 1), root = new TailPoint(0, 0);
        TailMotion tail = new TailMotion(0); tail.Airborne = true;
        for (int i = 0; i < 120; i++) tail.Step(root, up, 1, 1.65f, 0, 1f / 60);
        float burst = 0;
        for (int i = 0; i < 36; i++)
        {
            if (i < 12) { root.X += .15f; root.Y += i < 6 ? .05f : -.05f; }
            tail.Step(root, up, 1, 1.65f, 0, 1f / 60);
            burst = Math.Max(burst, ArcLength(tail));
        }
        float sustained = 0;
        for (int i = 0; i < 150; i++)
        {
            root.X += .15f; tail.Step(root, up, 1, 1.65f, 0, 1f / 60);
            sustained = Math.Max(sustained, ArcLength(tail));
        }
        Console.WriteLine("Brief move/jump arc: " + burst.ToString("F3") + "; sustained travel: " + sustained.ToString("F3"));
        Check(burst < 1.65f * 1.18f, "A 0.2-second move/jump burst only slightly stretches the tail");
        Check(sustained > 1.65f * 1.15f && sustained < 1.65f * 1.35f && sustained > burst * 1.08f, "Sustained travel opens a modest extension range");
        foreach (int fps in new int[] { 30, 60, 144 })
        for (int mode = 0; mode < 3; mode++)
        {
            TailMotion sample = new TailMotion(0); sample.Airborne = true; sample.AimHorizontal = 1;
            TailPoint position = new TailPoint(0, 0);
            float peak = 0, early = 0;
            sample.Step(position, up, 1, 1.65f, 0, 1f / fps);
            for (int frame = 0; frame < fps * 6; frame++)
            {
                float time = frame / (float)fps;
                bool active = mode != 1 || time % .4f < .2f;
                if (active)
                {
                    position.X += (mode == 0 ? 1.5f : 9f) / fps;
                    if (mode == 1) position.Y += (time % .4f < .1f ? 3f : -3f) / fps;
                }
                sample.Step(position, up, 1, 1.65f, 0, 1f / fps);
                float ratio = ArcLength(sample) / 1.65f;
                peak = Math.Max(peak, ratio);
                if (time < .5f) early = Math.Max(early, ratio);
                Check(ratio <= 1.301f, "Neither jumping nor sustained movement bypasses the curved-length cap");
            }
            Check(early < 1.2f, "First half second does not produce a large stretch");
            if (mode != 2) Check(peak < 1.2f, "Slow walking and repeated short impulses cannot accumulate full stretch");
            else Check(peak > 1.23f, "Sustained fast movement still opens a visible elastic range");
            Console.WriteLine("Restrained stretch " + fps + "/" + mode + ": early " + early.ToString("F3") + ", peak " + peak.ToString("F3"));
        }
    }
    private static void MovingAimTurns()
    {
        foreach (int fps in new int[] { 30, 60, 144 })
        foreach (float speed in new float[] { -3f, 0f, 3f })
        foreach (float period in new float[] { .1f, .4f, 1.5f })
        {
            TailMotion tail = new TailMotion(0); TailRibbon ribbon = new TailRibbon();
            TailPoint root = new TailPoint(0, 0), up = new TailPoint(0, 1);
            TailPoint[] previous = new TailPoint[48], edges = new TailPoint[96], velocities = new TailPoint[48];
            float[] widths = new float[48];
            float maxCenter = 0, maxEdge = 0, maxWidth = 0, maxAcceleration = 0;
            int worstFrame = 0, worstNode = 0;
            float dt = 1f / fps;
            for (int frame = 0; frame < fps * 12; frame++)
            {
                tail.AimHorizontal = frame < fps * 2 || (int)((frame - fps * 2) / (fps * period)) % 2 == 0 ? .8f : -.8f;
                root.X += speed * dt;
                tail.Step(root, up, 1, 1.65f, 1, dt);
                ribbon.Build(tail.Points, 1.65f, .3f, new TailPoint(0, 0, 1), dt);
                Check(TailPoint.Distance(ribbon.Centers[0], root) < .00001f && ribbon.Radii[47] == 0, "Filtered ribbon retains attachment and pointed tip");
                if (frame % 12 == 0)
                    for (int i = 1; i < 48; i++)
                    {
                        Check(Finite(ribbon.Vertices[i * 2].X) && Finite(ribbon.Vertices[i * 2].Y), "Animated ribbon stays finite");
                        for (int j = 1; j < i - 1; j++)
                            Check(!Crosses(ribbon.Centers[i - 1], ribbon.Centers[i], ribbon.Centers[j - 1], ribbon.Centers[j]), "Temporal filtering does not fold the curve into a loop");
                    }
                if (frame > fps * 2)
                {
                    for (int i = 0; i < 48; i++)
                    {
                        maxCenter = Math.Max(maxCenter, TailPoint.Distance(previous[i], ribbon.Centers[i]));
                        TailPoint velocity = TailPoint.Sub(ribbon.Centers[i], previous[i]);
                        float acceleration = TailPoint.Distance(velocities[i], velocity);
                        if (acceleration > maxAcceleration) { maxAcceleration = acceleration; worstFrame = frame; worstNode = i; }
                        maxWidth = Math.Max(maxWidth, Math.Abs(widths[i] - ribbon.Radii[i]));
                        for (int side = 0; side < 2; side++)
                            maxEdge = Math.Max(maxEdge, Math.Min(TailPoint.Distance(edges[i * 2 + side], ribbon.Vertices[i * 2]), TailPoint.Distance(edges[i * 2 + side], ribbon.Vertices[i * 2 + 1])));
                    }
                }
                for (int i = 0; i < 48; i++) velocities[i] = TailPoint.Sub(ribbon.Centers[i], previous[i]);
                Array.Copy(ribbon.Centers, previous, 48); Array.Copy(ribbon.Vertices, edges, 96); Array.Copy(ribbon.Radii, widths, 48);
            }
            Console.WriteLine("Moving aim " + fps + "fps " + speed + "/" + period + ": center " + maxCenter.ToString("F3") + ", edge " + maxEdge.ToString("F3") + ", radius " + maxWidth.ToString("F3") + ", acceleration " + maxAcceleration.ToString("F3") + " at " + worstFrame + "/" + worstNode);
            Check(maxCenter < 12f * dt && maxEdge < 13f * dt, "Moving aim turns have bounded rendered movement");
            Check(maxAcceleration < 180f * dt * dt, "Moving aim turns do not snap when elastic constraints activate");
            Check(maxWidth < 5f * dt * 1.4f, "Turning toward camera does not collapse a full-width section in one frame, including squash expansion");
        }
    }
    private static void VisualContinuity()
    {
        TailMotion tail = new TailMotion(0); TailRibbon ribbon = new TailRibbon(), raw = new TailRibbon();
        TailPoint root = new TailPoint(0, 0), up = new TailPoint(0, 1), view = new TailPoint(0, 0, 1);
        tail.AimHorizontal = 1;
        for (int frame = 0; frame < 180; frame++)
        {
            root.X += .04f;
            if (frame > 140) tail.AimHorizontal = -1;
            tail.Step(root, up, 1, 1.65f, 1, 1f / 60);
            ribbon.Build(tail.Points, 1.65f, .3f, view, 1f / 60);
        }
        TailPoint[] paused = (TailPoint[])ribbon.Vertices.Clone();
        for (int frame = 0; frame < 30; frame++) ribbon.Build(tail.Points, 1.65f, .3f, view, 0);
        for (int i = 0; i < 96; i++) Check(TailPoint.Distance(paused[i], ribbon.Vertices[i]) < .00001f, "Pausing retains the filtered visual shape");
        root.X += 100; tail.Step(root, up, 1, 1.65f, 1, 1f / 60);
        ribbon.Build(tail.Points, 1.65f, .3f, view, 1f / 60); raw.Build(tail.Points, 1.65f, .3f, view);
        for (int i = 0; i < 48; i++) Check(TailPoint.Distance(ribbon.Centers[i], raw.Centers[i]) < .00001f, "Teleport discards visual history");
        ribbon.Invalidate(); ribbon.Build(tail.Points, 1.65f, .3f, view, 1f / 60);
        for (int i = 0; i < 48; i++) Check(TailPoint.Distance(ribbon.Centers[i], raw.Centers[i]) < .00001f, "Respawn discards visual history");
        tail.AimHorizontal = 1;
        for (int i = 0; i < 120; i++) tail.Step(root, up, 1, 1.65f, 1, 1f / 60);
        for (int i = 0; i < 120; i++)
        {
            tail.AimHorizontal = i % 2 == 0 ? -1 : 1;
            tail.Step(root, up, 1, 1.65f, 1, 1f / 60);
            Check(tail.LastFacing == 1, "Single-frame opposite aim does not start a reversal");
        }
        tail.AimHorizontal = -1;
        for (int i = 0; i < 3; i++) tail.Step(root, up, 1, 1.65f, 1, 1f / 60);
        Check(tail.LastFacing == -1, "A deliberate aim reversal is accepted within 50 milliseconds");
    }
    private static void BackwardSquash(string previewPath)
    {
        using (StreamWriter preview = new StreamWriter(previewPath))
        {
            preview.WriteLine("frame,node,lx,ly,rx,ry,arc,width");
            foreach (int fps in new int[] { 30, 60, 144 })
            foreach (float direction in new float[] { -1, 1 })
            foreach (float speed in new float[] { 3, 6 })
            {
                TailMotion tail = new TailMotion(0); TailRibbon ribbon = new TailRibbon(); TailGroundState ground = new TailGroundState();
                TailPoint root = new TailPoint(0, 0), up = new TailPoint(0, 1), view = new TailPoint(0, 0, 1);
                float dt = 1f / fps, idleArc = 0, idleWidth = 0, shortArc = 10, compressedWidth = 0, rebound = 0;
                float lateMin = 10, lateMax = 0, lastArc = 0, maxArcStep = 0;
                float stopArc = 0, stopEarlyArc = 0;
                tail.AimHorizontal = direction;
                for (int frame = 0; frame < fps * 9; frame++)
                {
                    float time = frame * dt;
                    bool moving = time >= 2 && time < 6;
                    float walkPhase = (time - 2f) % .25f;
                    bool grounded = !moving || walkPhase >= .1f;
                    tail.Airborne = ground.Update(grounded, grounded ? 0 : walkPhase, 5, dt);
                    Check(!tail.Airborne, "Brief walking contact loss does not flip the tail into flight direction");
                    if (moving) root.X -= direction * speed * dt;
                    root.Y = moving ? .015f * (float)Math.Sin((time - 2) * 8 * Math.PI) : 0;
                    tail.Step(root, up, direction, 1.65f, 0, dt);
                    ribbon.Build(tail.Points, 1.65f, .3f, view, dt);
                    float arc = ribbon.Stretch * 1.65f;
                    if (frame == fps * 2 - 1) { idleArc = arc; idleWidth = ribbon.Radii[24]; }
                    if (time >= 4 && time < 6)
                    {
                        shortArc = Math.Min(shortArc, arc); compressedWidth = Math.Max(compressedWidth, ribbon.Radii[24]);
                        lateMin = Math.Min(lateMin, arc); lateMax = Math.Max(lateMax, arc);
                    }
                    if (frame == fps * 6) stopArc = arc;
                    if (frame == fps * 6 + fps / 10) stopEarlyArc = arc;
                    if (time >= 6) rebound = Math.Max(rebound, arc);
                    if (time >= 2) maxArcStep = Math.Max(maxArcStep, Math.Abs(arc - lastArc));
                    lastArc = arc;
                    if (frame % 8 == 0) Inspect(tail, root, 1.65f);
                    if (fps == 60 && direction == 1 && speed == 3)
                        for (int i = 0; i < 48; i++)
                        {
                            TailPoint l = TailPoint.Sub(ribbon.Vertices[i * 2], root), r = TailPoint.Sub(ribbon.Vertices[i * 2 + 1], root);
                            preview.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:R},{3:R},{4:R},{5:R},{6:R},{7:R}", frame, i, l.X, l.Y, r.X, r.Y, arc, ribbon.Radii[24] * 2));
                        }
                }
                Console.WriteLine("Backward squash " + fps + "/" + direction + "/" + speed + ": length " + (shortArc / idleArc).ToString("F3") + ", width " + (compressedWidth / idleWidth).ToString("F3") + ", rebound " + (rebound / idleArc).ToString("F3") + ", steady variation " + (lateMax - lateMin).ToString("F3") + ", step " + maxArcStep.ToString("F3"));
                Check(shortArc < idleArc * .85f, "Backward movement visibly squashes the tail");
                Check(compressedWidth > idleWidth * 1.1f, "Actual animated squashed tail becomes thicker");
                Check(lateMax - lateMin < idleArc * .08f, "Steady backpedalling does not repeatedly reset the tail length");
                Check(maxArcStep < 5f * dt, "Squash and elastic release have bounded length-change speed");
                Check(rebound > idleArc * 1.04f, "Releasing squash overshoots resting length before settling");
                Check(Math.Abs(stopEarlyArc - stopArc) < idleArc * .15f, "Stopping retains compression initially rather than snapping to rest");
                Check(Math.Abs(lastArc - idleArc) < idleArc * .02f, "Rebound settles back near original shape");
                Check(ground.Update(false, 1, 0, dt), "Native jump enters airborne mode immediately");
                Check(ground.Update(true, 0, 1, dt), "One contact frame does not terminate airborne motion");
                for (int i = 0; i < fps / 5; i++) ground.Update(true, 0, 1, dt);
                Check(!ground.Update(true, 0, 1, dt), "Stable landing returns to ground mode");
                ground.Reset();
                Check(ground.Update(false, .21f, 5, dt), "Walking off a ledge still enters flight after contact grace");
            }
        }
    }
    private static void AimedBackpedal()
    {
        foreach (float direction in new float[] { -1f, 1f })
        {
            TailMotion tail = new TailMotion(0); tail.AimHorizontal = direction * .8f;
            TailPoint root = new TailPoint(0, 0), up = new TailPoint(0, 1);
            for (int i = 0; i < 150; i++)
            {
                root.X -= direction * .04f; tail.Step(root, up, -direction, 1.65f, 0, 1f / 60);
                Check(tail.LastFacing == direction, "Backpedalling does not override aim-facing memory");
            }
            Check((tail.Points[2].X - root.X) * direction < -.02f, "Tail root stays behind aimed-facing body when backpedalling");
            for (int i = 0; i < 180; i++) tail.Step(root, up, -direction, 1.65f, 0, 1f / 60);
            Check((tail.Points[47].X - root.X) * direction < -1f, "Resting tail settles opposite the aim direction");
            tail.AimHorizontal = -direction * .8f;
            for (int i = 0; i < 180; i++) tail.Step(root, up, direction, 1.65f, 0, 1f / 60);
            Check(tail.LastFacing == -direction && (tail.Points[47].X - root.X) * direction > 1f, "Changing aim while stationary turns the resting tail");
            for (int i = 0; i < 180; i++)
            {
                tail.AimHorizontal = i % 2 == 0 ? .08f : -.08f;
                root.X += direction * .03f; tail.Step(root, up, direction, 1.65f, 0, 1f / 60);
                Check(tail.LastFacing == -direction, "Near-vertical aim preserves its last side despite opposite movement");
            }
            tail.AimHorizontal = float.NaN;
            for (int i = 0; i < 20; i++) { root.X += direction * .03f; tail.Step(root, up, -direction, 1.65f, 0, 1f / 60); }
            Check(tail.LastFacing == direction, "Absent aim source safely falls back to movement");
        }
        Console.WriteLine("Aimed facing: backpedal, stationary aim turn, vertical aim and missing-source fallback passed.");
    }
}

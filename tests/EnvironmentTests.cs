using System;
using System.Globalization;
using System.IO;
using StickFight.WoofTail;

internal static class EnvironmentTests
{
    private static int checks;
    private static void Check(bool value, string label) { checks++; if (!value) throw new Exception(label); }
    private static TailPoint Lerp(TailPoint a, TailPoint b, float t) { return TailPoint.Add(a, TailPoint.Scale(TailPoint.Sub(b, a), t)); }
    private sealed class Planes : ITailEnvironment
    {
        internal bool active = true;
        internal float floor = -100, wall = 100;
        internal int queries;
        public bool Nearby { get { return active; } }
        public bool Project(ref TailPoint p, float radius)
        {
            queries++;
            if (!active) return false;
            float y = p.Y, x = p.X;
            p.Y = Math.Max(p.Y, floor + radius); p.X = Math.Min(p.X, wall - radius);
            return p.Y != y || p.X != x;
        }
        public TailPoint Move(TailPoint from, TailPoint to, float radius, bool slide)
        {
            queries++;
            if (!active) return to;
            Project(ref from, radius);
            if (slide) { Project(ref to, radius); return to; }
            float t = 1;
            if (to.Y < floor + radius && to.Y < from.Y) t = Math.Min(t, (from.Y - floor - radius) / (from.Y - to.Y));
            if (to.X > wall - radius && to.X > from.X) t = Math.Min(t, (wall - radius - from.X) / (to.X - from.X));
            return Lerp(from, to, Math.Max(0, t));
        }
    }
    private static readonly TailPoint view = new TailPoint(0, 0, 1);
    private sealed class ThinWall : ITailEnvironment
    {
        internal float x = .7f;
        public bool Nearby { get { return true; } }
        public bool Project(ref TailPoint p, float radius)
        {
            if (p.X <= x - radius || p.X >= x + .02f + radius) return false;
            p.X = p.X < x + .01f ? x - radius : x + .02f + radius;
            return true;
        }
        public TailPoint Move(TailPoint from, TailPoint target, float radius, bool slide)
        {
            Project(ref from, radius);
            float edge;
            if (from.X <= x - radius && target.X > x - radius) edge = x - radius;
            else if (from.X >= x + .02f + radius && target.X < x + .02f + radius) edge = x + .02f + radius;
            else { Project(ref target, radius); return target; }
            float t = (edge - from.X) / (target.X - from.X);
            TailPoint hit = Lerp(from, target, t);
            if (slide) hit.Y = target.Y;
            return hit;
        }
    }
    private static void Target(TailRibbon ribbon, float rootY, float rootX, float slope)
    {
        TailPoint[] points = new TailPoint[48];
        for (int i = 0; i < points.Length; i++)
        {
            float t = i / 47f;
            points[i] = new TailPoint(rootX + t * 1.32f, rootY + slope * t + .06f * (float)Math.Sin(t * 4), .2f * t);
        }
        ribbon.Build(points, 1.32f, .3f, view);
    }
    private static void Inspect(TailRibbon ribbon, Planes world, float rootY, float rootX, bool geometry)
    {
        Check(TailPoint.Distance(ribbon.Centers[0], new TailPoint(rootX, rootY)) < .0001f, "Pinned root");
        for (int i = 1; i < 48; i++)
        {
            TailPoint p = ribbon.Centers[i];
            Check(!float.IsNaN(p.X) && !float.IsNaN(p.Y) && !float.IsInfinity(p.Y), "Finite environment correction");
            Check(p.Y >= world.floor + ribbon.Radii[i] - .0001f, "Tail thickness above ground " + i);
            Check(p.X <= world.wall - ribbon.Radii[i] + .0001f, "Tail thickness outside wall " + i);
            if (geometry)
                for (int k = 0; k < 2; k++)
                {
                    TailPoint edge = ribbon.Vertices[i * 2 + k];
                    Check(edge.Y >= world.floor - .0001f && edge.X <= world.wall + .0001f, "Final mesh remains outside obstacle");
                }
        }
    }
    private static void Write(StreamWriter output, string name, TailRibbon ribbon)
    {
        for (int i = 0; i < 48; i++)
            output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7}", name, i,
                ribbon.Centers[i].X, ribbon.Centers[i].Y, ribbon.Vertices[i * 2].X, ribbon.Vertices[i * 2].Y,
                ribbon.Vertices[i * 2 + 1].X, ribbon.Vertices[i * 2 + 1].Y));
    }
    private static void Contacts(StreamWriter output)
    {
        foreach (int fps in new int[] { 30, 60, 144 })
        {
            TailRibbon ribbon = new TailRibbon(); TailAvoidance avoid = new TailAvoidance();
            Planes world = new Planes(); world.floor = 0;
            for (int frame = 0; frame < fps * 3; frame++)
            {
                // A moving floor and a wall entering the active broad phase.
                world.floor = frame < fps ? 0 : .08f * (float)Math.Sin((frame - fps) * Math.PI / fps);
                world.wall = frame < fps * 2 ? 100 : .9f;
                Target(ribbon, .38f, 0, -.65f);
                if (avoid.Apply(ribbon, world, 1.32f, 1f / fps)) ribbon.RebuildContactVertices(view);
                Inspect(ribbon, world, .38f, 0, true);
                if (fps == 60 && frame == fps - 1) Write(output, "floor", ribbon);
                if (fps == 60 && frame == fps * 3 - 1) Write(output, "corner", ribbon);
            }
            // Obstacle removal must release old corrections smoothly and settle.
            world.active = false; int queries = world.queries;
            for (int frame = 0; frame < fps * 2; frame++)
            {
                Target(ribbon, .38f, 0, -.65f);
                avoid.Apply(ribbon, world, 1.32f, 1f / fps);
            }
            TailRibbon target = new TailRibbon(); Target(target, .38f, 0, -.65f);
            Check(TailPoint.Distance(target.Centers[47], ribbon.Centers[47]) < .001f, "Smooth release converges");
            Check(world.queries == queries, "No fine queries when no environment nearby");
            // Fresh enabled tail, zero-dt pause, teleports and root inside a solid.
            world.active = true; world.wall = .9f; world.floor = 0;
            foreach (float y in new float[] { .4f, -.1f, 10, .4f })
            {
                Target(ribbon, y, 0, -.65f); avoid.Apply(ribbon, world, 1.32f, 0);
                Check(ribbon.Centers[0].Y == y, "Root must never be pushed out of solid");
                for (int i = 0; i < 48; i++) Check(!float.IsNaN(ribbon.Centers[i].Y), "Initial overlap recovery is finite");
            }
            avoid.Reset(); world.active = false; Target(ribbon, .38f, 0, -.65f);
            Check(!avoid.Apply(ribbon, world, 1.32f, 1f / fps), "Disabled/reset correction leaves free tail unchanged");
        }
    }
    private static float BounceEnergy(float strength)
    {
        TailMotion motion = new TailMotion(0); motion.Bounce = strength;
        TailPoint root = new TailPoint(), up = new TailPoint(0, 1);
        float energy = 0; TailPoint last = new TailPoint();
        for (int i = 0; i < 600; i++)
        {
            if (i < 90) root.X += .05f;
            motion.AimHorizontal = 1;
            motion.Step(root, up, 1, 1.32f, 0, 1f / 60);
            float length = 0;
            for (int j = 1; j < 48; j++)
            {
                length += TailPoint.Distance(motion.Points[j - 1], motion.Points[j]);
                Check(!float.IsNaN(motion.Points[j].X), "Finite bounce positions");
            }
            Check(length < 1.32f * 1.301f, "Stronger rebound must retain stretch cap");
            if (i > 110 && i < 240) energy += TailPoint.Distance(motion.Points[47], last);
            last = motion.Points[47];
        }
        return energy;
    }
    private static float Cross(TailPoint a, TailPoint b, TailPoint c)
    { return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X); }
    private static void WallCompression(StreamWriter output)
    {
        foreach (int fps in new int[] { 30, 60, 144 })
            foreach (bool turning in new bool[] { false, true })
            {
                Planes world = new Planes(); world.wall = .27f;
                TailRibbon ribbon = new TailRibbon(); TailAvoidance avoid = new TailAvoidance();
                TailPoint[] source = new TailPoint[48]; TailPoint lastTip = new TailPoint();
                for (int frame = 0; frame < fps * 3; frame++)
                {
                    for (int i = 0; i < 48; i++)
                    {
                        float t = i / 47f;
                        source[i] = new TailPoint((turning ? .8f : 1.32f) * t, .7f + .01f * (float)Math.Sin(t * 4), turning ? t : .2f * t);
                    }
                    ribbon.Build(source, 1.32f, .3f, view);
                    if (avoid.Apply(ribbon, world, 1.32f, 1f / fps)) ribbon.RebuildContactVertices(view);
                    Inspect(ribbon, world, .7f, 0, true);
                    if (frame > fps)
                    {
                        float arc = 0, widest = 0;
                        for (int i = 1; i < 48; i++)
                        {
                            TailPoint delta = TailPoint.Sub(ribbon.Centers[i], ribbon.Centers[i - 1]); delta.Depth = 0;
                            arc += TailPoint.Distance(delta, new TailPoint()); widest = Math.Max(widest, ribbon.Radii[i]);
                            Check(Math.Abs(ribbon.Centers[i].Depth) < .002f, "Wall compression remains in the character plane, including depth turns");
                            for (int j = 1; j < i - 1; j++)
                            {
                                TailPoint a = ribbon.Centers[i - 1], b = ribbon.Centers[i];
                                TailPoint c = ribbon.Centers[j - 1], d = ribbon.Centers[j];
                                Check(!(Cross(a, b, c) * Cross(a, b, d) < -.00000001f && Cross(c, d, a) * Cross(c, d, b) < -.00000001f), "Pressed tail must not fold back across itself");
                            }
                        }
                        Check(arc > 1.32f * .75f && arc < 1.32f * 1.35f, "Close wall preserves visible tail length instead of collapsing");
                        Check(widest > .04f, "Wall contact retains visible width");
                        if (frame > fps * 2) Check(TailPoint.Distance(ribbon.Centers[47], lastTip) < .005f, "Stationary pressed tail settles without tangent flipping: fps=" + fps + " frame=" + frame + " turning=" + turning + " step=" + TailPoint.Distance(ribbon.Centers[47], lastTip));
                    }
                    lastTip = ribbon.Centers[47];
                }
                if (fps == 60 && !turning) Write(output, "pressed", ribbon);
                world.wall = 100; // Keep broad-phase active while leaving contact.
                for (int frame = 0; frame < fps * 2; frame++)
                { ribbon.Build(source, 1.32f, .3f, view); avoid.Apply(ribbon, world, 1.32f, 1f / fps); }
                Check(TailPoint.Distance(ribbon.Centers[47], source[47]) < .001f, "Leaving wall restores original depth and shape");
            }
    }
    private static void ThinWallAndStress()
    {
        ThinWall wall = new ThinWall(); TailAvoidance avoid = new TailAvoidance(); TailRibbon ribbon = new TailRibbon();
        for (int frame = 0; frame < 360; frame++)
        {
            wall.x = .7f + .15f * (float)Math.Sin(frame * .03f);
            Target(ribbon, .4f, 0, frame % 120 < 60 ? -.2f : .4f);
            if (avoid.Apply(ribbon, wall, 1.32f, 1f / 60)) ribbon.RebuildContactVertices(view);
            for (int i = 1; i < 48; i++)
            {
                Check(ribbon.Centers[i].X <= wall.x - ribbon.Radii[i] + .0001f, "Swept chain remains on root side of moving thin wall");
                Check(ribbon.Vertices[i * 2].X <= wall.x + .0001f && ribbon.Vertices[i * 2 + 1].X <= wall.x + .0001f, "Thin wall excludes final edges");
            }
        }
        foreach (int fps in new int[] { 30, 60, 144 })
            foreach (float strength in new float[] { .25f, 1.35f, 3f })
            {
                TailMotion motion = new TailMotion(0); motion.Bounce = strength;
                for (int frame = 0; frame < fps * 8; frame++)
                {
                    float time = (float)frame / fps;
                    motion.Airborne = frame % (fps * 2) >= fps;
                    motion.AimHorizontal = frame % (fps / 3) < fps / 6 ? 1 : -1;
                    TailPoint root = new TailPoint((float)Math.Sin(time * 4) * 2, (float)Math.Cos(time * 5));
                    TailPoint up = new TailPoint((float)Math.Sin(time * 6), (float)Math.Cos(time * 6));
                    motion.Step(root, up, 1, 1.32f, 1, 1f / fps);
                    float length = 0;
                    for (int i = 1; i < 48; i++) length += TailPoint.Distance(motion.Points[i], motion.Points[i - 1]);
                    Check(length < 1.32f * 1.301f && !float.IsNaN(length), "Rapid turns/max bounce preserve finite bounded length");
                }
            }
    }
    private static void DynamicContact(StreamWriter output)
    {
        foreach (int fps in new int[] { 30, 60, 144 })
        {
            Planes world = new Planes(); world.active = false;
            TailAvoidance avoid = new TailAvoidance(); TailRibbon ribbon = new TailRibbon();
            TailPoint[] source = new TailPoint[48]; TailPoint previousTip = new TailPoint();
            float chosenSide = 0, largestStep = 0, previousFreeY = 0;
            for (int frame = 0; frame < fps * 7; frame++)
            {
                float time = (float)frame / fps;
                // Vary which control node is the first hit, and reverse the
                // free curve's tiny slope repeatedly during one contact episode.
                float rootY = .7f + .02f * (float)Math.Sin(time * 2);
                float slope = .035f * (float)Math.Sin(time * 14);
                for (int i = 0; i < 48; i++)
                {
                    float t = i / 47f;
                    source[i] = new TailPoint(1.32f * t, rootY + slope * t, .2f * t * (float)Math.Sin(time * 3));
                }
                world.active = frame > 0;
                world.wall = .32f + .045f * (float)Math.Sin(time * 7);
                ribbon.Build(source, 1.32f, .3f, view);
                if (avoid.Apply(ribbon, world, 1.32f, 1f / fps)) ribbon.RebuildContactVertices(view);
                TailPoint tip = ribbon.Centers[47];
                if (frame > 0)
                {
                    float step = Math.Abs(tip.Y - previousTip.Y);
                    largestStep = Math.Max(largestStep, step);
                    float deformationStep = Math.Abs((tip.Y - previousTip.Y) - (source[47].Y - previousFreeY));
                    Check(deformationStep <= 1.32f * 1.8f / fps + .002f, "Contact unfolding has bounded tangential speed: fps=" + fps + " frame=" + frame + " step=" + deformationStep);
                }
                if (frame == fps * 2) chosenSide = Math.Sign(tip.Y - rootY);
                if (frame > fps * 2)
                    Check((tip.Y - rootY) * chosenSide > .25f, "Contact direction cannot flip with small aim/wall motion: fps=" + fps + " frame=" + frame);
                if (fps == 60 && (frame == 1 || frame == 8 || frame == 20 || frame == 60)) Write(output, "contact" + frame, ribbon);
                previousTip = tip; previousFreeY = source[47].Y;
            }
            Console.WriteLine("Moving contact " + fps + " fps: maximum tip tangent step=" + largestStep);
            // Leaving contact long enough must release the lock. A new, clearly
            // descending approach can choose the opposite way around the wall.
            world.wall = 100;
            bool stillCorrecting = false;
            for (int frame = 0; frame < fps * 3; frame++)
            {
                for (int i = 0; i < 48; i++) { float t = i / 47f; source[i] = new TailPoint(t * 1.32f, .7f - chosenSide * .3f * t); }
                ribbon.Build(source, 1.32f, .3f, view);
                stillCorrecting = avoid.Apply(ribbon, world, 1.32f, 1f / fps);
            }
            Check(!stillCorrecting, "After separation the render filter fully releases instead of latching residual smoothing");
            world.wall = .32f;
            for (int frame = 0; frame < fps * 3; frame++)
            { ribbon.Build(source, 1.32f, .3f, view); avoid.Apply(ribbon, world, 1.32f, 1f / fps); }
            Check((ribbon.Centers[47].Y - .7f) * chosenSide < -.25f, "A new contact after separation can choose the other direction");
        }
    }
    public static void Main(string[] args)
    {
        try { Run(args); }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex.Message); Environment.ExitCode = 1; }
    }
    private static void Run(string[] args)
    {
        using (StreamWriter output = new StreamWriter(args[0]))
        {
            output.WriteLine("case,index,x,y,leftx,lefty,rightx,righty");
            Contacts(output);
            WallCompression(output);
            DynamicContact(output);
            TailRibbon ribbon = new TailRibbon(); Target(ribbon, .38f, 0, 0); Write(output, "silhouette", ribbon);
        }
        float oldBounce = BounceEnergy(1), maxBounce = BounceEnergy(3);
        ThinWallAndStress();
        Console.WriteLine("Rebound travel after stop: old=" + oldBounce + ", max=" + maxBounce);
        Check(maxBounce > oldBounce * 1.2f, "Maximum bounce has measurably stronger rebound");
        Check(TailRibbon.Profile(.5f) > TailRibbon.Profile(0) * 1.8f, "Fluffy center vs supported root");
        Check(TailRibbon.Profile(.8f) < TailRibbon.Profile(.5f) * .5f, "Narrower outer tail");
        Check(TailRibbon.Profile(1) < .0001f, "Pointed tip");
        Console.WriteLine("PASS: " + checks + " environment/rebound assertions (analytic obstacles; not native Unity physics).");
    }
}

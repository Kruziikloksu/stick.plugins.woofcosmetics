using System;
using StickFight.WoofTail;

internal static class TransitionTests
{
    private const float Length = 1.32f;
    private static int failures, checks;
    private static void Check(bool ok, string message)
    { checks++; if (!ok) { failures++; Console.Error.WriteLine(message); } }
    private static float Arc(TailPoint[] points)
    {
        float total = 0;
        for (int i = 1; i < points.Length; i++) total += TailPoint.Distance(points[i], points[i - 1]);
        return total;
    }
    // A new/moving map can briefly contain the attachment, while the old map
    // is still unloading. Its nearest escape surface may be very far away.
    private sealed class MovingFloor : ITailEnvironment
    {
        internal float height = 20;
        internal bool active = true;
        public bool Nearby { get { return active; } }
        public bool Project(ref TailPoint p, float radius)
        {
            if (!active || p.Y >= height + radius) return false;
            p.Y = height + radius; return true;
        }
        public TailPoint Move(TailPoint from, TailPoint target, float radius, bool slide)
        { Project(ref target, radius); return target; }
    }
    private static void PreserveTransport(int fps, bool contact)
    {
        TailPoint up = new TailPoint(0, 1), view = new TailPoint(0, 0, 1), root = new TailPoint();
        TailMotion motion = new TailMotion(.7f), reference = new TailMotion(.7f);
        TailRibbon ribbon = new TailRibbon();
        for (int i = 0; i < fps; i++)
        {
            root = new TailPoint(i * .02f, .2f * (float)Math.Sin(i * .1f));
            motion.AimHorizontal = reference.AimHorizontal = i < fps / 2 ? 1 : -1;
            motion.Airborne = reference.Airborne = true;
            motion.Step(root, up, 1, Length, 1, 1f / fps);
            reference.Step(root, up, 1, Length, 1, 1f / fps);
            ribbon.Build(motion.Points, Length, .3f, view, 1f / fps);
        }
        // Stand in for a contact-deformed displayed curve, distinct from the
        // free spring. Its bend AND thickness must survive the entire freeze.
        if (contact)
        {
            for (int i = 1; i < TailMotion.Count; i++)
            {
                ribbon.Centers[i].Y += .12f * (float)Math.Sin(Math.PI * i / (TailMotion.Count - 1));
                ribbon.Radii[i] *= .8f;
            }
            ribbon.RebuildContactVertices(view);
        }
        TailPoint[] oldPoints = (TailPoint[])motion.Points.Clone();
        TailPoint[] oldCenters = (TailPoint[])ribbon.Centers.Clone();
        TailPoint[] oldVertices = (TailPoint[])ribbon.Vertices.Clone();
        float[] oldRadii = (float[])ribbon.Radii.Clone();
        TailPoint destination = root;
        for (int i = 0; i < fps * 3; i++)
        {
            destination = TailPoint.Add(root, new TailPoint(i * .8f, i * .3f, i * .01f));
            motion.Transport(destination); ribbon.Transport(destination);
            TailPoint delta = TailPoint.Sub(destination, root);
            for (int j = 0; j < TailMotion.Count; j++)
            {
                Check(TailPoint.Distance(motion.Points[j], TailPoint.Add(oldPoints[j], delta)) < .002f, "Frozen simulation changed its pose");
                Check(TailPoint.Distance(ribbon.Centers[j], TailPoint.Add(oldCenters[j], delta)) < .002f, "Frozen contact curve changed its pose");
                Check(ribbon.Radii[j] == oldRadii[j], "Frozen width changed");
            }
            for (int j = 0; j < oldVertices.Length; j++)
                Check(TailPoint.Distance(ribbon.Vertices[j], TailPoint.Add(oldVertices[j], delta)) < .002f, "Frozen mesh changed shape");
        }
        ribbon.ResumeFromDisplay();
        TailPoint nextMove = new TailPoint(.01f, -.005f);
        bool reset = motion.Step(TailPoint.Add(destination, nextMove), up, -1, Length, 1, 1f / fps);
        reference.Step(TailPoint.Add(root, nextMove), up, -1, Length, 1, 1f / fps);
        Check(!reset, "Resuming reset the saved spring");
        TailPoint transport = TailPoint.Sub(destination, root);
        for (int i = 0; i < TailMotion.Count; i++)
            Check(TailPoint.Distance(motion.Points[i], TailPoint.Add(reference.Points[i], transport)) < .003f,
                "Transport changed spring phase/velocity or injected relocation speed");
        ribbon.Build(motion.Points, Length, .3f, view, 1f / fps);
        for (int i = 0; i < TailMotion.Count; i++)
            Check(TailPoint.Distance(ribbon.Centers[i], TailPoint.Add(oldCenters[i], transport)) < .1f,
                "First resumed frame jumped away from the saved visible curve");
    }
    private static void LobbyUpdates()
    {
        Check(!TailTransition.IsTransporting(false, true, true, false, false, false, false), "Idle lobby must not freeze at the native default animation pose");
        Check(!TailTransition.IsTransporting(false, true, true, true, false, false, false), "Lobby entrance animation is not map transport");
        Check(TailTransition.IsTransporting(true, true, true, false, false, false, false), "First map load from lobby still freezes the saved tail");
        Check(TailTransition.IsTransporting(false, true, true, false, true, true, true), "First map handoff retains the freeze for the loading yield");
        Check(TailTransition.IsTransporting(false, false, true, false, true, false, true), "Inter-map hold retains the saved pose");
        Check(TailTransition.IsTransporting(false, false, false, true, true, false, true), "Map travel animation retains the saved pose");
        Check(!TailTransition.IsTransporting(false, false, false, false, true, false, true), "Completed map transport resumes simulation");
        Check(!TailTransition.IsTransporting(false, true, true, false, true, true, false), "Returning to lobby must unfreeze despite the default animation state");
        TailMotion motion = new TailMotion(0);
        TailPoint up = new TailPoint(0, 1), root = new TailPoint();
        motion.Step(root, up, 1, Length, 1, 1f / 60);
        TailPoint start = motion.Points[TailMotion.Count - 1];
        bool frozen = false;
        for (int i = 0; i < 120; i++)
        {
            frozen = TailTransition.IsTransporting(false, true, true, false, frozen, false, false);
            if (frozen) motion.Transport(root);
            else motion.Step(root, up, 1, Length, 1, 1f / 60);
        }
        Check(TailPoint.Distance(start, motion.Points[TailMotion.Count - 1]) > .01f, "Tail idle sway actually advances while standing in lobby");
    }
    public static void Main()
    {
        TailPoint up = new TailPoint(0, 1), view = new TailPoint(0, 0, 1);
        LobbyUpdates();
        foreach (int fps in new int[] { 30, 60, 144 })
        {
            PreserveTransport(fps, false); PreserveTransport(fps, true);
            TailMotion motion = new TailMotion(0);
            motion.Step(new TailPoint(), up, 1, Length, 1, 1f / fps);
            // Many small scripted moves while scaled time is zero must not
            // leave every node except the attachment at the old map location.
            for (int i = 1; i <= 12; i++)
                motion.Step(new TailPoint(i * .6f, i * .3f), up, 1, Length, 1, 0);
            Check(Arc(motion.Points) <= Length * 1.301f, "Paused map transport stretched the first span: " + Arc(motion.Points));
            foreach (float dt in new float[] { 0, 1f / fps })
            {
                TailRibbon ribbon = new TailRibbon(); TailAvoidance avoidance = new TailAvoidance();
                MovingFloor floor = new MovingFloor();
                motion.Invalidate();
                motion.Step(new TailPoint(), up, 1, Length, 1, 1f / fps);
                ribbon.Build(motion.Points, Length, .3f, view, dt);
                avoidance.Apply(ribbon, floor, Length, dt);
                ribbon.RebuildContactVertices(view);
                Check(Arc(ribbon.Centers) <= Length * 1.451f, "Map overlap bypassed final length limit: " + Arc(ribbon.Centers));
                for (int i = 1; i < TailMotion.Count; i++)
                    Check(TailPoint.Distance(ribbon.Centers[i], ribbon.Centers[i - 1]) <= Length * .121f, "Long isolated span after map overlap");
                floor.active = false;
                ribbon.Build(motion.Points, Length, .3f, view, dt);
                avoidance.Apply(ribbon, floor, Length, dt);
                Check(Arc(ribbon.Centers) <= Length * 1.301f, "Old map contact offset survived recovery");
            }
            // Positive-dt distant respawn remains bounded on the very first frame.
            motion.Step(new TailPoint(-80, 100), up, -1, Length, 1, 1f / fps);
            Check(Arc(motion.Points) <= Length * 1.301f, "Distant respawn retained old nodes");
        }
        Console.WriteLine("Transition tests: " + checks + " checks, " + failures + " failures");
        Environment.ExitCode = failures == 0 ? 0 : 1;
    }
}

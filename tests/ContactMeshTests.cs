using System;
using System.IO;
using System.Globalization;
using StickFight.WoofTail;

internal static class ContactMeshTests
{
    private sealed class Wall : ITailEnvironment
    {
        internal float edge = -.85f;
        public bool Nearby { get { return true; } }
        public bool Project(ref TailPoint p, float r)
        { if (p.X >= edge + r) return false; p.X = edge + r; return true; }
        public TailPoint Move(TailPoint a, TailPoint b, float r, bool slide)
        {
            Project(ref a, r);
            if (slide) { Project(ref b, r); return b; }
            if (b.X < edge + r && b.X < a.X)
            {
                float t = Math.Max(0, (a.X - edge - r) / (a.X - b.X));
                b = TailPoint.Add(a, TailPoint.Scale(TailPoint.Sub(b, a), t));
            }
            return b;
        }
    }
    private static void Check(bool condition, string text) { if (!condition) throw new Exception(text); }
    private static float Size(TailPoint p) { return TailPoint.Distance(p, new TailPoint()); }
    public static int Main(string[] args)
    {
        try { Run(args[0]); return 0; }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex.Message); return 1; }
    }
    private static void Run(string path)
    {
        using (StreamWriter csv = new StreamWriter(path))
        {
            csv.WriteLine("fps,frame,index,x,y,lx,ly,rx,ry,radius");
            foreach (int fps in new int[] { 30, 60, 144 })
            {
                TailMotion motion = new TailMotion(0); motion.Bounce = 1.35f; motion.AimHorizontal = 1; motion.Airborne = false;
                TailRibbon ribbon = new TailRibbon(), freeReference = new TailRibbon(); TailAvoidance avoidance = new TailAvoidance(); Wall world = new Wall();
                float worstTurn = 0, worstWidth = 0, worstRatio = 1; int worstFrame = 0;
                for (int frame = 0; frame < fps * 9; frame++)
                {
                    float time = (float)frame / fps, travel = Math.Max(0, Math.Min(1.25f, (time - 1.5f) * .5f));
                    TailPoint root = new TailPoint(.7f - travel, .8f + .025f * (float)Math.Sin(time * 3));
                    TailPoint up = new TailPoint(.18f * (float)Math.Sin(time * 4), 1);
                    motion.Step(root, up, 1, 1.32f, 1, 1f / fps);
                    // Exercise the real animated render path: non-animated Build
                    // does not expose feedback through previous frame widths.
                    ribbon.Build(motion.Points, 1.32f, .3f, new TailPoint(0, 0, 1), 1f / fps);
                    freeReference.Build(motion.Points, 1.32f, .3f, new TailPoint(0, 0, 1), 1f / fps);
                    for (int i = 0; i < 48; i++)
                        Check(Math.Abs(ribbon.Radii[i] - freeReference.Radii[i]) < .00001f, "Contact narrowing must not feed back into the next free frame");
                    if (avoidance.Apply(ribbon, world, 1.32f, 1f / fps)) ribbon.RebuildContactVertices(new TailPoint(0, 0, 1));
                    float min = float.MaxValue, max = 0, variation = 0, widest = 0;
                    for (int i = 0; i < 48; i++)
                    {
                        TailPoint p = ribbon.Centers[i];
                        Check(!float.IsNaN(p.X), "Finite contact mesh");
                        if (i > 0)
                        {
                            float d = TailPoint.Distance(p, ribbon.Centers[i - 1]); min = Math.Min(min, d); max = Math.Max(max, d);
                            variation += Math.Abs(ribbon.Radii[i] - ribbon.Radii[i - 1]);
                        }
                        widest = Math.Max(widest, ribbon.Radii[i]);
                        if (i > 0 && i < 47)
                        {
                            TailPoint a = TailPoint.Sub(p, ribbon.Centers[i - 1]), b = TailPoint.Sub(ribbon.Centers[i + 1], p);
                            float angle = (float)Math.Acos(Math.Max(-1, Math.Min(1, TailPoint.Dot(a, b) / Math.Max(.00000001f, Size(a) * Size(b))))) * 180 / (float)Math.PI;
                            if (time > 2 && angle > worstTurn) { worstTurn = angle; worstFrame = frame; }
                        }
                        Check(ribbon.Vertices[i * 2].X >= world.edge - .0001f && ribbon.Vertices[i * 2 + 1].X >= world.edge - .0001f, "Final contact silhouette outside wall");
                        if (fps == 60)
                            csv.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9}", fps, frame, i, p.X, p.Y,
                                ribbon.Vertices[i * 2].X, ribbon.Vertices[i * 2].Y, ribbon.Vertices[i * 2 + 1].X, ribbon.Vertices[i * 2 + 1].Y, ribbon.Radii[i]));
                    }
                    if (time > 2) { worstWidth = Math.Max(worstWidth, variation / Math.Max(.001f, widest)); worstRatio = Math.Max(worstRatio, max / Math.Max(.00001f, min)); }
                }
                Console.WriteLine("Animated approach " + fps + " fps: worst turn=" + worstTurn + " deg at " + worstFrame + ", width variation=" + worstWidth + ", spacing ratio=" + worstRatio);
                Check(worstTurn < 20f, "Contact bend should spread over an arc, not one sharp section");
                Check(worstWidth < 3f, "Moving contact must not produce repeated wide/narrow wrinkles");
                Check(worstRatio < 1.2f, "Contact samples should retain near-uniform spacing");
            }
        }
        Console.WriteLine("PASS: animated contact mesh has rounded bends, stable widths and regular spacing.");
    }
}

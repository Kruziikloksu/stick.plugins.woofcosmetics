using System;
using System.Globalization;
using System.IO;
using StickFight.WoofTail;

internal static class CatInertiaTests
{
    private static int checks;
    private static void Check(bool ok, string label) { checks++; if (!ok) throw new Exception(label); }
    private static TailPoint Relative(TailPoint[] points, int i) { return TailPoint.Sub(points[i], points[0]); }
    private static float Bend(TailPoint[] p)
    {
        float angle = 0;
        for (int i = 2; i < p.Length; i++)
        {
            TailPoint a = TailPoint.Sub(p[i - 1], p[i - 2]), b = TailPoint.Sub(p[i], p[i - 1]);
            float n = TailPoint.Distance(a, new TailPoint()) * TailPoint.Distance(b, new TailPoint());
            angle += (float)Math.Acos(Math.Max(-1, Math.Min(1, TailPoint.Dot(a, b) / Math.Max(.000001f, n))));
        }
        return angle;
    }
    private static void Inertia(bool baseline)
    {
        foreach (int fps in new int[] { 30, 60, 144 })
        {
            CatTailMotion cat = new CatTailMotion(0); cat.Pose = 1; cat.AimHorizontal = 1;
            cat.Gestures = false;
            cat.Step(new TailPoint(), new TailPoint(0, 1), 1, 1.2f, 0, 0);
            TailPoint initial = Relative(cat.Points, 47), previous = initial;
            float recoveryMotion = 0, minBend = 100, maxBend = 0, minY = 100, maxY = -100, movingBend = 0;
            float maxBendChange = 0, previousBend = Bend(cat.Points);
            for (int frame = 1; frame < fps * 9; frame++)
            {
                float time = (float)frame / fps;
                float x = time < 1 ? 0 : time < 2 ? (time - 1) * 3 : 3;
                cat.Step(new TailPoint(x, 0), new TailPoint(0, 1), 1, 1.2f, 0, 1f / fps);
                TailPoint tip = Relative(cat.Points, 47);
                float bend = Bend(cat.Points);
                if (frame == (int)(fps * 1.7f)) movingBend = bend;
                maxBendChange = Math.Max(maxBendChange, Math.Abs(bend - previousBend));
                if (time > 2.1f && time < 3.8f)
                {
                    recoveryMotion += TailPoint.Distance(tip, previous);
                    minBend = Math.Min(minBend, bend); maxBend = Math.Max(maxBend, bend);
                    minY = Math.Min(minY, tip.Y); maxY = Math.Max(maxY, tip.Y);
                }
                if (!baseline) Check(TailPoint.Distance(tip, previous) * fps < 9, "Inertial tail remains continuous");
                previous = tip; previousBend = bend;
            }
            Console.WriteLine("fps=" + fps + " post-stop tip travel=" + recoveryMotion + " bend range=" + (maxBend - minBend)
                + " vertical rebound=" + (maxY - minY) + " moving curvature=" + movingBend + " max frame bend change=" + maxBendChange);
            if (!baseline)
            {
                Check(recoveryMotion > .30f, "Visible follow-through after player stops, even without idle waves");
                Check(movingBend > 1f, "Locomotion retains a clearly bent tail rather than flattening it");
                Check(maxBend - minBend > .35f, "Tail changes curvature instead of rigidly swinging");
                Check(maxY - minY > .15f, "Visible rebound in the gameplay plane");
                Check(TailPoint.Distance(Relative(cat.Points, 47), initial) < .05f, "Inertia eventually settles without permanent drift");
            }
        }
    }
    private static void Preview(string path)
    {
        using (StreamWriter output = new StreamWriter(path))
        {
            output.WriteLine("frame,time,index,x,y,ax,ay,bx,by,rootX");
            CatTailMotion cat = new CatTailMotion(0); cat.Pose = 1;
            TailRibbon ribbon = new TailRibbon(); ribbon.Feline = true;
            for (int frame = 0; frame < 420; frame++)
            {
                float t = frame / 60f;
                float x = t < 1 ? 0 : t < 2 ? (t - 1) * 3 : t < 3.5f ? 3 : t < 4.5f ? 3 - (t - 3.5f) * 3 : 0;
                cat.AimHorizontal = t < 3.5f ? 1 : -1;
                cat.Step(new TailPoint(x, 0), new TailPoint(0, 1), 1, 1.2f, .7f, 1f / 60);
                ribbon.Build(cat.Points, 1.2f, .105f, new TailPoint(0, 0, 1), 1f / 60);
                for (int i = 0; i < 48 + ribbon.EndCap.Length; i++)
                {
                    TailPoint a = i < 48 ? ribbon.Vertices[i * 2] : ribbon.EndCap[i - 48];
                    TailPoint b = i < 48 ? ribbon.Vertices[i * 2 + 1] : a;
                    TailPoint c = i < 48 ? ribbon.Centers[i] : a;
                    output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9}",
                        frame, t, i, c.X - x, c.Y, a.X - x, a.Y, b.X - x, b.Y, x));
                }
            }
        }
    }
    public static int Main(string[] args)
    {
        try { Inertia(args.Length > 1); Preview(args[0]); Console.WriteLine("PASS: cat inertia: " + checks); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}

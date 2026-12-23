using System;
using System.IO;
using System.Globalization;
using StickFight.WoofTail;

internal static class CatTailTests
{
    private static int checks;
    private static readonly TailPoint view = new TailPoint(0, 0, 1);
    private static void Check(bool ok, string label) { checks++; if (!ok) throw new Exception(label); }
    private static bool Finite(float n) { return !float.IsNaN(n) && !float.IsInfinity(n); }
    private static TailPoint Relative(TailPoint[] p, int i) { return TailPoint.Sub(p[i], p[0]); }
    private static void Geometry(CatTailMotion motion, float length)
    {
        float total = 0;
        for (int i = 0; i < motion.Points.Length; i++)
        {
            TailPoint p = motion.Points[i];
            Check(Finite(p.X) && Finite(p.Y) && Finite(p.Depth), "Finite cat tail");
            if (i > 0) total += TailPoint.Distance(p, motion.Points[i - 1]);
            Check(TailPoint.Distance(p, motion.Points[0]) < length * 1.001f, "No runaway nodes");
        }
        Check(Math.Abs(total - length) < length * .0002f, "Cat tail retains arc length");
    }
    private static void Motion()
    {
        foreach (int fps in new int[] { 30, 60, 144 })
        foreach (float response in new float[] { .1f, .24f, .6f })
        foreach (float curl in new float[] { 0, 1, 1.5f })
        {
            CatTailMotion motion = new CatTailMotion(.3f); motion.Response = response; motion.Curl = curl;
            TailPoint previous = new TailPoint();
            for (int frame = 0; frame < fps * 9; frame++)
            {
                float t = (float)frame / fps;
                TailPoint root = new TailPoint(.5f * (float)Math.Sin(t * 3), .3f * (float)Math.Sin(t * 2));
                motion.AimHorizontal = t < 2 ? 1 : t < 4 ? -1 : (float)Math.Sin(t * 7);
                motion.Airborne = t > 4;
                TailPoint up = t > 4 ? new TailPoint((float)Math.Sin(t), (float)Math.Cos(t)) : new TailPoint(0, 1);
                motion.Step(root, up, 1, 1.2f, .7f, 1f / fps);
                Geometry(motion, 1.2f);
                TailPoint tip = Relative(motion.Points, 47);
                if (frame > 0) Check(TailPoint.Distance(tip, previous) < 14f / fps, "Continuous fast aim reversal and body rotation: fps=" + fps + " response=" + response + " curl=" + curl + " frame=" + frame + " speed=" + (TailPoint.Distance(tip, previous) * fps));
                previous = tip;
            }
        }
        CatTailMotion cat = new CatTailMotion(0);
        cat.AimHorizontal = 1;
        cat.Step(new TailPoint(), new TailPoint(0, 1), 1, 1.2f, .7f, 0);
        Check(cat.Points[30].Y < -.15f && cat.Points[47].Y < -.3f, "Default cat posture is relaxed, not permanently raised");
        TailPoint still = cat.Points[47];
        for (int i = 0; i < 120; i++) cat.Step(new TailPoint(), new TailPoint(0, 1), 1, 1.2f, .7f, 1f / 60);
        Check(TailPoint.Distance(still, cat.Points[47]) > .01f, "Natural tail motion in stationary lobby");
        cat.AimHorizontal = -1;
        for (int i = 0; i < 300; i++) cat.Step(new TailPoint(), new TailPoint(0, 1), 1, 1.2f, 0, 1f / 60);
        Check(cat.Points[20].X > 0, "Settled tail follows last aim");
        cat.AimHorizontal = 0;
        for (int i = 0; i < 60; i++) cat.Step(new TailPoint(), new TailPoint(0, 1), 1, 1.2f, 0, 1f / 60);
        Check(cat.LastFacing == -1, "Vertical aim keeps last side");
        cat.AimHorizontal = float.NaN;
        cat.Step(new TailPoint(.1f, 0), new TailPoint(0, 1), 1, 1.2f, 0, 1f / 60);
        Check(cat.LastFacing == 1, "Missing aim uses movement");
    }
    private static void Postures()
    {
        foreach (int fps in new int[] { 30, 60, 144 })
        {
            CatTailMotion cat = new CatTailMotion(0); cat.AimHorizontal = 1;
            TailPoint previous = new TailPoint();
            float lowest = 100, highest = -100;
            // One complete automatic cycle, including the final-to-first blend.
            for (int frame = 0; frame < fps * 64; frame++)
            {
                cat.Step(new TailPoint(), new TailPoint(0, 1), 1, 1.2f, .7f, 1f / fps);
                Geometry(cat, 1.2f);
                TailPoint tip = cat.Points[47];
                if (frame > 0) Check(TailPoint.Distance(previous, tip) * fps < 3, "Automatic expression transitions have no jumps");
                lowest = Math.Min(lowest, tip.Y); highest = Math.Max(highest, tip.Y); previous = tip;
            }
            Check(highest - lowest > .35f, "Automatic posture has visible variety");
            Check(highest < .85f, "Default automatic mode does not over-raise the tail");
            for (int pose = 1; pose <= 6; pose++)
            {
                cat.Pose = pose;
                cat.Flexibility = 2; cat.Curl = 1.5f;
                for (int frame = 0; frame < fps * 5; frame++)
                {
                    cat.Step(new TailPoint(), new TailPoint(0, 1), 1, 1.2f, 3, 1f / fps);
                    Geometry(cat, 1.2f);
                    TailPoint tip = cat.Points[47];
                    Check(TailPoint.Distance(tip, previous) * fps < 14, "Live posture changes and maximum twisting stay continuous");
                    previous = tip;
                }
            }
        }
        CatTailMotion relaxed = new CatTailMotion(0); relaxed.Pose = 1; relaxed.Flexibility = 0;
        CatTailMotion automatic = new CatTailMotion(0); automatic.Variation = 0; automatic.Flexibility = 0;
        relaxed.Gestures = automatic.Gestures = false;
        for (int i = 0; i < 720; i++)
        {
            relaxed.Step(new TailPoint(), new TailPoint(0, 1), 1, 1.2f, .7f, 1f / 60);
            automatic.Step(new TailPoint(), new TailPoint(0, 1), 1, 1.2f, .7f, 1f / 60);
        }
        Check(TailPoint.Distance(relaxed.Points[47], automatic.Points[47]) < .00001f, "Zero variation retains relaxed posture");
        automatic.Pose = 3;
        for (int i = 0; i < 300; i++) automatic.Step(new TailPoint(), new TailPoint(0, 1), 1, 1.2f, .7f, 1f / 60);
        Check(automatic.Points[47].Y > relaxed.Points[47].Y + .7f, "Manual curious posture is distinct and ignores automatic variation");
        Check(automatic.Points[47].X > automatic.Points[35].X, "Curious tip curls back");
        TailPoint frozen = automatic.Points[47];
        for (int i = 0; i < 100; i++) automatic.Step(new TailPoint(), new TailPoint(0, 1), 1, 1.2f, .7f, 0);
        Check(TailPoint.Distance(frozen, automatic.Points[47]) < .00001f, "Paused expressions do not advance");
    }
    private static void Transition()
    {
        CatTailMotion cat = new CatTailMotion(0); cat.AimHorizontal = -1;
        TailRibbon ribbon = new TailRibbon(); ribbon.Feline = true;
        for (int i = 0; i < 80; i++)
        {
            cat.Step(new TailPoint(i * .01f, 0), new TailPoint(0, 1), 1, 1.2f, 1, 1f / 60);
            ribbon.Build(cat.Points, 1.2f, .105f, view, 1f / 60);
        }
        TailPoint[] shape = (TailPoint[])cat.Points.Clone();
        TailPoint[] display = (TailPoint[])ribbon.Vertices.Clone();
        TailPoint shift = new TailPoint(250, -130, 12);
        cat.Transport(TailPoint.Add(cat.Points[0], shift));
        ribbon.Transport(TailPoint.Add(ribbon.Centers[0], shift));
        for (int i = 0; i < 48; i++) Check(TailPoint.Distance(Relative(cat.Points, i), Relative(shape, i)) < .0001f, "Map transport preserves pose");
        for (int i = 0; i < display.Length; i++) Check(TailPoint.Distance(ribbon.Vertices[i], TailPoint.Add(display[i], shift)) < .0001f, "Transport preserves visible curve");
        ribbon.ResumeFromDisplay();
        Check(!cat.Step(cat.Points[0], new TailPoint(0, 1), 1, 1.2f, 1, 1f / 60), "Resume does not reset pose");
        Geometry(cat, 1.2f);
        Check(cat.Step(new TailPoint(-500, 800), new TailPoint(0, 1), 1, 1.2f, 1, 1f / 60), "Unannounced teleport resets safely");
        Geometry(cat, 1.2f);
        Check(cat.Step(new TailPoint(-499, 800), new TailPoint(0, 1), 1, 1.2f, 1, 0), "Paused displaced anchor resets safely");
        cat.Invalidate();
        Check(cat.Step(new TailPoint(), new TailPoint(0, 1), 1, 2.5f, 3, .2f), "Reactivation initializes");
        Geometry(cat, 2.5f);
    }
    private sealed class Wall : ITailEnvironment
    {
        public bool Nearby { get { return true; } }
        public bool Project(ref TailPoint p, float radius)
        {
            float x = p.X, y = p.Y;
            p.X = Math.Max(p.X, -.28f + radius); p.Y = Math.Max(p.Y, -.4f + radius);
            return x != p.X || y != p.Y;
        }
        public TailPoint Move(TailPoint from, TailPoint to, float radius, bool slide)
        {
            Project(ref from, radius);
            if (slide) { Project(ref to, radius); return to; }
            float t = 1;
            if (to.X < -.28f + radius && to.X < from.X) t = Math.Min(t, (from.X + .28f - radius) / (from.X - to.X));
            if (to.Y < -.4f + radius && to.Y < from.Y) t = Math.Min(t, (from.Y + .4f - radius) / (from.Y - to.Y));
            return TailPoint.Add(from, TailPoint.Scale(TailPoint.Sub(to, from), Math.Max(0, t)));
        }
    }
    private static void Write(StreamWriter output, string label, TailRibbon ribbon)
    {
        for (int i = 0; i < 48; i++)
            output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5}", label, i,
                ribbon.Vertices[i * 2].X, ribbon.Vertices[i * 2].Y, ribbon.Vertices[i * 2 + 1].X, ribbon.Vertices[i * 2 + 1].Y));
        for (int i = 0; i < ribbon.EndCap.Length; i++)
            output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{2},{3}", label, 48 + i, ribbon.EndCap[i].X, ribbon.EndCap[i].Y));
    }
    private static void EnvironmentAndPreview(string path)
    {
        using (StreamWriter output = new StreamWriter(path))
        {
            output.WriteLine("state,index,ax,ay,bx,by");
            foreach (string state in new string[] { "relaxed", "raised", "curious", "lively", "walking", "wall" })
            {
                CatTailMotion cat = new CatTailMotion(0); cat.AimHorizontal = 1;
                cat.Pose = state == "raised" ? 2 : state == "curious" ? 3 : state == "lively" ? 4 : 1;
                TailRibbon ribbon = new TailRibbon(); ribbon.Feline = true;
                TailAvoidance avoid = new TailAvoidance(); Wall wall = new Wall();
                for (int i = 0; i < 180; i++)
                {
                    TailPoint root = state == "walking" ? new TailPoint(i * .025f, 0)
                        : state == "jumping" ? new TailPoint(i * .025f, i * .02f) : new TailPoint();
                    cat.Airborne = state == "jumping";
                    cat.Step(root, new TailPoint(0, 1), 1, 1.2f, .7f, 1f / 60);
                    ribbon.Build(cat.Points, 1.2f, .105f, view, 1f / 60);
                    if (state == "wall")
                    {
                        if (avoid.Apply(ribbon, wall, 1.2f, 1f / 60)) ribbon.RebuildContactVertices(view);
                        for (int j = 0; j < ribbon.Vertices.Length; j++)
                        {
                            Check(ribbon.Vertices[j].X >= -.2801f && ribbon.Vertices[j].Y >= -.4001f, "Cat mesh stays outside wall and floor");
                            Check(TailPoint.Distance(ribbon.Vertices[j], root) < 1.8f, "Contact remains bounded");
                        }
                        for (int j = 0; j < ribbon.EndCap.Length; j++)
                            Check(ribbon.EndCap[j].X >= -.2801f && ribbon.EndCap[j].Y >= -.4001f, "Round cap stays outside wall and floor");
                    }
                    Check(ribbon.Radii[47] > .001f, "Cat endpoint retains thickness");
                    for (int j = 0; j < ribbon.EndCap.Length; j++)
                        Check(Math.Abs(TailPoint.Distance(ribbon.EndCap[j], ribbon.Centers[47]) - ribbon.Radii[47]) < .00001f, "Cap is circular, not pointed");
                    if (i == 179) { ribbon.Transport(new TailPoint()); Write(output, state, ribbon); }
                }
            }
        }
        Check(TailRibbon.CatProfile(.75f) > TailRibbon.CatProfile(.4f) * 1.15f, "Rear third slightly fuller than middle");
        Check(TailRibbon.CatProfile(0) > TailRibbon.CatProfile(.75f), "Natural tail root remains thicker than rear third");
        Check(TailRibbon.CatProfile(1) > .85f, "Blunt endpoint has substantial thickness");
    }
    public static int Main(string[] args)
    {
        try { RootJunction(); Motion(); Postures(); Transition(); EnvironmentAndPreview(args[0]); Console.WriteLine("PASS: cat root junction, postures, motion, turning, transport, wall clearance and profile: " + checks); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
    private static void RootJunction()
    {
        foreach(float body in new float[]{.015f,.03f,.06f})
        foreach(float width in new float[]{.035f,.131f,.3f})
        foreach(float rootWidth in new float[]{1,1.174f,1.4f})
        {
            float inset=TailRibbon.CatRootInset(body);
            TailRibbon ribbon=new TailRibbon();ribbon.Feline=true;ribbon.CatRootWidth=rootWidth;
            ribbon.CatAttachmentRatio=TailRibbon.CatRootRatio(body,width,rootWidth);
            TailPoint[] points=new TailPoint[TailMotion.Count];
            for(int i=0;i<points.Length;i++)points[i]=new TailPoint(-inset+.9f*i/(points.Length-1),0);
            ribbon.Build(points,.9f,width,view,0);
            Check(inset+ribbon.Radii[0]<=body*.5f,"Thick root stays inside the body stroke at any tangent angle");
            Check(ribbon.Radii[8]>ribbon.Radii[0],"Only buried junction narrows; visible root keeps thickness");
            Check(TailPoint.Distance(ribbon.Centers[0],points[0])<.000001f,"Rendering retains inset attachment");
        }
    }
}

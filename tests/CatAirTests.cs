using System;
using System.IO;
using System.Globalization;
using StickFight.WoofTail;

internal static class CatAirTests
{
    private static int checks;
    private static void Check(bool ok, string label) { checks++; if (!ok) throw new Exception(label); }
    private static float Wrap(float a) { while(a > Math.PI) a -= (float)(Math.PI * 2); while(a < -Math.PI) a += (float)(Math.PI * 2); return a; }
    private static float Heading(TailPoint[] p) { return (float)Math.Atan2(p[1].Y - p[0].Y, p[1].X - p[0].X); }
    private static void Rolls()
    {
        foreach (int fps in new int[] { 30, 60, 144 })
        {
            CatTailMotion cat = new CatTailMotion(0, 123); cat.Airborne = true; cat.Gestures = false; cat.Pose = 1; cat.AimHorizontal = 1;
            float previousHeading = 0, rotation = 0, maxDepth = 0, maxTurn = 0;
            TailPoint previousTip = new TailPoint();
            for (int frame = 0; frame < fps * 5; frame++)
            {
                float time = (float)frame / fps;
                float roll = (float)Math.PI * 2 * Math.Max(0, Math.Min(1, (time - .5f) / 2));
                cat.Step(new TailPoint(), new TailPoint(-(float)Math.Sin(roll), (float)Math.Cos(roll)), 1, 1.2f, 0, 1f/fps);
                float heading = Heading(cat.Points);
                if (frame > 0)
                {
                    rotation += Wrap(heading - previousHeading);
                    Check(TailPoint.Distance(previousTip, cat.Points[47]) * fps < 10, "Somersault curve is continuous");
                }
                previousHeading = heading; previousTip = cat.Points[47];
                for (int i = 1; i < 48; i++)
                {
                    maxDepth = Math.Max(maxDepth, Math.Abs(cat.Points[i].Depth));
                    if (i > 1)
                    {
                        TailPoint a = TailPoint.Sub(cat.Points[i-1], cat.Points[i-2]), b = TailPoint.Sub(cat.Points[i], cat.Points[i-1]);
                        float dot = TailPoint.Dot(a,b) / (TailPoint.Distance(a,new TailPoint()) * TailPoint.Distance(b,new TailPoint()));
                        maxTurn = Math.Max(maxTurn, (float)Math.Acos(Math.Max(-1, Math.Min(1,dot))));
                    }
                }
            }
            Console.WriteLine("Air roll fps=" + fps + " rotation=" + rotation + " depth=" + maxDepth + " segment turn=" + maxTurn);
            Check(rotation > 5.5f, "Tail follows a complete body somersault, not a clamped lean");
            Check(maxDepth < .05f, "Air roll remains in the gameplay plane");
            Check(maxTurn < .55f, "Air roll has no folded adjacent segments");
            cat.AimHorizontal = -1;
            for (int frame = 0; frame < fps; frame++)
            {
                cat.Step(new TailPoint(),new TailPoint(0,1),1,1.2f,0,1f/fps);
                Check(Math.Abs(cat.Points[47].Depth) < .06f, "Air reversal does not become a horizontal depth sweep");
            }
        }
    }
    private static void Randomness()
    {
        CatTailMotion a = new CatTailMotion(0, 113), b = new CatTailMotion(0,113), c = new CatTailMotion(0,227);
        a.Variation = b.Variation = c.Variation = 1;
        a.Gestures = b.Gestures = c.Gestures = false;
        TailRibbon ribbon = new TailRibbon(); ribbon.Feline = true;
        float maxDifference = 0;
        for(int i=0;i<60*90;i++)
        {
            a.Step(new TailPoint(),new TailPoint(0,1),1,1.2f,0,1f/60);
            b.Step(new TailPoint(),new TailPoint(0,1),1,1.2f,0,1f/60);
            c.Step(new TailPoint(),new TailPoint(0,1),1,1.2f,0,1f/60);
            Check(TailPoint.Distance(a.Points[47],b.Points[47]) < .00001f,"Local seed reproduces the same posture schedule");
            maxDifference=Math.Max(maxDifference,TailPoint.Distance(a.Points[47],c.Points[47]));
            ribbon.Build(a.Points,1.2f,.105f,new TailPoint(0,0,1),1f/60);
            for(int n=6;n<48;n++) Check(ribbon.Radii[n] >= ribbon.ContactRadii[n]*.65f,"Random postures retain a continuous thick silhouette");
        }
        Check(maxDifference > .4f,"Different characters do not follow a fixed shared posture cycle");
        a = new CatTailMotion(0,113); b = new CatTailMotion(0,113);
        a.Pose=b.Pose=1; a.Flexibility=b.Flexibility=0; b.Gestures=false;
        float maxAction=0; int quietFrames=0;
        for(int i=0;i<60*25;i++)
        {
            a.Step(new TailPoint(),new TailPoint(0,1),1,1.2f,0,1f/60);
            b.Step(new TailPoint(),new TailPoint(0,1),1,1.2f,0,1f/60);
            float distance=TailPoint.Distance(a.Points[47],b.Points[47]);
            ribbon.Build(a.Points,1.2f,.105f,new TailPoint(0,0,1),1f/60);
            for(int n=6;n<48;n++) Check(ribbon.Radii[n] >= ribbon.ContactRadii[n]*.65f,"Active S bends do not pinch into a thread");
            maxAction=Math.Max(maxAction,distance);
            if(distance<.01f) quietFrames++;
        }
        Console.WriteLine("Active gestures amplitude="+maxAction+" quiet frames="+quietFrames);
        Check(maxAction>.12f,"Active curls and flicks work while completely stationary without idle waves");
        Check(quietFrames>150,"Active gestures have quiet gaps instead of nonstop oscillation");
        a.Gestures=false; a.Pose=5;
        for(int i=0;i<300;i++)a.Step(new TailPoint(),new TailPoint(0,1),1,1.2f,0,1f/60);
        float lowest=0;foreach(TailPoint point in a.Points)lowest=Math.Min(lowest,point.Y);
        Check(lowest<-.25f && a.Points[47].X>.25f && a.Points[47].Y>lowest+.05f,"Tucked tail curves under the body and back up toward the belly");
        a.Pose=6;
        for(int i=0;i<300;i++)a.Step(new TailPoint(),new TailPoint(0,1),1,1.2f,0,1f/60);
        Check(a.Points[47].Y < -.8f,"Low pose hangs toward the ground");
    }
    private static void Preview(string path)
    {
        using(StreamWriter output=new StreamWriter(path))
        {
            output.WriteLine("scene,frame,time,index,ax,ay,bx,by,roll,rootX,rootY");
            foreach(string scene in new string[]{"jump","gesture","tucked","low"})
            {
                CatTailMotion cat=new CatTailMotion(0,113); cat.Pose=1;
                if(scene=="tucked")cat.Pose=5;
                if(scene=="low")cat.Pose=6;
                TailRibbon ribbon=new TailRibbon(); ribbon.Feline=true;
                TailAvoidance avoidance=new TailAvoidance(); Floor floor=new Floor();
                int count=scene=="gesture"?1200:420;
                for(int frame=0;frame<count;frame++)
                {
                    float time=frame/60f;
                    float airTime=time-1;
                    bool inAir=scene=="jump" && airTime>=0 && airTime<3;
                    float roll=scene=="jump"?(float)(Math.PI*2)*Math.Max(0,Math.Min(1,(airTime-.3f)/1.8f)):0;
                    TailPoint root=scene=="jump"?new TailPoint(time*1.8f,inAir?1.6f*(float)Math.Sin(airTime*Math.PI/3):0):new TailPoint();
                    cat.Airborne=inAir; cat.AimHorizontal=scene=="jump"&&time>2.2f?-1:1;
                    cat.Step(root,new TailPoint(-(float)Math.Sin(roll),(float)Math.Cos(roll)),1,1.2f,.7f,1f/60);
                    ribbon.Build(cat.Points,1.2f,.105f,new TailPoint(0,0,1),1f/60);
                    if(scene=="tucked"||scene=="low")
                    {
                        if(avoidance.Apply(ribbon,floor,1.2f,1f/60))ribbon.RebuildContactVertices(new TailPoint(0,0,1));
                        foreach(TailPoint vertex in ribbon.Vertices) Check(vertex.Y>=-.6501f,"Hanging/tucked mesh stays above the ground");
                        foreach(TailPoint vertex in ribbon.EndCap) Check(vertex.Y>=-.6501f,"Round hanging tip stays above the ground");
                    }
                    for(int i=6;i<48;i++)
                        Check(ribbon.Radii[i] >= ribbon.ContactRadii[i] * .65f,
                            "No thread-like pinching in the actual mesh: " + scene + " frame=" + frame + " node=" + i
                            + " radius=" + ribbon.Radii[i] + "/" + ribbon.ContactRadii[i]
                            + " previous=" + ribbon.Centers[i-1].X + "," + ribbon.Centers[i-1].Y
                            + " current=" + ribbon.Centers[i].X + "," + ribbon.Centers[i].Y
                            + " next=" + ribbon.Centers[Math.Min(47,i+1)].X + "," + ribbon.Centers[Math.Min(47,i+1)].Y);
                    for(int i=0;i<48+ribbon.EndCap.Length;i++)
                    {
                        TailPoint a=i<48?ribbon.Vertices[i*2]:ribbon.EndCap[i-48];
                        TailPoint b=i<48?ribbon.Vertices[i*2+1]:a;
                        output.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10}",scene,frame,time,i,a.X-root.X,a.Y-root.Y,b.X-root.X,b.Y-root.Y,roll,root.X,root.Y));
                    }
                }
            }
        }
    }
    private sealed class Floor : ITailEnvironment
    {
        public bool Nearby { get{return true;} }
        public bool Project(ref TailPoint p,float radius)
        { if(p.Y>=-.65f+radius)return false;p.Y=-.65f+radius;return true; }
        public TailPoint Move(TailPoint from,TailPoint to,float radius,bool slide)
        {
            Project(ref from,radius);
            if(slide){Project(ref to,radius);return to;}
            if(to.Y>=-.65f+radius||to.Y>=from.Y)return to;
            float t=(from.Y+.65f-radius)/(from.Y-to.Y);
            return TailPoint.Add(from,TailPoint.Scale(TailPoint.Sub(to,from),Math.Max(0,t)));
        }
    }
    public static int Main(string[] args)
    { try{ Rolls(); Randomness(); Preview(args[0]);Console.WriteLine("PASS: cat air rolls, planar reversal and random gestures: "+checks);return 0; }
      catch(Exception ex){Console.Error.WriteLine(ex);return 1;} }
}

using System;
using System.IO;
using System.Globalization;
using StickFight.WoofTail;

internal static class CatBendTests
{
    private sealed class Floor : ITailEnvironment
    {
        public bool Nearby { get { return true; } }
        public bool Project(ref TailPoint p,float r) { if(p.Y>=r)return false;p.Y=r;return true; }
        public TailPoint Move(TailPoint a,TailPoint b,float r,bool slide)
        {
            Project(ref a,r);if(slide){Project(ref b,r);return b;}
            if(b.Y>=r||b.Y>=a.Y)return b;
            return TailPoint.Add(a,TailPoint.Scale(TailPoint.Sub(b,a),Math.Max(0,(a.Y-r)/(a.Y-b.Y))));
        }
    }
    private static float Size(TailPoint p) { p.Depth=0;return TailPoint.Distance(p,new TailPoint()); }
    public static int Main(string[] args)
    {
        bool baseline=args.Length>1;int failed=0;
        using(StreamWriter csv=new StreamWriter(args[0]))
        {
            csv.WriteLine("scenario,fps,frame,index,ax,ay,bx,by,x,y");
            for(int scenario=0;scenario<4;scenario++)
            foreach(int fps in new int[]{30,60,144})
            {
                CatTailMotion cat=new CatTailMotion(0,811);cat.GestureStrength=4;
                cat.GesturePauseMin=.1f;cat.GesturePauseMax=.3f;
                cat.PosturePauseMin=.1f;cat.PosturePauseMax=.4f;cat.PostureTransition=.5f;
                TailRibbon ribbon=new TailRibbon();ribbon.Feline=true;
                TailAvoidance avoid=new TailAvoidance();Floor floor=new Floor();
                float minWidth=1,maxTurn=0,maxSpeed=0,minArc=100;
                float windowMin=100,windowMax=-100,minWindowRange=100;
                int worst=0;TailPoint[] previous=new TailPoint[48];
                for(int frame=0;frame<fps*30;frame++)
                {
                    float t=(float)frame/fps;
                    cat.AimHorizontal=((int)(t/.85f)%2)==0?1:-1;
                    cat.Pose=(int)(t/2.2f)%7;
                    cat.Airborne=scenario==2;
                    float roll=scenario==2?t*1.3f:scenario==3?1.35f:0;
                    TailPoint root=new TailPoint(.08f*(float)Math.Sin(t*4),scenario==3?.038f:scenario==1?.6f:2);
                    cat.Step(root,new TailPoint(-(float)Math.Sin(roll),(float)Math.Cos(roll)),1,1.35f,.7f,1f/fps);
                    ribbon.Build(cat.Points,1.35f,.105f,new TailPoint(0,0,1),1f/fps);
                    if(scenario==1||scenario==3)
                        if(avoid.Apply(ribbon,floor,1.35f,1f/fps))ribbon.RebuildContactVertices(new TailPoint(0,0,1));
                    float arc=0;
                    for(int i=0;i<48;i++)
                    {
                        if(float.IsNaN(ribbon.Centers[i].X)||float.IsNaN(ribbon.Radii[i]))throw new Exception("Non-finite ribbon");
                        if((scenario==1||scenario==3) && ribbon.Centers[i].Y<-.001f)throw new Exception("Tail center below floor");
                        if(i>0)arc+=TailPoint.Distance(ribbon.Centers[i],ribbon.Centers[i-1]);
                        if(frame>fps)
                        {
                            if(i>5)minWidth=Math.Min(minWidth,ribbon.Radii[i]/Math.Max(.000001f,ribbon.ContactRadii[i]));
                            maxSpeed=Math.Max(maxSpeed,TailPoint.Distance(previous[i],ribbon.Centers[i])*fps);
                            if(i>1)
                            {
                                TailPoint a=TailPoint.Sub(ribbon.Centers[i-1],ribbon.Centers[i-2]),b=TailPoint.Sub(ribbon.Centers[i],ribbon.Centers[i-1]);
                                a.Depth=b.Depth=0;
                                float turn=(float)Math.Acos(Math.Max(-1,Math.Min(1,TailPoint.Dot(a,b)/Math.Max(.00000001f,Size(a)*Size(b)))));
                                if(turn>maxTurn){maxTurn=turn;worst=frame;}
                            }
                        }
                        previous[i]=ribbon.Centers[i];
                        if(fps==60)csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6},{7},{8},{9}",scenario,fps,frame,i,ribbon.Vertices[i*2].X,ribbon.Vertices[i*2].Y,ribbon.Vertices[i*2+1].X,ribbon.Vertices[i*2+1].Y,ribbon.Centers[i].X,ribbon.Centers[i].Y));
                    }
                    if(frame>fps)minArc=Math.Min(minArc,arc);
                    float relativeTip=ribbon.Centers[47].X-root.X;
                    windowMin=Math.Min(windowMin,relativeTip);windowMax=Math.Max(windowMax,relativeTip);
                    if((frame+1)%(fps*5)==0)
                    {
                        minWindowRange=Math.Min(minWindowRange,windowMax-windowMin);
                        windowMin=100;windowMax=-100;
                    }
                }
                Console.WriteLine("Bends scenario="+scenario+" fps="+fps+" max turn="+maxTurn+" worst="+worst+" min width="+minWidth+" max speed="+maxSpeed+" min arc="+minArc+" min 5s tip range="+minWindowRange);
                if(maxTurn>.5f||minWidth<.65f||maxSpeed>10||minArc<.65f||minWindowRange<.3f)failed++;
            }
        }
        Console.WriteLine("Bend failures="+failed);return baseline?0:failed>0?1:0;
    }
}

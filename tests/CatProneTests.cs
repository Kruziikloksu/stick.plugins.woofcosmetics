using System;
using System.IO;
using System.Globalization;
using StickFight.WoofTail;

internal static class CatProneTests
{
    private sealed class Floor : ITailEnvironment
    {
        public bool Nearby {get{return true;}}
        public bool Project(ref TailPoint p,float r){if(p.Y>=r)return false;p.Y=r;return true;}
        public TailPoint Move(TailPoint a,TailPoint b,float r,bool slide)
        {
            Project(ref a,r);if(slide){Project(ref b,r);return b;}
            if(b.Y>=r||b.Y>=a.Y)return b;
            float t=(a.Y-r)/(a.Y-b.Y);
            return TailPoint.Add(a,TailPoint.Scale(TailPoint.Sub(b,a),Math.Max(0,t)));
        }
    }
    public static int Main(string[] args)
    {
        bool baseline=args.Length>1;
        try
        {
            using(StreamWriter output=new StreamWriter(args[0]))
            {
                output.WriteLine("fps,frame,index,ax,ay,bx,by,x,y");
                foreach(int pose in new int[]{1,5,6,0})
                foreach(int fps in new int[]{30,60,144})
                {
                    CatTailMotion cat=new CatTailMotion(0,443);cat.Pose=pose;cat.Gestures=false;
                    TailRibbon ribbon=new TailRibbon();ribbon.Feline=true;
                    TailAvoidance avoid=new TailAvoidance();Floor floor=new Floor();
                    TailPoint[] previous=new TailPoint[48];float peak=0;int worst=0;float minWidth=1,minArc=100;
                    for(int frame=0;frame<fps*12;frame++)
                    {
                        float time=(float)frame/fps;
                        float rootY=.038f+.003f*(float)Math.Sin(time*3);
                        cat.AimHorizontal=((int)(time/1.4f)%2)==0?1:-1;
                        float roll=1.35f+.1f*(float)Math.Sin(time*2);
                        cat.Step(new TailPoint(0,rootY),new TailPoint(-(float)Math.Sin(roll),(float)Math.Cos(roll)),1,1.35f,.7f,1f/fps);
                        ribbon.Build(cat.Points,1.35f,.105f,new TailPoint(0,0,1),1f/fps);
                        if(avoid.Apply(ribbon,floor,1.35f,1f/fps))ribbon.RebuildContactVertices(new TailPoint(0,0,1));
                        float arc=0;
                        for(int i=0;i<48;i++)
                        {
                            if(frame>fps)
                            {
                                float speed=TailPoint.Distance(previous[i],ribbon.Centers[i])*fps;
                                if(speed>peak){peak=speed;worst=frame;}
                                if(i>5)minWidth=Math.Min(minWidth,ribbon.Radii[i]/Math.Max(.00001f,ribbon.ContactRadii[i]));
                            }
                            if(i>0)arc+=TailPoint.Distance(ribbon.Centers[i],ribbon.Centers[i-1]);
                            previous[i]=ribbon.Centers[i];
                            if(!baseline && (float.IsNaN(ribbon.Centers[i].Y)||ribbon.Centers[i].Y<-.001f))throw new Exception("Prone tail center penetrates floor");
                            if(fps==60 && pose==1)output.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6},{7},{8}",fps,frame,i,ribbon.Vertices[i*2].X,ribbon.Vertices[i*2].Y,ribbon.Vertices[i*2+1].X,ribbon.Vertices[i*2+1].Y,ribbon.Centers[i].X,ribbon.Centers[i].Y));
                        }
                        if(frame>fps)minArc=Math.Min(minArc,arc);
                    }
                    Console.WriteLine("Prone pose="+pose+" fps="+fps+" peak point speed="+peak+" worst frame="+worst+" minimum width ratio="+minWidth+" minimum arc="+minArc);
                    if(!baseline && peak>5)throw new Exception("Prone contact/turn must not snap between distant shapes");
                    if(!baseline && minWidth<.5f)throw new Exception("Prone tail must not become a broken thin line");
                    if(!baseline && minArc<.65f)throw new Exception("Prone reversal must not collapse the tail to a point");
                }
            }
            Console.WriteLine("PASS: prone floor contact and repeated turning");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}

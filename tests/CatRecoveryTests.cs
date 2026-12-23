using System;
using System.IO;
using System.Globalization;
using StickFight.WoofTail;

internal static class CatRecoveryTests
{
    private sealed class Floor : ITailEnvironment
    {
        public bool Nearby { get { return true; } }
        public bool Project(ref TailPoint p,float r)
        { if(p.Y>=r)return false;p.Y=r+.002f;return true; }
        public TailPoint Move(TailPoint a,TailPoint b,float r,bool slide)
        {
            Project(ref a,r);
            if(b.Y<r && b.Y<a.Y)
            {
                float t=Math.Max(0,(a.Y-r)/(a.Y-b.Y));
                if(!slide)b=TailPoint.Add(a,TailPoint.Scale(TailPoint.Sub(b,a),t));
                else b.Y=r+.003f;
            }
            Project(ref b,r);return b;
        }
    }
    public static int Main(string[] args)
    {
        bool baseline=args.Length>1;int failed=0;
        using(StreamWriter csv=new StreamWriter(args[0]))
        {
            csv.WriteLine("fps,pose,frame,index,x,y,depth,radius");
            foreach(int fps in new int[]{30,60,144})
            foreach(int pose in new int[]{0,1,5,6})
            foreach(float length in new float[]{1.35f,.9f})
            {
                CatTailMotion cat=new CatTailMotion(0,443);cat.Pose=pose;
                TailRibbon ribbon=new TailRibbon();ribbon.Feline=true;
                TailAvoidance avoid=new TailAvoidance();Floor world=new Floor();
                float minArc=100,maxArc=0,recoveryArc=100,minExtent=100,minWidth=1,peakSpeed=0;
                TailPoint[] previous=new TailPoint[48];
                string narrowest="";
                for(int frame=0;frame<fps*50;frame++)
                {
                    float t=(float)frame/fps,cycle=t%12;
                    float prone=cycle<2?0:cycle<2.5f?(cycle-2)*2:cycle<8?1:cycle<8.5f?1-(cycle-8)*2:0;
                    float y=.7f*(1-prone)+.006f*prone;
                    cat.AimHorizontal=((int)(t/1.3f)%2)==0?1:-1;
                    float roll=prone*1.55f;
                    cat.Step(new TailPoint(.04f*(float)Math.Sin(t*3),y),new TailPoint(-(float)Math.Sin(roll),(float)Math.Cos(roll)),1,length,.7f,1f/fps);
                    ribbon.Build(cat.Points,length,.105f,new TailPoint(0,0,1),1f/fps);
                    bool contacted=avoid.Apply(ribbon,world,length,1f/fps);
                    if(contacted)ribbon.RebuildContactVertices(new TailPoint(0,0,1));
                    float arc=0,extent=0;
                    for(int i=0;i<48;i++)
                    {
                        TailPoint p=ribbon.Centers[i];
                        if(frame>fps)peakSpeed=Math.Max(peakSpeed,TailPoint.Distance(p,previous[i])*fps);
                        previous[i]=p;
                        if(i>0)arc+=TailPoint.Distance(p,ribbon.Centers[i-1]);
                        TailPoint visible=TailPoint.Sub(p,ribbon.Centers[0]);visible.Depth=0;
                        extent=Math.Max(extent,TailPoint.Distance(visible,new TailPoint()));
                        if(i>5&&frame>fps)
                        {
                            float ratio=ribbon.Radii[i]/Math.Max(.000001f,ribbon.ContactRadii[i]);
                            if(ratio<minWidth){minWidth=ratio;narrowest="frame="+frame+" node="+i+" contact="+contacted;}
                        }
                        if(fps==60&&length==1.35f)csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6},{7}",fps,pose,frame,i,p.X,p.Y,p.Depth,ribbon.Radii[i]));
                    }
                    if(frame>fps){minArc=Math.Min(minArc,arc);maxArc=Math.Max(maxArc,arc);minExtent=Math.Min(minExtent,extent);}
                    if(t>12&&cycle>10)recoveryArc=Math.Min(recoveryArc,arc);
                }
                Console.WriteLine("Recovery length="+length+" fps="+fps+" pose="+pose+" minArc="+minArc+" maxArc="+maxArc+" recoveredArc="+recoveryArc+" minExtent="+minExtent+" minWidth="+minWidth+" peakSpeed="+peakSpeed);
                if(minArc<length-.005f||maxArc>length+.005f||recoveryArc<length-.005f||minExtent<length*.25f||minWidth<.5f||peakSpeed>8)failed++;
                if(minWidth<.5f)Console.WriteLine("Narrowest: "+narrowest);
            }
        }
        Console.WriteLine("Recovery failures="+failed);return baseline?0:failed>0?1:0;
    }
}

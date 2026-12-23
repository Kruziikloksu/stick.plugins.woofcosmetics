using System;
using System.IO;
using System.Globalization;
using StickFight.WoofTail;
using StickFight.WoofCosmetics;

internal static class RabbitTests
{
    private static int checks;
    private static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
    private sealed class Floor:ITailEnvironment
    {
        internal int Calls;
        public bool Nearby {get{return true;}}
        public bool Project(ref TailPoint p,float r){if(p.Y>=r)return false;p.Y=r;return true;}
        public TailPoint Move(TailPoint a,TailPoint b,float r,bool slide)
        {
            Calls++;
            Project(ref a,r);
            if(b.Y>=r)return b;
            if(slide){Project(ref b,r);return b;}
            if(b.Y>=a.Y)return a;
            return TailPoint.Add(a,TailPoint.Scale(TailPoint.Sub(b,a),Math.Max(0,(a.Y-r)/(a.Y-b.Y))));
        }
    }
    private static float Bend(RabbitEarMotion m,int i)
    {TailPoint a=TailPoint.Sub(m.Points[i],m.Points[i-1]),b=TailPoint.Sub(m.Points[i+1],m.Points[i]);return Math.Abs(RabbitEarMotion.Delta((float)Math.Atan2(a.X,a.Y),(float)Math.Atan2(b.X,b.Y)));}
    private static void Scenario(int scenario,int fps,float inertia,StreamWriter csv)
    {
        RabbitEarMotion ear=new RabbitEarMotion();Floor floor=new Floor();
        TailPoint last=new TailPoint();float worstBend=0,worstSpeed=0,minFloor=10;
        for(int frame=0;frame<fps*16;frame++)
        {
            float t=frame/(float)fps;
            float angle=scenario==0?.14f*(float)Math.Sin(t*2):scenario==1?t*4:scenario==2?2.5f:1.5f*(float)Math.Sin(t*3);
            TailPoint root=new TailPoint(.16f*(float)Math.Sin(t*5),scenario==2?.065f:1+.18f*(float)Math.Sin(t*3));
            floor.Calls=0;
            ear.Step(root,angle,.36f,.085f,30,.48f,inertia,1f/fps,false,scenario==2?floor:null);
            Check(floor.Calls<=64,"Bounded environment queries per ear per frame");
            Check(TailPoint.Distance(root,ear.Points[0])<.00001f,"Attachment drift");
            for(int i=1;i<RabbitEarMotion.Count;i++)
            {
                float length=TailPoint.Distance(ear.Points[i],ear.Points[i-1]);
                Check(!float.IsNaN(length)&&Math.Abs(length-.36f/(RabbitEarMotion.Count-1))<.00001f,"Finite constant segment length");
                if(i<RabbitEarMotion.Count-1)worstBend=Math.Max(worstBend,Bend(ear,i));
                if(frame>fps*4)minFloor=Math.Min(minFloor,ear.Points[i].Y);
            }
            TailPoint tip=ear.Points[RabbitEarMotion.Count-1];
            if(frame>0)worstSpeed=Math.Max(worstSpeed,TailPoint.Distance(tip,last)*fps);last=tip;
            Check(TailPoint.Distance(RabbitGeometry.Sample(ear.Points,0),root)<.000001f,"Rounded curve starts at attachment");
            Check(TailPoint.Distance(RabbitGeometry.Sample(ear.Points,1),tip)<.000001f,"Rounded curve retains ear tip");
            for(int i=1;i<RabbitGeometry.Samples-1;i++)
            {
                float u=i/(float)(RabbitGeometry.Samples-1),epsilon=.00001f;
                Check(TailPoint.Distance(RabbitGeometry.Sample(ear.Points,u-epsilon),RabbitGeometry.Sample(ear.Points,u+epsilon))<.0001f,"Continuous rounded curve");
                if(scenario==2&&frame>fps*4&&inertia==1.8f)
                {
                    TailPoint center=RabbitGeometry.Sample(ear.Points,u);
                    TailPoint tangent=TailPoint.Sub(RabbitGeometry.Sample(ear.Points,u+.001f),RabbitGeometry.Sample(ear.Points,u-.001f));
                    float magnitude=TailPoint.Distance(tangent,new TailPoint());
                    float bottom=center.Y-Math.Abs(tangent.X)/Math.Max(.00001f,magnitude)*RabbitGeometry.Radius(u,.085f);
                    Check(bottom>-.001f,"Visible rounded rim stays above floor after contact settles");
                }
            }
            if(csv!=null&&fps==60&&inertia==1.8f)
                for(int i=0;i<RabbitGeometry.Samples;i++)
                {TailPoint point=RabbitGeometry.Sample(ear.Points,i/(float)(RabbitGeometry.Samples-1));csv.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5},{6},{7}",scenario,frame,i,root.X,root.Y,point.X,point.Y,RabbitGeometry.Radius(i/(float)(RabbitGeometry.Samples-1),.085f)));}
        }
        Console.WriteLine("Rabbit scenario="+scenario+" fps="+fps+" inertia="+inertia+" maxBend="+worstBend+" tipSpeed="+worstSpeed+" minY="+minFloor);
        Check(worstBend<.9f,"No folded joints");Check(worstSpeed<15,"No instantaneous tip resets");
        if(scenario==2)Check(minFloor>.015f,"Prone ears recover above the floor");
        TailPoint[] before=(TailPoint[])ear.Points.Clone();TailPoint shift=new TailPoint(100,-50);
        ear.Step(TailPoint.Add(before[0],shift),0,.36f,.085f,30,.48f,1.8f,1f/fps,true,null);
        for(int i=0;i<before.Length;i++)Check(TailPoint.Distance(ear.Points[i],TailPoint.Add(before[i],shift))<.00001f,"Map transport preserves complete pose");
    }
    private static void Rebound()
    {
        RabbitEarMotion ear=new RabbitEarMotion();float maximum=0,minimum=0;
        for(int i=0;i<600;i++)
        {
            float x=i<120?0:.25f;ear.Step(new TailPoint(x,1),0,.36f,.085f,30,.48f,1.8f,1f/120,false,null);
            float lean=ear.Points[7].X-x;
            if(i>=120){maximum=Math.Max(maximum,lean);minimum=Math.Min(minimum,lean);}
        }
        Check(minimum<-.001f&&maximum>.001f,"Translation generates damped back-and-forth rebound");
        Check(Math.Abs(ear.Points[7].X-.25f)<.001f,"Stiff ears return to rest");
        RabbitFacing facing=new RabbitFacing();facing.Step(1,0,.13f,false);
        float old=facing.Yaw;
        for(int i=0;i<120;i++){facing.Step(-1,1f/120,.13f,false);Check(facing.Yaw>=old&&facing.Yaw-old<.25f,"Tail yaw is smooth without overshoot");old=facing.Yaw;}
        float held=facing.Yaw;facing.Step(float.NaN,0,.13f,false);Check(facing.Yaw==held,"Missing aim preserves last direction");
        facing.Step(1,.05f,.13f,true);Check(facing.Yaw==held,"Transition freezes yaw");
    }
    private static void Extremes()
    {
        foreach(float stiffness in new float[]{8,80})foreach(float damping in new float[]{.12f,1})foreach(int fps in new int[]{30,144})
        {
            RabbitEarMotion ear=new RabbitEarMotion();
            for(int i=0;i<fps*8;i++)
            {
                float t=i/(float)fps;TailPoint root=new TailPoint((float)Math.Sin(t*12)*.25f,1);
                ear.Step(root,t*8,.65f,.65f*.32f,stiffness,damping,8,1f/fps,false,null);
                for(int n=1;n<RabbitEarMotion.Count;n++)Check(Math.Abs(TailPoint.Distance(ear.Points[n],ear.Points[n-1])-.65f/7)<.00001f,"Extreme settings stay finite and retain length");
            }
        }
    }
    private sealed class Plane:ITailEnvironment
    {
        internal TailPoint Normal;internal float Offset;
        public bool Nearby {get{return true;}}
        internal float Distance(TailPoint p){return TailPoint.Dot(p,Normal)-Offset;}
        public bool Project(ref TailPoint p,float r)
        {float d=Distance(p);if(d>=r)return false;p=TailPoint.Add(p,TailPoint.Scale(Normal,r-d));return true;}
        public TailPoint Move(TailPoint a,TailPoint b,float r,bool slide)
        {
            Project(ref a,r);float da=Distance(a),db=Distance(b);if(db>=r)return b;
            if(slide){Project(ref b,r);return b;}
            return TailPoint.Add(a,TailPoint.Scale(TailPoint.Sub(b,a),Math.Max(0,(da-r)/Math.Max(.00001f,da-db))));
        }
    }
    private static void Walls()
    {
        foreach(TailPoint normal in new TailPoint[]{new TailPoint(1,0),new TailPoint(-1,0),new TailPoint(0,1),new TailPoint(0,-1)})
        {
            RabbitEarMotion ear=new RabbitEarMotion();Plane env=new Plane();env.Normal=normal;
            TailPoint root=TailPoint.Scale(normal,.085f);float angle=(float)Math.Atan2(-normal.X,-normal.Y);
            for(int frame=0;frame<900;frame++)
            {
                env.Offset=.015f*(float)Math.Sin(frame/60f*2);
                ear.Step(root,angle,.36f,.085f,30,.48f,1.8f,1f/60,false,env);
                if(frame<240)continue;
                for(int i=1;i<49;i++)
                {
                    float t=i/48f;TailPoint center=RabbitGeometry.Sample(ear.Points,t);
                    Check(env.Distance(center)>=.025f,"Walls/ceiling/moving plane keep the ear outside after settling: normal="+normal.X+","+normal.Y+" frame="+frame+" sample="+i+" distance="+env.Distance(center));
                    TailPoint delta=TailPoint.Sub(RabbitGeometry.Sample(ear.Points,Math.Min(1,t+.001f)),RabbitGeometry.Sample(ear.Points,t-.001f));
                    float magnitude=Math.Max(.00001f,TailPoint.Distance(delta,new TailPoint()));
                    float radius=RabbitGeometry.Radius(t,.085f);
                    float edge=env.Distance(center)-Math.Abs(normal.X*delta.Y-normal.Y*delta.X)/magnitude*radius;
                    Check(edge>-.001f,"Visible ear rim outside moving walls and ceiling: "+edge+" normal="+normal.X+","+normal.Y+" frame="+frame+" sample="+i);
                }
            }
        }
    }
    public static int Main(string[] args)
    {
        try
        {
            using(StreamWriter csv=new StreamWriter(args[0]))
            {
                csv.WriteLine("scenario,frame,index,rootx,rooty,x,y,radius");
                foreach(int fps in new int[]{30,60,144})foreach(float inertia in new float[]{0,1.8f,8})for(int s=0;s<4;s++)Scenario(s,fps,inertia,csv);
            }
            Rebound();Extremes();Walls();Console.WriteLine("PASS: "+checks+" rabbit motion/geometry assertions (analytic environment, not native Unity).");return 0;
        }
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
}

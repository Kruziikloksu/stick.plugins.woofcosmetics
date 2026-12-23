using System;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using StickFight.WoofCosmetics;
internal static class TigerTests
{
    private static int checks;
    private static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
    private static void Build(TigerProjection model,HeadPoint[] points,float yaw,float pitch,float[] v)
    {model.Build(yaw,pitch,v[0],v[1],v[2],v[3],v[4],v[5],points);}
    internal static readonly float[] Default={.44f,1,.44f,.28f,1,1};
    private static float BoundaryDistance(HeadPoint[] a,HeadPoint[] b)
    {
        float worst=0;
        foreach(HeadPoint p in a)
        {
            float best=float.MaxValue;
            for(int j=0;j<b.Length;j++)
            {
                HeadPoint u=b[j],v=b[(j+1)%b.Length];float x=v.X-u.X,y=v.Y-u.Y,n=x*x+y*y;
                float t=n<1e-12f?0:Math.Max(0,Math.Min(1,((p.X-u.X)*x+(p.Y-u.Y)*y)/n));
                x=p.X-u.X-t*x;y=p.Y-u.Y-t*y;best=Math.Min(best,x*x+y*y);
            }
            worst=Math.Max(worst,best);
        }
        return (float)Math.Sqrt(worst);
    }
    private static float OutlineChange(HeadPoint[] a,HeadPoint[] b)
    {return Math.Max(BoundaryDistance(a,b),BoundaryDistance(b,a));}
    public static int Main(string[] args)
    {
        try
        {
            TigerProjection model=new TigerProjection();HeadPoint[] p=new HeadPoint[CanineShape.Samples],q=new HeadPoint[p.Length];
            using(StreamWriter w=new StreamWriter(args[0]))
            {
                w.WriteLine("pitch,facing,x,y");
                foreach(float pitch in new float[]{25,0,-25,45,-45,40.25f,40.5f,10,-10})foreach(float yaw in new float[]{-1,-.9f,-.75f,-.6f,-.5f,0,.25f,.35f,.5f,.75f,1})
                {Build(model,p,yaw,pitch,Default);foreach(HeadPoint a in p)w.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3}",pitch,yaw,a.X,a.Y));}
            }
            using(StreamWriter w=new StreamWriter(Path.Combine(Path.GetDirectoryName(args[0]),"tiger-attachment.csv")))
            {
                w.WriteLine("kind,pitch,facing,x,y");
                foreach(float yaw in new float[]{-1,-.5f,0,.5f,1})for(int i=0;i<TigerAttachment.Fur.Length;i++)
                {HeadPoint a=TigerAttachment.NeckPoint(i,yaw);w.WriteLine(string.Format(CultureInfo.InvariantCulture,"fur,0,{0},{1},{2}",yaw,TigerAttachment.NeckX(a,1,.0325f),a.Y));}
                foreach(float pitch in new float[]{-45,-25,-10,0,10,25,45})foreach(float yaw in new float[]{-1,-.5f,0,.5f,1})
                {HeadPoint a=TigerAttachment.HeadOffset(yaw,pitch);w.WriteLine(string.Format(CultureInfo.InvariantCulture,"shift,{0},{1},{2},{3}",pitch,yaw,a.X,a.Y));}
                w.WriteLine(string.Format(CultureInfo.InvariantCulture,"neckFan,0,0,{0},{1}",TigerAttachment.Center.X,TigerAttachment.Center.Y));
                foreach(float pitch in new float[]{-45,-25,-10,0,10,25,45})foreach(float yaw in new float[]{-1,-.5f,0,.5f,1})
                {Build(model,p,yaw,pitch,Default);w.WriteLine(string.Format(CultureInfo.InvariantCulture,"headFan,{0},{1},{2},{3}",pitch,yaw,model.FanCenter.X,model.FanCenter.Y));}
            }
            if(args.Length>1&&args[1]=="--preview")return 0;
            // Landmarks measured from the user's 240x214 side-view redline,
            // registered using the unedited ear/nose (138 px per head unit).
            // In particular, the low concavity must not be filled by sampling
            // around the anatomical neck pivot.
            Build(model,p,1,0,Default);
            foreach(HeadPoint landmark in new HeadPoint[]{new HeadPoint((80-132)/138f,(107-113)/138f),new HeadPoint((70-132)/138f,(107-140)/138f),new HeadPoint((80-132)/138f,(107-160)/138f)})
            {
                double lift=6*Math.PI/180;
                float y=landmark.Y-CanineProjection.PivotY;
                HeadPoint raised=new HeadPoint((float)(landmark.X*Math.Cos(lift)-y*Math.Sin(lift)),CanineProjection.PivotY+(float)(landmark.X*Math.Sin(lift)+y*Math.Cos(lift)));
                Check(BoundaryDistance(new HeadPoint[]{raised},p)<.018f,"Side-view redline recess remains visible after neutral lift");
            }
            foreach(float facing in new float[]{-1,-.75f,-.5f,-.25f,0,.25f,.5f,.75f,1})
            foreach(float neckHalf in new float[]{.01f,.0325f,.07f,.12f})
            {
                float furSign=0;
                for(int i=0;i<TigerAttachment.Fur.Length;i++)
                {
                    HeadPoint a=TigerAttachment.NeckPoint(i,facing),b=TigerAttachment.NeckPoint((i+1)%TigerAttachment.Fur.Length,facing),c=TigerAttachment.Center;
                    a.X=TigerAttachment.NeckX(a,1,neckHalf);b.X=TigerAttachment.NeckX(b,1,neckHalf);
                    float cross=(a.X-c.X)*(b.Y-c.Y)-(a.Y-c.Y)*(b.X-c.X);
                    Check(Math.Abs(cross)>.00001f,"Neck fur triangles have visible area");
                    if(i==0)furSign=cross;else Check(cross*furSign>0,"Neck fur fan has consistent winding at "+facing+", edge "+i);
                }
            }
            Random random=new Random(105);
            // The resting lift must not extend either aiming limit or reverse
            // the response when crossing the lifted neutral pose.
            foreach(float facing in new float[]{-1,-.5f,0,.5f,1})
            {
                float previous=-46;
                for(int i=0;i<=360;i++)
                {
                    float aim=-45+i*.25f,posed=TigerAttachment.PoseElevation(facing,aim);
                    Check(posed>=-45&&posed<=45&&posed>previous,"Resting lift retains limits and monotonic pitch");
                    Check(Math.Abs(posed-TigerAttachment.PoseElevation(-facing,aim))<.000001f,"Resting lift mirrors across yaw");
                    if(facing==0)Check(Math.Abs(posed-aim)<.000001f,"Frontal pitch has no resting side lift");
                    previous=posed;
                }
            }
            for(int config=0;config<14;config++)
            {
                float[] v=(float[])Default.Clone();
                if(config>0)for(int i=0;i<6;i++)
                {float[] lo={.22f,.7f,.28f,.18f,.8f,.5f},hi={.60f,1.3f,.64f,.40f,1.25f,1.5f};v[i]=config==1?lo[i]:config==2?hi[i]:lo[i]+(hi[i]-lo[i])*(float)random.NextDouble();}
                foreach(float pitch in new float[]{-70,-45,0,45,90,120})for(int step=-10;step<=10;step++)
                {
                    float yaw=step/10f;Build(model,p,yaw,pitch,v);HeadPoint fan=model.FanCenter;Build(model,q,-yaw,pitch,v);double area=0;
                    for(int i=0;i<p.Length;i++)
                    {
                        HeadPoint a=p[i],b=p[(i+1)%p.Length],mirror=q[(p.Length-i)%p.Length];
                        Check(!float.IsNaN(a.X)&&!float.IsNaN(a.Y)&&Math.Abs(a.X)<2&&Math.Abs(a.Y)<2,"Finite bounded geometry");
                        float tri=(a.X-fan.X)*(b.Y-fan.Y)-(a.Y-fan.Y)*(b.X-fan.X);
                        Check(tri>.00000001f,"No inverted or collapsed fan triangles at any pose/range");area+=tri*.5;
                        Check(Math.Abs(a.X+mirror.X)<.0001&&Math.Abs(a.Y-mirror.Y)<.0001,"Left/right mirror symmetry");
                    }
                    Check(area>.12,"Head retains volume at config "+config+", yaw "+yaw+", pitch "+pitch+": "+area);
                }
            }
            // Continuous keyforms, rather than discrete front/profile switches.
            Build(model,p,-1,25,Default);float maxStep=0,worstYaw=0;
            for(int i=1;i<=400;i++)
            {
                Build(model,q,-1+i*.005f,25,Default);
                float yawDelta=OutlineChange(p,q);if(yawDelta>maxStep){maxStep=yawDelta;worstYaw=-1+i*.005f;}
                HeadPoint[] swap=p;p=q;q=swap;
            }
            // Compare the rendered boundary, not identities of radial samples:
            // a ray changes which surface it hits as an ear becomes occluded.
            Check(maxStep<.025f,"No visible yaw outline jumps: "+maxStep+" at "+worstYaw);
            Build(model,p,.35f,-45,Default);float maxPitchStep=0,worstPitch=0;
            for(int i=1;i<=360;i++)
            {
                Build(model,q,.35f,-45+i*.25f,Default);
                float delta=OutlineChange(p,q);if(delta>maxPitchStep){maxPitchStep=delta;worstPitch=-45+i*.25f;}
                HeadPoint[] swap=p;p=q;q=swap;
            }
            Check(maxPitchStep<.025f,"No visible pitch outline jumps: "+maxPitchStep+" at "+worstPitch);
            foreach(float pitch in new float[]{-45,-25,-10,0,10,25,45})
            {
                Build(model,p,0,pitch,Default);float mid=p[0].Y,near=0;float closest=10;
                foreach(HeadPoint a in p)if(a.Y>.15f&&Math.Abs(Math.Abs(a.X)-.10f)<closest)
                {closest=Math.Abs(Math.Abs(a.X)-.10f);near=a.Y;}
                Check(mid>=near-.012f&&mid<=near+.035f,"Frontal crown stays rounded, without a V or a pointed peak: "+pitch);
            }
            // The revised frontal chin must remain broad and the head must
            // keep volume at both pitch signs, rather than flattening a sprite.
            foreach(float pitch in new float[]{-45,-25,0,25,45})
            {
                Build(model,p,0,pitch,Default);float low=10,high=-10,left=10,right=-10;
                foreach(HeadPoint a in p){low=Math.Min(low,a.Y);high=Math.Max(high,a.Y);}
                foreach(HeadPoint a in p)if(a.Y<low+.002f){left=Math.Min(left,a.X);right=Math.Max(right,a.X);}
                Check(right-left>.18f,"Frontal chin has a broad lower edge: "+pitch);
                Check(high-low>.70f,"Frontal head is not flattened: "+pitch);
            }
            Stopwatch timer=Stopwatch.StartNew();
            for(int i=0;i<1000;i++)Build(model,p,(float)Math.Sin(i*.01),25*(float)Math.Sin(i*.017),Default);
            timer.Stop();
            Console.WriteLine("PASS tiger geometry: "+checks+" checks; yaw step "+maxStep+", pitch step "+maxPitchStep+"; 1000 poses "+timer.ElapsedMilliseconds+" ms (standalone, not Unity).");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}

using System;
namespace StickFight.WoofCosmetics
{
    // Anatomical depth model used for pitch; a single closed muzzle shares
    // the skull/ear/cheek coordinate frame. No front/profile muzzle crossfade.
    internal sealed class TigerVolume
    {
        private const float PivotY=CanineProjection.PivotY;
        private struct Point3
        {
            internal float X,Y,Z;
            internal Point3(float x,float y,float z) { X=x; Y=y; Z=z; }
        }
        private sealed class Part
        {
            internal readonly Point3[] Points=new Point3[96];
            private readonly HeadPoint[] sorted=new HeadPoint[96],hull=new HeadPoint[192];
            internal int Count;
            private int hullCount;
            internal void Add(float x,float y,float z)
            { Points[Count++]=new Point3(x,y,z); }
            internal void Project(float yawSin,float yawCos,float pitchSin,float pitchCos,float[] warp,float neutralCenterY,HeadPoint center)
            {
                for(int i=0;i<Count;i++)
                {
                    Point3 p=Points[i];
                    if(warp!=null)
                    {
                        float u=p.X*yawCos+p.Z*yawSin,v=p.Y-neutralCenterY;
                        float depth=-p.X*yawSin+p.Z*yawCos;
                        float index=(float)((Math.Atan2(v,u)-Math.PI*.5)*warp.Length/(Math.PI*2));
                        while(index<0)index+=warp.Length;
                        int ia=(int)index%warp.Length,ib=(ia+1)%warp.Length;float t=index-(int)index;
                        float ratio=warp[ia]+(warp[ib]-warp[ia])*t;
                        u*=ratio;v*=ratio;
                        p.X=u*yawCos-depth*yawSin;p.Z=u*yawSin+depth*yawCos;p.Y=neutralCenterY+v;
                    }
                    float y=p.Y-PivotY,forward=p.Z*pitchCos-y*pitchSin;
                    sorted[i]=new HeadPoint(p.X*yawCos+forward*yawSin-center.X,PivotY+y*pitchCos+p.Z*pitchSin-center.Y);
                }
                // Small, fixed buffers: no per-frame garbage or mesh allocation.
                for(int i=1;i<Count;i++)
                {
                    HeadPoint p=sorted[i]; int j=i-1;
                    while(j>=0 && (sorted[j].X>p.X || (sorted[j].X==p.X && sorted[j].Y>p.Y)))
                    { sorted[j+1]=sorted[j]; j--; }
                    sorted[j+1]=p;
                }
                int k=0;
                for(int i=0;i<Count;i++)
                {
                    while(k>=2 && Cross(hull[k-2],hull[k-1],sorted[i])<=.0000001f) k--;
                    hull[k++]=sorted[i];
                }
                int threshold=k+1;
                for(int i=Count-2;i>=0;i--)
                {
                    while(k>=threshold && Cross(hull[k-2],hull[k-1],sorted[i])<=.0000001f) k--;
                    hull[k++]=sorted[i];
                }
                hullCount=k>1 ? k-1 : k;
            }
            private static float Cross(HeadPoint a,HeadPoint b,HeadPoint c)
            { return (b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X); }
            internal void Accumulate(float[] radii,HeadPoint[] rays)
            {
                int count=radii.Length;
                for(int i=0;i<hullCount;i++)
                {
                    HeadPoint u=hull[i],v=hull[(i+1)%hullCount];
                    double a=(Math.Atan2(u.Y,u.X)-Math.PI*.5)*count/(Math.PI*2),b=(Math.Atan2(v.Y,v.X)-Math.PI*.5)*count/(Math.PI*2);
                    if(b-a>count*.5)a+=count;else if(a-b>count*.5)b+=count;
                    int lo=(int)Math.Ceiling(Math.Min(a,b)-.0001),hi=(int)Math.Floor(Math.Max(a,b)+.0001);
                    for(int n=lo;n<=hi;n++)
                    {int j=n%count;if(j<0)j+=count;HeadPoint ray=rays[j];radii[j]=Math.Max(radii[j],CanineShape.RayHit(ray.X,ray.Y,u,v));}
                }
            }
        }

        private readonly Part[] parts={new Part(),new Part(),new Part(),new Part(),new Part(),new Part(),new Part(),new Part()};
        private readonly HeadPoint[] rays=new HeadPoint[CanineShape.Samples];
        private readonly float[] saved=new float[6];
        private readonly float[] baseline=new float[CanineShape.Samples],warp=new float[CanineShape.Samples],posed=new float[CanineShape.Samples];
        private bool ready;
        private static readonly float[] RingY={-.55f,-.44f,-.28f,-.06f,.15f,.34f,.43f,.445f};
        private static readonly float[] RingWidth={.025f,.25f,.40f,.46f,.43f,.35f,.18f,.01f};
        private static readonly float[] RingBack={.10f,.30f,.45f,.48f,.43f,.33f,.18f,.01f};
        private static readonly float[] RingFront={.08f,.25f,.38f,.42f,.36f,.24f,.10f,.01f};
        private static readonly float[] MuzzleY={.30f,.22f,.10f,.02f,-.08f,-.18f,-.25f,-.32f,-.42f,-.47f,-.44f,-.35f,-.18f};
        private static readonly float[] MuzzleZ={.15f,.35f,.43f,.44f,.53f,.59f,.56f,.48f,.44f,.37f,.30f,.20f,.15f};
        private static readonly float[] MuzzleW={.18f,.24f,.28f,.29f,.29f,.28f,.26f,.24f,.21f,.16f,.14f,.20f,.26f};
        internal TigerVolume()
        {
            for(int i=0;i<rays.Length;i++) {double a=Math.PI*.5+i*Math.PI*2/rays.Length;rays[i]=new HeadPoint((float)Math.Cos(a),(float)Math.Sin(a));}
        }
        private void Model(float muzzle,float thickness,float earHeight,float earWidth,float width,float cheek)
        {
            if(ready&&saved[0]==muzzle&&saved[1]==thickness&&saved[2]==earHeight&&saved[3]==earWidth&&saved[4]==width&&saved[5]==cheek)return;
            saved[0]=muzzle;saved[1]=thickness;saved[2]=earHeight;saved[3]=earWidth;saved[4]=width;saved[5]=cheek;ready=true;
            foreach(Part part in parts){part.Count=0;}
            for(int r=0;r<RingY.Length;r++)for(int i=0;i<12;i++)
            {double a=i*Math.PI/6;float x=(float)Math.Cos(a),z=(float)Math.Sin(a);parts[0].Add(x*RingWidth[r]*width,RingY[r],z*(z<0?RingBack[r]:RingFront[r]));}
            // The muzzle follows the descending bridge, rounded upper lip
            // and recessed chin of the approved profile. It is a short solid
            // facial wedge, not a constant-depth rectangular extrusion.
            for(int k=0;k<MuzzleY.Length;k++)for(int side=0;side<7;side++)
            {
                float x=(side-3)/3f;
                float z=.15f+(MuzzleZ[k]-.15f)*.78f+(muzzle-.44f)*Math.Max(0,(MuzzleZ[k]-.20f)/.39f);
                z-=.09f*x*x*x*x;
                parts[1].Add(x*MuzzleW[k]*width*.96f,-.25f+(MuzzleY[k]+.25f)*thickness,z);
            }
            for(int ear=0;ear<2;ear++)
            {
                float sign=ear==0?1:-1;
                // Preserve the approved cupped ear profile instead of circles.
                for(int i=120;i<=178;i+=2)
                {
                    HeadPoint p=TigerKeyforms.Front[i];
                    float x=(.32f+(p.X-.32f)*earWidth/.28f)*sign*width;
                    float y=.23f+(p.Y-.23f)*earHeight/.44f;
                    parts[2+ear].Add(x,y,-.20f);
                    parts[2+ear].Add(x,y,-.12f);
                }
            }
            for(int level=0;level<2;level++)for(int side=0;side<2;side++)
            {
                float sign=side==0?-1:1,y=level==0?.075f:-.12f;
                Part part=parts[4+level*2+side];
                part.Add(0,PivotY,0);
                part.Add(sign*.36f*width,y+.15f,-.10f);
                part.Add(sign*.32f*width,y-.14f,-.15f);
                part.Add(sign*(level==0?.515f:.56f)*width*cheek,y,-.45f);
            }
        }
        internal void Build(float facing,float elevation,float muzzle,float thickness,float earHeight,float earWidth,float width,float cheek,float[] target,float neutralCenterY,HeadPoint center,HeadPoint[] output)
        {
            Model(muzzle,thickness,earHeight,earWidth,width,cheek);
            // A frontal low-angle silhouette needs the muzzle to clear the
            // forehead. Perspective articulation fades away toward profile.
            float front=(float)Math.Cos(facing*Math.PI*.5);
            float angle=elevation+(elevation>0?15f:0)*(float)Math.Sin(elevation*Math.PI/90)*front*front;
            double yaw=facing*Math.PI*.5,pitch=angle*Math.PI/180;
            float ys=(float)Math.Sin(yaw),yc=(float)Math.Cos(yaw),ps=(float)Math.Sin(pitch),pc=(float)Math.Cos(pitch);
            foreach(Part part in parts)part.Project(ys,yc,0,1,null,neutralCenterY,new HeadPoint(0,neutralCenterY));
            Sample(baseline);
            for(int i=0;i<warp.Length;i++)
            {
                float sum=0,weight=0;
                for(int k=-12;k<=12;k++)
                {int j=(i+k+warp.Length)%warp.Length;float w=13-Math.Abs(k);sum+=w*Math.Max(.65f,Math.Min(1.45f,target[j]/Math.Max(.012f,baseline[j])));weight+=w;}
                warp[i]=sum/weight;
            }
            foreach(Part part in parts)part.Project(ys,yc,ps,pc,warp,neutralCenterY,center);
            Sample(posed);
            for(int i=0;i<output.Length;i++)
            {
                HeadPoint ray=rays[i];
                float radius=posed[i];
                output[i]=new HeadPoint(center.X+ray.X*radius,center.Y+ray.Y*radius);
            }
        }
        private void Sample(float[] radii)
        {
            for(int i=0;i<radii.Length;i++)radii[i]=.012f;
            foreach(Part part in parts)part.Accumulate(radii,rays);
        }
    }
}

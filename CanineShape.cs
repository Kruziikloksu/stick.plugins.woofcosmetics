using System;

namespace StickFight.WoofCosmetics
{
    // Pure numerical shape/motion code, also exercised outside Unity.
    internal struct HeadPoint
    {
        internal float X, Y;
        internal HeadPoint(float x, float y) { X = x; Y = y; }
    }
    internal static class CanineShape
    {
        internal const int Samples = 384;
        private const int ProfileSamples = 112;
        private static readonly HeadPoint[] Front = {
            new HeadPoint(0,.50f), new HeadPoint(-.27f,.48f), new HeadPoint(-.40f,.32f),
            new HeadPoint(-.43f,.04f), new HeadPoint(-.56f,0), new HeadPoint(-.46f,-.09f),
            new HeadPoint(-.61f,-.18f), new HeadPoint(-.36f,-.27f), new HeadPoint(-.22f,-.39f),
            new HeadPoint(0,-.46f), new HeadPoint(.22f,-.39f), new HeadPoint(.36f,-.27f),
            new HeadPoint(.61f,-.18f), new HeadPoint(.46f,-.09f), new HeadPoint(.56f,0),
            new HeadPoint(.43f,.04f), new HeadPoint(.40f,.32f), new HeadPoint(.27f,.48f)
        };
        private static HeadPoint P(float x, float y) { return new HeadPoint(x, y); }
        internal static HeadPoint Profile(int index, float muzzle, float thickness)
        {
            float end = .46f + muzzle, low = -.27f - .07f * thickness, high = .06f + .05f * thickness;
            HeadPoint a, b, c, d;
            switch (index / 8)
            {
                // Broad cranium, two clear cheek tufts and a shorter lower jaw.
                // Straight jaw segments retain definition without a box-shaped snout.
                case 0: a=P(0,.51f); b=P(-.22f,.54f); c=P(-.38f,.50f); d=P(-.40f,.38f); break;
                case 1: a=P(-.40f,.38f); b=P(-.44f,.25f); c=P(-.43f,.12f); d=P(-.43f,.08f); break;
                case 2: a=P(-.43f,.08f); b=P(-.49f,.055f); c=P(-.55f,.025f); d=P(-.59f,0); break;
                case 3: a=P(-.59f,0); b=P(-.55f,-.033f); c=P(-.50f,-.066f); d=P(-.46f,-.10f); break;
                case 4: a=P(-.46f,-.10f); b=P(-.52f,-.133f); c=P(-.58f,-.166f); d=P(-.64f,-.20f); break;
                case 5: a=P(-.64f,-.20f); b=P(-.537f,-.237f); c=P(-.433f,-.273f); d=P(-.33f,-.31f); break;
                case 6: a=P(-.33f,-.31f); b=P(-.17f,-.31f+(low+.31f)/3); c=P(-.01f,-.31f+2*(low+.31f)/3); d=P(.15f,low); break;
                case 7: a=P(.15f,low); b=P(.15f+(end-.35f)/3,low); c=P(.15f+2*(end-.35f)/3,low); d=P(end-.20f,low); break;
                case 8: a=P(end-.20f,low); b=P(end-.145f,low+(-.09f-low)/3); c=P(end-.09f,low+2*(-.09f-low)/3); d=P(end-.035f,-.09f); break;
                case 9: a=P(end-.035f,-.09f); b=P(end,-.04f); c=P(end+.005f,high-.025f); d=P(end,high); break;
                case 10: a=P(end,high); b=P(end-.11f,high); c=P(.56f,.14f); d=P(.46f,.16f); break;
                case 11: a=P(.46f,.16f); b=P(.38f,.16f); c=P(.32f,.16f); d=P(.29f,.25f); break;
                case 12: a=P(.29f,.25f); b=P(.28f,.38f); c=P(.23f,.42f); d=P(.18f,.47f); break;
                default: a=P(.18f,.47f); b=P(.14f,.51f); c=P(.06f,.52f); d=P(0,.51f); break;
            }
            float t=(index % 8)/8f, u=1-t;
            return P(a.X*u*u*u+3*b.X*u*u*t+3*c.X*u*t*t+d.X*t*t*t,
                a.Y*u*u*u+3*b.Y*u*u*t+3*c.Y*u*t*t+d.Y*t*t*t);
        }
        internal static HeadPoint Outline(int index, float facing, float muzzle, float thickness)
        {
            // Match by polar angle instead of mirroring vertex indices: during
            // a turn the skull retains its width and the fan never folds over.
            double angle = Math.PI * .5 + index * Math.PI * 2 / Samples;
            float x=(float)Math.Cos(angle), y=(float)Math.Sin(angle);
            float weight=Math.Abs(facing);
            float queryX=facing < 0 ? -x : x;
            float radius=Radius(queryX,y,muzzle,thickness);
            float roundRadius=0;
            for(int i=0;i<Front.Length;i++) roundRadius=Math.Max(roundRadius,RayHit(x,y,Front[i],Front[(i+1)%Front.Length]));
            radius=roundRadius+(radius-roundRadius)*weight;
            return P(x*radius,y*radius);
        }
        private static float Radius(float x, float y, float muzzle, float thickness)
        {
            float best=0;
            HeadPoint a=Profile(ProfileSamples-1,muzzle,thickness);
            for(int i=0;i<ProfileSamples;i++)
            {
                HeadPoint b=Profile(i,muzzle,thickness);
                float ex=b.X-a.X, ey=b.Y-a.Y, det=x*ey-y*ex;
                if(Math.Abs(det)>.000001f)
                {
                    float ray=(a.X*ey-a.Y*ex)/det, segment=(a.X*y-a.Y*x)/det;
                    if(ray>0 && segment>=0 && segment<=1 && ray>best) best=ray;
                }
                a=b;
            }
            return best>0 ? best : .46f;
        }
        internal static void CreateEars(HeadPoint[] head, float facing, float height, float width, HeadPoint[] ears)
        {
            float weight=Math.Abs(facing);
            for(int ear=0;ear<2;ear++)
            {
                float sign=ear==0 ? -1 : 1;
                float pivot=sign*(.24f-.02f*weight)-facing*.06f;
                float angle=(-sign*(18-8*weight)+facing*4)*(float)Math.PI/180;
                float far=Math.Max(0,sign*facing);
                float w=width*(1-.12f*far), h=height*(1-.12f*far);
                HeadPoint a=EarPoint(-w*.5f,0,pivot,angle), b=EarPoint(w*.5f,0,pivot,angle), tip=EarPoint(0,h,pivot,angle);
                // Both root vertices are inside the CURRENT morphed skull,
                // including at the widest config setting and while turning.
                a=InsetRoot(a,head); b=InsetRoot(b,head);
                int start=ear*7; ears[start]=a; ears[start+1]=b;
                HeadPoint r=P(tip.X+(b.X-tip.X)*.07f,tip.Y+(b.Y-tip.Y)*.07f);
                HeadPoint l=P(tip.X+(a.X-tip.X)*.07f,tip.Y+(a.Y-tip.Y)*.07f);
                for(int i=0;i<5;i++)
                {
                    float t=i/4f,u=1-t;
                    ears[start+2+i]=P(r.X*u*u+tip.X*2*u*t+l.X*t*t,r.Y*u*u+tip.Y*2*u*t+l.Y*t*t);
                }
            }
        }
        private static HeadPoint EarPoint(float x,float y,float pivot,float angle)
        {
            float c=(float)Math.Cos(angle),s=(float)Math.Sin(angle);
            return P(pivot+x*c-y*s,.27f+x*s+y*c);
        }
        internal static HeadPoint InsetRoot(HeadPoint p,HeadPoint[] head)
        {
            float distance=(float)Math.Sqrt(p.X*p.X+p.Y*p.Y);
            if(distance<.000001f) return p;
            float radius=0;
            for(int i=0;i<head.Length;i++) radius=Math.Max(radius,
                RayHit(p.X/distance,p.Y/distance,head[i],head[(i+1)%head.Length]));
            float scale=Math.Min(1,radius*.90f/distance);
            return P(p.X*scale,p.Y*scale);
        }
        internal static HeadPoint WithEars(HeadPoint head,HeadPoint[] ears)
        {
            float radius=(float)Math.Sqrt(head.X*head.X+head.Y*head.Y);
            float x=head.X/radius,y=head.Y/radius,earRadius=0;
            for(int ear=0;ear<2;ear++)
                for(int i=0;i<7;i++)
                    earRadius=Math.Max(earRadius,RayHit(x,y,ears[ear*7+i],ears[ear*7+(i+1)%7]));
            // A very small rounded union softens the root transition, while
            // leaving the ear tips and the hard lower jaw untouched.
            float blend=Math.Max(.04f-Math.Abs(earRadius-radius),0)/.04f;
            float best=Math.Max(radius,earRadius)+.01f*blend*blend;
            return P(x*best,y*best);
        }
        internal static float RayHit(float x,float y,HeadPoint a,HeadPoint b)
        {
            float ex=b.X-a.X,ey=b.Y-a.Y,det=x*ey-y*ex;
            if(Math.Abs(det)<.0000001f) return 0;
            float ray=(a.X*ey-a.Y*ex)/det,segment=(a.X*y-a.Y*x)/det;
            return ray>0 && segment>=-.00001f && segment<=1.00001f ? ray : 0;
        }
    }
    internal sealed class CaninePosture
    {
        private float walkingWeight;
        private bool ready;
        internal float Step(float angle,bool walking,float dt)
        {
            float desired=walking ? 1 : 0;
            if(!ready) { walkingWeight=desired; ready=true; }
            else if(dt>0) walkingWeight+=(desired-walkingWeight)*(1-(float)Math.Exp(-Math.Min(dt,.05f)/.12f));
            angle%=360; if(angle>180) angle-=360; if(angle< -180) angle+=360;
            // Only stabilize ordinary upright locomotion. Fade out before the
            // body becomes horizontal so falls and complete rolls remain intact.
            float upright=Math.Max(0,Math.Min(1,(75-Math.Abs(angle))/30));
            float restrained=Math.Max(-12,Math.Min(12,angle*.35f));
            return angle+(restrained-angle)*walkingWeight*upright;
        }
        internal static HeadPoint AnchoredCenter(float x,float y,float neckAngle,float headAngle,float height,float scale)
        {
            double neck=neckAngle*Math.PI/180,head=headAngle*Math.PI/180;
            float radius=height*.28f;
            // The same point inside the lower skull always meets the neck,
            // independently of visual rotation and head-size configuration.
            return new HeadPoint(x-(float)Math.Sin(neck)*radius+(float)Math.Sin(head)*radius*scale,
                y-(float)Math.Cos(neck)*radius+(float)Math.Cos(head)*radius*scale);
        }
    }
    internal sealed class CanineAim
    {
        internal float Pitch, FacingBias, Facing, Elevation;
        private bool initialized;
        private float facingVelocity, elevationVelocity;
        internal void Step(float horizontal,float vertical,float bodyFacing,float shownFacing,float strength,float limit,float response,float dt)
        { Step(horizontal,vertical,bodyFacing,shownFacing,strength,limit,limit,response,response,dt); }
        internal void Step(float horizontal,float vertical,float bodyFacing,float shownFacing,float strength,float upLimit,float downLimit,float response,float turnResponse,float dt)
        { StepWorld(horizontal,vertical,horizontal,vertical,bodyFacing,shownFacing,strength,upLimit,downLimit,response,turnResponse,dt); }
        internal void StepWorld(float horizontal,float vertical,float worldHorizontal,float worldVertical,float bodyFacing,float shownFacing,float strength,float upLimit,float downLimit,float response,float turnResponse,float dt)
        {
            if(dt<=0) return;
            if(!initialized) { Facing=shownFacing; initialized=true; }
            dt=Math.Min(dt,.05f);
            float elevationTarget=0,facingTarget=bodyFacing;
            float length=(float)Math.Sqrt(horizontal*horizontal+vertical*vertical);
            float worldLength=(float)Math.Sqrt(worldHorizontal*worldHorizontal+worldVertical*worldVertical);
            if(!float.IsNaN(length) && !float.IsInfinity(length) && length>.0001f &&
                !float.IsNaN(worldLength) && !float.IsInfinity(worldLength) && worldLength>.0001f)
            {
                horizontal/=length; vertical/=length;
                worldHorizontal/=worldLength; worldVertical/=worldLength;
                // Absolute aim direction chooses the silhouette: horizontal =
                // profile, vertical = front, diagonals = intermediate views.
                // Do not use the leaning torso frame or a remembered side here.
                float frontalBlend=Math.Max(0,Math.Min(1,(Math.Abs(worldHorizontal)-.04f)/.16f));
                frontalBlend=frontalBlend*frontalBlend*(3-2*frontalBlend);
                float aimFacing=worldHorizontal*frontalBlend;
                facingTarget=bodyFacing+(aimFacing-bodyFacing)*strength;
                float frontalElevation=(float)(Math.Atan2(worldVertical,Math.Abs(worldHorizontal))*180/Math.PI);
                // A continuous torso compensation replaces interpolation of
                // wrapped atan2 angles. The latter could switch +/-180 branches.
                // Fold compensation during full rolls rather than counteracting
                // the entire body's roll with a sudden neck rotation.
                float leanSine=worldHorizontal*vertical-worldVertical*horizontal;
                float lean=(float)(Math.Asin(Math.Max(-1,Math.Min(1,leanSine)))*180/Math.PI);
                float elevation=frontalElevation+lean*aimFacing;
                elevationTarget=Math.Max(-downLimit,Math.Min(upLimit,elevation))*strength;
            }
            // Pitch also preserves velocity, with a maximum approach distance
            // per spring step. A sudden up/down input cannot snap the silhouette.
            float pitchTime=Math.Max(.02f,response),pitchOmega=2/pitchTime;
            float pitchSpeed=30/pitchTime;
            float pitchOffset=Math.Max(-30,Math.Min(30,Elevation-elevationTarget));
            float pitchTarget=Elevation-pitchOffset;
            float pitchTemp=(elevationVelocity+pitchOmega*pitchOffset)*dt;
            float pitchDecay=(float)Math.Exp(-pitchOmega*dt);
            float nextElevation=pitchTarget+(pitchOffset+pitchTemp)*pitchDecay;
            elevationVelocity=(elevationVelocity-pitchOmega*pitchTemp)*pitchDecay;
            Elevation+=Math.Max(-pitchSpeed*dt,Math.Min(pitchSpeed*dt,nextElevation-Elevation));
            elevationVelocity=Math.Max(-pitchSpeed,Math.Min(pitchSpeed,elevationVelocity));
            // Critically damped yaw retains velocity during reversals and spends
            // visible time near the frontal pose rather than instantly flipping.
            float omega=2/Math.Max(.02f,turnResponse),offset=Facing-facingTarget;
            float temp=(facingVelocity+omega*offset)*dt,decay=(float)Math.Exp(-omega*dt);
            float next=facingTarget+(offset+temp)*decay;
            facingVelocity=(facingVelocity-omega*temp)*decay;
            float maxSpeed=.8f/Math.Max(.02f,turnResponse);
            next=Facing+Math.Max(-maxSpeed*dt,Math.Min(maxSpeed*dt,next-Facing));
            facingVelocity=Math.Max(-maxSpeed,Math.Min(maxSpeed,facingVelocity));
            Facing=Math.Max(-1,Math.Min(1,next));
            if(Facing!=next) facingVelocity=0;
            FacingBias=Facing-bodyFacing;
            Pitch=-Elevation*Facing;
        }
    }
    internal sealed class CanineMotion
    {
        internal float Angle, Facing;
        private bool ready;
        internal void Step(float angle, float facing, float dt, float response)
        {
            if(!ready) { Angle=angle; Facing=facing; ready=true; return; }
            if(dt<=0) return;
            dt=Math.Min(dt,.05f);
            float alpha=1f-(float)Math.Exp(-dt/Math.Max(.02f,response));
            float delta=Delta(angle-Angle);
            Angle+=delta*alpha;
            Angle%=360;
            Facing+=(Math.Max(-1,Math.Min(1,facing))-Facing)*alpha;
        }
        private static float Delta(float value)
        { value%=360; if(value>180) value-=360; if(value< -180) value+=360; return value; }
    }
}

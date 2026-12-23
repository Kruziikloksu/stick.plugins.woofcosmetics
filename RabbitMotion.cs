using System;
using StickFight.WoofTail;

namespace StickFight.WoofCosmetics
{
    // Angular springs, fixed segment lengths, no Unity physics objects.
    internal sealed class RabbitEarMotion
    {
        internal const int Count=8;
        internal readonly TailPoint[] Points=new TailPoint[Count];
        private readonly float[] angles=new float[Count-1], speeds=new float[Count-1];
        private readonly float[] previousAngles=new float[Count-1];
        private TailPoint lastRoot, velocity;
        private bool ready;
        private float previousBase;
        internal static float Delta(float a,float b)
        {float d=(b-a)%(2*(float)Math.PI);if(d>(float)Math.PI)d-=2*(float)Math.PI;if(d<-(float)Math.PI)d+=2*(float)Math.PI;return d;}
        private static float Clamp(float a,float low,float high){return Math.Max(low,Math.Min(high,a));}
        private static TailPoint Direction(float a){return new TailPoint((float)Math.Sin(a),(float)Math.Cos(a));}
        internal void Reset(){ready=false;}
        internal void Transport(TailPoint root)
        {
            if(!ready)return;
            TailPoint shift=TailPoint.Sub(root,lastRoot);
            for(int i=0;i<Count;i++)Points[i]=TailPoint.Add(Points[i],shift);
            lastRoot=root;velocity=new TailPoint();
        }
        internal void Step(TailPoint root,float baseAngle,float length,float width,float stiffness,float damping,float inertia,float dt,bool freeze,ITailEnvironment environment)
        {
            length=TailMotion.Safe(length,.35f,.05f,2);width=TailMotion.Safe(width,.08f,.01f,.5f);
            dt=TailMotion.Safe(dt,0,0,.05f);
            stiffness=TailMotion.Safe(stiffness,30,8,80);damping=TailMotion.Safe(damping,.48f,.12f,1);
            inertia=TailMotion.Safe(inertia,1.8f,0,8);
            if(!ready)
            {
                ready=true;lastRoot=root;previousBase=baseAngle;velocity=new TailPoint();
                for(int i=0;i<angles.Length;i++){angles[i]=baseAngle;speeds[i]=0;}
                Rebuild(root,length);return;
            }
            if(freeze||dt==0){Transport(root);return;}
            TailPoint shift=TailPoint.Sub(root,lastRoot);
            if(TailPoint.Distance(root,lastRoot)>Math.Max(2,length*5))
            {Transport(root);previousBase=baseAngle;return;}
            TailPoint measured=TailPoint.Scale(shift,1/dt);
            TailPoint acceleration=TailPoint.Scale(TailPoint.Sub(measured,velocity),1/dt);
            float am=(float)Math.Sqrt(acceleration.X*acceleration.X+acceleration.Y*acceleration.Y);
            if(am>90)acceleration=TailPoint.Scale(acceleration,90/am);
            velocity=measured;
            Array.Copy(angles,previousAngles,angles.Length);
            int steps=Math.Max(1,(int)Math.Ceiling(dt*120));float h=dt/steps;
            float baseDelta=Delta(previousBase,baseAngle);
            for(int s=0;s<steps;s++)
            {
                float anchorAngle=previousBase+baseDelta*(s+1)/steps;
                for(int i=0;i<angles.Length;i++)
                {
                    float t=i/(float)(angles.Length-1);
                    float parent=i==0?anchorAngle:angles[i-1];
                    float target=anchorAngle+Delta(anchorAngle,parent)*.65f;
                    // More flexible at the tip. Translation/rotation excite the
                    // springs without ground-state switches or aim sign flips.
                    float w=stiffness*(1-.38f*t);
                    float a=angles[i];
                    float torque=((-acceleration.X)*(float)Math.Cos(a)+(9+acceleration.Y)*(float)Math.Sin(a))*(.7f+t*.8f)*inertia;
                    speeds[i]+=(w*w*Delta(a,target)+torque-2*damping*w*speeds[i])*h;
                    speeds[i]=Clamp(speeds[i],-18,18);
                    angles[i]+=speeds[i]*h;
                    float limit=i==0?1.9f:.55f;
                    float bend=Delta(parent,angles[i]);
                    if(Math.Abs(bend)>limit){angles[i]=parent+Clamp(bend,-limit,limit);speeds[i]*=.5f;}
                }
            }
            previousBase+=baseDelta;lastRoot=root;
            // Resolve only visual angular degrees of freedom: contact cannot
            // move the attachment or shorten/elongate a segment.
            Points[0]=root;float step=length/(Count-1);int queryBudget=64;
            for(int i=0;i<angles.Length;i++)
            {
                float a=angles[i],parent=i==0?baseAngle:angles[i-1];
                // A stiff ear anticipates the remaining shaft at its root;
                // testing only the tiny first link aims the other links into
                // a wall and exhausts the contact budget correcting them.
                float probeLength=i==0?length:step;
                // Reserve the full rounded-strip envelope, including the
                // quadratic blend before the tip. A half-width tip cast alone
                // leaves the adjacent visible rim inside the floor.
                float radius=width*.55f+.004f;
                if(environment!=null&&environment.Nearby&&queryBudget>0)
                {
                    queryBudget--;
                    float blocked=Blocked(environment,Points[i],a,probeLength,radius);
                    if(blocked>.002f)
                    {
                        float best=a,bestCost=blocked*100;
                        bool alongParent=false;
                        if(queryBudget>0)
                        {
                            queryBudget--;
                            float old=previousAngles[i];
                            if(Blocked(environment,Points[i],old,probeLength,radius)<.001f)
                            {
                                best=old;alongParent=true;
                                // Retain the current side of a wall. Advance
                                // only a clear fraction of the spring target;
                                // do not choose the opposite tangent when the
                                // free prediction happens to cross its normal.
                                for(float fraction=.5f;fraction>=.0625f&&queryBudget>0;fraction*=.5f)
                                {
                                    float candidate=old+Delta(old,a)*fraction;queryBudget--;
                                    if(Blocked(environment,Points[i],candidate,probeLength,radius)<.001f){best=candidate;break;}
                                }
                            }
                        }
                        if(!alongParent&&i>0&&queryBudget>0)
                        {
                            queryBudget--;
                            float error=Blocked(environment,Points[i],parent,step,radius);
                            if(error<.001f){best=parent;bestCost=error*100;alongParent=true;}
                        }
                        // Search outward from the current angle and stop at
                        // the nearest clear alternative. Fixed query budget
                        // bounds the cost even between several moving solids.
                        for(int k=1;k<=16&&queryBudget>0&&!alongParent;k++)
                        {
                            bool clear=false;
                            for(int sign=-1;sign<=1&&queryBudget>0;sign+=2)
                            {
                                float candidate=a+sign*k*.12f;
                                if(Math.Abs(Delta(parent,candidate))>(i==0?2.8f:.68f))continue;
                                queryBudget--;
                                float error=Blocked(environment,Points[i],candidate,probeLength,radius);
                                float cost=error*100+k*.0025f;
                                if(cost<bestCost){bestCost=cost;best=candidate;}
                                if(error<.001f)clear=true;
                            }
                            if(clear)break;
                        }
                        // Limit from the last displayed angle, not from the
                        // spring's penetrating prediction. Otherwise every
                        // frame spends its correction budget undoing that
                        // prediction and the visible rim stays in the solid.
                        float change=Clamp(Delta(previousAngles[i],best),-10*dt,10*dt);
                        angles[i]=previousAngles[i]+change;speeds[i]*=(float)Math.Exp(-20*dt);
                    }
                }
                if(i>0)
                {
                    float bend=Delta(angles[i-1],angles[i]);
                    if(Math.Abs(bend)>.68f){angles[i]=angles[i-1]+Clamp(bend,-.68f,.68f);speeds[i]*=.5f;}
                }
                // A joint rotation carries its entire child chain. Leaving
                // world-space child headings unchanged bends them back into
                // the very wall the parent just avoided.
                float inherited=Delta(a,angles[i]);
                if(Math.Abs(inherited)>.00001f)
                    for(int child=i+1;child<angles.Length;child++)angles[child]+=inherited;
                Points[i+1]=TailPoint.Add(Points[i],TailPoint.Scale(Direction(angles[i]),step));
            }
            ITailWorkBudget work=environment as ITailWorkBudget;
            if(work!=null&&work.Exhausted)
            {
                // Do not display a partially searched ear. Retain its complete
                // chain and follow the attachment until contact work fits again.
                Array.Copy(previousAngles,angles,angles.Length);
                for(int i=0;i<speeds.Length;i++)speeds[i]*=.5f;
                Rebuild(root,length);
            }
        }
        private static float Blocked(ITailEnvironment env,TailPoint root,float angle,float length,float radius)
        {
            TailPoint end=TailPoint.Add(root,TailPoint.Scale(Direction(angle),length));
            return TailPoint.Distance(end,env.Move(root,end,radius,false));
        }
        private void Rebuild(TailPoint root,float length)
        {Points[0]=root;for(int i=0;i<angles.Length;i++)Points[i+1]=TailPoint.Add(Points[i],TailPoint.Scale(Direction(angles[i]),length/(Count-1)));}
    }

    internal sealed class RabbitFacing
    {
        internal float Yaw;
        private float target;
        private bool ready;
        internal void Step(float horizontal,float dt,float response,bool freeze)
        {
            if(!float.IsNaN(horizontal)&&Math.Abs(horizontal)>.12f)target=horizontal>0?0:(float)Math.PI;
            if(!ready){Yaw=target;ready=true;}
            if(freeze)return;
            // Always pass through a depth-facing intermediate pose. Position
            // follows the current attachment exactly, only yaw is smoothed.
            Yaw+=(target-Yaw)*(1-(float)Math.Exp(-TailMotion.Safe(dt,0,0,.05f)/Math.Max(.04f,response)));
        }
    }

    internal static class RabbitGeometry
    {
        internal const int Samples=49;
        internal static TailPoint Sample(TailPoint[] p,float t)
        {
            // Quadratic corner rounding stays inside the control polygon.
            float u=Math.Max(0,Math.Min(1,t))*p.Length;int i=Math.Min(p.Length-1,(int)u);float f=u-i;
            TailPoint a=i==0?p[0]:TailPoint.Scale(TailPoint.Add(p[i-1],p[i]),.5f);
            TailPoint b=p[i],c=i+1==p.Length?b:TailPoint.Scale(TailPoint.Add(p[i],p[i+1]),.5f);
            return Bezier(a,b,c,f);
        }
        private static TailPoint Bezier(TailPoint a,TailPoint b,TailPoint c,float t)
        {float u=1-t;return TailPoint.Add(TailPoint.Add(TailPoint.Scale(a,u*u),TailPoint.Scale(b,2*u*t)),TailPoint.Scale(c,t*t));}
        internal static float Radius(float t,float width)
        {
            // Cartoon rabbit ear: a narrow stem expands into a broad upper
            // lobe, then ends in a rounded cap rather than a uniform capsule.
            if(t<.66f)
            {
                float u=Math.Max(0,t)/.66f;
                return width*.5f*(.34f+.66f*u*u*(3-2*u));
            }
            float cap=Math.Max(0,(t-.66f)/.34f);
            return width*.5f*(float)Math.Sqrt(Math.Max(0,1-cap*cap));
        }
    }
}

using System;

namespace StickFight.WoofTail
{
    // Query-only adapter. The solver owns no native physics objects.
    internal interface ITailEnvironment
    {
        bool Nearby { get; }
        bool Project(ref TailPoint point, float radius);
        TailPoint Move(TailPoint from, TailPoint target, float radius, bool slide);
    }

    internal interface ITailWorkBudget
    {
        bool Exhausted { get; }
    }

    internal sealed class TailAvoidance
    {
        private const int Controls = 12;
        private readonly TailPoint[] desired = new TailPoint[Controls], solved = new TailPoint[Controls];
        private readonly TailPoint[] previous = new TailPoint[Controls], offsets = new TailPoint[Controls];
        private readonly TailPoint[] slideHints = new TailPoint[Controls];
        private readonly float[] radii = new float[Controls];
        private readonly bool[] contact = new bool[Controls];
        private readonly TailPoint[] smooth = new TailPoint[TailMotion.Count];
        private readonly TailPoint[] freeShape = new TailPoint[TailMotion.Count], renderOffsets = new TailPoint[TailMotion.Count];
        private readonly TailPoint[] curveScratch = new TailPoint[TailMotion.Count];
        private readonly float[] curveArc = new float[TailMotion.Count];
        private static readonly float[] CurveWeights = MakeWeights();
        private TailPoint lockedNormal, lockedTangent;
        private bool directionLocked, renderActive;
        private float noContactTime;
        private bool ready;
        private TailPoint lastRoot;
        private float lastLength, planeBlend;
        private readonly TailPoint[] felineDisplay = new TailPoint[TailMotion.Count];
        private readonly TailPoint[] felineTarget = new TailPoint[TailMotion.Count];
        private readonly TailPoint[] felineCandidate = new TailPoint[TailMotion.Count];
        private readonly TailPoint[] felineArcPoints = new TailPoint[TailMotion.Count * 3];
        private readonly float[] felineArcDistances = new float[TailMotion.Count * 3];
        private bool felineHistory, felineLag;
        private readonly TailPoint[] budgetPose=new TailPoint[TailMotion.Count];
        private bool hasBudgetPose;
        private float budgetLength;
        private ITailWorkBudget workBudget;
        private bool HasWork {get{return workBudget==null||!workBudget.Exhausted;}}
        private static int Index(int i) { return i * (TailMotion.Count - 1) / (Controls - 1); }
        private static TailPoint Lerp(TailPoint a, TailPoint b, float t)
        { return TailPoint.Add(a, TailPoint.Scale(TailPoint.Sub(b, a), t)); }
        internal void Reset() { ready = false; felineHistory = felineLag = hasBudgetPose = false; }
        private bool Bounded(TailPoint[] points, float length)
        {
            float total = 0;
            for (int i = 1; i < points.Length; i++)
            {
                float span = TailPoint.Distance(points[i - 1], points[i]);
                // Contact can compress a tail, but cannot create an arbitrarily
                // long segment when a new map projects a node out of a solid.
                if (float.IsNaN(span) || float.IsInfinity(span) || span > length * .12f) return false;
                total += span;
            }
            return total <= length * 1.45f;
        }
        private static TailPoint Planar(TailPoint p) { p.Depth = 0; return p; }
        private static float Size(TailPoint p) { return TailPoint.Distance(p, new TailPoint()); }
        private static TailPoint Unit(TailPoint p)
        { float n = Size(p); return n < .00001f ? new TailPoint(0, -1) : TailPoint.Scale(p, 1 / n); }
        private static float[] MakeWeights()
        {
            float[] values = new float[25];
            for (int i = -12; i <= 12; i++) values[i + 12] = (float)Math.Exp(-i * i / 32f);
            return values;
        }
        private void ResampleContact(TailPoint[] points)
        {
            Array.Copy(points, curveScratch, points.Length);
            curveArc[0] = 0;
            for (int i = 1; i < points.Length; i++) curveArc[i] = curveArc[i - 1] + TailPoint.Distance(points[i], points[i - 1]);
            float total = curveArc[points.Length - 1];
            if (total < .0001f) return;
            int segment = 1;
            for (int i = 1; i < points.Length - 1; i++)
            {
                float distance = total * i / (points.Length - 1);
                while (segment < points.Length - 1 && curveArc[segment] < distance) segment++;
                float t = (distance - curveArc[segment - 1]) / Math.Max(.000001f, curveArc[segment] - curveArc[segment - 1]);
                points[i] = Lerp(curveScratch[segment - 1], curveScratch[segment], t);
            }
        }
        private void RoundContact(TailRibbon ribbon, ITailEnvironment world)
        {
            if(!HasWork)return;
            // Contact projection happens after the free ribbon was sampled.
            // Redistribute by the NEW arc and round across a finite bend length,
            // not just the two neighbours of a nearly collapsed section.
            // Preserve a comparable physical bend radius when a shorter cat
            // tail uses the same thickness and the same number of samples.
            float radiusScale=Math.Max(1f,1.35f/Math.Max(.25f,lastLength));
            int passes=ribbon.Feline?Math.Min(5,(int)Math.Ceiling(2*radiusScale*radiusScale-.0001f)):2;
            for (int pass = 0; pass < passes&&HasWork; pass++)
            {
                ResampleContact(ribbon.Centers);
                Array.Copy(ribbon.Centers, curveScratch, TailMotion.Count);
                for (int i = 1; i < TailMotion.Count - 1; i++)
                {
                    TailPoint sum = new TailPoint(); float weights = 0;
                    for (int j = -12; j <= 12; j++)
                    {
                        int sample = Math.Max(0, Math.Min(TailMotion.Count - 1, i + j));
                        float w = CurveWeights[j + 12];
                        sum = TailPoint.Add(sum, TailPoint.Scale(curveScratch[sample], w)); weights += w;
                    }
                    ribbon.Centers[i] = TailPoint.Scale(sum, 1 / weights);
                }
                ResampleContact(ribbon.Centers);
                for (int i = 1; i < TailMotion.Count; i++)
                {
                    TailPoint p = ribbon.Centers[i];
                    world.Project(ref p, ribbon.ContactRadii[i] + .004f);
                    p = world.Move(ribbon.Centers[i - 1], p, .003f, false);
                    world.Project(ref p, ribbon.ContactRadii[i] + .004f);
                    ribbon.Centers[i] = p;
                }
            }
            if(ribbon.Feline)ConserveFelineArc(ribbon,world,lastLength);
        }

        private void ConserveFelineArc(TailRibbon ribbon,ITailEnvironment world,float length)
        {
            if(!HasWork)return;
            // Fairing is allowed to bend a cat tail, not erase its arc length.
            // Continue the clear corridor at the tip, then redistribute samples;
            // never scale the whole curve through a wall to make it longer.
            int count=TailMotion.Count;
            Array.Copy(ribbon.Centers,felineArcPoints,count);
            felineArcDistances[0]=0;
            for(int i=1;i<count;i++)
                felineArcDistances[i]=felineArcDistances[i-1]+Size(TailPoint.Sub(felineArcPoints[i],felineArcPoints[i-1]));
            float wanted=length;
            float step=length/(TailMotion.Count-1);
            TailPoint direction=Unit(Planar(TailPoint.Sub(felineArcPoints[count-1],felineArcPoints[count-2])));
            float radius=0;
            for(int i=0;i<TailMotion.Count;i++)radius=Math.Max(radius,ribbon.ContactRadii[i]);
            radius+=.004f;
            while(count<felineArcPoints.Length && felineArcDistances[count-1]<wanted&&HasWork)
            {
                TailPoint start=felineArcPoints[count-1];
                TailPoint probe=TailPoint.Add(start,TailPoint.Scale(direction,Math.Max(step,radius*4)));
                if(world.Project(ref probe,radius))
                {
                    TailPoint projected=Planar(TailPoint.Sub(probe,start));
                    if(Size(projected)>.001f)direction=Unit(projected);
                }
                TailPoint goal=TailPoint.Add(start,TailPoint.Scale(direction,step));
                TailPoint point=world.Move(start,goal,radius,true);
                if(Size(Planar(TailPoint.Sub(point,start)))<step*.5f)
                {
                    TailPoint normal=Unit(Planar(TailPoint.Sub(point,goal)));
                    TailPoint tangent=new TailPoint(-normal.Y,normal.X);
                    TailPoint hint=directionLocked?lockedTangent:direction;
                    if(TailPoint.Dot(tangent,hint)<0)tangent=TailPoint.Scale(tangent,-1);
                    point=world.Move(start,TailPoint.Add(start,TailPoint.Scale(tangent,step)),radius,true);
                }
                float distance=Size(TailPoint.Sub(point,start));
                if(distance<step*.05f || distance>step*3)break;
                float remain=wanted-felineArcDistances[count-1];
                if(distance>remain){point=Lerp(start,point,remain/distance);distance=remain;}
                direction=Unit(Planar(TailPoint.Sub(point,start)));
                felineArcPoints[count]=point;
                felineArcDistances[count]=felineArcDistances[count-1]+distance;
                count++;
            }
            float total=Math.Min(wanted,felineArcDistances[count-1]);int segment=1;
            for(int i=1;i<TailMotion.Count;i++)
            {
                float distance=total*i/(TailMotion.Count-1);
                while(segment<count-1 && felineArcDistances[segment]<distance)segment++;
                float t=(distance-felineArcDistances[segment-1])/Math.Max(.000001f,felineArcDistances[segment]-felineArcDistances[segment-1]);
                ribbon.Centers[i]=Lerp(felineArcPoints[segment-1],felineArcPoints[segment],t);
            }
        }

        private void Unfold(ITailEnvironment world)
        {
            // Reconstruct from the free curve, not last frame's clipped nodes.
            // Otherwise threshold crossings alternate between two compressed
            // solutions even with a completely stationary character and wall.
            bool following = false;
            for (int i = 1; i < Controls; i++)
            {
                float span = TailPoint.Distance(desired[i], desired[i - 1]);
                TailPoint start = solved[i - 1];
                TailPoint natural = Unit(Planar(TailPoint.Sub(desired[i], desired[i - 1])));
                TailPoint hint = Size(slideHints[i]) > .1f ? slideHints[i] : natural;
                if (following && i > 1)
                    hint = Unit(Planar(TailPoint.Sub(solved[i - 1], solved[i - 2])));
                TailPoint direction = following ? Unit(Lerp(hint, natural, .12f)) : natural;
                float radius = Math.Max(radii[i - 1], radii[i]);
                TailPoint goal = TailPoint.Add(start, TailPoint.Scale(direction, span));
                TailPoint best = world.Move(start, goal, radius, true);
                if (Size(Planar(TailPoint.Sub(best, goal))) > .001f) following = true;
                float travel = Size(Planar(TailPoint.Sub(best, start)));
                if (travel < span * .90f)
                {
                    TailPoint normal = Unit(Planar(TailPoint.Sub(best, goal)));
                    TailPoint tangent = new TailPoint(-normal.Y, normal.X);
                    float bestScore = -100;
                    bool sameSurface = directionLocked && TailPoint.Dot(normal, lockedNormal) > .55f;
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        TailPoint along = TailPoint.Scale(tangent, sign);
                        // A contact episode has one orientation, shared by all
                        // nodes on this face. Never flip it just because a new
                        // node becomes the first hit or one route is shorter.
                        if (sameSurface && TailPoint.Dot(along, lockedTangent) < 0) continue;
                        TailPoint candidate = world.Move(start, TailPoint.Add(start, TailPoint.Scale(along, span)), radius, true);
                        TailPoint actual = Planar(TailPoint.Sub(candidate, start));
                        float score = Math.Min(1, Size(actual) / Math.Max(.00001f, span)) * 3
                            + TailPoint.Dot(Unit(actual), hint) * .8f + TailPoint.Dot(Unit(actual), natural) * .15f;
                        score -= along.Y * .015f;
                        if (score > bestScore) { best = candidate; bestScore = score; }
                    }
                    if (!directionLocked)
                    {
                        TailPoint chosen = Planar(TailPoint.Sub(best, start));
                        lockedNormal = normal;
                        lockedTangent = TailPoint.Dot(chosen, tangent) >= 0 ? tangent : TailPoint.Scale(tangent, -1);
                        directionLocked = true;
                    }
                    following = true;
                }
                TailPoint delta = Planar(TailPoint.Sub(best, start));
                if (Size(delta) > span * 1.08f)
                {
                    best = TailPoint.Add(start, TailPoint.Scale(Unit(delta), span));
                    world.Project(ref best, radius);
                }
                solved[i] = best;
                if (Size(delta) > span * .3f) slideHints[i] = Unit(delta);
            }
        }
        private void UnfoldFelineContact(TailRibbon ribbon, ITailEnvironment world, float length)
        {
            if(!HasWork)return;
            // A tucked, rounded tail has a thick endpoint (the canine endpoint
            // is zero-width). Blending its old free shape into floor contact can
            // briefly reverse or stack the last samples. Continue the contact
            // corridor instead of allowing a tiny loop that forces zero width.
            float span = length / (TailMotion.Count - 1);
            bool repairing = false;
            for (int i = 2; i < TailMotion.Count; i++)
            {
                TailPoint previousPoint = ribbon.Centers[i - 1];
                TailPoint incoming = Unit(Planar(TailPoint.Sub(previousPoint, ribbon.Centers[i - 2])));
                TailPoint delta = Planar(TailPoint.Sub(ribbon.Centers[i], previousPoint));
                TailPoint natural = Unit(delta);
                float turn = (float)Math.Sqrt(Math.Max(0, (1 - Math.Min(1, TailPoint.Dot(incoming, natural))) * .5f));
                float curvatureRadius = .45f * Math.Min(Size(delta), Size(Planar(TailPoint.Sub(previousPoint, ribbon.Centers[i - 2])))) / Math.Max(.0001f, turn);
                if (Size(delta) < span * .8f || curvatureRadius < ribbon.ContactRadii[i - 1] * .9f) repairing = true;
                if (!repairing) continue;
                TailPoint direction = TailPoint.Dot(incoming, natural) > 0 ? Unit(Lerp(incoming, natural, .18f)) : incoming;
                float radius = Math.Max(ribbon.ContactRadii[i - 1], ribbon.ContactRadii[i]) + .004f;
                TailPoint p = world.Move(previousPoint, TailPoint.Add(previousPoint, TailPoint.Scale(direction, span)), radius, true);
                if (Size(Planar(TailPoint.Sub(p, previousPoint))) < span * .65f && directionLocked)
                    p = world.Move(previousPoint, TailPoint.Add(previousPoint, TailPoint.Scale(lockedTangent, span)), radius, true);
                world.Project(ref p, radius);
                p.Depth = ribbon.Centers[i].Depth;
                ribbon.Centers[i] = p;
            }
            if (repairing) RoundContact(ribbon, world);
        }
        private void RememberFeline(TailRibbon ribbon)
        {
            Array.Copy(ribbon.Centers,felineDisplay,TailMotion.Count);
            felineHistory=true;
        }
        private TailPoint FelineOrigin(int index,TailPoint shift)
        {
            // The attachment follows the player immediately, while distal
            // contact points retain world-space inertia. Translating all of
            // them down with the torso crushed the whole tail into the floor.
            float rootWeight=1f-(float)index/(TailMotion.Count-1);
            return TailPoint.Add(felineDisplay[index],TailPoint.Scale(shift,rootWeight*rootWeight));
        }
        private static float WrapAngle(float angle)
        { angle%=(float)(2*Math.PI);if(angle>Math.PI)angle-=(float)(2*Math.PI);if(angle<-Math.PI)angle+=(float)(2*Math.PI);return angle; }
        private bool FelineCrease(TailRibbon ribbon, float margin)
        {
            float total=0;
            for(int i=1;i<TailMotion.Count;i++)total+=Size(TailPoint.Sub(ribbon.Centers[i],ribbon.Centers[i-1]));
            if(total<lastLength*(margin>1.5f?.94f:.86f))return true;
            for(int i=2;i<TailMotion.Count;i++)
            {
                TailPoint a=Planar(TailPoint.Sub(ribbon.Centers[i-1],ribbon.Centers[i-2]));
                TailPoint b=Planar(TailPoint.Sub(ribbon.Centers[i],ribbon.Centers[i-1]));
                float la=Size(a),lb=Size(b);
                float turn=(float)Math.Sqrt(Math.Max(0,(1-TailPoint.Dot(a,b)/Math.Max(.0000001f,la*lb))*.5f));
                if(Math.Min(la,lb)<Math.Min(.006f,ribbon.ContactRadii[i-1]*.12f)
                    || .45f*Math.Min(la,lb)<turn*ribbon.ContactRadii[i-1]*margin)return true;
            }
            return false;
        }
        private void StabilizeFeline(TailRibbon ribbon,ITailEnvironment world,bool nearby,float length,float dt)
        {
            if(!HasWork)return;
            if(!felineHistory){RememberFeline(ribbon);felineLag=false;return;}
            Array.Copy(ribbon.Centers,felineTarget,TailMotion.Count);
            float blend=1f-(float)Math.Exp(-7f*dt);
            felineLag=false;
            float previousChange=0;
            for(int i=1;i<TailMotion.Count;i++)
            {
                TailPoint old=TailPoint.Sub(felineDisplay[i],felineDisplay[i-1]);
                TailPoint goal=TailPoint.Sub(felineTarget[i],felineTarget[i-1]);
                float oldSpan=Size(old),goalSpan=Size(goal);
                float angle=(float)Math.Atan2(old.Y,old.X);
                float change=WrapAngle((float)Math.Atan2(goal.Y,goal.X)-angle);
                // A floor reversal travels through the space ABOVE the contact
                // face, not through the floor followed by a projection snap.
                if(directionLocked && Math.Abs(change)>Math.PI*.5f)
                {
                    float middle=angle+change*.5f;
                    if((float)Math.Cos(middle)*lockedNormal.X+(float)Math.Sin(middle)*lockedNormal.Y<0)
                        change += change>0 ? -(float)(2*Math.PI):(float)(2*Math.PI);
                }
                // Share one winding along the whole chain. Independent shortest
                // arcs can rotate adjacent segments in opposite directions.
                if(i>1)change=previousChange+WrapAngle(change-previousChange);
                previousChange=change;
                float maxAngle=2.8f*dt;
                angle+=Math.Max(-maxAngle,Math.Min(maxAngle,change*blend));
                float span=Math.Max(length/(TailMotion.Count-1)*.8f,
                    Math.Min(length/(TailMotion.Count-1)*1.1f,oldSpan+(goalSpan-oldSpan)*blend));
                float oldDepth=old.Depth/Math.Max(.00001f,oldSpan),goalDepth=goal.Depth/Math.Max(.00001f,goalSpan);
                float depth=Math.Max(-.97f,Math.Min(.97f,oldDepth+(goalDepth-oldDepth)*blend));
                float planar=(float)Math.Sqrt(1-depth*depth);
                if(nearby && i>2)
                {
                    // Start bending before reaching a surface. Projecting only
                    // the next tiny segment leaves no room for the bend radius
                    // and stacks samples directly on the floor.
                    float lookAhead=Math.Max(span*3,ribbon.ContactRadii[i]*4f);
                    TailPoint start=ribbon.Centers[i-1];
                    TailPoint probe=TailPoint.Add(start,new TailPoint((float)Math.Cos(angle)*lookAhead,(float)Math.Sin(angle)*lookAhead));
                    if(world.Project(ref probe,ribbon.ContactRadii[i]+.004f))
                    {
                        TailPoint projectedDirection=Planar(TailPoint.Sub(probe,start));
                        if(Size(projectedDirection)>.001f)
                            angle=(float)Math.Atan2(projectedDirection.Y,projectedDirection.X);
                    }
                }
                if(i>2)
                {
                    TailPoint incoming=TailPoint.Sub(ribbon.Centers[i-1],ribbon.Centers[i-2]);
                    float incomingAngle=(float)Math.Atan2(incoming.Y,incoming.X);
                    float maxBend=Math.Min(.24f*Math.Min(1f,length/1.35f),span*planar/Math.Max(.01f,ribbon.ContactRadii[i-1])* .7f);
                    angle=incomingAngle+Math.Max(-maxBend,Math.Min(maxBend,WrapAngle(angle-incomingAngle)));
                }
                TailPoint direction=new TailPoint((float)Math.Cos(angle)*planar,(float)Math.Sin(angle)*planar,depth);
                TailPoint point=TailPoint.Add(ribbon.Centers[i-1],TailPoint.Scale(direction,span));
                if(nearby)
                {
                    float radius=ribbon.ContactRadii[i]+.004f;
                    point=world.Move(ribbon.Centers[i-1],point,radius,true);
                    world.Project(ref point,radius);
                }
                ribbon.Centers[i]=point;
                if(TailPoint.Distance(point,felineTarget[i])>.001f)felineLag=true;
            }
            if(nearby)
            {
                if(FelineCrease(ribbon,2f))
                {
                    RoundContact(ribbon,world);
                    UnfoldFelineContact(ribbon,world,length);
                }
                // Fairing contact must share the same final displacement budget.
                // All nodes use one blend so a corrected tip cannot leap ahead
                // of an otherwise unchanged segment and crease the ribbon.
                TailPoint shift=TailPoint.Sub(ribbon.Centers[0],felineDisplay[0]);
                float movement=0;
                for(int i=1;i<TailMotion.Count;i++)
                    movement=Math.Max(movement,TailPoint.Distance(ribbon.Centers[i],FelineOrigin(i,shift)));
                float mix=Math.Min(1,length*2.8f*dt/Math.Max(.00001f,movement));
                Array.Copy(ribbon.Centers,felineCandidate,TailMotion.Count);
                for(int attempt=0;attempt<9&&HasWork;attempt++)
                {
                    if(attempt==8)mix=0;
                    for(int i=1;i<TailMotion.Count;i++)
                    {
                        float radius=ribbon.ContactRadii[i]+.004f;
                        TailPoint from=FelineOrigin(i,shift);
                        TailPoint p=world.Move(from,Lerp(from,felineCandidate[i],mix),radius,true);
                        p=world.Move(ribbon.Centers[i-1],p,.003f,false);
                        world.Project(ref p,radius);
                        ribbon.Centers[i]=p;
                    }
                    if(!FelineCrease(ribbon,1.2f))break;
                    mix*=.5f;
                }
                if(mix==0)
                {
                    // If the direct morph pinches, relax the existing bend to
                    // make room before trying again. Holding it unchanged would
                    // lock a hanging tail against the floor indefinitely.
                    RoundContact(ribbon,world);
                    float relaxation=0;
                    for(int i=1;i<TailMotion.Count;i++)
                        relaxation=Math.Max(relaxation,TailPoint.Distance(ribbon.Centers[i],FelineOrigin(i,shift)));
                    float ease=Math.Min(1,length*1.4f*dt/Math.Max(.00001f,relaxation));
                    for(int i=1;i<TailMotion.Count;i++)
                    {
                        float radius=ribbon.ContactRadii[i]+.004f;
                        TailPoint from=FelineOrigin(i,shift);
                        TailPoint p=world.Move(from,Lerp(from,ribbon.Centers[i],ease),radius,true);
                        p=world.Move(ribbon.Centers[i-1],p,.003f,false);
                        world.Project(ref p,radius);
                        ribbon.Centers[i]=p;
                    }
                }
                if(mix<1)felineLag=true;
                if(FelineCrease(ribbon,2.2f*Math.Min(1.5f,Math.Max(1f,1.35f/length))))
                {
                    // Lowering the attachment can put the transported history
                    // inside the floor. Blending back toward that invalid curve
                    // would reintroduce its crushed segments after every repair.
                    Array.Copy(ribbon.Centers,felineCandidate,TailMotion.Count);
                    RoundContact(ribbon,world);
                    float repairDistance=0;
                    for(int i=1;i<TailMotion.Count;i++)
                        repairDistance=Math.Max(repairDistance,Size(TailPoint.Sub(ribbon.Centers[i],felineCandidate[i])));
                    float repairBlend=Math.Min(1,length*1.5f*dt/Math.Max(.00001f,repairDistance));
                    for(int i=1;i<TailMotion.Count;i++)
                    {
                        float radius=ribbon.ContactRadii[i]+.004f;
                        TailPoint p=world.Move(felineCandidate[i],Lerp(felineCandidate[i],ribbon.Centers[i],repairBlend),radius,true);
                        p=world.Move(ribbon.Centers[i-1],p,.003f,false);
                        world.Project(ref p,radius);
                        ribbon.Centers[i]=p;
                    }
                    felineLag=true;
                }
            }
            if(!Bounded(ribbon.Centers,length))
            {
                // A moving obstacle may make the intermediate arc impossible.
                // Use the already validated destination, never a long escape
                // segment produced by projecting an old point out of a solid.
                Array.Copy(felineTarget,ribbon.Centers,TailMotion.Count);
                felineLag=false;
            }
            // Cat tails have a fixed arc length, including during contact and
            // temporal interpolation. Distribute bending instead of storing a
            // compressed curve and waiting for it to grow back on later frames.
            ConserveFelineArc(ribbon,world,length);
            RememberFeline(ribbon);
        }
        internal bool Apply(TailRibbon ribbon, ITailEnvironment world, float length, float deltaTime)
        {
            ITailWorkBudget budget=world as ITailWorkBudget;
            workBudget=budget;
            bool hadBudgetPose=hasBudgetPose;
            bool changed=false;
            if(HasWork)changed=ApplyCore(ribbon,world,length,deltaTime);
            else Array.Copy(ribbon.Centers,freeShape,TailMotion.Count);
            if(budget!=null&&budget.Exhausted)
            {
                // Never show a half-solved tail. Keep its complete previous
                // arc, following the root, until contact work fits again.
                TailPoint shift=TailPoint.Sub(ribbon.Centers[0],budgetPose[0]);
                if(hadBudgetPose&&Math.Abs(length-budgetLength)<.001f&&Size(shift)<length*3)
                    for(int i=0;i<TailMotion.Count;i++)ribbon.Centers[i]=TailPoint.Add(budgetPose[i],shift);
                else Array.Copy(freeShape,ribbon.Centers,TailMotion.Count);
                ready=false;felineHistory=felineLag=false;
                changed=true;
            }
            Array.Copy(ribbon.Centers,budgetPose,TailMotion.Count);
            budgetLength=length;hasBudgetPose=true;
            return changed;
        }
        private bool ApplyCore(TailRibbon ribbon, ITailEnvironment world, float length, float deltaTime)
        {
            float dt = TailMotion.Safe(deltaTime, 0, 0, .05f);
            TailPoint root = ribbon.Centers[0];
            if (!ready || Math.Abs(length - lastLength) > .001f || TailPoint.Distance(root, lastRoot) > length * 3)
            {
                for (int i = 0; i < Controls; i++) { offsets[i] = slideHints[i] = new TailPoint(); previous[i] = ribbon.Centers[Index(i)]; }
                for (int i = 0; i < TailMotion.Count; i++) renderOffsets[i] = new TailPoint();
                planeBlend = noContactTime = 0; directionLocked = renderActive = false;
                felineHistory=felineLag=false;
                ready = true;
            }
            Array.Copy(ribbon.Centers, freeShape, TailMotion.Count);
            lastRoot = root; lastLength = length;
            bool nearby = world.Nearby;
            float release = (float)Math.Exp(-9f * dt);
            for (int i = 0; i < Controls; i++)
            {
                desired[i] = ribbon.Centers[Index(i)];
                radii[i] = .006f;
                // Cover the largest width across both adjoining spans.
                for (int j = Index(Math.Max(0, i - 1)); j <= Index(Math.Min(Controls - 1, i + 1)); j++)
                    radii[i] = Math.Max(radii[i], ribbon.ContactRadii[j] + .006f);
                solved[i] = TailPoint.Add(desired[i], TailPoint.Scale(offsets[i], release));
                contact[i] = false;
                if (i > 0 && nearby)
                {
                    solved[i] = world.Move(previous[i], solved[i], radii[i], true);
                    contact[i] = world.Project(ref solved[i], radii[i]);
                }
            }
            solved[0] = root;
            if (nearby)
            {
                // Forward constraints permit compression but never pull on the
                // player. A second pass settles corners and moving platforms.
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 1; i < Controls; i++)
                    {
                        float max = TailPoint.Distance(desired[i], desired[i - 1]) * 1.05f;
                        float distance = TailPoint.Distance(solved[i], solved[i - 1]);
                        if (distance > max && distance > .00001f)
                            solved[i] = Lerp(solved[i - 1], solved[i], max / distance);
                        float spanRadius = Math.Max(radii[i - 1], radii[i]);
                        // Both endpoints must clear the swept radius. Sweeping
                        // toward a lower-radius endpoint resting on the floor
                        // would stop at distance zero and bunch the tail up.
                        world.Project(ref solved[i], spanRadius);
                        solved[i] = world.Move(solved[i - 1], solved[i], spanRadius, false);
                    }
            }
            bool pressing = false;
            if (nearby)
                for (int i = 1; i < Controls && !pressing; i++)
                {
                    // Test the free shape, not stored correction offsets. Old
                    // offsets must not latch planar contact after leaving a wall.
                    TailPoint probe = world.Move(desired[i - 1], desired[i], Math.Max(radii[i - 1], radii[i]), false);
                    pressing = Size(Planar(TailPoint.Sub(probe, desired[i]))) > .002f;
                }
            if (pressing) noContactTime = 0;
            else noContactTime += dt;
            if (noContactTime > .3f)
            {
                directionLocked = false;
                for (int i = 0; i < Controls; i++) slideHints[i] = new TailPoint();
            }
            if (nearby && pressing) Unfold(world);
            float planeTarget = nearby && pressing ? 1f : 0f;
            planeBlend += (planeTarget - planeBlend) * (1f - (float)Math.Exp(-14f * dt));
            bool shapeChanged = planeBlend > .0001f;
            for (int i = 0; i < Controls; i++)
            {
                // Depth is decorative: environment queries operate in the same
                // Y/Z plane as native body lines, without side-stepping a wall.
                solved[i].Depth = desired[i].Depth + (root.Depth - desired[i].Depth) * planeBlend;
                offsets[i] = TailPoint.Sub(solved[i], desired[i]);
                if (TailPoint.Distance(offsets[i], new TailPoint()) < .00005f) offsets[i] = new TailPoint();
                contact[i] |= TailPoint.Distance(offsets[i], new TailPoint()) > .0001f;
                shapeChanged |= contact[i]; previous[i] = solved[i];
            }
            if (!shapeChanged && !renderActive && !(ribbon.Feline && felineLag))
            {if(ribbon.Feline)RememberFeline(ribbon);return false;}
            for (int i = 1; i < Controls; i++)
            {
                int first = Index(i - 1), last = Index(i);
                for (int j = first + 1; j <= last; j++)
                {
                    float t = (float)(j - first) / (last - first);
                    TailPoint source = ribbon.Centers[j];
                    TailPoint correction = Lerp(offsets[i - 1], offsets[i], t);
                    TailPoint p = TailPoint.Add(source, correction);
                    // A contacted span uses its swept straight corridor. A free
                    // span retains all 48 samples of the original smooth curve.
                    if (nearby && (contact[i - 1] || contact[i])) p = Lerp(solved[i - 1], solved[i], t);
                    p.Depth = source.Depth + (root.Depth - source.Depth) * planeBlend;
                    ribbon.Centers[j] = p;
                }
            }
            // Round the junction between free and contacted spans. This filter
            // is followed by another projection (not the other way around).
            for (int pass = 0; pass < 6; pass++)
            {
                for (int j = 1; j < TailMotion.Count - 1; j++)
                    smooth[j] = TailPoint.Add(TailPoint.Scale(ribbon.Centers[j], .5f),
                        TailPoint.Scale(TailPoint.Add(ribbon.Centers[j - 1], ribbon.Centers[j + 1]), .25f));
                for (int j = 1; j < TailMotion.Count - 1; j++) ribbon.Centers[j] = smooth[j];
            }
            // Fold toward the solved shape over time, rather than replacing
            // the entire tail on the first contact frame. Limit only the visual
            // deformation; normal collision correction still prevents overlap.
            float response = 1f - (float)Math.Exp(-8f * dt);
            float maxStep = length * 1.8f * dt;
            for (int j = 1; j < TailMotion.Count; j++)
            {
                TailPoint targetOffset = shapeChanged ? TailPoint.Sub(ribbon.Centers[j], freeShape[j]) : new TailPoint();
                TailPoint step = TailPoint.Scale(TailPoint.Sub(targetOffset, renderOffsets[j]), response);
                float distance = Size(step);
                if (distance > maxStep && distance > .000001f) step = TailPoint.Scale(step, maxStep / distance);
                step.Depth = (targetOffset.Depth - renderOffsets[j].Depth) * (1f - (float)Math.Exp(-12f * dt));
                ribbon.Centers[j] = TailPoint.Add(freeShape[j], TailPoint.Add(renderOffsets[j], step));
            }
            if (nearby)
                for (int j = 1; j < TailMotion.Count; j++)
                {
                    TailPoint p = ribbon.Centers[j];
                    world.Project(ref p, ribbon.ContactRadii[j] + .004f);
                    // Dense guard after smoothing: preserve thin-wall separation
                    // even when smoothing spans adjacent obstacle faces.
                    p = world.Move(ribbon.Centers[j - 1], p, .003f, false);
                    world.Project(ref p, ribbon.ContactRadii[j] + .004f);
                    ribbon.Centers[j] = p;
                }
            renderActive = false;
            for (int j = 1; j < TailMotion.Count; j++)
            {
                renderOffsets[j] = TailPoint.Sub(ribbon.Centers[j], freeShape[j]);
                if (Size(renderOffsets[j]) < .00005f) renderOffsets[j] = new TailPoint();
                else renderActive = true;
            }
            // Do not feed the spatial fairing back into the temporal solver:
            // repeated smoothing of last frame's rounded curve would shorten it.
            if (nearby && (pressing || planeBlend > .01f)) RoundContact(ribbon, world);
            if (ribbon.Feline && nearby && (pressing || planeBlend > .01f)) UnfoldFelineContact(ribbon, world, length);
            if (!Bounded(ribbon.Centers, length))
            {
                // The attachment is owned by the game and must never be moved.
                // If contact and attachment constraints are incompatible, draw
                // the bounded free curve for this frame and discard ALL contact
                // history; do not keep easing a bad correction after map unload.
                // The feline display history is separately bounded and must
                // survive a rejected intermediate solve, otherwise resetting it
                // would bypass the final continuity guard during an ordinary turn.
                Array.Copy(freeShape, ribbon.Centers, TailMotion.Count);
                if(!ribbon.Feline)Reset();
                else
                {
                    // Discard invalid contact corrections, but keep the valid
                    // displayed curve as the next interpolation origin.
                    for(int i=0;i<Controls;i++)offsets[i]=new TailPoint();
                    for(int i=0;i<TailMotion.Count;i++)renderOffsets[i]=new TailPoint();
                    renderActive=false;
                }
            }
            // Last geometric stage: no later unfold/resample may bypass the
            // angular rate limit. Save the actual displayed curve as history.
            if(ribbon.Feline)StabilizeFeline(ribbon,world,nearby,length,dt);
            return true;
        }
    }
}

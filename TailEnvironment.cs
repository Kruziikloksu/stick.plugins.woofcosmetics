using System;
using System.Diagnostics;
using UnityEngine;

namespace StickFight.WoofTail
{
    // Query-only, fixed storage. Contact caches expire on every Prepare so
    // moving platforms and map transitions never reuse stale shape results.
    internal sealed class TailEnvironment : ITailEnvironment, ITailWorkBudget
    {
        private const int MaxObstacles=32, CacheSize=512;
        private readonly Collider[] small=new Collider[64],large=new Collider[256];
        private readonly RaycastHit[] hits=new RaycastHit[32],manyHits=new RaycastHit[128];
        private readonly Collider[] obstacles=new Collider[MaxObstacles];
        private readonly Bounds[] bounds=new Bounds[MaxObstacles];
        private readonly float[] distances=new float[MaxObstacles];
        private readonly bool[] closestSupported=new bool[MaxObstacles];
        private readonly TailQueryBudget budget=new TailQueryBudget();
        private readonly Classification[] classifications=new Classification[CacheSize];
        private readonly Projection[] projections=new Projection[CacheSize];
        private readonly Movement[] movements=new Movement[CacheSize];
        private int count,epoch;
        private readonly int mask;
        private static readonly Vector3[] EscapeDirections={Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
        private struct Classification
        {internal Collider Collider;internal Transform Parent;internal int Until,Layer;internal bool Accepted;}
        private struct Projection
        {internal int Epoch;internal Vector3 From,To;internal float Radius;internal bool Changed;}
        private struct Movement
        {internal int Epoch;internal Vector3 From,Target,To;internal float Radius;internal bool Slide;}
        public bool Nearby {get{return count>0;}}
        public bool Exhausted {get{return budget.Exhausted;}}
        internal int QueryUnits {get{return budget.Used;}}
        internal int ObstacleCount {get{return count;}}
        internal TailEnvironment()
        {
            mask=Physics.DefaultRaycastLayers;
            foreach(string name in new string[]{"player1","player2","player3","player4","AI","ZOMBIE","ignoreCollision","ignoreCollisionTransition","IgnoreMap","UI","MENU"})
            {int layer=LayerMask.NameToLayer(name);if(layer>=0)mask&=~(1<<layer);}
        }
        private bool Begin(int cost){return budget.Begin(Time.frameCount,cost,Stopwatch.GetTimestamp());}
        private void End(){budget.End(Stopwatch.GetTimestamp());}
        private void ResetQueries()
        {
            for(int i=0;i<count;i++)obstacles[i]=null;
            count=0;budget.Reset();
            if(epoch==int.MaxValue){Array.Clear(projections,0,CacheSize);Array.Clear(movements,0,CacheSize);epoch=0;}
            epoch++;
        }
        internal void Clear(){ResetQueries();Array.Clear(classifications,0,CacheSize);}
        private bool Accept(Collider collider)
        {
            int slot=collider.GetInstanceID()&(CacheSize-1);
            Classification cached=classifications[slot];
            Transform parent=collider.transform.parent;int layer=collider.gameObject.layer;
            if(cached.Collider==collider&&cached.Parent==parent&&cached.Layer==layer&&Time.frameCount<cached.Until)return cached.Accepted;
            if(!Begin(6))return false;
            bool accepted=collider.GetComponentInParent<Controller>()==null&&
                collider.GetComponentInParent<Weapon>()==null&&collider.GetComponentInParent<WeaponPickUp>()==null&&
                collider.GetComponentInParent<ThrownWeapon>()==null&&collider.GetComponentInParent<ProjectileCollision>()==null&&
                collider.GetComponentInParent<BluntCollision>()==null;
            End();
            classifications[slot]=new Classification{Collider=collider,Parent=parent,Layer=layer,Until=Time.frameCount+15,Accepted=accepted};
            return accepted;
        }
        internal void Prepare(TailPoint root,float length,float width)
        {
            ResetQueries();Vector3 origin=World(root);
            if(!Begin(8))return;
            Collider[] found=small;
            int n=Physics.OverlapSphereNonAlloc(origin,length*1.7f+width,found,mask,QueryTriggerInteraction.Ignore);End();
            if(n==found.Length)
            {
                Array.Clear(small,0,small.Length);
                if(!Begin(8))return;
                found=large;n=Physics.OverlapSphereNonAlloc(origin,length*1.7f+width,found,mask,QueryTriggerInteraction.Ignore);End();
            }
            for(int i=0;i<n;i++)
            {
                Collider collider=found[i];found[i]=null;
                if(Exhausted)continue;
                if(collider==null||!collider.enabled||collider.isTrigger||!collider.gameObject.activeInHierarchy)continue;
                if(!Begin(1))continue;
                Bounds box=collider.bounds;End();
                if(box.min.x>0||box.max.x<0)continue;
                float distance=box.SqrDistance(origin);
                if(count==MaxObstacles&&distance>=distances[count-1])continue;
                if(!Accept(collider))continue;
                // Do not multiply every node query by hundreds of colliders.
                int insert=Math.Min(count,MaxObstacles-1);
                while(insert>0&&distance<distances[insert-1])
                {obstacles[insert]=obstacles[insert-1];bounds[insert]=bounds[insert-1];distances[insert]=distances[insert-1];closestSupported[insert]=closestSupported[insert-1];insert--;}
                obstacles[insert]=collider;bounds[insert]=box;distances[insert]=distance;count=Math.Min(count+1,MaxObstacles);
                MeshCollider mesh=collider as MeshCollider;
                closestSupported[insert]=collider is BoxCollider||collider is SphereCollider||collider is CapsuleCollider||(mesh!=null&&mesh.convex);
            }
        }
        private static Vector3 World(TailPoint p){return new Vector3(0,p.Y,p.X);}
        private static TailPoint Point(Vector3 p,float depth){return new TailPoint(p.z,p.y,depth);}
        private static Vector3 Planar(Vector3 v){v.x=0;return v;}
        private static bool Same(Vector3 a,Vector3 b){return a.y==b.y&&a.z==b.z;}
        private static int Hash(Vector3 p,float radius)
        {
            unchecked
            {
                uint h=(uint)((p.y.GetHashCode()*397)^p.z.GetHashCode()^radius.GetHashCode());
                h^=h>>16;h*=0x7feb352d;h^=h>>15;
                return (int)(h&(CacheSize-1));
            }
        }
        private bool Accepted(Collider collider)
        {for(int i=0;i<count;i++)if(obstacles[i]==collider)return true;return false;}
        private bool Potential(Vector3 from,Vector3 to,float radius)
        {
            Vector3 delta=to-from;float length=delta.magnitude;
            Ray ray=new Ray(from,length>.00001f?delta/length:Vector3.up);
            for(int i=0;i<count;i++)
            {
                Bounds box=bounds[i];box.Expand(radius*2);float distance;
                if(box.Contains(from)||box.Contains(to)||(box.IntersectRay(ray,out distance)&&distance<=length))return true;
            }
            return false;
        }
        private bool Sweep(Vector3 from,Vector3 to,float radius,out RaycastHit hit)
        {
            hit=new RaycastHit();if(Exhausted||!Potential(from,to,radius))return false;
            Vector3 delta=to-from;float length=delta.magnitude;if(length<.00001f)return false;
            if(!Begin(4))return false;
            RaycastHit[] buffer=hits;
            int n=Physics.SphereCastNonAlloc(from,radius,delta/length,buffer,length,mask,QueryTriggerInteraction.Ignore);End();
            if(n==buffer.Length)
            {
                if(!Begin(4))return false;
                buffer=manyHits;n=Physics.SphereCastNonAlloc(from,radius,delta/length,buffer,length,mask,QueryTriggerInteraction.Ignore);End();
            }
            float closest=float.MaxValue;bool found=false;
            for(int i=0;i<n;i++)
            {
                RaycastHit candidate=buffer[i];
                if(candidate.collider==null||!Accepted(candidate.collider)||candidate.distance>=closest)continue;
                Vector3 normal=Planar(candidate.normal);
                if(normal.sqrMagnitude<.0001f||Vector3.Dot(delta,normal)>=-.000001f)continue;
                hit=candidate;closest=candidate.distance;found=true;
            }
            return found;
        }
        public TailPoint Move(TailPoint from,TailPoint target,float radius,bool slide)
        {
            if(!Nearby||Exhausted)return target;
            Vector3 input=World(from),goal=World(target);
            int slot=(Hash(input,radius)^(Hash(goal,radius)*31)^(slide?123:0))&(CacheSize-1);
            Movement cached=movements[slot];
            if(cached.Epoch==epoch&&Same(cached.From,input)&&Same(cached.Target,goal)&&cached.Radius==radius&&cached.Slide==slide)return Point(cached.To,target.Depth);
            Project(ref from,radius);Vector3 start=World(from);
            for(int pass=0;pass<(slide?2:1)&&!Exhausted;pass++)
            {
                RaycastHit hit;if(!Sweep(start,goal,radius,out hit)){start=goal;break;}
                Vector3 delta=goal-start;
                Vector3 stopped=start+delta.normalized*Mathf.Max(0,hit.distance-.003f);
                if(!slide){start=stopped;break;}
                Vector3 normal=Planar(hit.normal).normalized,remaining=goal-stopped;
                remaining-=normal*Mathf.Min(0,Vector3.Dot(remaining,normal));start=stopped;goal=stopped+remaining;
            }
            TailPoint result=Point(start,target.Depth);Project(ref result,radius);
            if(!Exhausted)movements[slot]=new Movement{Epoch=epoch,From=input,Target=World(target),To=World(result),Radius=radius,Slide=slide};
            return result;
        }
        public bool Project(ref TailPoint point,float radius)
        {
            if(!Nearby||Exhausted)return false;
            Vector3 p=World(point),input=p;int slot=Hash(p,radius);Projection cached=projections[slot];
            if(cached.Epoch==epoch&&Same(cached.From,p)&&cached.Radius==radius){point=Point(cached.To,point.Depth);return cached.Changed;}
            bool changed=false;
            for(int pass=0;pass<2&&!Exhausted;pass++)
            {
                bool pushed=false;
                for(int i=0;i<count;i++)
                {
                    // Unity 5.6 ClosestPoint only supports primitives/convex
                    // meshes. Concave meshes still participate in Sweep; do not
                    // turn their bounding box into a fake solid or spam an
                    // unsupported native query when a node starts inside one.
                    Collider collider=obstacles[i];if(collider==null||!closestSupported[i])continue;
                    Bounds box=bounds[i];box.Expand(radius*2);if(!box.Contains(p))continue;
                    if(!Begin(1))break;
                    Vector3 closest=collider.ClosestPoint(p);End();
                    Vector3 delta=Planar(p-closest);float distance=delta.magnitude;
                    if(distance>=radius)continue;
                    if(distance>.00001f)p+=delta/distance*(radius-distance+.002f);
                    else{Vector3 exit;if(!FindExit(collider,bounds[i],p,radius,out exit))continue;p=exit;}
                    p.x=0;pushed=changed=true;
                }
                if(!pushed)break;
            }
            point=Point(p,point.Depth);
            if(!Exhausted)projections[slot]=new Projection{Epoch=epoch,From=input,To=p,Radius=radius,Changed=changed};
            return changed;
        }
        private bool FindExit(Collider collider,Bounds box,Vector3 p,float radius,out Vector3 exit)
        {
            exit=p;float best=float.MaxValue;float reach=box.size.magnitude+(p-box.center).magnitude+radius+1;
            foreach(Vector3 direction in EscapeDirections)
            {
                if(!Begin(1))return false;
                RaycastHit hit;bool found=collider.Raycast(new Ray(p+direction*reach,-direction),out hit,reach+.001f);End();
                if(!found)continue;
                Vector3 normal=Planar(hit.normal);if(normal.sqrMagnitude<.0001f)continue;
                Vector3 candidate=Planar(hit.point+normal.normalized*(radius+.002f));float distance=(candidate-p).sqrMagnitude;
                if(distance<best){best=distance;exit=candidate;}
            }
            return best<float.MaxValue;
        }
    }
}

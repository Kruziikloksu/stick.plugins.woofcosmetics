// Test double for query counting, not a substitute for Unity/PhysX timing.
using System;
namespace UnityEngine
{
    public struct Vector3
    {
        public float x,y,z;
        public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public static Vector3 up{get{return new Vector3(0,1,0);}}
        public static Vector3 down{get{return -up;}}
        public static Vector3 forward{get{return new Vector3(0,0,1);}}
        public static Vector3 back{get{return -forward;}}
        public float sqrMagnitude{get{return x*x+y*y+z*z;}}
        public float magnitude{get{return (float)Math.Sqrt(sqrMagnitude);}}
        public Vector3 normalized{get{return magnitude<1e-8f?new Vector3():this/magnitude;}}
        public static Vector3 operator +(Vector3 a,Vector3 b){return new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);}
        public static Vector3 operator -(Vector3 a,Vector3 b){return a+-b;}
        public static Vector3 operator -(Vector3 a){return new Vector3(-a.x,-a.y,-a.z);}
        public static Vector3 operator *(Vector3 a,float b){return new Vector3(a.x*b,a.y*b,a.z*b);}
        public static Vector3 operator /(Vector3 a,float b){return a*(1/b);}
        public static float Dot(Vector3 a,Vector3 b){return a.x*b.x+a.y*b.y+a.z*b.z;}
    }
    public struct Ray{public Vector3 origin,direction;public Ray(Vector3 p,Vector3 d){origin=p;direction=d;}}
    public struct Bounds
    {
        public Vector3 center,size;
        public Bounds(Vector3 c,Vector3 s){center=c;size=s;}
        public Vector3 min{get{return center-size*.5f;}}
        public Vector3 max{get{return center+size*.5f;}}
        public void Expand(float a){size+=new Vector3(a,a,a);}
        public bool Contains(Vector3 p){Vector3 a=min,b=max;return p.x>=a.x&&p.x<=b.x&&p.y>=a.y&&p.y<=b.y&&p.z>=a.z&&p.z<=b.z;}
        public Vector3 ClosestPoint(Vector3 p){Vector3 a=min,b=max;return new Vector3(Math.Max(a.x,Math.Min(b.x,p.x)),Math.Max(a.y,Math.Min(b.y,p.y)),Math.Max(a.z,Math.Min(b.z,p.z)));}
        public float SqrDistance(Vector3 p){return (p-ClosestPoint(p)).sqrMagnitude;}
        private static bool Slab(float o,float d,float lo,float hi,Vector3 axis,ref float near,ref float far,ref Vector3 normal)
        {
            if(Math.Abs(d)<1e-8f)return o>=lo&&o<=hi;
            float a=(lo-o)/d,b=(hi-o)/d;Vector3 n=-axis;
            if(a>b){float t=a;a=b;b=t;n=axis;}
            if(a>near){near=a;normal=n;}far=Math.Min(far,b);return far>=Math.Max(0,near);
        }
        public bool Hit(Ray ray,out float distance,out Vector3 normal)
        {
            float near=float.MinValue,far=float.MaxValue;normal=new Vector3();Vector3 a=min,b=max;
            bool ok=Slab(ray.origin.x,ray.direction.x,a.x,b.x,new Vector3(1,0,0),ref near,ref far,ref normal)&&
                Slab(ray.origin.y,ray.direction.y,a.y,b.y,Vector3.up,ref near,ref far,ref normal)&&
                Slab(ray.origin.z,ray.direction.z,a.z,b.z,Vector3.forward,ref near,ref far,ref normal);
            distance=Math.Max(0,near);return ok;
        }
        public bool IntersectRay(Ray ray,out float distance){Vector3 n;return Hit(ray,out distance,out n);}
    }
    public sealed class GameObject{public bool activeInHierarchy=true;public int layer;}
    public sealed class Transform{public Transform parent;public Type ExcludedType;}
    public class Collider
    {
        private static int ids;
        private readonly int id=++ids;
        public readonly GameObject gameObject=new GameObject();
        public readonly Transform transform=new Transform();
        public bool enabled=true,isTrigger,NoExit;
        public Bounds bounds;
        public int GetInstanceID(){return id;}
        public T GetComponentInParent<T>() where T:class
        {
            Physics.Classifications++;
            for(Transform t=transform;t!=null;t=t.parent)if(t.ExcludedType==typeof(T))return (T)Activator.CreateInstance(typeof(T));
            return null;
        }
        public Vector3 ClosestPoint(Vector3 p){Physics.PointQueries++;return NoExit?p:bounds.ClosestPoint(p);}
        public bool Raycast(Ray ray,out RaycastHit hit,float max)
        {
            Physics.ExitRays++;hit=new RaycastHit();if(NoExit)return false;
            float distance;Vector3 normal;if(!bounds.Hit(ray,out distance,out normal)||distance>max)return false;
            hit=new RaycastHit{collider=this,distance=distance,normal=normal,point=ray.origin+ray.direction*distance};return true;
        }
    }
    public sealed class BoxCollider:Collider{}
    public sealed class SphereCollider:Collider{}
    public sealed class CapsuleCollider:Collider{}
    public sealed class MeshCollider:Collider{public bool convex;}
    public struct RaycastHit{public Collider collider;public float distance;public Vector3 normal,point;}
    public enum QueryTriggerInteraction{Ignore}
    public static class LayerMask{public static int NameToLayer(string name){return -1;}}
    public static class Time{public static int frameCount;}
    public static class Mathf{public static float Max(float a,float b){return Math.Max(a,b);}public static float Min(float a,float b){return Math.Min(a,b);}}
    public static class Physics
    {
        public const int DefaultRaycastLayers=-5;
        public static Collider[] Scene=new Collider[0];
        public static int Overlaps,Sweeps,PointQueries,ExitRays,Classifications;
        public static int NativeCalls{get{return Overlaps+Sweeps+PointQueries+ExitRays;}}
        public static void ResetCounts(){Overlaps=Sweeps=PointQueries=ExitRays=Classifications=0;}
        public static int OverlapSphereNonAlloc(Vector3 p,float radius,Collider[] buffer,int mask,QueryTriggerInteraction q)
        {
            Overlaps++;int n=0;
            foreach(Collider c in Scene)if(c.enabled&&!c.isTrigger&&c.gameObject.activeInHierarchy&&(mask&(1<<c.gameObject.layer))!=0&&c.bounds.SqrDistance(p)<=radius*radius)
            {buffer[n++]=c;if(n==buffer.Length)break;}
            return n;
        }
        public static int SphereCastNonAlloc(Vector3 p,float radius,Vector3 direction,RaycastHit[] buffer,float length,int mask,QueryTriggerInteraction q)
        {
            Sweeps++;int n=0;
            foreach(Collider c in Scene)
            {
                if(!c.enabled||c.isTrigger||!c.gameObject.activeInHierarchy||(mask&(1<<c.gameObject.layer))==0)continue;
                Bounds b=c.bounds;b.Expand(radius*2);if(b.Contains(p))continue;
                float distance;Vector3 normal;
                if(b.Hit(new Ray(p,direction),out distance,out normal)&&distance<=length)
                {buffer[n++]=new RaycastHit{collider=c,distance=distance,normal=normal,point=p+direction*distance-normal*radius};if(n==buffer.Length)break;}
            }
            return n;
        }
    }
}
public sealed class Controller{}
public sealed class Weapon{}
public sealed class WeaponPickUp{}
public sealed class ThrownWeapon{}
public sealed class ProjectileCollision{}
public sealed class BluntCollision{}

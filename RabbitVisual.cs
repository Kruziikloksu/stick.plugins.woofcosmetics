using System;
using StickFight.WoofTail;
using UnityEngine;
using UnityEngine.Rendering;

namespace StickFight.WoofCosmetics
{
    internal sealed class RabbitVisual : IDisposable
    {
        private readonly Controller player;
        private readonly SpriteRenderer head;
        private readonly FollowTransform follower;
        private readonly LineRenderer body;
        private readonly Transform hip,torso,aim;
        private readonly RabbitEarMotion[] ears={new RabbitEarMotion(),new RabbitEarMotion()};
        private readonly RabbitFacing earFacing=new RabbitFacing(),tailFacing=new RabbitFacing();
        private readonly TailEnvironment environment=new TailEnvironment();
        private readonly RabbitMesh earMesh,tailMesh;
        private readonly TailPoint[] centers=new TailPoint[RabbitGeometry.Samples];
        private SkinProfile skin;
        private Vector3 headCenter;
        private float earWidth,bodyAngle;
        private bool initialized,wasTransporting,earActive;
        private MapInfo lastMap;
        internal bool Valid {get{return player!=null&&head!=null&&body!=null&&hip!=null&&torso!=null&&earMesh.Valid&&tailMesh.Valid;}}
        internal RabbitVisual(Controller player,SpriteRenderer head,LineRenderer body,Transform hip,Transform torso)
        {
            this.player=player;this.head=head;this.body=body;this.hip=hip;this.torso=torso;
            follower=head.GetComponent<FollowTransform>();
            AimTarget marker=player.GetComponentInChildren<AimTarget>(true);aim=marker==null?null:marker.transform.parent;
            try
            {
                earMesh=new RabbitMesh(player,"SFTG_WoofRabbitEars",RabbitGeometry.Samples*4,RabbitMesh.EarIndices());
                tailMesh=new RabbitMesh(player,"SFTG_WoofRabbitTail",42,RabbitMesh.CircleIndices());
            }
            catch{Dispose();throw;}
        }
        private Vector3 HeadCenter()
        {
            Vector3 position=head.transform.position;
            if(follower!=null&&follower.target!=null)
            {
                position=follower.target.position*follower.multiplier;
                if(follower.local&&head.transform.parent!=null)position=head.transform.parent.TransformPoint(position);
                if(follower.cap!=Vector2.zero)
                {position.y=Mathf.Clamp(position.y,follower.cap.y,follower.capTop.y);position.z=Mathf.Clamp(position.z,follower.cap.x,follower.capTop.x);}
            }
            return position+head.transform.TransformVector(head.sprite.bounds.center);
        }
        internal void Tick(SkinProfile p,Camera camera)
        {
            skin=p;
            if(!Valid)return;
            if(player.inactive||!player.gameObject.activeInHierarchy||!head.gameObject.activeInHierarchy||head.sprite==null||body.sharedMaterial==null)
            {earMesh.Enabled=false;tailMesh.Enabled=false;initialized=false;earActive=false;foreach(RabbitEarMotion ear in ears)ear.Reset();environment.Clear();return;}
            GameManager gm=GameManager.Instance;MapInfo map=gm==null?null:gm.currentMapInfo;
            bool transporting=gm!=null&&TailTransition.IsTransporting(gm.isLoading,GameManager.stillInMenu,
                gm.mapAnimation!=null&&gm.mapAnimation.state1,gm.mapAnimation!=null&&gm.mapAnimation.isAnimating,
                wasTransporting,map!=lastMap,map!=null);
            lastMap=map;
            headCenter=HeadCenter();
            Vector3 up=torso.position-hip.position;up.x=0;
            if(up.sqrMagnitude<.00001f)up=Vector3.up;else up.Normalize();
            float angle=Mathf.Atan2(up.z,up.y),dt=Time.deltaTime;
            if(!initialized){bodyAngle=angle;initialized=true;}
            else if(!transporting)bodyAngle+=RabbitEarMotion.Delta(bodyAngle,angle)*(1-Mathf.Exp(-Mathf.Min(dt,.05f)/p.Get(SkinValue.RabbitEarResponse)));
            float horizontal=aim!=null?aim.forward.z:hip.forward.z;
            earFacing.Step(horizontal,dt,p.Get(SkinValue.RabbitEarResponse),transporting);
            tailFacing.Step(horizontal,dt,p.Get(SkinValue.RabbitTailResponse),transporting);
            bool wantsEars=p.HasRabbit(SkinProfile.RabbitHead);
            if(wantsEars&&!earActive)foreach(RabbitEarMotion ear in ears)ear.Reset();
            earActive=wantsEars;
            if(wantsEars)
            {
                float size=head.transform.TransformVector(Vector3.up*head.sprite.bounds.size.y).magnitude;
                float length=size*p.Get(SkinValue.RabbitEarLength);
                earWidth=Mathf.Min(size*p.Get(SkinValue.RabbitEarWidth),length*.32f);
                bool avoid=p.HasRabbit(SkinProfile.RabbitEnvironment)&&!transporting;
                if(avoid)environment.Prepare(new TailPoint(headCenter.z,headCenter.y),length+size,earWidth);
                else environment.Clear();
                Vector3 earUp=new Vector3(0,Mathf.Cos(bodyAngle),Mathf.Sin(bodyAngle));
                Vector3 side=new Vector3(0,-earUp.z,earUp.y);
                for(int e=0;e<2;e++)
                {
                    float sign=e==0?-1:1;
                    // Roots remain buried in the original circular head through
                    // yaw and physical roll; never parent ears to an aim pivot.
                    Vector3 root=headCenter+earUp*(size*.26f)+side*(sign*size*p.Get(SkinValue.RabbitEarSpread)*(.65f+.35f*Mathf.Abs(Mathf.Cos(earFacing.Yaw))));
                    float target=bodyAngle+sign*p.Get(SkinValue.RabbitEarTilt)*Mathf.Deg2Rad-Mathf.Cos(earFacing.Yaw)*.06f;
                    TailPoint attachment=new TailPoint(root.z,root.y);
                    if(wasTransporting&&!transporting)ears[e].Transport(attachment);
                    ears[e].Step(attachment,target,length,earWidth,p.Get(SkinValue.RabbitEarStiffness)*(e==0?1:.96f),p.Get(SkinValue.RabbitEarDamping),p.Get(SkinValue.RabbitEarInertia),dt,transporting,avoid?environment:null);
                }
            }
            else environment.Clear();
            wasTransporting=transporting;
            earMesh.Enabled=wantsEars;tailMesh.Enabled=p.HasRabbit(SkinProfile.RabbitTail);
            Draw(camera);
        }
        internal void Draw(Camera camera)
        {
            if(!Valid||skin==null||!initialized||head.sprite==null)return;
            Vector3 forward=camera==null?Vector3.right:camera.transform.forward;
            Color tint=Color.Lerp(body.startColor,body.endColor,.5f);
            if(skin.HasRabbit(SkinProfile.RabbitHead))
            {
                Vector3 shift=HeadCenter()-headCenter;
                for(int e=0;e<2;e++)
                {
                    for(int i=0;i<centers.Length;i++)centers[i]=RabbitGeometry.Sample(ears[e].Points,i/(float)(centers.Length-1));
                    for(int i=0;i<centers.Length;i++)
                    {
                        TailPoint a=centers[Math.Max(0,i-1)],b=centers[Math.Min(centers.Length-1,i+1)];
                        Vector3 tangent=new Vector3(0,b.Y-a.Y,b.X-a.X);
                        Vector3 normal=Vector3.Cross(forward,tangent).normalized;
                        float radius=RabbitGeometry.Radius(i/(float)(centers.Length-1),earWidth);
                        Vector3 center=new Vector3(0,centers[i].Y,centers[i].X)+shift+forward*.006f;
                        int k=(e*centers.Length+i)*2;
                        earMesh.Set(k,center+normal*radius);earMesh.Set(k+1,center-normal*radius);
                    }
                }
                earMesh.Upload(body,head.gameObject.layer,tint,forward,head.sortingLayerID,head.sortingOrder);
            }
            if(skin.HasRabbit(SkinProfile.RabbitTail))
            {
                Vector3 up=torso.position-hip.position;up.x=0;up=up.sqrMagnitude<.00001f?Vector3.up:up.normalized;
                Vector3 back=new Vector3(0,up.z,-up.y);
                float radius=skin.Get(SkinValue.RabbitTailSize)*.5f;
                // Respect the configured center offset, including a deliberate
                // gap. Tail diameter and body width must not clamp this value.
                float offset=skin.Get(SkinValue.RabbitTailOffset);
                Vector3 center=Vector3.Lerp(hip.position,torso.position,skin.Get(SkinValue.RabbitTailRoot));
                center+=back*(offset*Mathf.Cos(tailFacing.Yaw));
                center.x=0;center+=forward*(.012f+Mathf.Sin(tailFacing.Yaw)*offset);
                Vector3 side=camera==null?Vector3.forward:camera.transform.right;
                Vector3 vertical=camera==null?Vector3.up:camera.transform.up;
                tailMesh.Set(0,center);
                for(int i=0;i<=40;i++)
                {float a=i*Mathf.PI*2/40;tailMesh.Set(i+1,center+(side*Mathf.Cos(a)+vertical*Mathf.Sin(a))*radius);}
                tailMesh.Upload(body,hip.gameObject.layer,tint,forward,body.sortingLayerID,body.sortingOrder);
            }
        }
        public void Dispose()
        {if(earMesh!=null)earMesh.Dispose();if(tailMesh!=null)tailMesh.Dispose();environment.Clear();}
    }

    internal sealed class RabbitMesh : IDisposable
    {
        private GameObject root;
        private MeshRenderer renderer;
        private Mesh mesh;
        private readonly Vector3[] vertices,normals;
        private readonly Color[] colors;
        internal bool Valid {get{return root!=null&&renderer!=null&&mesh!=null;}}
        internal bool Enabled {set{if(renderer!=null)renderer.enabled=value;}}
        internal RabbitMesh(Controller owner,string name,int count,int[] triangles)
        {
            vertices=new Vector3[count];normals=new Vector3[count];colors=new Color[count];
            try
            {
                root=new GameObject(name);root.transform.SetParent(owner.transform,false);
                renderer=root.AddComponent<MeshRenderer>();renderer.enabled=false;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                mesh=new Mesh();mesh.name=name+"Mesh";mesh.MarkDynamic();mesh.vertices=vertices;
                Vector2[] uv=new Vector2[count];for(int i=0;i<count;i++)uv[i]=new Vector2(.5f,.5f);
                mesh.uv=uv;mesh.triangles=triangles;root.AddComponent<MeshFilter>().sharedMesh=mesh;
            }
            catch{Dispose();throw;}
        }
        internal void Set(int i,Vector3 world){vertices[i]=root.transform.InverseTransformPoint(world);}
        internal void Upload(LineRenderer body,int layer,Color tint,Vector3 forward,int sortingLayer,int sortingOrder)
        {
            Vector3 normal=root.transform.InverseTransformDirection(-forward);
            for(int i=0;i<vertices.Length;i++){colors[i]=tint;normals[i]=normal;}
            mesh.vertices=vertices;mesh.normals=normals;mesh.colors=colors;mesh.RecalculateBounds();
            renderer.sharedMaterial=body.sharedMaterial;root.layer=layer;
            renderer.sortingLayerID=sortingLayer;renderer.sortingOrder=sortingOrder;
        }
        private static void Triangle(int[] a,ref int k,int x,int y,int z)
        {a[k++]=x;a[k++]=y;a[k++]=z;a[k++]=z;a[k++]=y;a[k++]=x;}
        internal static int[] EarIndices()
        {
            int n=RabbitGeometry.Samples,k=0;int[] a=new int[2*(n-1)*12];
            for(int ear=0;ear<2;ear++)for(int i=0;i<n-1;i++)
            {int p=(ear*n+i)*2;Triangle(a,ref k,p,p+2,p+1);Triangle(a,ref k,p+1,p+2,p+3);}
            return a;
        }
        internal static int[] CircleIndices()
        {int[] a=new int[40*6];int k=0;for(int i=0;i<40;i++)Triangle(a,ref k,0,i+1,i+2);return a;}
        public void Dispose()
        {Enabled=false;if(root!=null)UnityEngine.Object.Destroy(root);if(mesh!=null)UnityEngine.Object.Destroy(mesh);root=null;renderer=null;mesh=null;}
    }
}

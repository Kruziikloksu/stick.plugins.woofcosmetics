using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StickFight.WoofCosmetics
{
    internal sealed class CanineHeadVisual : IDisposable
    {
        private readonly Controller player;
        private readonly SpriteRenderer head;
        private readonly LineRenderer body;
        private readonly Transform hip, torso;
        private readonly Transform aim;
        private readonly CharacterInformation info;
        private readonly FollowTransform headFollower;
        private readonly CanineMotion motion = new CanineMotion();
        private readonly CanineAim aimMotion = new CanineAim();
        private readonly CaninePosture posture = new CaninePosture();
        private readonly HeadPoint[] outline = new HeadPoint[CanineShape.Samples];
        private readonly CanineProjection projection;
        private readonly TigerProjection tigerProjection;
        private float faceWidth=1,cheekSize=1;
        internal bool IsTiger {get; private set;}
        private const int HeadCount = CanineShape.Samples + 1;
        private readonly int Count;
        private readonly Vector3[] vertices, normals;
        private readonly Color[] colors;
        private GameObject root;
        private MeshRenderer renderer;
        private Mesh mesh;
        private Vector3 center, up, side, nativeBoundsCenter;
        private float shownAngle, shownFacing;
        private float sizeX, sizeY, scale, earSize, earWidth, cachedMuzzle=-1, cachedThickness=-1;
        internal bool Ready { get; private set; }
        internal SpriteRenderer Original { get { return head; } }
        internal bool Valid { get { return player!=null && head!=null && body!=null && hip!=null && torso!=null && root!=null && renderer!=null; } }

        internal CanineHeadVisual(Controller player, SpriteRenderer head, LineRenderer body, Transform hip, Transform torso, bool tiger)
        {
            IsTiger=tiger;
            Count=HeadCount+(tiger?TigerAttachment.Fur.Length+1:0);
            vertices=new Vector3[Count];normals=new Vector3[Count];colors=new Color[Count];
            if(tiger)tigerProjection=new TigerProjection();else projection=new CanineProjection();
            this.player=player; this.head=head; this.body=body; this.hip=hip; this.torso=torso;
            info=player.GetComponent<CharacterInformation>();
            headFollower=head.GetComponent<FollowTransform>();
            AimTarget marker=player.GetComponentInChildren<AimTarget>(true);
            aim=marker==null ? null : marker.transform.parent;
            try
            {
                root=new GameObject(tiger?"SFTG_TigerHead":"SFTG_CanineHead"); root.transform.SetParent(player.transform,false);
                renderer=root.AddComponent<MeshRenderer>(); renderer.enabled=false;
                renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
                mesh=new Mesh(); mesh.name=tiger?"SFTG_TigerHeadMesh":"SFTG_CanineHeadMesh"; mesh.MarkDynamic(); mesh.vertices=vertices;
                int[] triangles=new int[(CanineShape.Samples+(tiger?TigerAttachment.Fur.Length:0))*6]; int k=0;
                for(int i=0;i<CanineShape.Samples;i++) Triangle(triangles,ref k,0,i+1,(i+1)%CanineShape.Samples+1);
                if(tiger)for(int i=0;i<TigerAttachment.Fur.Length;i++)
                    Triangle(triangles,ref k,HeadCount,HeadCount+i+1,HeadCount+(i+1)%TigerAttachment.Fur.Length+1);
                mesh.triangles=triangles;
                Vector2[] uv=new Vector2[Count]; for(int i=0;i<Count;i++) uv[i]=new Vector2(.5f,.5f);
                mesh.uv=uv; root.AddComponent<MeshFilter>().sharedMesh=mesh;
            }
            catch { Dispose(); throw; }
        }
        private static void Triangle(int[] values, ref int k, int a,int b,int c)
        { values[k++]=a;values[k++]=b;values[k++]=c;values[k++]=c;values[k++]=b;values[k++]=a; }

        internal void Tick(Camera camera,SkinProfile p)
        {
            // Each style stores twelve independent pose/shape settings in the
            // same order; tiger adds width and cheek mass, never overwrites dog.
            int start=(int)(IsTiger?SkinValue.TigerScale:SkinValue.HeadScale);
            if(IsTiger){faceWidth=p.Get(SkinValue.TigerFaceWidth);cheekSize=p.Get(SkinValue.TigerCheekSize);}
            float[] v=p.Values;
            Tick(camera,v[start],v[start+1],v[start+2],v[start+3],v[start+4],v[start+5],v[start+6],v[start+7],v[start+8],v[start+9],v[start+10],v[start+11]);
        }
        internal void Tick(Camera camera,float scale,float muzzle,float thickness,float earSize,float earWidth,float follow,float response,float aimStrength,float aimLimit,float aimDownLimit,float aimResponse,float aimTurnResponse)
        {
            Ready=false;
            if(!Valid) return;
            renderer.enabled=false;
            if(player.inactive || !player.gameObject.activeInHierarchy || !head.gameObject.activeInHierarchy ||
                head.sprite==null || !head.enabled || body.sharedMaterial==null) return;
            // Capture the native sprite before avatar camera callbacks temporarily
            // replace it. Neither its Sprite nor its transform is ever written here.
            Bounds bounds=head.sprite.bounds;
            nativeBoundsCenter=bounds.center;
            center=ReadHeadCenter();
            sizeX=head.transform.TransformVector(Vector3.right*bounds.size.x).magnitude;
            sizeY=head.transform.TransformVector(Vector3.up*bounds.size.y).magnitude;
            if(sizeX<.0001f || sizeY<.0001f) return;
            this.scale=scale; this.earSize=earSize; this.earWidth=earWidth;
            cachedMuzzle=muzzle; cachedThickness=thickness;
            Vector3 bodyUp=torso.position-hip.position; bodyUp.x=0;
            Vector3 neckUp=center-torso.position; neckUp.x=0;
            // Blend physical directions, not Euler angles: even at an in-between
            // setting, a complete somersault returns the head upright.
            Vector3 targetUp=bodyUp.normalized*follow+neckUp.normalized*(1-follow);
            float targetAngle=targetUp.sqrMagnitude>.00001f ? Mathf.Atan2(-targetUp.z,targetUp.y)*Mathf.Rad2Deg : motion.Angle;
            // Rotation.Update drives the hip's physical forward axis into the
            // travel direction. Reading the bone includes actual turning lag,
            // unlike flipping immediately from keyboard/mouse input.
            float radians=targetAngle*Mathf.Deg2Rad;
            Vector3 targetSide=new Vector3(0,-Mathf.Sin(radians),-Mathf.Cos(radians));
            Vector3 boneForward=hip.forward*.7f+torso.forward*.3f;
            float facing=Mathf.Clamp(Vector3.Dot(boneForward.normalized,targetSide),-1,1);
            bool walking=info!=null && !info.isDead && info.sinceFallen>0 && !info.isBeingGrabbed &&
                info.sinceJumped>.2f && (info.isGrounded || info.sinceGrounded<.12f);
            targetAngle=posture.Step(targetAngle,walking,Time.deltaTime);
            motion.Step(targetAngle,facing,Time.deltaTime,response);
            // Aim relative to the actual smoothed display frame. Mixing this
            // with the unsmoothed bone frame added a second walking oscillation.
            radians=motion.Angle*Mathf.Deg2Rad;
            targetSide=new Vector3(0,-Mathf.Sin(radians),-Mathf.Cos(radians));
            Vector3 aimDirection=aim==null || (info!=null && info.isDead) ? Vector3.zero : aim.forward;
            Vector3 targetVertical=new Vector3(0,Mathf.Cos(radians),-Mathf.Sin(radians));
            aimMotion.StepWorld(Vector3.Dot(aimDirection,targetSide),Vector3.Dot(aimDirection,targetVertical),-aimDirection.z,aimDirection.y,
                motion.Facing,shownFacing,aimStrength,aimLimit,aimDownLimit,aimResponse,aimTurnResponse,Time.deltaTime);
            shownFacing=aimMotion.Facing;
            // Aim rotation is already shared by every point in the local model.
            shownAngle=motion.Angle;
            radians=shownAngle*Mathf.Deg2Rad;
            up=new Vector3(0,Mathf.Cos(radians),-Mathf.Sin(radians));
            side=new Vector3(0,-Mathf.Sin(radians),-Mathf.Cos(radians));
            UpdateShape();
            renderer.sharedMaterial=body.sharedMaterial;
            Ready=true; Draw(camera); renderer.enabled=true;
        }
        internal void Draw(Camera camera)
        {
            if(!Valid || !Ready) return;
            // Read the physical follow target again after all LateUpdates. This
            // is independent of FollowTransform/other camera callback ordering.
            center=ReadHeadCenter();
            Vector3 neck=center-torso.position; neck.x=0;
            float neckAngle=neck.sqrMagnitude>.00001f ? Mathf.Atan2(-neck.z,neck.y)*Mathf.Rad2Deg : motion.Angle;
            HeadPoint anchored=CaninePosture.AnchoredCenter(-center.z,center.y,neckAngle,shownAngle,sizeY,scale);
            Vector3 origin=new Vector3(center.x,anchored.Y,-anchored.X);
            Vector3 neckAnchor=origin+up*(CanineProjection.PivotY*sizeY*scale);
            if(IsTiger)
            {
                // Attach the rear lower jaw, rather than the skull centre, to
                // the existing neck. Project that rearward local anchor through
                // the same pitch/yaw frame so it stays attached while looking
                // up/down, turning through front view, or rolling with the body.
                HeadPoint shift=TigerAttachment.HeadOffset(shownFacing,aimMotion.Elevation);
                origin+=side*(shift.X*sizeX*scale)+up*(shift.Y*sizeY*scale);
            }
            // Native body lines use X=0. Always stay just in front of that plane,
            // even when the physical head rolls deeper into the ragdoll.
            origin.x=camera==null || camera.transform.forward.x>=0 ? -.03f : .03f;
            HeadPoint fan=IsTiger?tigerProjection.FanCenter:new HeadPoint(0,CanineProjection.PivotY);
            SetVertex(0,origin,fan.X,fan.Y);
            for(int i=0;i<CanineShape.Samples;i++)
            {
                HeadPoint point=outline[i];
                SetVertex(i+1,origin,point.X,point.Y);
            }
            if(IsTiger)
            {
                neckAnchor.x=origin.x;
                Vector3 neckUp=neck.sqrMagnitude>.000001f?neck.normalized:up;
                Vector3 neckSide=new Vector3(0,neckUp.z,-neckUp.y);
                // Keep the tuft short even when the physical neck is compressed.
                float furHeight=Mathf.Min(sizeY*scale,neck.magnitude*1.2f);
                float furWidth=sizeX*scale*Mathf.Min(1,furHeight/(sizeY*scale));
                float neckHalfWidth=Mathf.Max(0,(body.startWidth+body.endWidth)*.25f);
                for(int i=0;i<=TigerAttachment.Fur.Length;i++)
                {
                    // The neck stays on its physical bone, but its silhouette
                    // must share the head's smoothed yaw. Body-facing fur can
                    // fill the rear notches when the head looks the other way.
                    HeadPoint p=i==0?TigerAttachment.Center:TigerAttachment.NeckPoint(i-1,shownFacing);
                    float x=TigerAttachment.NeckX(p,furWidth,neckHalfWidth);
                    vertices[HeadCount+i]=root.transform.InverseTransformPoint(neckAnchor+neckSide*x+neckUp*(p.Y*furHeight));
                }
            }
            Color color=Color.Lerp(body.startColor,body.endColor,.5f);
            Vector3 normal=root.transform.InverseTransformDirection(camera==null ? -Vector3.right : -camera.transform.forward);
            for(int i=0;i<Count;i++) { colors[i]=color; normals[i]=normal; }
            mesh.vertices=vertices;mesh.colors=colors;mesh.normals=normals;mesh.RecalculateBounds();
            renderer.sharedMaterial=body.sharedMaterial;
            renderer.sortingLayerID=head.sortingLayerID;renderer.sortingOrder=head.sortingOrder;
            root.layer=head.gameObject.layer;
            // Do not enable here: the visibility mod may have masked us already.
        }
        private void UpdateShape()
        {
            // Solve the pose once per Tick; camera callbacks only reposition
            // its cached vertices against the current physical head target.
            if(IsTiger)tigerProjection.Build(shownFacing,aimMotion.Elevation,cachedMuzzle,cachedThickness,earSize,earWidth,faceWidth,cheekSize,outline);
            else projection.Build(shownFacing,aimMotion.Elevation,cachedMuzzle,cachedThickness,earSize,earWidth,outline);
        }
        private void SetVertex(int i,Vector3 origin,float x,float y)
        {
            vertices[i]=root.transform.InverseTransformPoint(origin+side*(x*sizeX*scale)+up*(y*sizeY*scale));
        }
        private Vector3 ReadHeadCenter()
        {
            Vector3 position=head.transform.position;
            if(headFollower!=null && headFollower.target!=null)
            {
                position=headFollower.target.position*headFollower.multiplier;
                if(headFollower.local && head.transform.parent!=null) position=head.transform.parent.TransformPoint(position);
                if(headFollower.cap!=Vector2.zero)
                {
                    position.y=Mathf.Clamp(position.y,headFollower.cap.y,headFollower.capTop.y);
                    position.z=Mathf.Clamp(position.z,headFollower.cap.x,headFollower.capTop.x);
                }
            }
            return position+head.transform.TransformVector(nativeBoundsCenter);
        }
        public void Dispose()
        {
            Ready=false;
            if(renderer!=null) renderer.enabled=false;
            if(root!=null) UnityEngine.Object.Destroy(root);
            if(mesh!=null) UnityEngine.Object.Destroy(mesh);
            root=null;renderer=null;mesh=null;
        }
    }
}

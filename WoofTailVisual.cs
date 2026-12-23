using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StickFight.WoofTail
{
    internal sealed class WoofTailVisual : IDisposable
    {
        private readonly Controller player;
        private readonly CharacterInformation info;
        private readonly Transform hip, torso, aim;
        private readonly LineRenderer bodyLine;
        private readonly TailMotion motion;
        private readonly CatTailMotion catMotion;
        private readonly TailRibbon ribbon = new TailRibbon();
        private readonly TailGroundState groundState = new TailGroundState();
        private readonly TailAvoidance avoidance = new TailAvoidance();
        private readonly TailEnvironment environment = new TailEnvironment();
        private readonly Vector3[] vertices;
        private readonly Vector3[] normals;
        private readonly Color[] colors;
        private GameObject root;
        private MeshRenderer tailRenderer;
        private Mesh mesh;
        private float facing = 1f;
        private float attachmentFacing = 1f;
        private MapInfo lastMap;
        private bool wasTransporting, hasPose;

        private void ResetSimulation()
        {
            motion.Invalidate(); ribbon.Invalidate(); groundState.Reset();
            if (catMotion != null) catMotion.Invalidate();
            avoidance.Reset(); environment.Clear();
            hasPose = false;
        }

        internal WoofTailVisual(Controller player, CharacterInformation info, Transform hip, Transform torso, bool feline)
        {
            this.player = player; this.info = info; this.hip = hip; this.torso = torso;
            int vertexCount = TailMotion.Count * 2 + (feline ? TailRibbon.CapSegments + 2 : 0);
            vertices = new Vector3[vertexCount]; normals = new Vector3[vertexCount]; colors = new Color[vertexCount];
            // Controller.UserAim / SetNewLookRotation rotate the marker's parent.
            AimTarget target = player.GetComponentInChildren<AimTarget>(true); aim = target == null ? null : target.transform.parent;
            int bestScore = -1;
            foreach (SetLinePositions candidate in player.GetComponentsInChildren<SetLinePositions>(true))
            {
                LineRenderer renderer = candidate.GetComponent<LineRenderer>();
                if (renderer == null || candidate.transforms == null) continue;
                int score = 0;
                foreach (Transform bone in candidate.transforms)
                { if (bone == hip) score += 4; if (bone == torso) score += 2; }
                if (score > bestScore) { bodyLine = renderer; bestScore = score; }
            }
            motion = new TailMotion(player.playerID * 1.37f);
            if (feline) catMotion = new CatTailMotion(player.playerID * 1.37f, unchecked((uint)Environment.TickCount ^ (uint)player.GetInstanceID()));
            ribbon.Feline = feline;
            try
            {
                root = new GameObject(feline ? "SFTG_WoofCatTail" : "SFTG_WoofTail"); root.transform.SetParent(player.transform, false);
                tailRenderer = root.AddComponent<MeshRenderer>(); tailRenderer.enabled = false;
                tailRenderer.sharedMaterial = bodyLine == null ? info.myMaterial : bodyLine.sharedMaterial;
                tailRenderer.shadowCastingMode = ShadowCastingMode.Off; tailRenderer.receiveShadows = false;
                mesh = new Mesh(); mesh.name = "SFTG_WoofTailRibbon"; mesh.MarkDynamic();
                Vector2[] uv = new Vector2[vertices.Length];
                for (int i = 0; i < TailMotion.Count; i++)
                { uv[i * 2] = new Vector2((float)i / (TailMotion.Count - 1), 0); uv[i * 2 + 1] = new Vector2((float)i / (TailMotion.Count - 1), 1); }
                int stripIndices = (TailMotion.Count - 1) * 12;
                int[] indices = new int[stripIndices + (feline ? TailRibbon.CapSegments * 6 : 0)];
                for (int i = 0; i < TailMotion.Count - 1; i++)
                {
                    int a = i * 2, b = a + 1, c = a + 2, d = a + 3, k = i * 12;
                    // Both windings preserve visibility through a horizontal turn.
                    indices[k] = a; indices[k + 1] = c; indices[k + 2] = b;
                    indices[k + 3] = b; indices[k + 4] = c; indices[k + 5] = d;
                    indices[k + 6] = b; indices[k + 7] = c; indices[k + 8] = a;
                    indices[k + 9] = d; indices[k + 10] = c; indices[k + 11] = b;
                }
                if (feline)
                {
                    int center = TailMotion.Count * 2;
                    uv[center] = new Vector2(1, .5f);
                    for (int i = 0; i <= TailRibbon.CapSegments; i++) uv[center + 1 + i] = new Vector2(1, (float)i / TailRibbon.CapSegments);
                    for (int i = 0; i < TailRibbon.CapSegments; i++)
                    {
                        int k = stripIndices + i * 6, a = center + 1 + i;
                        indices[k] = center; indices[k + 1] = a; indices[k + 2] = a + 1;
                        indices[k + 3] = center; indices[k + 4] = a + 1; indices[k + 5] = a;
                    }
                }
                mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = indices;
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                if (aim != null && Mathf.Abs(aim.forward.z) > .1f) facing = Mathf.Sign(aim.forward.z);
                attachmentFacing = facing;
            }
            catch { Dispose(); throw; }
        }
        internal bool Valid { get { return player != null && info != null && hip != null && torso != null && tailRenderer != null; } }
        internal void ConfigureCatMotion(int pose, float variation, float flexibility, bool gestures, float gestureStrength)
        {
            if (catMotion == null) return;
            catMotion.Pose = pose; catMotion.Variation = variation; catMotion.Flexibility = flexibility;
            catMotion.Gestures = gestures; catMotion.GestureStrength = gestureStrength;
        }
        internal void ConfigureCatTiming(float gestureMin,float gestureMax,float postureMin,float postureMax,float transition)
        {
            if(catMotion==null)return;
            catMotion.GesturePauseMin=gestureMin;catMotion.GesturePauseMax=gestureMax;
            catMotion.PosturePauseMin=postureMin;catMotion.PosturePauseMax=postureMax;catMotion.PostureTransition=transition;
        }
        internal void Tick(float length, float width, float sway, float depth, float rootHeight, Camera camera, bool avoidEnvironment, float bounce, float curl, float response, float catRootWidth)
        {
            if (!Valid) return;
            // Keep the existing motion state through death and follow the ragdoll.
            if (player.inactive || !player.gameObject.activeInHierarchy)
            { tailRenderer.enabled = false; ResetSimulation(); return; }
            GameManager manager = GameManager.Instance;
            MapInfo map = manager == null ? null : manager.currentMapInfo;
            bool transporting = manager != null && TailTransition.IsTransporting(manager.isLoading, GameManager.stillInMenu,
                manager.mapAnimation != null && manager.mapAnimation.state1,
                manager.mapAnimation != null && manager.mapAnimation.isAnimating,
                wasTransporting, map != lastMap, map != null);
            // LoadMap clears isLoading one yield before MovePlayer/RemoveMap.
            // Preserve the freeze across that map-object handoff as well.
            if (map != lastMap && !transporting && !wasTransporting) ResetSimulation();
            lastMap = map;
            Vector3 up = torso.position - hip.position; up.x = 0;
            if (up.sqrMagnitude < .0001f) up = Vector3.up; else up.Normalize();
            // Use the same aiming transform as native local/network controllers.
            motion.AimHorizontal = aim == null ? float.NaN : aim.forward.z;
            if (!transporting)
                attachmentFacing = Mathf.Lerp(attachmentFacing, facing, 1f - Mathf.Exp(-12f * Time.deltaTime));
            Vector3 back = new Vector3(0f, up.z, -up.y) * attachmentFacing;
            // Cat root starts under the native body stroke. Only the short
            // buried junction grows out to the natural, thicker tail root.
            Vector3 anchor = Vector3.Lerp(hip.position, torso.position, rootHeight) + back * (catMotion == null ? .04f : 0f);
            float depthSign = camera == null || camera.transform.forward.x >= 0f ? 1f : -1f;
            motion.DepthDirection = depthSign;
            motion.Bounce = bounce;
            if (catMotion != null)
            {
                catMotion.AimHorizontal = motion.AimHorizontal;
                catMotion.DepthDirection = depthSign;
                catMotion.Curl = curl; catMotion.Response = response;
                ribbon.CatRootWidth = catRootWidth;
                float bodyWidth = bodyLine == null ? .03f : Mathf.Lerp(bodyLine.startWidth, bodyLine.endWidth, rootHeight);
                bodyWidth=Mathf.Max(.001f,Mathf.Abs(bodyWidth));
                anchor-=back*TailRibbon.CatRootInset(bodyWidth);
                ribbon.CatAttachmentRatio=TailRibbon.CatRootRatio(bodyWidth,width,catRootWidth);
            }
            Vector3 forward = camera == null ? Vector3.right : camera.transform.forward;
            TailPoint attachment = new TailPoint(anchor.z, anchor.y, anchor.x);
            if (hasPose && (transporting || wasTransporting))
            {
                motion.Transport(attachment);
                if (catMotion != null) catMotion.Transport(attachment);
                ribbon.Transport(attachment);
                avoidance.Reset(); environment.Clear();
                if (!transporting) { ribbon.ResumeFromDisplay(); groundState.Reset(); }
            }
            if (!transporting || !hasPose)
            {
                // A character first created during loading has no prior pose;
                // initialize it once, then freeze like all existing characters.
                float dt = transporting ? 0f : Time.deltaTime;
                if (!transporting)
                    motion.Airborne = groundState.Update(info.isGrounded, info.sinceGrounded, info.sinceJumped, dt);
                if (catMotion != null) catMotion.Airborne = motion.Airborne;
                bool reset = catMotion == null
                    ? motion.Step(attachment, new TailPoint(up.z, up.y), facing, length, sway, dt)
                    : catMotion.Step(attachment, new TailPoint(up.z, up.y), facing, length, sway, dt);
                if (reset)
                { ribbon.Invalidate(); avoidance.Reset(); environment.Clear(); }
                facing = catMotion == null ? motion.LastFacing : catMotion.LastFacing;
                ribbon.Build(catMotion == null ? motion.Points : catMotion.Points, length, width, new TailPoint(forward.z, forward.y, forward.x), dt);
                hasPose = true;
            }
            wasTransporting = transporting;
            if (avoidEnvironment && !transporting)
            {
                environment.Prepare(ribbon.Centers[0], length, width);
                if (avoidance.Apply(ribbon, environment, length, Time.deltaTime))
                    ribbon.RebuildContactVertices(new TailPoint(forward.z, forward.y, forward.x));
            }
            else { avoidance.Reset(); environment.Clear(); }
            Color start = bodyLine == null ? Color.white : bodyLine.startColor;
            Color end = bodyLine == null ? Color.white : bodyLine.endColor;
            Vector3 normal = root.transform.InverseTransformDirection(-forward);
            for (int i = 0; i < vertices.Length; i++)
            {
                int stripCount = TailMotion.Count * 2;
                TailPoint p = i < stripCount ? ribbon.Vertices[i] : i == stripCount
                    ? ribbon.Centers[TailMotion.Count - 1] : ribbon.EndCap[i - stripCount - 1];
                vertices[i] = root.transform.InverseTransformPoint(new Vector3(p.Depth + depthSign * depth, p.Y, p.X));
                normals[i] = normal; colors[i] = Color.Lerp(start, end, Mathf.Min(1f, (float)(i / 2) / (TailMotion.Count - 1)));
            }
            mesh.vertices = vertices; mesh.normals = normals; mesh.colors = colors; mesh.RecalculateBounds();
            root.layer = hip.gameObject.layer;
            // Use the actual body line's live shader/material, including damage
            // flashes and custom colours. Disabled physics meshes can be black.
            // Never tint or modify a shared game material.
            Material current = bodyLine == null ? null : bodyLine.sharedMaterial;
            tailRenderer.sharedMaterial = current == null ? info.myMaterial : current;
            if (bodyLine != null)
            { tailRenderer.sortingLayerID = bodyLine.sortingLayerID; tailRenderer.sortingOrder = bodyLine.sortingOrder; }
            // The existing visibility mod masks this descendant at camera render time.
            tailRenderer.enabled = tailRenderer.sharedMaterial != null;
        }
        public void Dispose()
        {
            if (root != null) { if (tailRenderer != null) tailRenderer.enabled = false; UnityEngine.Object.Destroy(root); }
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            root = null; tailRenderer = null; mesh = null;
        }
    }
}

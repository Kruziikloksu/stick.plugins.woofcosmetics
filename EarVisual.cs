using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StickFight.Ears
{
    internal sealed class EarVisual : IDisposable
    {
        private readonly Controller player;
        private readonly CharacterInformation info;
        private readonly SpriteRenderer head;
        private readonly LineRenderer body;
        private const int EarVertices = 7;
        private readonly Vector3[] vertices = new Vector3[EarVertices * 2];
        private readonly Vector3[] normals = new Vector3[EarVertices * 2];
        private readonly Color[] colors = new Color[EarVertices * 2];
        private GameObject root;
        private MeshRenderer renderer;
        private Mesh mesh;

        internal EarVisual(Controller player, CharacterInformation info, SpriteRenderer head, LineRenderer body)
        {
            this.player = player; this.info = info; this.head = head; this.body = body;
            try
            {
                // A sibling visual under the character. Keeping HeadRenderer a
                // leaf preserves the avatar mod's independent depth adjustment.
                root = new GameObject("SFTG_TriangleEars"); root.transform.SetParent(player.transform, false);
                renderer = root.AddComponent<MeshRenderer>(); renderer.enabled = false;
                renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                mesh = new Mesh(); mesh.name = "SFTG_TriangleEarsMesh"; mesh.MarkDynamic();
                mesh.vertices = vertices;
                Vector2[] uv = new Vector2[vertices.Length];
                int[] indices = new int[2 * (EarVertices - 2) * 6];
                int k = 0;
                for (int ear = 0; ear < 2; ear++)
                {
                    int start = ear * EarVertices;
                    uv[start] = new Vector2(0, 0); uv[start + 1] = new Vector2(1, 0);
                    for (int i = 2; i < EarVertices; i++) uv[start + i] = new Vector2(.5f, 1);
                    for (int i = 1; i < EarVertices - 1; i++)
                    {
                        indices[k++] = start; indices[k++] = start + i; indices[k++] = start + i + 1;
                        indices[k++] = start + i + 1; indices[k++] = start + i; indices[k++] = start;
                    }
                }
                mesh.uv = uv; mesh.triangles = indices;
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
            }
            catch { Dispose(); throw; }
        }
        internal bool Valid { get { return player != null && info != null && head != null && body != null && root != null && renderer != null; } }
        private bool Visible
        // Death leaves the native head/ragdoll visible; cosmetics follow its lifetime.
        { get { return Valid && !player.inactive && player.gameObject.activeInHierarchy && head.gameObject.activeInHierarchy && head.sprite != null; } }
        internal void Refresh()
        {
            if (!Valid) return;
            renderer.enabled = Visible && body.sharedMaterial != null;
        }
        internal void Draw(Camera camera, float width, float height, float spread, float tilt)
        {
            if (!Valid) return;
            if (!Visible) { renderer.enabled = false; return; }
            Bounds bounds = head.sprite.bounds;
            Vector3 size = bounds.size, center = bounds.center;
            Vector3 behind = camera == null ? Vector3.right * .003f : camera.transform.forward * .003f;
            Vector3 normal = root.transform.InverseTransformDirection(camera == null ? -Vector3.right : -camera.transform.forward);
            for (int ear = 0; ear < 2; ear++)
            {
                float sign = ear == 0 ? -1f : 1f;
                // Broad triangular ears with a short quadratic arc replacing
                // the needle-like apex. Still independent of the head sprite.
                // Rotate around each ear's embedded root, not around the head.
                // Tucking the roots inward keeps the widened bases inside the
                // round head rather than forming ledges at its sides.
                Vector3 pivot = new Vector3(sign * spread, .22f, 0);
                Quaternion rotation = Quaternion.AngleAxis(-sign * tilt, Vector3.forward);
                Vector3 left = Vector3.Scale(pivot + rotation * new Vector3(-width * .5f, 0, 0), size);
                Vector3 right = Vector3.Scale(pivot + rotation * new Vector3(width * .5f, 0, 0), size);
                Vector3 tip = Vector3.Scale(pivot + rotation * new Vector3(0, height, 0), size);
                int start = ear * EarVertices;
                SetVertex(start, center + left, behind);
                SetVertex(start + 1, center + right, behind);
                Vector3 a = Vector3.Lerp(tip, right, .18f), b = Vector3.Lerp(tip, left, .18f);
                for (int i = 0; i < 5; i++)
                {
                    float t = i / 4f, u = 1f - t;
                    SetVertex(start + 2 + i, center + a * (u * u) + tip * (2f * u * t) + b * (t * t), behind);
                }
            }
            Color tint = Color.Lerp(body.startColor, body.endColor, .5f);
            for (int i = 0; i < vertices.Length; i++) { colors[i] = tint; normals[i] = normal; }
            mesh.vertices = vertices; mesh.colors = colors; mesh.normals = normals; mesh.RecalculateBounds();
            renderer.sharedMaterial = body.sharedMaterial;
            renderer.sortingLayerID = head.sortingLayerID; renderer.sortingOrder = head.sortingOrder;
            root.layer = head.gameObject.layer;
        }
        private void SetVertex(int index, Vector3 local, Vector3 depth)
        { vertices[index] = root.transform.InverseTransformPoint(head.transform.TransformPoint(local) + depth); }
        public void Dispose()
        {
            if (renderer != null) renderer.enabled = false;
            if (root != null) UnityEngine.Object.Destroy(root);
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            root = null; mesh = null; renderer = null;
        }
    }
}

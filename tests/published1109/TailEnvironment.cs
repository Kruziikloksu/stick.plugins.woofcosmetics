using System.Collections.Generic;
using UnityEngine;

namespace StickFight.WoofTail
{
    // All calls are reads: no Rigidbody, Collider, callback, force, layer or
    // transform is added/changed on native objects (including moving platforms).
    internal sealed class TailEnvironment : ITailEnvironment
    {
        private readonly Collider[] small = new Collider[64], large = new Collider[256];
        private readonly RaycastHit[] hits = new RaycastHit[32], manyHits = new RaycastHit[128];
        private readonly Collider[] obstacles = new Collider[256];
        private readonly Bounds[] bounds = new Bounds[256];
        private readonly HashSet<Collider> accepted = new HashSet<Collider>();
        private int count;
        private readonly int mask;
        private static readonly Vector3[] EscapeDirections = { Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        public bool Nearby { get { return count > 0; } }

        internal TailEnvironment()
        {
            mask = Physics.DefaultRaycastLayers;
            foreach (string name in new string[] { "player1", "player2", "player3", "player4", "AI", "ZOMBIE", "ignoreCollision", "ignoreCollisionTransition", "IgnoreMap", "UI", "MENU" })
            {
                int layer = LayerMask.NameToLayer(name);
                if (layer >= 0) mask &= ~(1 << layer);
            }
        }
        internal void Clear()
        {
            accepted.Clear();
            for (int i = 0; i < count; i++) obstacles[i] = null;
            count = 0;
        }
        internal void Prepare(TailPoint root, float length, float width)
        {
            Clear();
            // A single broad query, reused arrays, no scene-wide collider scan.
            // Refresh each frame: platforms may approach a stationary tail.
            Collider[] found = small;
            int n = Physics.OverlapSphereNonAlloc(World(root), length * 1.7f + width, found, mask, QueryTriggerInteraction.Ignore);
            if (n == found.Length)
            {
                found = large;
                n = Physics.OverlapSphereNonAlloc(World(root), length * 1.7f + width, found, mask, QueryTriggerInteraction.Ignore);
            }
            for (int i = 0; i < n; i++)
            {
                Collider collider = found[i]; found[i] = null;
                if (collider == null || !collider.enabled || collider.isTrigger || !collider.gameObject.activeInHierarchy) continue;
                Bounds box = collider.bounds;
                if (box.min.x > 0 || box.max.x < 0) continue;
                // Hierarchy filtering is also required: several weapon/attack
                // prefabs use the default environment layer.
                if (collider.GetComponentInParent<Controller>() != null ||
                    collider.GetComponentInParent<Weapon>() != null ||
                    collider.GetComponentInParent<WeaponPickUp>() != null ||
                    collider.GetComponentInParent<ThrownWeapon>() != null ||
                    collider.GetComponentInParent<ProjectileCollision>() != null ||
                    collider.GetComponentInParent<BluntCollision>() != null) continue;
                obstacles[count] = collider; bounds[count] = box; count++;
                accepted.Add(collider);
            }
        }
        private static Vector3 World(TailPoint p) { return new Vector3(0, p.Y, p.X); }
        private static TailPoint Point(Vector3 p, float depth) { return new TailPoint(p.z, p.y, depth); }
        private static Vector3 Planar(Vector3 v) { v.x = 0; return v; }
        private bool Potential(Vector3 from, Vector3 to, float radius)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            Ray ray = new Ray(from, length > .00001f ? delta / length : Vector3.up);
            for (int i = 0; i < count; i++)
            {
                Bounds box = bounds[i]; box.Expand(radius * 2f);
                float distance;
                if (box.Contains(from) || box.Contains(to) || (box.IntersectRay(ray, out distance) && distance <= length)) return true;
            }
            return false;
        }
        private bool Sweep(Vector3 from, Vector3 to, float radius, out RaycastHit hit)
        {
            hit = new RaycastHit();
            if (!Potential(from, to, radius)) return false;
            Vector3 delta = to - from; float length = delta.magnitude;
            if (length < .00001f) return false;
            RaycastHit[] buffer = hits;
            int n = Physics.SphereCastNonAlloc(from, radius, delta / length, buffer, length, mask, QueryTriggerInteraction.Ignore);
            if (n == buffer.Length)
            {
                buffer = manyHits;
                n = Physics.SphereCastNonAlloc(from, radius, delta / length, buffer, length, mask, QueryTriggerInteraction.Ignore);
            }
            float closest = float.MaxValue; bool found = false;
            for (int i = 0; i < n; i++)
            {
                RaycastHit candidate = buffer[i];
                if (candidate.collider == null || !accepted.Contains(candidate.collider) || candidate.distance >= closest) continue;
                Vector3 normal = Planar(candidate.normal);
                if (normal.sqrMagnitude < .0001f || Vector3.Dot(delta, normal) >= -.000001f) continue;
                hit = candidate; closest = candidate.distance; found = true;
            }
            return found;
        }
        public TailPoint Move(TailPoint from, TailPoint target, float radius, bool slide)
        {
            if (!Nearby) return target;
            // SphereCast does not resolve initial overlap. Recover it explicitly,
            // including spawned tails and platforms moving into existing nodes.
            Project(ref from, radius);
            Vector3 start = World(from), goal = World(target);
            for (int pass = 0; pass < (slide ? 2 : 1); pass++)
            {
                RaycastHit hit;
                if (!Sweep(start, goal, radius, out hit)) { start = goal; break; }
                Vector3 delta = goal - start;
                Vector3 stopped = start + delta.normalized * Mathf.Max(0, hit.distance - .003f);
                if (!slide) { start = stopped; break; }
                Vector3 normal = Planar(hit.normal).normalized;
                Vector3 remaining = goal - stopped;
                remaining -= normal * Mathf.Min(0, Vector3.Dot(remaining, normal));
                start = stopped; goal = stopped + remaining;
            }
            TailPoint result = Point(start, target.Depth);
            Project(ref result, radius);
            return result;
        }
        public bool Project(ref TailPoint point, float radius)
        {
            Vector3 p = World(point); bool changed = false;
            // Fixed iteration budget for corners; this never moves a game object.
            for (int pass = 0; pass < 2; pass++)
            {
                bool pushed = false;
                for (int i = 0; i < count; i++)
                {
                    Collider collider = obstacles[i];
                    if (collider == null) continue;
                    Bounds box = bounds[i]; box.Expand(radius * 2);
                    if (!box.Contains(p)) continue;
                    Vector3 closest = collider.ClosestPoint(p);
                    Vector3 delta = Planar(p - closest);
                    float distance = delta.magnitude;
                    if (distance >= radius) continue;
                    if (distance > .00001f) p += delta / distance * (radius - distance + .002f);
                    else
                    {
                        // For points already inside a solid, query actual shape
                        // surfaces from outside its bounds; never use an AABB
                        // face as the collision surface of a rotated platform.
                        Vector3 exit;
                        if (!FindExit(collider, bounds[i], p, radius, out exit)) continue;
                        p = exit;
                    }
                    p.x = 0; pushed = changed = true;
                }
                if (!pushed) break;
            }
            point = Point(p, point.Depth);
            return changed;
        }
        private static bool FindExit(Collider collider, Bounds box, Vector3 p, float radius, out Vector3 exit)
        {
            exit = p; float best = float.MaxValue;
            float reach = box.size.magnitude + (p - box.center).magnitude + radius + 1;
            foreach (Vector3 direction in EscapeDirections)
            {
                RaycastHit hit;
                if (!collider.Raycast(new Ray(p + direction * reach, -direction), out hit, reach + .001f)) continue;
                Vector3 normal = Planar(hit.normal);
                if (normal.sqrMagnitude < .0001f) continue;
                Vector3 candidate = Planar(hit.point + normal.normalized * (radius + .002f));
                float distance = (candidate - p).sqrMagnitude;
                if (distance < best) { best = distance; exit = candidate; }
            }
            return best < float.MaxValue;
        }
    }
}

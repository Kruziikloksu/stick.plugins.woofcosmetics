using System;

namespace StickFight.WoofTail
{
    // Camera-facing strip, with no per-segment corner fans. Pure numeric geometry
    // keeps the mesh construction testable without starting Unity.
    internal sealed class TailRibbon
    {
        internal const int Count = TailMotion.Count;
        internal readonly TailPoint[] Vertices = new TailPoint[Count * 2];
        internal readonly TailPoint[] Centers = new TailPoint[Count];
        internal readonly float[] Radii = new float[Count];
        // Stable thickness for environment clearance. Contact mesh curvature
        // may narrow the drawing, but must not shrink next frame's obstacle probe.
        internal readonly float[] ContactRadii = new float[Count];
        internal float Stretch, WidthScale;
        internal bool Feline;
        internal float CatRootWidth = 1.10f, CatAttachmentRatio = .3f;
        // Keep the buried cross-section inside the native body stroke even
        // with the widest tail. The first 10% still grows to the full root.
        internal static float CatRootInset(float bodyWidth)
        { return Math.Max(.001f,Math.Abs(bodyWidth))*.22f; }
        internal static float CatRootRatio(float bodyWidth,float width,float rootWidth)
        { return Math.Min(.65f,Math.Max(.001f,Math.Abs(bodyWidth))*.52f/Math.Max(.001f,width*rootWidth)); }
        internal const int CapSegments = 12;
        internal readonly TailPoint[] EndCap = new TailPoint[CapSegments + 1];
        private readonly TailPoint[] smoothed = new TailPoint[Count], normals = new TailPoint[Count];
        private readonly float[] arc = new float[Count], caps = new float[Count];
        private readonly float[] previousRadii = new float[Count];
        private readonly TailPoint[] filtered = new TailPoint[Count], filterStage = new TailPoint[Count];
        private TailPoint lastRoot;
        private float lastLength;
        private bool history;
        internal void Invalidate() { history = false; }
        internal void Transport(TailPoint root)
        {
            TailPoint delta = TailPoint.Sub(root, Centers[0]);
            for (int i = 0; i < Count; i++) Centers[i] = TailPoint.Add(Centers[i], delta);
            for (int i = 0; i < Vertices.Length; i++) Vertices[i] = TailPoint.Add(Vertices[i], delta);
            if (Feline) for (int i = 0; i < EndCap.Length; i++) EndCap[i] = TailPoint.Add(EndCap[i], delta);
            lastRoot = root;
        }
        internal void ResumeFromDisplay()
        {
            // Contact may have bent the visible tail away from the free solver.
            // Resume the temporal filter from that visible shape, not from the
            // pre-contact curve. Old-map collision offsets are discarded outside.
            for (int i = 0; i < Count; i++)
            {
                filtered[i] = filterStage[i] = TailPoint.Sub(Centers[i], Centers[0]);
                previousRadii[i] = Radii[i];
            }
            lastRoot = Centers[0]; history = true;
        }
        internal static float Profile(float t)
        { return .50f * (1f - t) * (1f - t) * (1f - t) + .98f * (float)Math.Pow(Math.Max(0, Math.Sin(Math.PI * t)), 1.65); }
        internal static float CatProfile(float t)
        { return CatProfile(t, 1.10f); }
        internal static float CatProfile(float t, float rootWidth)
        {
            // A thick root, a narrower middle and a subtly fuller rear third.
            // Only the short attachment buried under the body narrows (below).
            // The endpoint stays
            // thick: its separate semicircular cap closes the mesh, not a spike.
            if (t < .4f) return Blend(rootWidth, .84f, t / .4f);
            if (t < .75f) return Blend(.84f, 1f, (t - .4f) / .35f);
            return Blend(1f, .90f, (t - .75f) / .25f);
        }
        private static float Blend(float a, float b, float t)
        { t = Math.Max(0, Math.Min(1, t)); return a + (b - a) * t * t * (3 - 2 * t); }

        private void BuildEndCap(TailPoint viewDirection)
        {
            if (!Feline) return;
            int end = Count - 1;
            TailPoint view = Unit(viewDirection, new TailPoint(0, 0, 1));
            TailPoint tangent = TailPoint.Sub(Centers[end], Centers[end - 1]);
            tangent = TailPoint.Sub(tangent, TailPoint.Scale(view, TailPoint.Dot(tangent, view)));
            tangent = Unit(tangent, Cross(normals[end], view));
            for (int i = 0; i <= CapSegments; i++)
            {
                float angle = (float)Math.PI * i / CapSegments;
                TailPoint offset = TailPoint.Add(TailPoint.Scale(normals[end], (float)Math.Cos(angle)),
                    TailPoint.Scale(tangent, (float)Math.Sin(angle)));
                EndCap[i] = TailPoint.Add(Centers[end], TailPoint.Scale(offset, Radii[end]));
            }
        }

        // Collision corrections happen AFTER the temporal/spatial filters so
        // smoothing cannot blend the display back into a surface.
        internal void RebuildContactVertices(TailPoint viewDirection)
        {
            // Contact changes the centerline. Reusing free-shape width caps can
            // leave a pinched cat tip even after the offending bend was removed.
            // The solver reserved clearance for ContactRadii, including its cap.
            if (Feline) Array.Copy(ContactRadii, Radii, Count);
            TailPoint lastNormal = normals[0];
            for (int i = 0; i < Count; i++)
            {
                TailPoint a = TailPoint.Sub(Centers[i], Centers[Math.Max(0, i - 1)]);
                TailPoint b = TailPoint.Sub(Centers[Math.Min(Count - 1, i + 1)], Centers[i]);
                TailPoint normal = Unit(Cross(viewDirection, TailPoint.Add(a, b)), lastNormal);
                if (TailPoint.Dot(normal, lastNormal) < 0) normal = TailPoint.Scale(normal, -1f);
                normals[i] = lastNormal = normal;
                if (i > 0 && i < Count - 1)
                {
                    float la = TailPoint.Distance(a, new TailPoint()), lb = TailPoint.Distance(b, new TailPoint());
                    if (Math.Min(la, lb) < .00001f) { Radii[i] = 0; continue; }
                    float dot = TailPoint.Dot(a, b) / Math.Max(.0000001f, la * lb);
                    float turn = (float)Math.Sqrt(Math.Max(0, (1 - Math.Min(1, dot)) * .5f));
                    // A round cat tail can use 96% of the local bend radius
                    // while retaining a positive inner edge. The old larger
                    // margin unnecessarily pinched the shorter, thicker tail.
                    float allowance=Feline?.48f:.45f;
                    if (turn > .001f) Radii[i] = Math.Min(Radii[i], allowance * Math.Min(la, lb) / turn);
                }
            }
            // Spread local narrowing over neighbours; a single sharp contact
            // must not leave alternating wide fans and pinched sections.
            for (int i = 1; i < Count; i++)
                Radii[i] = Math.Min(Radii[i], Radii[i - 1] + TailPoint.Distance(Centers[i], Centers[i - 1]) * .6f);
            for (int i = Count - 2; i >= 0; i--)
                Radii[i] = Math.Min(Radii[i], Radii[i + 1] + TailPoint.Distance(Centers[i], Centers[i + 1]) * .6f);
            for (int i = 0; i < Count; i++)
            {
                TailPoint side = TailPoint.Scale(normals[i], Radii[i]);
                Vertices[i * 2] = TailPoint.Add(Centers[i], side);
                Vertices[i * 2 + 1] = TailPoint.Sub(Centers[i], side);
            }
            BuildEndCap(viewDirection);
        }
        private static TailPoint Cross(TailPoint a, TailPoint b)
        { return new TailPoint(a.Y * b.Depth - a.Depth * b.Y, a.Depth * b.X - a.X * b.Depth, a.X * b.Y - a.Y * b.X); }
        private static TailPoint Unit(TailPoint v, TailPoint fallback)
        { float n = TailPoint.Distance(v, new TailPoint(0, 0)); return n < .00001f ? fallback : TailPoint.Scale(v, 1f / n); }
        internal void Build(TailPoint[] source, float restLength, float width, TailPoint viewDirection)
        { Build(source, restLength, width, viewDirection, -1); }
        internal void Build(TailPoint[] source, float restLength, float width, TailPoint viewDirection, float deltaTime)
        {
            float dt = TailMotion.Safe(deltaTime, 0, 0, .05f);
            bool animated = deltaTime >= 0;
            bool continuous = animated && history && Math.Abs(lastLength - restLength) < .001f
                && TailPoint.Distance(lastRoot, source[0]) < restLength * 3f;
            // The elastic solver enforces compression/extension bounds. Carry
            // their corrections into the visual curve over a short critically
            // damped transition instead of exposing single-frame projections.
            // Filter relative to the attachment so the root never detaches.
            float rate = 28f, decay = (float)Math.Exp(-rate * dt);
            for (int i = 0; i < Count; i++)
            {
                TailPoint target = TailPoint.Sub(source[i], source[0]);
                if (continuous)
                {
                    TailPoint firstError = TailPoint.Sub(filterStage[i], target);
                    filtered[i] = TailPoint.Add(target, TailPoint.Scale(TailPoint.Add(TailPoint.Sub(filtered[i], target), TailPoint.Scale(firstError, rate * dt)), decay));
                    filterStage[i] = TailPoint.Add(target, TailPoint.Scale(firstError, decay));
                }
                else filtered[i] = filterStage[i] = target;
            }
            lastRoot = source[0]; lastLength = restLength; history = animated;
            // A small spatial filter removes control-point kinks. Reparameterize
            // by actual arc length so compressed samples cannot bunch up.
            smoothed[0] = source[0]; smoothed[Count - 1] = TailPoint.Add(source[0], filtered[Count - 1]);
            for (int i = 1; i < Count - 1; i++)
                smoothed[i] = TailPoint.Add(source[0], TailPoint.Scale(TailPoint.Add(TailPoint.Add(filtered[i - 1], TailPoint.Scale(filtered[i], 2f)), filtered[i + 1]), .25f));
            arc[0] = 0;
            for (int i = 1; i < Count; i++) arc[i] = arc[i - 1] + TailPoint.Distance(smoothed[i], smoothed[i - 1]);
            float total = Math.Max(.0001f, arc[Count - 1]);
            Stretch = total / restLength;
            // Expand when squashed, narrow when stretched. Cap the expansion
            // before a very tight bend can turn the body into a large blob.
            WidthScale = Stretch >= 1f ? (float)Math.Pow(Stretch, -1.2f)
                : Math.Min(1.4f, (float)Math.Pow(Math.Max(.4f, Stretch), -.65f));
            int segment = 1;
            for (int i = 0; i < Count; i++)
            {
                float distance = total * i / (Count - 1);
                while (segment < Count - 1 && arc[segment] < distance) segment++;
                float weight = (distance - arc[segment - 1]) / Math.Max(.000001f, arc[segment] - arc[segment - 1]);
                Centers[i] = TailPoint.Add(smoothed[segment - 1], TailPoint.Scale(TailPoint.Sub(smoothed[segment], smoothed[segment - 1]), weight));
            }
            if (Feline)
            {
                // Spatial/temporal filtering changes a polyline's arc length.
                // A feline tail bends but does not elastically shorten; restore
                // its configured arc before the query-only contact solver runs.
                float visibleArc=0;
                for(int i=1;i<Count;i++)visibleArc+=TailPoint.Distance(Centers[i],Centers[i-1]);
                float scale=restLength/Math.Max(.00001f,visibleArc);
                for(int i=1;i<Count;i++)Centers[i]=TailPoint.Add(Centers[0],TailPoint.Scale(TailPoint.Sub(Centers[i],Centers[0]),scale));
                Stretch=WidthScale=1;
            }
            viewDirection = Unit(viewDirection, new TailPoint(0, 0, 1));
            TailPoint lastNormal = continuous ? normals[0] : Unit(Cross(viewDirection, new TailPoint(1, 0)), new TailPoint(0, 1));
            for (int i = 0; i < Count; i++)
            {
                TailPoint tangent = TailPoint.Sub(Centers[Math.Min(Count - 1, i + 1)], Centers[Math.Max(0, i - 1)]);
                TailPoint normal = Unit(Cross(viewDirection, tangent), lastNormal);
                if (TailPoint.Dot(normal, lastNormal) < 0) normal = TailPoint.Scale(normal, -1f);
                normals[i] = lastNormal = normal;
                float t = (float)i / (Count - 1);
                // Protect the thicker root; body and tip visibly narrow on stretch.
                float thinning = 1f + (WidthScale - 1f) * Math.Min(1f, t / .2f);
                Radii[i] = !Feline && i == Count - 1 ? 0 : width * .5f * (Feline ? CatProfile(t, CatRootWidth) : Profile(t)) * thinning;
                if (Feline && t < .1f)
                    Radii[i] *= Blend(CatAttachmentRatio, 1f, t / .1f);
                ContactRadii[i] = Radii[i];
                caps[i] = Radii[i];
                // Foreshorten smoothly before a section points at the camera.
                // A full-width billboard used to survive until its projected
                // curvature became singular, then collapse in a single frame.
                float tangentLength = TailPoint.Distance(tangent, new TailPoint(0, 0));
                TailPoint projected = TailPoint.Sub(tangent, TailPoint.Scale(viewDirection, TailPoint.Dot(tangent, viewDirection)));
                float visibility = Math.Min(1f, TailPoint.Distance(projected, new TailPoint(0, 0)) / Math.Max(.000001f, tangentLength) / .55f);
                caps[i] *= visibility * visibility * (3f - 2f * visibility);
                if (i > 0 && i < Count - 1)
                {
                    TailPoint a = TailPoint.Sub(Centers[i], Centers[i - 1]), b = TailPoint.Sub(Centers[i + 1], Centers[i]);
                    // Limit width to the screen-space curvature radius, preventing
                    // inside edges from crossing when the strip points at camera.
                    a = TailPoint.Sub(a, TailPoint.Scale(viewDirection, TailPoint.Dot(a, viewDirection)));
                    b = TailPoint.Sub(b, TailPoint.Scale(viewDirection, TailPoint.Dot(b, viewDirection)));
                    float la = TailPoint.Distance(a, new TailPoint(0, 0)), lb = TailPoint.Distance(b, new TailPoint(0, 0));
                    if (la > .00001f && lb > .00001f)
                    {
                        float cosine = TailMotion.Safe(TailPoint.Dot(a, b) / (la * lb), 1, -1, 1);
                        float turn = (float)Math.Sqrt(Math.Max(0, (1f - cosine) * .5f));
                        if (turn > .001f) caps[i] = Math.Min(caps[i], .55f * Math.Min(la, lb) / (2f * turn));
                    }
                    else caps[i] = Math.Min(caps[i], total / (Count - 1) * .2f);
                }
                // A section may narrow promptly for a bend, but should regain
                // its fluff gradually instead of flashing back to full width.
                if (continuous) caps[i] = Math.Min(caps[i], previousRadii[i] + (Radii[i] - previousRadii[i]) * (1f - (float)Math.Exp(-12f * dt)));
            }
            // Spread a tight-bend width limit over its neighbours, avoiding a
            // sudden pinch followed by a wide section (the wrinkled silhouette).
            float slope = Math.Max(total, restLength) / (Count - 1) * .35f * Math.Max(1f, WidthScale);
            for (int i = 1; i < Count; i++) caps[i] = Math.Min(caps[i], caps[i - 1] + slope);
            for (int i = Count - 2; i >= 0; i--) caps[i] = Math.Min(caps[i], caps[i + 1] + slope);
            for (int i = 0; i < Count; i++)
            {
                float smooth = (caps[Math.Max(0, i - 1)] + 2f * caps[i] + caps[Math.Min(Count - 1, i + 1)]) * .25f;
                Radii[i] = Math.Min(caps[i], smooth);
                if (continuous && dt == 0) Radii[i] = previousRadii[i];
                previousRadii[i] = Radii[i];
                TailPoint side = TailPoint.Scale(normals[i], Radii[i]);
                Vertices[i * 2] = TailPoint.Add(Centers[i], side);
                Vertices[i * 2 + 1] = TailPoint.Sub(Centers[i], side);
            }
            BuildEndCap(viewDirection);
        }
    }
}

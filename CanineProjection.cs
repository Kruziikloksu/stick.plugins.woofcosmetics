using System;

namespace StickFight.WoofCosmetics
{
    // One local model: X is left/right, Y is up, Z points out of the muzzle.
    // Every part shares the neck pivot and the same pitch-then-yaw transform.
    // Body roll is the parent transform applied later by CanineHeadVisual.
    internal sealed class CanineProjection
    {
        internal const float PivotY=-.28f;
        private struct Point3
        {
            internal float X,Y,Z;
            internal Point3(float x,float y,float z) { X=x; Y=y; Z=z; }
        }
        private sealed class Part
        {
            internal readonly Point3[] Points=new Point3[96];
            private readonly Point3[] raised=new Point3[96];
            private readonly HeadPoint[] sorted=new HeadPoint[96],hull=new HeadPoint[192];
            internal int Count;
            internal int TipIndex=-1;
            private int hullCount;
            internal void Add(float x,float y,float z) { Add(x,y,z,x,y,z); }
            internal void Add(float x,float y,float z,float raisedX,float raisedY,float raisedZ)
            { Points[Count]=new Point3(x,y,z); raised[Count++]=new Point3(raisedX,raisedY,raisedZ); }
            internal void Project(float yawSin,float yawCos,float pitchSin,float pitchCos,float cheekBlend)
            {
                for(int i=0;i<Count;i++)
                {
                    Point3 p=Points[i];
                    // Frontal pitch needs a shallower rear tip. A profile view
                    // must retain its swept-back apex instead of burying it in
                    // the cranium; blend this correction continuously with yaw.
                    float localBlend=i==TipIndex ? cheekBlend*yawCos*yawCos : cheekBlend;
                    p.X+=(raised[i].X-p.X)*localBlend;
                    p.Y+=(raised[i].Y-p.Y)*localBlend;
                    p.Z+=(raised[i].Z-p.Z)*localBlend;
                    // Correct the diagonal keyform so a single cheek apex
                    // does not add full front and side protrusions together.
                    if(i==TipIndex)
                    {
                        float correction=1/(Math.Abs(yawSin)+Math.Abs(yawCos));
                        p.X*=correction; p.Z*=correction;
                        p.Y-=.025f*Math.Abs(yawSin);
                    }
                    float y=p.Y-PivotY,forward=p.Z*pitchCos-y*pitchSin;
                    sorted[i]=new HeadPoint(p.X*yawCos+forward*yawSin,y*pitchCos+p.Z*pitchSin);
                }
                // Small, fixed buffers: no per-frame garbage or mesh allocation.
                for(int i=1;i<Count;i++)
                {
                    HeadPoint p=sorted[i]; int j=i-1;
                    while(j>=0 && (sorted[j].X>p.X || (sorted[j].X==p.X && sorted[j].Y>p.Y)))
                    { sorted[j+1]=sorted[j]; j--; }
                    sorted[j+1]=p;
                }
                int k=0;
                for(int i=0;i<Count;i++)
                {
                    while(k>=2 && Cross(hull[k-2],hull[k-1],sorted[i])<=.0000001f) k--;
                    hull[k++]=sorted[i];
                }
                int threshold=k+1;
                for(int i=Count-2;i>=0;i--)
                {
                    while(k>=threshold && Cross(hull[k-2],hull[k-1],sorted[i])<=.0000001f) k--;
                    hull[k++]=sorted[i];
                }
                hullCount=k>1 ? k-1 : k;
            }
            private static float Cross(HeadPoint a,HeadPoint b,HeadPoint c)
            { return (b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X); }
            internal float Radius(float x,float y)
            {
                float radius=0;
                for(int i=0;i<hullCount;i++) radius=Math.Max(radius,
                    CanineShape.RayHit(x,y,hull[i],hull[(i+1)%hullCount]));
                return radius;
            }
        }
        private readonly Part[] parts={new Part(),new Part(),new Part(),new Part(),new Part(),new Part(),new Part(),new Part()};
        private readonly HeadPoint[] rays=new HeadPoint[CanineShape.Samples];
        private float cachedMuzzle=-1,cachedThickness=-1,cachedEarHeight=-1,cachedEarWidth=-1;
        private static readonly float[] RingY={-.44f,-.34f,-.20f,.08f,.36f,.48f,.51f};
        private static readonly float[] RingWidth={.05f,.24f,.36f,.43f,.35f,.19f,.02f};
        private static readonly float[] RingBack={.06f,.24f,.36f,.43f,.39f,.23f,.04f};
        private static readonly float[] RingFront={.04f,.15f,.23f,.29f,.24f,.13f,.03f};
        private static readonly float[] CapX={-.6f,.6f,1,1,.6f,-.6f,-1,-1};
        private static readonly float[] CapY={1,1,.78f,.22f,0,0,.22f,.78f};

        internal CanineProjection()
        {
            for(int i=0;i<rays.Length;i++)
            {
                double angle=Math.PI*.5+i*Math.PI*2/rays.Length;
                rays[i]=new HeadPoint((float)Math.Cos(angle),(float)Math.Sin(angle));
            }
        }
        private void Model(float muzzle,float thickness,float earHeight,float earWidth)
        {
            if(muzzle==cachedMuzzle && thickness==cachedThickness && earHeight==cachedEarHeight && earWidth==cachedEarWidth) return;
            cachedMuzzle=muzzle; cachedThickness=thickness; cachedEarHeight=earHeight; cachedEarWidth=earWidth;
            foreach(Part part in parts) { part.Count=0; part.TipIndex=-1; }
            // Cranium only. It contains no side-view nose to blend against a
            // second frontal nose. The single muzzle below is used at all angles.
            for(int ring=0;ring<RingY.Length;ring++)
            for(int i=0;i<12;i++)
            {
                double angle=i*Math.PI/6;
                float x=(float)Math.Cos(angle),z=(float)Math.Sin(angle);
                parts[0].Add(x*RingWidth[ring],RingY[ring],z*(z<0 ? RingBack[ring] : RingFront[ring]));
            }
            for(int i=0;i<16;i++)
            {
                bool tip=i>=8; int cap=i%8;
                float width=tip ? .22f : .30f;
                float low=-.27f-.07f*thickness,high=tip ? .06f+.05f*thickness : .22f;
                float depth=tip ? .46f+muzzle-.20f*(1-CapY[cap])-.035f*CapX[cap]*CapX[cap] : .16f;
                parts[1].Add(CapX[cap]*width,low+(high-low)*CapY[cap],depth);
            }
            for(int ear=0;ear<2;ear++)
            {
                float sign=ear==0 ? -1 : 1;
                float pivot=sign*.24f;
                float a=Math.Max(-.34f,Math.Min(.34f,pivot-earWidth*.5f));
                float b=Math.Max(-.34f,Math.Min(.34f,pivot+earWidth*.5f));
                for(int layer=0;layer<2;layer++)
                {
                    float depth=layer==0 ? -.14f : .14f;
                    parts[2+ear].Add(a,.27f,-.12f+depth);
                    parts[2+ear].Add(b,.27f,-.12f+depth);
                    parts[2+ear].Add(pivot+sign*earHeight*.309017f,.27f+earHeight*.951057f,-.18f-.22f*earHeight+depth*.18f);
                }
            }
            // Four solid triangular cheek masses. No ring/arc samples exist in
            // any pose. Three embedded root vertices and one apex form each
            // tetrahedron, preserving broad roots and the two-layer silhouette.
            for(int tuft=0;tuft<2;tuft++)
            for(int cheek=0;cheek<2;cheek++)
            {
                float y=tuft==0 ? 0 : -.18f;
                float width=tuft==0 ? .62f : .68f,back=tuft==0 ? .65f : .70f;
                float sign=cheek==0 ? -1 : 1;
                Part part=parts[4+tuft*2+cheek];
                part.Add(0,PivotY,0);
                part.Add(sign*.37f,y+.13f,-.20f);
                part.Add(sign*.30f,y-.13f,-.20f);
                part.TipIndex=part.Count;
                part.Add(sign*width,y,-back-.015f,sign*width,y,-.30f);
            }
        }
        internal void Build(float facing,float elevation,float muzzle,float thickness,float earHeight,float earWidth,HeadPoint[] output)
        {
            Model(muzzle,thickness,earHeight,earWidth);
            double yaw=facing*Math.PI*.5,pitch=elevation*Math.PI/180;
            float ys=(float)Math.Sin(yaw),yc=(float)Math.Cos(yaw),ps=(float)Math.Sin(pitch),pc=(float)Math.Cos(pitch);
            float cheekBlend=Math.Min(1,Math.Abs(elevation)/45);
            cheekBlend=cheekBlend*cheekBlend*(3-2*cheekBlend);
            foreach(Part part in parts) part.Project(ys,yc,ps,pc,cheekBlend);
            for(int i=0;i<output.Length;i++)
            {
                HeadPoint ray=rays[i]; float radius=0;
                foreach(Part part in parts) radius=Math.Max(radius,part.Radius(ray.X,ray.Y));
                output[i]=new HeadPoint(ray.X*radius,PivotY+ray.Y*radius);
            }
        }
        // Exposes the same transform for geometric regression tests/landmarks.
        internal static HeadPoint ProjectPoint(float x,float y,float z,float facing,float elevation)
        {
            double yaw=facing*Math.PI*.5,pitch=elevation*Math.PI/180;
            float ps=(float)Math.Sin(pitch),pc=(float)Math.Cos(pitch);
            y-=PivotY;
            return new HeadPoint(x*(float)Math.Cos(yaw)+(z*pc-y*ps)*(float)Math.Sin(yaw),PivotY+y*pc+z*ps);
        }
    }
}

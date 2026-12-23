using System;

namespace StickFight.WoofCosmetics
{
    // Approved level-view silhouettes and anatomical depth deformation share
    // one neck-centred frame. Profile pitch keeps the approved outline intact;
    // frontal pitch exposes the short muzzle and receding ears of TigerVolume.
    internal sealed class TigerProjection
    {
        private const int Count=CanineShape.Samples;
        private readonly TigerVolume volume=new TigerVolume();
        private readonly HeadPoint[] cage=new HeadPoint[Count],rays=new HeadPoint[Count];
        private readonly float[] angles=new float[Count],radius=new float[Count];
        internal HeadPoint FanCenter;
        internal TigerProjection()
        {
            for(int i=0;i<Count;i++)
            {double a=Math.PI*.5+i*Math.PI*2/Count;rays[i]=new HeadPoint((float)Math.Cos(a),(float)Math.Sin(a));}
        }
        private static float Hermite(float a,float b,float ma,float mb,float t)
        {return (2*t*t*t-3*t*t+1)*a+(t*t*t-2*t*t+t)*ma+(-2*t*t*t+3*t*t)*b+(t*t*t-t*t)*mb;}
        private static HeadPoint Form(int index,float facing)
        {
            HeadPoint a=TigerKeyforms.Front[index],b=TigerKeyforms.Oblique[index],c=TigerKeyforms.Profile[index];
            float mx=(c.X-a.X)*.5f,my=(c.Y-a.Y)*.5f;
            if(facing<=.5f)return new HeadPoint(Hermite(a.X,b.X,0,mx,facing*2),Hermite(a.Y,b.Y,0,my,facing*2));
            float t=(facing-.5f)*2;
            return new HeadPoint(Hermite(b.X,c.X,mx,0,t),Hermite(b.Y,c.Y,my,0,t));
        }
        // Rear silhouette follows the user's redline: a sloping nape, two
        // distinct rear-facing tufts, then short neck tips. Interpolate the
        // contour itself, rather than bending an offset around old notches.
        private static readonly int[] RearLandmarks={264,270,278,285,290,296,300,306,312,320,328,336,342,348,352,356,360,365,376,384};
        private static readonly HeadPoint[] RearPoints={
            new HeadPoint(-.080f,.355f),new HeadPoint(-.138f,.333f),
            new HeadPoint(-.239f,.246f),new HeadPoint(-.319f,.210f),
            new HeadPoint(-.370f,.167f),new HeadPoint(-.514f,.058f),
            new HeadPoint(-.478f,.022f),new HeadPoint(-.435f,0),
            new HeadPoint(-.377f,-.043f),new HeadPoint(-.464f,-.123f),
            new HeadPoint(-.594f,-.232f),new HeadPoint(-.449f,-.239f),
            new HeadPoint(-.464f,-.319f),new HeadPoint(-.493f,-.493f),
            new HeadPoint(-.442f,-.449f),new HeadPoint(-.413f,-.406f),
            new HeadPoint(-.377f,-.384f),new HeadPoint(-.362f,-.507f),
            new HeadPoint(-.08f,-.48f),
            new HeadPoint(0,-.52f)
        };
        private static HeadPoint RearContour(int index)
        {
            for(int i=1;i<RearLandmarks.Length;i++)
                if(index>=RearLandmarks[i-1]&&index<=RearLandmarks[i])
                {
                    float t=(float)(index-RearLandmarks[i-1])/(RearLandmarks[i]-RearLandmarks[i-1]);
                    HeadPoint a=RearPoints[i-1],b=RearPoints[i];
                    return new HeadPoint(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t);
                }
            return TigerKeyforms.Profile[index];
        }
        internal void Build(float facing,float elevation,float muzzle,float thickness,float earHeight,float earWidth,float width,float cheek,HeadPoint[] output)
        {
            elevation=TigerAttachment.PoseElevation(facing,elevation);
            float turn=Math.Min(1,Math.Abs(facing));
            float yc=(float)Math.Cos(turn*Math.PI*.5),ys=(float)Math.Sin(turn*Math.PI*.5);
            float rearWeight=Math.Max(0,Math.Min(1,(turn-.35f)/.65f));
            rearWeight=rearWeight*rearWeight*(3-2*rearWeight);
            // Rear neck notches are hidden by rays cast from the low neck
            // pivot. Move only the sampling/fan centre into the side skull;
            // anatomical rotation and attachment still use the neck pivot.
            float centerBlend=Math.Max(0,(turn-.5f)*2);centerBlend=centerBlend*centerBlend*(3-2*centerBlend);
            float neutralCenterY=CanineProjection.PivotY+.28f*centerBlend;
            FanCenter=new HeadPoint(0,neutralCenterY);
            for(int i=0;i<Count;i++)
            {
                int j=facing<0?(Count-i)%Count:i;
                HeadPoint point=Form(j,turn),front=TigerKeyforms.Front[j];
                float x=point.X,y=point.Y,ear=TigerKeyforms.Ear[j],fur=TigerKeyforms.Tuft[j],sign=front.X>=0?1:-1;
                HeadPoint rear=RearContour(j),profile=TigerKeyforms.Profile[j];
                x+=(rear.X-profile.X)*rearWeight;
                y+=(rear.Y-profile.Y)*rearWeight;
                x*=1+(width-1)*yc*yc;
                x+=(earWidth-.28f)*ear*sign*(.5f*yc+.18f*ys);
                y+=(earHeight-.44f)*ear*.65f;
                x+=(cheek-1)*.14f*fur*sign*(sign>0?yc*yc:1);
                float nose=Math.Max(0,Math.Min(1,(point.X-.08f)/.45f))*ys*ys;
                x+=(muzzle-.44f)*nose;
                y=-.30f+(y+.30f)*(1+(thickness-1)*nose);
                if(facing<0)x=-x;
                y-=neutralCenterY;
                cage[i]=new HeadPoint(x,y);
                angles[i]=(float)((Math.Atan2(y,x)-Math.PI*.5)*Count/(Math.PI*2));radius[i]=0;
            }
            Rasterize();
            if(Math.Abs(elevation)<.00001f)
            {
                for(int i=0;i<Count;i++)output[i]=new HeadPoint(rays[i].X*Math.Max(.012f,radius[i]),neutralCenterY+rays[i].Y*Math.Max(.012f,radius[i]));
                FlattenChin(turn,output);
                return;
            }
            // In profile pitch is an in-plane rotation of the approved outline.
            // Preserve that exact shape; gradually introduce depth deformation
            // as the head faces the camera, in the same neck-centred frame.
            double angle=elevation*ys*(facing<0?-1:1)*Math.PI/180;
            float sn=(float)Math.Sin(angle),cs=(float)Math.Cos(angle);
            float centerOffset=neutralCenterY-CanineProjection.PivotY;
            FanCenter=new HeadPoint(-centerOffset*sn,CanineProjection.PivotY+centerOffset*cs);
            volume.Build(facing,elevation,muzzle,thickness,earHeight,earWidth,width,cheek,radius,neutralCenterY,FanCenter,output);
            for(int i=0;i<Count;i++)
            {
                HeadPoint p=cage[i];float x=p.X*cs-p.Y*sn,y=p.X*sn+p.Y*cs;
                cage[i]=new HeadPoint(x,y);angles[i]=(float)((Math.Atan2(y,x)-Math.PI*.5)*Count/(Math.PI*2));radius[i]=0;
            }
            Rasterize();float pitchBlend=Math.Min(1,Math.Abs(elevation)/20);pitchBlend=pitchBlend*pitchBlend*(3-2*pitchBlend);
            float depthWeight=yc*yc*yc*yc*pitchBlend;
            for(int i=0;i<Count;i++)
            {
                float x=output[i].X-FanCenter.X,y=output[i].Y-FanCenter.Y;
                float r=depthWeight*(float)Math.Sqrt(x*x+y*y)+(1-depthWeight)*radius[i];
                output[i]=new HeadPoint(FanCenter.X+rays[i].X*r,FanCenter.Y+rays[i].Y*r);
            }
            FlattenChin(turn,output);

        }
        private static void FlattenChin(float turn,HeadPoint[] outline)
        {
            // Frontal tiger chin has a broad, short lower edge. Fade out by
            // the approved oblique keyform, leaving both side views intact.
            float t=Math.Min(1,turn*2),weight=1-t*t*(3-2*t);
            if(weight<=0)return;
            float low=float.MaxValue;
            for(int i=0;i<outline.Length;i++)low=Math.Min(low,outline[i].Y);
            float floor=Math.Min(CanineProjection.PivotY-.035f,low+.055f*weight);
            for(int i=0;i<outline.Length;i++)
            {
                HeadPoint p=outline[i];
                if(p.Y<floor)
                {
                    // Intersect the existing fan ray with the chin plane;
                    // retaining X would reverse adjacent clipped triangles.
                    p.X*=(floor-CanineProjection.PivotY)/(p.Y-CanineProjection.PivotY);p.Y=floor;
                }
                float lower=Math.Max(0,Math.Min(1,(-p.Y-.26f)/.20f));
                p.X*=1-.12f*weight*lower;
                outline[i]=p;
            }
        }
        private void Rasterize()
        {
            // Each straight edge only intersects rays within its angular span.
            // This resolves occluded/collapsed keyform segments without an
            // O(samples squared) scan or per-frame lists/mesh allocations.
            for(int i=0;i<Count;i++)
            {
                int next=(i+1)%Count;float a=angles[i],b=angles[next];
                if(b-a>Count*.5f)a+=Count;else if(a-b>Count*.5f)b+=Count;
                int begin=(int)Math.Ceiling(Math.Min(a,b)-.0001f),end=(int)Math.Floor(Math.Max(a,b)+.0001f);
                for(int n=begin;n<=end;n++)
                {
                    int ray=n%Count;if(ray<0)ray+=Count;
                    HeadPoint direction=rays[ray];
                    float hit=CanineShape.RayHit(direction.X,direction.Y,cage[i],cage[next]);
                    if(hit>radius[ray])radius[ray]=hit;
                }
            }
        }

    }
}

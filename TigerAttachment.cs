using System;
namespace StickFight.WoofCosmetics
{
    internal static class TigerAttachment
    {
        // Fur continues from the rear neck contour into the throat side.
        // The roots overlap the upper neck; the tips follow its boundary
        // instead of forming a narrow group directly under the skull.
        internal static readonly HeadPoint Center=new HeadPoint(0,.175f);
        internal static readonly HeadPoint[] Fur={
            new HeadPoint(-.25f,.23f),new HeadPoint(.25f,.23f),
            new HeadPoint(.28f,.05f),new HeadPoint(.32f,-.04f),
            new HeadPoint(.25f,-.035f),new HeadPoint(.25f,-.18f),
            new HeadPoint(.18f,-.105f),new HeadPoint(.17f,-.29f),
            new HeadPoint(.08f,-.20f),new HeadPoint(.035f,-.285f),
            new HeadPoint(-.035f,-.285f),new HeadPoint(-.08f,-.20f),
            new HeadPoint(-.17f,-.29f),new HeadPoint(-.18f,-.105f),
            new HeadPoint(-.25f,-.18f),new HeadPoint(-.25f,-.035f),
            new HeadPoint(-.32f,-.04f),new HeadPoint(-.28f,.05f)
        };
        private static readonly HeadPoint[] SideFur={
            new HeadPoint(-.04f,.23f),new HeadPoint(.29f,.14f),
            new HeadPoint(.27f,.01f),new HeadPoint(.27f,-.12f),
            new HeadPoint(.205f,-.055f),new HeadPoint(.21f,-.235f),
            new HeadPoint(.14f,-.165f),new HeadPoint(.12f,-.31f),
            new HeadPoint(.07f,-.22f),new HeadPoint(.03f,-.29f),
            new HeadPoint(-.03f,-.28f),new HeadPoint(-.06f,-.20f),
            new HeadPoint(-.12f,-.31f),new HeadPoint(-.105f,-.14f),
            new HeadPoint(-.18f,-.215f),new HeadPoint(-.10f,-.025f),
            new HeadPoint(-.14f,0),new HeadPoint(-.075f,.13f)
        };
        internal static HeadPoint NeckPoint(int index,float facing)
        {
            int j=facing<0?(1-index+Fur.Length)%Fur.Length:index;
            float t=Math.Min(1,Math.Abs(facing));t=t*t*(3-2*t);
            HeadPoint a=Fur[j],b=SideFur[j];
            return new HeadPoint((a.X+(b.X-a.X)*t)*(facing<0?-1:1),a.Y+(b.Y-a.Y)*t);
        }
        internal static float NeckX(HeadPoint point,float width,float neckHalfWidth)
        {
            if(point.X==0)return 0;
            // Only the two inner endpoints meet the body stroke. Keep the
            // little outer tuft tips intact instead of tapering every vertex.
            if(Math.Abs(point.X)<.05f&&point.Y<-.20f)
            {
                float inner=Math.Min(neckHalfWidth,width*.055f);
                return point.X<0?-inner:inner;
            }
            return point.X*width;
        }
        internal static HeadPoint HeadOffset(float facing,float elevation)
        {
            elevation=PoseElevation(facing,elevation);
            double pitch=elevation*Math.PI/180;
            return new HeadPoint(.20f*(float)(Math.Sin(facing*Math.PI*.5)*Math.Cos(pitch)),.20f*(float)Math.Sin(pitch));
        }
        internal static float PoseElevation(float facing,float elevation)
        {
            // Lift the resting profile slightly without changing the frontal
            // keyform or extending the existing up/down aim endpoints.
            float side=(float)Math.Sin(Math.Min(1,Math.Abs(facing))*Math.PI*.5);
            float t=Math.Min(1,Math.Abs(elevation)/45f);
            return elevation+6f*side*side*(1-t*t*(3-2*t));
        }
    }
}

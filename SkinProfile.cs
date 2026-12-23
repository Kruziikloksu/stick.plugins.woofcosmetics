using System;
namespace StickFight.WoofCosmetics
{
    internal enum SkinValue { TailLength, TailWidth, TailSway, TailDepth, TailRoot, TailBounce, CatLength, CatWidth, CatSway, CatDepth, CatRoot, CatCurl, CatResponse, CatRootWidth, CatVariation, CatFlexibility, CatGestureStrength, CatGestureMin, CatGestureMax, CatPostureMin, CatPostureMax, CatTransition, EarWidth, EarHeight, EarSpread, EarTilt, HeadScale, MuzzleLength, MuzzleThickness, HeadEarHeight, HeadEarWidth, HeadFollow, HeadResponse, HeadAimStrength, HeadAimLimit, HeadAimDownLimit, HeadAimResponse, HeadAimTurnResponse, RabbitEarLength, RabbitEarWidth, RabbitEarSpread, RabbitEarTilt, RabbitEarStiffness, RabbitEarDamping, RabbitEarInertia, RabbitEarResponse, RabbitTailSize, RabbitTailRoot, RabbitTailOffset, RabbitTailResponse, TigerScale, TigerMuzzleLength, TigerMuzzleThickness, TigerEarHeight, TigerEarWidth, TigerFollow, TigerResponse, TigerAimStrength, TigerAimLimit, TigerAimDownLimit, TigerAimResponse, TigerAimTurnResponse, TigerFaceWidth, TigerCheekSize, Count }
    internal sealed class SkinProfile
    {
        internal const byte Tail=1, Cat=2, Ears=4, Head=8, TailEnvironment=16, CatEnvironment=32, Gestures=64;
        internal byte Flags, Pose, Rabbit;
        // Sentinel derives the style from flags; unknown explicit IDs render as original.
        internal ushort HeadId=ushort.MaxValue, TailId=ushort.MaxValue;
        internal const byte RabbitHead=1, RabbitTail=2, RabbitEnvironment=4;
        internal bool HasRabbit(byte flag){return (Rabbit&flag)!=0;}
        internal bool Tiger {get{return HeadId==4;}}
        internal bool MeshHead {get{return Tiger||Has(Head);}}
        internal bool Active(int i){return Module[i]==130?Tiger:Module[i]==128?HasRabbit(RabbitHead):Module[i]==129?HasRabbit(RabbitTail):Has(Module[i]);}
        internal readonly float[] Values=(float[])Defaults.Clone();
        // Local render/config values. The unified wire uses stable per-style
        // field IDs and thousandths, independent of these range tables. The
        // released v2 range mapping is frozen in LegacySkinProtocol.
        internal static readonly float[] Defaults={1.32f,0.3f,1f,0.04f,0.16f,1.35f,0.9f,0.131f,0.7f,0.04f,0.16f,1f,0.24f,1.174f,0.65f,1f,2f,2.5f,8f,4f,11f,2.5f,0.5f,0.7f,0.22f,15f,1f,0.36f,1.25f,0.75f,0.48f,0.7f,0.1f,1f,45f,45f,0.08f,0.18f,1.996f,0.32f,0.22f,10f,30f,0.48f,1.8f,0.1f,0.178f,0f,0.12f,0.13f,1.35f,0.44f,1.0f,0.44f,0.28f,0.7f,0.1f,1.0f,45.0f,45.0f,0.08f,0.18f,1.0f,1.0f};
        internal static readonly float[] Minimum={0.25f,0.08f,0f,0.01f,0f,0.25f,0.25f,0.035f,0f,0.01f,0f,0f,0.1f,1f,0f,0f,0f,0.1f,0.1f,0.1f,0.1f,0.5f,0.1f,0.2f,0.15f,-30f,0.6f,0.1f,0.5f,0.15f,0.25f,0f,0.02f,0f,0f,0f,0.02f,0.06f,0.5f,0.15f,0.1f,0f,8f,0.12f,0f,0.04f,0.08f,0f,0f,0.04f,0.6f,0.22f,0.7f,0.28f,0.18f,0.0f,0.02f,0.0f,0.0f,0.0f,0.02f,0.06f,0.8f,0.5f};
        internal static readonly float[] Maximum={2.5f,0.9f,3f,0.2f,1f,3f,2.5f,0.3f,3f,0.2f,1f,1.5f,0.6f,1.4f,1f,2f,4f,60f,60f,60f,60f,8f,0.5f,0.7f,0.4f,30f,1.8f,0.65f,1.8f,1.2f,0.7f,1f,0.5f,1f,120f,70f,0.5f,0.6f,2.5f,0.65f,0.4f,40f,80f,1f,8f,0.4f,0.45f,0.65f,0.2f,0.5f,1.8f,0.6f,1.3f,0.64f,0.4f,1.0f,0.5f,1.0f,120.0f,70.0f,0.5f,0.6f,1.25f,1.5f};
        internal static readonly byte[] Module={1,1,1,1,1,1,2,2,2,2,2,2,2,2,2,2,2,2,2,2,2,2,4,4,4,4,8,8,8,8,8,8,8,8,8,8,8,8,128,128,128,128,128,128,128,128,129,129,129,129,130,130,130,130,130,130,130,130,130,130,130,130,130,130};
        internal static readonly SkinProfile Empty=new SkinProfile();
        internal bool Has(byte flag){return (Flags&flag)!=0;}
        internal bool Any {get{return Tiger||(Flags&15)!=0||(Rabbit&3)!=0;}}
        internal float Get(SkinValue value){return Values[(int)value];}
    }
}

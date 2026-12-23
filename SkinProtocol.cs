using System;
using System.IO;

namespace StickFight.WoofCosmetics
{
    // Stable complete snapshot. New styles extend records, not the envelope or
    // discovery key. The already released 1.8.2 layout is a frozen adapter.
    internal static class SkinProtocol
    {
        internal const string Capability="sftg.woof.skin",LegacyCapability="sftg.woof.v2";
        internal const int Channel=19474,MaxPacket=512;
        private const uint Magic=0x53464F57; // WOFS
        private sealed class Style
        {
            internal readonly byte Part;internal readonly ushort Id;
            internal readonly SkinValue[] Values;
            internal Style(byte part,ushort id,params SkinValue[] values){Part=part;Id=id;Values=values;}
        }
        // Field IDs are explicit list positions + 1. Never reorder or reuse;
        // append optional fields only. 0 = options, 250 = cat posture.
        private static readonly Style[] Styles={
            new Style(1,1,SkinValue.EarWidth,SkinValue.EarHeight,SkinValue.EarSpread,SkinValue.EarTilt),
            new Style(1,2,SkinValue.HeadScale,SkinValue.MuzzleLength,SkinValue.MuzzleThickness,SkinValue.HeadEarHeight,SkinValue.HeadEarWidth,SkinValue.HeadFollow,SkinValue.HeadResponse,SkinValue.HeadAimStrength,SkinValue.HeadAimLimit,SkinValue.HeadAimDownLimit,SkinValue.HeadAimResponse,SkinValue.HeadAimTurnResponse),
            new Style(1,3,SkinValue.RabbitEarLength,SkinValue.RabbitEarWidth,SkinValue.RabbitEarSpread,SkinValue.RabbitEarTilt,SkinValue.RabbitEarStiffness,SkinValue.RabbitEarDamping,SkinValue.RabbitEarInertia,SkinValue.RabbitEarResponse),
            new Style(1,4,SkinValue.TigerScale,SkinValue.TigerMuzzleLength,SkinValue.TigerMuzzleThickness,SkinValue.TigerEarHeight,SkinValue.TigerEarWidth,SkinValue.TigerFollow,SkinValue.TigerResponse,SkinValue.TigerAimStrength,SkinValue.TigerAimLimit,SkinValue.TigerAimDownLimit,SkinValue.TigerAimResponse,SkinValue.TigerAimTurnResponse,SkinValue.TigerFaceWidth,SkinValue.TigerCheekSize),
            new Style(2,1,SkinValue.TailLength,SkinValue.TailWidth,SkinValue.TailSway,SkinValue.TailDepth,SkinValue.TailRoot,SkinValue.TailBounce),
            new Style(2,2,SkinValue.CatLength,SkinValue.CatWidth,SkinValue.CatSway,SkinValue.CatDepth,SkinValue.CatRoot,SkinValue.CatCurl,SkinValue.CatResponse,SkinValue.CatRootWidth,SkinValue.CatVariation,SkinValue.CatFlexibility,SkinValue.CatGestureStrength,SkinValue.CatGestureMin,SkinValue.CatGestureMax,SkinValue.CatPostureMin,SkinValue.CatPostureMax,SkinValue.CatTransition),
            new Style(2,3,SkinValue.RabbitTailSize,SkinValue.RabbitTailRoot,SkinValue.RabbitTailOffset,SkinValue.RabbitTailResponse)
        };
        private static Style Find(byte part,ushort id){foreach(Style s in Styles)if(s.Part==part&&s.Id==id)return s;return null;}
        internal static byte Flags(SkinProfile p){return LegacySkinProtocol.Flags(p);}
        internal static byte RabbitFlags(SkinProfile p){return LegacySkinProtocol.RabbitFlags(p);}
        internal static bool Newer(uint value,uint old){return unchecked((int)(value-old))>0;}
        internal static bool Same(byte[] a,byte[] b){return LegacySkinProtocol.Same(a,b);}
        // The request has no style data; retain the released control message.
        internal static byte[] Request(ulong lobby,ulong sender,ulong recipient){return LegacySkinProtocol.Request(lobby,sender,recipient);}
        internal static bool IsRequest(byte[] bytes,int size,ulong lobby,ulong sender,ulong recipient)
        {return LegacySkinProtocol.IsRequest(bytes,size,lobby,sender,recipient);}
        private static ushort Id(SkinProfile p,byte part)
        {
            if(part==1)
            {
                if(p.HeadId!=ushort.MaxValue)return p.HeadId;
                return p.HasRabbit(SkinProfile.RabbitHead)?(ushort)3:p.Has(SkinProfile.Head)?(ushort)2:p.Has(SkinProfile.Ears)?(ushort)1:(ushort)0;
            }
            if(p.TailId!=ushort.MaxValue)return p.TailId;
            return p.HasRabbit(SkinProfile.RabbitTail)?(ushort)3:p.Has(SkinProfile.Cat)?(ushort)2:p.Has(SkinProfile.Tail)?(ushort)1:(ushort)0;
        }
        private static byte Options(SkinProfile p,Style s)
        {
            if(s.Part==1&&s.Id==3)return p.HasRabbit(SkinProfile.RabbitEnvironment)?(byte)1:(byte)0;
            if(s.Part==2&&s.Id==1)return p.Has(SkinProfile.TailEnvironment)?(byte)1:(byte)0;
            if(s.Part==2&&s.Id==2)return (byte)((p.Has(SkinProfile.CatEnvironment)?1:0)|(p.Has(SkinProfile.Gestures)?2:0));
            return 0;
        }
        private static void Enable(SkinProfile p,Style s,byte options)
        {
            if(s.Part==1)
            {
                if(s.Id==1)p.Flags|=SkinProfile.Ears;
                else if(s.Id==2)p.Flags|=SkinProfile.Head;
                else if(s.Id==3){p.Rabbit|=SkinProfile.RabbitHead;if((options&1)!=0)p.Rabbit|=SkinProfile.RabbitEnvironment;}
            }
            else
            {
                if(s.Id==1){p.Flags|=SkinProfile.Tail;if((options&1)!=0)p.Flags|=SkinProfile.TailEnvironment;}
                else if(s.Id==2){p.Flags|=SkinProfile.Cat;if((options&1)!=0)p.Flags|=SkinProfile.CatEnvironment;if((options&2)!=0)p.Flags|=SkinProfile.Gestures;}
                else if(s.Id==3)p.Rabbit|=SkinProfile.RabbitTail;
            }
        }
        internal static byte[] EncodeLegacy(ulong lobby,ulong sender,ulong recipient,uint revision,byte slots,SkinProfile p)
        {
            SkinProfile view=new SkinProfile();
            Array.Copy(p.Values,view.Values,Math.Min(p.Values.Length,view.Values.Length));view.Pose=p.Pose;
            for(byte part=1;part<=2;part++)
            {
                ushort id=Id(p,part);
                // The released client knows exactly IDs 1..3 for each part;
                // adding a future codec must never extend this projection.
                Style s=id<=3?Find(part,id):null;if(s!=null)Enable(view,s,Options(p,s));
            }
            return LegacySkinProtocol.Encode(lobby,sender,recipient,revision,slots,view);
        }
        internal static byte[] Encode(ulong lobby,ulong sender,ulong recipient,uint revision,byte slots,SkinProfile p)
        {
            if((slots&240)!=0)throw new ArgumentException("Invalid player slots");
            using(MemoryStream stream=new MemoryStream())using(BinaryWriter writer=new BinaryWriter(stream))
            {
                writer.Write(Magic);writer.Write(lobby);writer.Write(sender);writer.Write(recipient);writer.Write(revision);writer.Write(slots);writer.Write((ushort)0);
                if(slots!=0)for(byte part=1;part<=2;part++)
                {
                    ushort id=Id(p,part);Style s=Find(part,id);
                    writer.Write(part);writer.Write(id);long lengthPosition=stream.Position;writer.Write((ushort)0);long begin=stream.Position;
                    if(s!=null)
                    {
                        if((s.Part==1&&s.Id==3)||(s.Part==2&&(s.Id==1||s.Id==2)))
                        {writer.Write((byte)0);writer.Write((byte)1);writer.Write(Options(p,s));}
                        if(s.Part==2&&s.Id==2){writer.Write((byte)250);writer.Write((byte)1);writer.Write((byte)Math.Min(6,(int)p.Pose));}
                        for(int i=0;i<s.Values.Length;i++)
                        {
                            int key=(int)s.Values[i];float value=p.Values[key];
                            if(float.IsNaN(value)||float.IsInfinity(value))value=SkinProfile.Defaults[key];
                            value=Math.Max(SkinProfile.Minimum[key],Math.Min(SkinProfile.Maximum[key],value));
                            int scaled=(int)Math.Round(value*1000.0,MidpointRounding.AwayFromZero);
                            uint packed=unchecked((uint)((scaled<<1)^(scaled>>31)));
                            int n=1;for(uint rest=packed>>7;rest!=0;rest>>=7)n++;
                            writer.Write((byte)(i+1));writer.Write((byte)n);
                            do{byte b=(byte)(packed&127);packed>>=7;writer.Write((byte)(b|(packed!=0?128:0)));}while(packed!=0);
                        }
                    }
                    long end=stream.Position;stream.Position=lengthPosition;writer.Write((ushort)(end-begin));stream.Position=end;
                }
                long size=stream.Length;if(size>MaxPacket)throw new InvalidOperationException("Skin snapshot exceeds fixed packet budget");
                stream.Position=33;writer.Write((ushort)(size-35));return stream.ToArray();
            }
        }
        private static bool Integer(byte[] bytes,int start,int length,out int value)
        {
            value=0;if(length<1||length>5)return false;uint packed=0;
            for(int i=0;i<length;i++)
            {
                byte b=bytes[start+i];bool last=i==length-1;
                if(((b&128)==0)!=last||(i==4&&(b&240)!=0)||(last&&i>0&&b==0))return false;
                packed|=(uint)(b&127)<<(i*7);
            }
            value=unchecked((int)(packed>>1)^-((int)packed&1));return true;
        }
        internal static bool Decode(byte[] bytes,int size,ulong lobby,ulong sender,ulong recipient,out uint revision,out byte slots,out SkinProfile profile)
        {
            revision=0;slots=0;profile=null;
            if(bytes==null||size<35||size>MaxPacket||size>bytes.Length||sender==0||recipient==0)return false;
            if(BitConverter.ToUInt32(bytes,0)!=Magic)return LegacySkinProtocol.Decode(bytes,size,lobby,sender,recipient,out revision,out slots,out profile);
            if(BitConverter.ToUInt64(bytes,4)!=lobby||BitConverter.ToUInt64(bytes,12)!=sender||BitConverter.ToUInt64(bytes,20)!=recipient)return false;
            byte mask=bytes[32];if((mask&240)!=0||BitConverter.ToUInt16(bytes,33)!=size-35||(mask==0&&size!=35))return false;
            SkinProfile parsed=new SkinProfile();bool[] parts=new bool[256];int cursor=35;
            while(cursor<size)
            {
                if(size-cursor<5)return false;
                byte part=bytes[cursor];ushort id=BitConverter.ToUInt16(bytes,cursor+1);int count=BitConverter.ToUInt16(bytes,cursor+3);cursor+=5;
                if(part==0||id==ushort.MaxValue||parts[part]||count>size-cursor)return false;
                parts[part]=true;int end=cursor+count;
                if(part==1)parsed.HeadId=id;else if(part==2)parsed.TailId=id;
                Style s=Find(part,id);
                if(s==null){cursor=end;continue;}
                bool[] seen=new bool[256];byte options=0;
                while(cursor<end)
                {
                    if(end-cursor<2)return false;
                    byte field=bytes[cursor++];int length=bytes[cursor++];if(seen[field]||length>end-cursor)return false;seen[field]=true;
                    if(field==0){if(length!=1)return false;options=bytes[cursor];}
                    else if(field==250&&s.Part==2&&s.Id==2){if(length!=1||bytes[cursor]>6)return false;parsed.Pose=bytes[cursor];}
                    else if(field>=1&&field<=s.Values.Length)
                    {
                        int number;if(!Integer(bytes,cursor,length,out number))return false;
                        int key=(int)s.Values[field-1];float value=number/1000f;
                        parsed.Values[key]=Math.Max(SkinProfile.Minimum[key],Math.Min(SkinProfile.Maximum[key],value));
                    }
                    cursor+=length;
                }
                Enable(parsed,s,options);
            }
            if(mask!=0&&(!parts[1]||!parts[2]))return false;
            revision=BitConverter.ToUInt32(bytes,28);slots=mask;profile=parsed;return true;
        }
    }
}

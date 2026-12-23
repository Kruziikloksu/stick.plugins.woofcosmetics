using System;
using System.IO;

namespace Published182
{
    internal static class SkinProtocol
    {
        internal const string Capability="sftg.woof.v2";
        internal const int Channel=19474, MaxPacket=128;
        private const uint Magic=0x32534657;
        internal static byte[] Request(ulong lobby,ulong senderSession,ulong recipientSession)
        {
            using(MemoryStream stream=new MemoryStream())using(BinaryWriter writer=new BinaryWriter(stream))
            {writer.Write((uint)0x32514657);writer.Write(lobby);writer.Write(senderSession);writer.Write(recipientSession);return stream.ToArray();}
        }
        internal static bool IsRequest(byte[] bytes,int size,ulong lobby,ulong senderSession,ulong recipientSession)
        {
            if(bytes==null||size!=28||bytes.Length<size||senderSession==0||recipientSession==0)return false;
            return BitConverter.ToUInt32(bytes,0)==0x32514657&&BitConverter.ToUInt64(bytes,4)==lobby
                &&BitConverter.ToUInt64(bytes,12)==senderSession&&BitConverter.ToUInt64(bytes,20)==recipientSession;
        }
        internal static bool Newer(uint value,uint old){return unchecked((int)(value-old))>0;}
        internal static byte Flags(SkinProfile p)
        {
            byte flags=(byte)(p.Flags&127);
            if(p.HasRabbit(SkinProfile.RabbitHead))flags&=unchecked((byte)~(SkinProfile.Ears|SkinProfile.Head));
            if(p.HasRabbit(SkinProfile.RabbitTail))flags&=unchecked((byte)~(SkinProfile.Tail|SkinProfile.Cat));
            if((flags&SkinProfile.Cat)!=0)flags&=unchecked((byte)~SkinProfile.Tail);
            if((flags&SkinProfile.Head)!=0)flags&=unchecked((byte)~SkinProfile.Ears);
            if((flags&SkinProfile.Tail)==0)flags&=unchecked((byte)~SkinProfile.TailEnvironment);
            if((flags&SkinProfile.Cat)==0)flags&=unchecked((byte)~(SkinProfile.CatEnvironment|SkinProfile.Gestures));
            return flags;
        }
        internal static byte RabbitFlags(SkinProfile p)
        {return (byte)(p.Rabbit&(p.HasRabbit(SkinProfile.RabbitHead)?7:3));}
        private static bool Active(byte flags,byte rabbit,int i)
        {return SkinProfile.Module[i]==128?(rabbit&1)!=0:SkinProfile.Module[i]==129?(rabbit&2)!=0:(flags&SkinProfile.Module[i])!=0;}
        internal static byte[] Encode(ulong lobby,ulong senderSession,ulong recipientSession,uint revision,byte slots,SkinProfile profile)
        {
            if((slots&240)!=0)throw new ArgumentException("Invalid player slots");
            byte flags=slots==0?(byte)0:Flags(profile);
            byte rabbit=slots==0?(byte)0:RabbitFlags(profile);
            using(MemoryStream stream=new MemoryStream())
            using(BinaryWriter writer=new BinaryWriter(stream))
            {
                writer.Write(Magic);writer.Write(lobby);writer.Write(senderSession);writer.Write(recipientSession);
                writer.Write(revision);writer.Write(slots);writer.Write(flags);writer.Write(rabbit);
                if((flags&SkinProfile.Cat)!=0)writer.Write((byte)Math.Min(6,(int)profile.Pose));
                for(int i=0;i<SkinProfile.Module.Length;i++)
                {
                    if(!Active(flags,rabbit,i))continue;
                    float value=profile.Values[i];
                    if(float.IsNaN(value)||float.IsInfinity(value))value=SkinProfile.Defaults[i];
                    double t=(value-SkinProfile.Minimum[i])/(SkinProfile.Maximum[i]-SkinProfile.Minimum[i]);
                    writer.Write((ushort)Math.Round(Math.Max(0,Math.Min(1,t))*65535));
                }
                return stream.ToArray();
            }
        }
        internal static bool Decode(byte[] bytes,int size,ulong lobby,ulong senderSession,ulong recipientSession,out uint revision,out byte slots,out SkinProfile profile)
        {
            revision=0;slots=0;profile=null;
            if(bytes==null||size<35||size>MaxPacket||size>bytes.Length||senderSession==0||recipientSession==0)return false;
            try
            {
                using(MemoryStream stream=new MemoryStream(bytes,0,size))
                using(BinaryReader reader=new BinaryReader(stream))
                {
                    if(reader.ReadUInt32()!=Magic||reader.ReadUInt64()!=lobby||reader.ReadUInt64()!=senderSession||reader.ReadUInt64()!=recipientSession)return false;
                    uint seq=reader.ReadUInt32();byte mask=reader.ReadByte(),flags=reader.ReadByte(),rabbit=reader.ReadByte();
                    if((mask&240)!=0||(flags&128)!=0||((flags&3)==3)||((flags&12)==12)||(mask==0&&flags!=0))return false;
                    SkinProfile parsed=new SkinProfile();parsed.Flags=flags;parsed.Rabbit=rabbit;
                    if(Flags(parsed)!=flags||RabbitFlags(parsed)!=rabbit||(mask==0&&rabbit!=0))return false;
                    if(parsed.Has(SkinProfile.Cat)){parsed.Pose=reader.ReadByte();if(parsed.Pose>6)return false;}
                    for(int i=0;i<SkinProfile.Module.Length;i++)
                        if(Active(flags,rabbit,i))
                            parsed.Values[i]=SkinProfile.Minimum[i]+reader.ReadUInt16()/65535f*(SkinProfile.Maximum[i]-SkinProfile.Minimum[i]);
                    if(stream.Position!=stream.Length)return false;
                    revision=seq;slots=mask;profile=parsed;return true;
                }
            }
            catch(IOException){return false;}
            catch(ArgumentException){return false;}
        }
        internal static bool Same(byte[] a,byte[] b)
        {if(a==null||b==null||a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;}
    }
}

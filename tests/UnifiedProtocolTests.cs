using System;
using System.Collections.Generic;
using StickFight.WoofCosmetics;

internal static class UnifiedProtocolTests
{
    private static int checks;
    private static void Check(bool ok,string text){checks++;if(!ok)throw new Exception(text);}
    private static byte[] Packet(SkinProfile p){return SkinProtocol.Encode(10,11,12,1,1,p);}
    private static bool Read(byte[] b,out SkinProfile p){uint r;byte slots;return SkinProtocol.Decode(b,b.Length,10,11,12,out r,out slots,out p);}
    private static void Word(byte[] b,int at,int n){b[at]=(byte)n;b[at+1]=(byte)(n>>8);}
    private static int Record(byte[] b,int part)
    {for(int at=35;at<b.Length;at+=5+BitConverter.ToUInt16(b,at+3))if(b[at]==part)return at;throw new Exception("Missing block");}
    private static byte[] Replace(byte[] b,int at,int count,byte[] insert)
    {byte[] n=new byte[b.Length-count+insert.Length];Array.Copy(b,0,n,0,at);Array.Copy(insert,0,n,at,insert.Length);Array.Copy(b,at+count,n,at+insert.Length,b.Length-at-count);Word(n,33,n.Length-35);return n;}
    private static byte[] Field(byte[] b,int part,byte[] field)
    {int at=Record(b,part),length=BitConverter.ToUInt16(b,at+3);byte[] n=Replace(b,at+5+length,0,field);Word(n,at+3,length+field.Length);return n;}
    internal static void Run()
    {
        SkinProfile source=new SkinProfile();source.Rabbit=7;source.Values[(int)SkinValue.RabbitEarLength]=1.996f;
        SkinProfile p;byte[] normal=Packet(source),bytes;
        Check(Read(normal,out p)&&p.Rabbit==7&&p.Get(SkinValue.RabbitEarLength)==1.996f,"Rabbit thousandth precision");
        SkinProfile invalidLocal=new SkinProfile();invalidLocal.Rabbit=7;
        invalidLocal.Values[(int)SkinValue.RabbitEarLength]=float.NaN;
        invalidLocal.Values[(int)SkinValue.RabbitTailOffset]=float.PositiveInfinity;
        Check(Read(Packet(invalidLocal),out p)&&p.Get(SkinValue.RabbitEarLength)==SkinProfile.Defaults[(int)SkinValue.RabbitEarLength]&&p.Get(SkinValue.RabbitTailOffset)==SkinProfile.Defaults[(int)SkinValue.RabbitTailOffset],"Non-finite local values use safe defaults before encoding");
        bytes=Field(normal,1,new byte[]{200,3,255,253,0});
        Check(Read(bytes,out p)&&p.Rabbit==7,"Unknown field skips opaque bytes, preserving both parts");
        bytes=Replace(normal,normal.Length,0,new byte[]{40,15,0,3,0,255,3,17});
        Check(Read(bytes,out p)&&p.Rabbit==7,"Unknown body part skipped by length");
        bytes=(byte[])normal.Clone();Word(bytes,Record(bytes,1)+1,500);
        Check(Read(bytes,out p)&&!p.HasRabbit(SkinProfile.RabbitHead)&&p.HasRabbit(SkinProfile.RabbitTail),"Future head clears only head; known tail survives");
        bytes=(byte[])normal.Clone();Word(bytes,Record(bytes,2)+1,501);
        Check(Read(bytes,out p)&&p.HasRabbit(SkinProfile.RabbitHead)&&!p.HasRabbit(SkinProfile.RabbitTail),"Future tail clears only tail");
        source.HeadId=500;source.TailId=501;
        Check(Read(Packet(source),out p)&&!p.Any,"Unknown-only snapshot restores original appearance");
        byte[] old=SkinProtocol.EncodeLegacy(10,11,12,1,1,source);Published182.SkinProfile oldP;uint rev;byte slots;
        Check(Published182.SkinProtocol.Decode(old,old.Length,10,11,12,out rev,out slots,out oldP)&&!oldP.Any,"Unknown styles explicitly cleared for released reader");
        source.TailId=3;old=SkinProtocol.EncodeLegacy(10,11,12,2,1,source);
        Check(Published182.SkinProtocol.Decode(old,old.Length,10,11,12,out rev,out slots,out oldP)&&oldP.HasRabbit(2)&&!oldP.HasRabbit(1),"Released reader retains common tail with future head");
        bytes=Field(normal,1,new byte[]{1,1,0});Check(!Read(bytes,out p),"Duplicate known field rejected atomically");
        bytes=Field(normal,1,new byte[]{200,0,200,0});Check(!Read(bytes,out p),"Duplicate unknown field rejected");
        bytes=Field(normal,1,new byte[]{201,255});Check(!Read(bytes,out p),"Field cannot escape its part");
        bytes=(byte[])normal.Clone();Word(bytes,Record(bytes,1)+3,65535);Check(!Read(bytes,out p),"Oversized block rejected without allocating claimed size");
        bytes=Replace(normal,normal.Length,0,new byte[]{1,0,0,0,0});Check(!Read(bytes,out p),"Duplicate part rejected");
        bytes=(byte[])normal.Clone();Word(bytes,33,bytes.Length-34);Check(!Read(bytes,out p),"Whole payload length checked");
        bytes=Replace(normal,Record(normal,2),normal.Length-Record(normal,2),new byte[0]);Check(!Read(bytes,out p),"Missing tail cannot leave stale tail behind");
        // Reorder the two records, without changing their independent meaning.
        int second=Record(normal,2);bytes=new byte[normal.Length];Array.Copy(normal,bytes,35);
        Array.Copy(normal,second,bytes,35,normal.Length-second);Array.Copy(normal,35,bytes,35+normal.Length-second,second-35);
        Check(Read(bytes,out p)&&p.Rabbit==7,"Record order is irrelevant");
        // Known missing numeric fields use defaults; future flags are ignored.
        bytes=(byte[])normal.Clone();int option=Record(bytes,1)+5;bytes[option+2]=255;
        Check(Read(bytes,out p)&&p.Rabbit==7,"Unknown option bits ignored");
        int field=option+3,length=bytes[field+1];bytes=Replace(normal,field,2+length,new byte[0]);Word(bytes,Record(bytes,1)+3,BitConverter.ToUInt16(normal,Record(normal,1)+3)-2-length);
        Check(Read(bytes,out p)&&p.Get(SkinValue.RabbitEarLength)==SkinProfile.Defaults[(int)SkinValue.RabbitEarLength],"Missing optional field uses safe default");
        foreach(byte[] bad in new byte[][]{new byte[]{1,0},new byte[]{1,1,128},new byte[]{1,2,128,0},new byte[]{1,5,255,255,255,255,16}})
        {
            byte[] n=Replace(normal,field,2+length,bad);Word(n,Record(n,1)+3,BitConverter.ToUInt16(normal,Record(normal,1)+3)+bad.Length-2-length);
            Check(!Read(n,out p),"Malformed or overflowing integer rejected");
        }
        // Freeze compatibility against the unmodified published codec, not a
        // second call into today's implementation.
        Random random=new Random(182);
        for(int n=0;n<500;n++)
        {
            SkinProfile a=new SkinProfile();a.Flags=(byte)random.Next(128);a.Rabbit=(byte)random.Next(8);a.Pose=(byte)random.Next(7);
            Published182.SkinProfile b=new Published182.SkinProfile();b.Flags=a.Flags;b.Rabbit=a.Rabbit;b.Pose=a.Pose;
            for(int i=0;i<b.Values.Length;i++)a.Values[i]=b.Values[i]=SkinProfile.Minimum[i]+(float)random.NextDouble()*(SkinProfile.Maximum[i]-SkinProfile.Minimum[i]);
            byte[] expected=Published182.SkinProtocol.Encode(10,11,12,(uint)n,3,b);
            byte[] actual=SkinProtocol.EncodeLegacy(10,11,12,(uint)n,3,a);
            Check(SkinProtocol.Same(expected,actual),"Frozen adapter is byte-for-byte identical to 1.8.2");
            Check(SkinProtocol.Decode(expected,expected.Length,10,11,12,out rev,out slots,out p),"New receiver accepts published sender");
            Check(Published182.SkinProtocol.Decode(actual,actual.Length,10,11,12,out rev,out slots,out oldP),"Published receiver accepts new adapter");
            foreach(int size in new int[]{0,1,20,actual.Length-1})Check(!SkinProtocol.Decode(actual,size,10,11,12,out rev,out slots,out p),"Legacy truncation rejected");
        }
        int largest=0;
        foreach(byte flags in new byte[]{0,1,2,4,8,5,9,6,10,127})foreach(byte rabbit in new byte[]{0,1,2,3,5,7})
        foreach(float fraction in new float[]{0,.5f,1})
        {
            SkinProfile limit=new SkinProfile();limit.Flags=flags;limit.Rabbit=rabbit;
            for(int i=0;i<limit.Values.Length;i++)limit.Values[i]=SkinProfile.Minimum[i]+fraction*(SkinProfile.Maximum[i]-SkinProfile.Minimum[i]);
            byte[] packet=Packet(limit);largest=Math.Max(largest,packet.Length);
            Check(Read(packet,out p),"Every current style combination fits and decodes at range extremes");
        }
        Console.WriteLine("Largest current snapshot at range extremes: "+largest+" bytes.");
        // Structured fuzz retains a valid envelope, exercising parsers inside.
        for(int n=0;n<6000;n++)
        {byte[] fuzz=(byte[])normal.Clone();int at=random.Next(35,fuzz.Length);fuzz[at]=(byte)random.Next(256);Read(fuzz,out p);}
        Console.WriteLine("PASS: unified records, unknown-data fallback and frozen 1.8.2 codec; "+checks+" checks plus 6000 structured mutations.");
    }
}

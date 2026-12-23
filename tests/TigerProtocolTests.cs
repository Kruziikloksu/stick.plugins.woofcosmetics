using System;
using StickFight.WoofCosmetics;
internal static class TigerProtocolTests
{
    private static int checks;
    private static void Check(bool ok,string text){checks++;if(!ok)throw new Exception(text);}
    internal static void Run()
    {
        int largest=0;
        foreach(byte tail in new byte[]{0,1,2,3})foreach(float fraction in new float[]{0,.367f,1})
        {
            SkinProfile a=new SkinProfile();a.HeadId=4;a.TailId=tail;a.Flags=SkinProfile.TailEnvironment|SkinProfile.CatEnvironment|SkinProfile.Gestures;
            for(int i=0;i<a.Values.Length;i++)a.Values[i]=SkinProfile.Minimum[i]+fraction*(SkinProfile.Maximum[i]-SkinProfile.Minimum[i]);
            a.Pose=6;
            byte[] data=SkinProtocol.Encode(10,11,12,8,3,a);largest=Math.Max(largest,data.Length);
            uint revision;byte slots;SkinProfile b;
            Check(SkinProtocol.Decode(data,data.Length,10,11,12,out revision,out slots,out b)&&b.Tiger&&b.MeshHead&&b.Any,"Tiger independently activates head rendering");
            Check(!b.Has(SkinProfile.Head)&&!b.Has(SkinProfile.Ears)&&!b.HasRabbit(SkinProfile.RabbitHead),"Tiger excludes all other head renderers");
            Check(revision==8&&slots==3,"Tiger keeps ownership and revision fields");
            for(int i=(int)SkinValue.TigerScale;i<(int)SkinValue.Count;i++)Check(Math.Abs(b.Values[i]-a.Values[i])<.000501f,"All tiger settings round trip independently");
            Published190.SkinProfile old;
            Check(Published190.SkinProtocol.Decode(data,data.Length,10,11,12,out revision,out slots,out old),"Actual 1.9.0 accepts tiger record with same envelope");
            Check(!old.Has(8)&&!old.Has(4)&&!old.HasRabbit(1)&&old.HeadId==4,"1.9.0 unknown head restores original head");
            Check(old.TailId==tail&&(tail!=0||!old.Any),"1.9.0 retains supported tail or restores original-only");
            byte[] legacy=SkinProtocol.EncodeLegacy(10,11,12,8,3,a);Published182.SkinProfile old182;
            Check(Published182.SkinProtocol.Decode(legacy,legacy.Length,10,11,12,out revision,out slots,out old182)&&!old182.Has(8)&&!old182.Has(4)&&!old182.HasRabbit(1),"Actual 1.8.2 gets a known original-head fallback");
            if(tail==1)Check(old182.Has(1),"1.8.2 canine tail remains");
            if(tail==2)Check(old182.Has(2),"1.8.2 cat tail remains");
            if(tail==3)Check(old182.HasRabbit(2),"1.8.2 rabbit tail remains");
            a.Values[(int)SkinValue.HeadScale]=1.77f;
            Check(SkinProtocol.Same(data,SkinProtocol.Encode(10,11,12,8,3,a)),"Inactive canine edits do not change tiger payload");
            for(int len=0;len<data.Length;len++)Check(!SkinProtocol.Decode(data,len,10,11,12,out revision,out slots,out b),"Tiger truncation never partially applies");
        }
        Check(largest<192,"Tiger plus most detailed tail stays below 192 bytes");
        Console.WriteLine("PASS tiger protocol: "+checks+" assertions; largest tiger snapshot "+largest+" bytes; frozen 1.9.0/1.8.2 fallbacks.");
    }
}

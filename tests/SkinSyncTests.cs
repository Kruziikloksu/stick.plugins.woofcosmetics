using System;
using System.Collections.Generic;
using System.Globalization;
using StickFight.WoofCosmetics;
using Steamworks;
using UnityEngine;

namespace UnityEngine
{
    public class Object {public static T FindObjectOfType<T>() where T:class{return MultiplayerManager.Live as T;}}
    public static class Time {public static float realtimeSinceStartup;}
    public class GameObject
    {
        private static int serial;private readonly int id=++serial;
        public Controller Player;
        public int GetInstanceID(){return id;}
        public T GetComponent<T>() where T:class{return Player as T;}
    }
}
public class Controller
{
    public bool isAI;
    public NetworkPlayer Network=new NetworkPlayer();
    public T GetComponent<T>() where T:class{return Network as T;}
}
public class NetworkPlayer {public bool HasLocalControl;}
public class ConnectedClientData {public CSteamID ClientID;public GameObject PlayerObject;}
public class MultiplayerManager {public static MultiplayerManager Live;public ConnectedClientData[] ConnectedClients;}
public class MapInfo { }
public class GameManager {public static GameManager Instance=new GameManager();public MapInfo currentMapInfo;}
public class MatchmakingHandler
{
    public static bool RunningOnSockets;public static bool IsNetworkMatch=true;
    public static MatchmakingHandler Instance=new MatchmakingHandler();
    public bool IsInsideLobby=true;public CSteamID CurrentLobby=new CSteamID(10);
}
public class SteamManager
{
    private static SteamManager s_instance=new SteamManager();private bool m_bInitialized=true;
    public static bool Keep(){return s_instance.m_bInitialized;}
}
namespace Steamworks
{
    public struct CSteamID
    {
        public ulong m_SteamID;public CSteamID(ulong id){m_SteamID=id;}
        public bool IsValid(){return m_SteamID!=0;}
        public static bool operator ==(CSteamID a,CSteamID b){return a.m_SteamID==b.m_SteamID;}
        public static bool operator !=(CSteamID a,CSteamID b){return !(a==b);}
        public override bool Equals(object o){return o is CSteamID&&this==(CSteamID)o;}
        public override int GetHashCode(){return m_SteamID.GetHashCode();}
    }
    public enum EP2PSend {k_EP2PSendReliable}
    public static class SteamUser {public static ulong Local=1;public static CSteamID GetSteamID(){return new CSteamID(Local);}}
    public static class SteamMatchmaking
    {
        public static List<ulong> Members=new List<ulong>(new ulong[]{1,2,3});
        public static Dictionary<string,string> Data=new Dictionary<string,string>();
        public static int GetNumLobbyMembers(CSteamID lobby){return Members.Count;}
        public static CSteamID GetLobbyMemberByIndex(CSteamID lobby,int i){return new CSteamID(Members[i]);}
        public static string GetLobbyMemberData(CSteamID lobby,CSteamID user,string key)
        {string s;return Data.TryGetValue(lobby.m_SteamID+"/"+user.m_SteamID+"/"+key,out s)?s:"";}
        public static void SetLobbyMemberData(CSteamID lobby,string key,string data)
        {Data[lobby.m_SteamID+"/"+SteamUser.Local+"/"+key]=data;}
        public static void Peer(ulong token){Data["10/2/"+SkinProtocol.Capability]=token==0?"":token.ToString("X16");}
    }
    public class Packet {public ulong User,Sender;public byte[] Data;public int Channel;}
    public static class SteamNetworking
    {
        public static List<Packet> Sent=new List<Packet>(),Incoming=new List<Packet>();
        public static bool Fail;
        public static bool SendP2PPacket(CSteamID user,byte[] bytes,uint size,EP2PSend method,int channel)
        {Sent.Add(new Packet{User=user.m_SteamID,Sender=SteamUser.Local,Data=bytes,Channel=channel});return !Fail;}
        public static bool IsP2PPacketAvailable(out uint size,int channel)
        {foreach(Packet p in Incoming)if(p.Channel==channel){size=(uint)p.Data.Length;return true;}size=0;return false;}
        public static bool ReadP2PPacket(byte[] buffer,uint capacity,out uint size,out CSteamID sender,int channel)
        {
            for(int i=0;i<Incoming.Count;i++)if(Incoming[i].Channel==channel)
            {Packet p=Incoming[i];Incoming.RemoveAt(i);size=(uint)Math.Min(buffer.Length,p.Data.Length);sender=new CSteamID(p.User);Array.Copy(p.Data,buffer,(int)size);return true;}
            size=0;sender=new CSteamID(0);return false;
        }
    }
}
internal static class SkinSyncTests
{
    private static int checks;
    private static void Check(bool ok,string name){checks++;if(!ok)throw new Exception(name);}
    private static ulong Token(){return ulong.Parse(SteamMatchmaking.GetLobbyMemberData(new CSteamID(10),new CSteamID(1),SkinProtocol.Capability),NumberStyles.HexNumber);}
    private static void Queue(ulong sender,byte[] data){SteamNetworking.Incoming.Add(new Packet{User=sender,Data=data,Channel=SkinProtocol.Channel});}
    private static void WireTests()
    {
        Check(SkinProfile.Empty.Values.Length==(int)SkinValue.Count,"Profile static initialization");
        foreach(byte rabbit in new byte[]{0,1,2,3,5,7})
        foreach(byte flags in new byte[]{0,1,2,4,8,5,9,6,10,127})
        {
            SkinProfile p=new SkinProfile();p.Flags=flags;p.Rabbit=rabbit;p.Pose=6;
            for(int i=0;i<p.Values.Length;i++)p.Values[i]=SkinProfile.Minimum[i]+(SkinProfile.Maximum[i]-SkinProfile.Minimum[i])*.367f;
            byte[] bytes=SkinProtocol.Encode(10,11,12,13,5,p);uint seq;byte mask;SkinProfile decoded;
            Check(bytes.Length<=192,"Compact active-style payload under 192 bytes");
            Check(SkinProtocol.Decode(bytes,bytes.Length,10,11,12,out seq,out mask,out decoded),"Roundtrip");
            Check(seq==13&&mask==5&&decoded.Flags==SkinProtocol.Flags(p)&&decoded.Rabbit==SkinProtocol.RabbitFlags(p),"Metadata and exclusive styles");
            for(int i=0;i<p.Values.Length;i++)
                if(decoded.Active(i))
                    Check(Math.Abs(p.Values[i]-decoded.Values[i])<=0.000501f,"Quantization accuracy");
            Check(!SkinProtocol.Decode(bytes,bytes.Length,99,11,12,out seq,out mask,out decoded),"Wrong lobby");
            Check(!SkinProtocol.Decode(bytes,bytes.Length,10,99,12,out seq,out mask,out decoded),"Old sender session");
            Check(!SkinProtocol.Decode(bytes,bytes.Length,10,11,99,out seq,out mask,out decoded),"Old receiver session");
            for(int n=0;n<bytes.Length;n++)Check(!SkinProtocol.Decode(bytes,n,10,11,12,out seq,out mask,out decoded),"Truncated packet");
        }
        UnifiedProtocolTests.Run();
        Random random=new Random(733);
        for(int i=0;i<6000;i++)
        {
            byte[] data=new byte[random.Next(0,600)];random.NextBytes(data);uint seq;byte slots;SkinProfile p;
            SkinProtocol.Decode(data,data.Length,10,11,12,out seq,out slots,out p);
            SkinProtocol.IsRequest(data,data.Length,10,11,12);
        }
        Check(SkinProtocol.Newer(0,uint.MaxValue)&&!SkinProtocol.Newer(3,4),"Revision wrap and reordering");
        Check(SkinProtocol.Encode(10,11,12,1,0,SkinProfile.Empty).Length==35,"Clear snapshot is 35 bytes");
        Check(SkinProtocol.Request(10,11,12).Length==28,"Resync request is 28 bytes");
    }
    public static int Main()
    {
        try
        {
            WireTests();
            Controller me=new Controller();me.Network.HasLocalControl=true;Controller other=new Controller(),vanilla=new Controller();
            MultiplayerManager.Live=new MultiplayerManager{ConnectedClients=new ConnectedClientData[]{
                new ConnectedClientData{ClientID=new CSteamID(1),PlayerObject=new GameObject{Player=me}},
                new ConnectedClientData{ClientID=new CSteamID(2),PlayerObject=new GameObject{Player=other}},
                new ConnectedClientData{ClientID=new CSteamID(3),PlayerObject=new GameObject{Player=vanilla}}}};
            SteamMatchmaking.Peer(123);int refreshes=0;SkinSync sync=new SkinSync(delegate{refreshes++;});
            SkinProfile own=new SkinProfile();own.Flags=SkinProfile.Cat|SkinProfile.Head;
            sync.Tick(SkinMode.LocalAll,own);
            Check(SteamNetworking.Sent.Count==0&&SteamMatchmaking.Data.Count==1,"Local modes never advertise or send");
            sync.Tick(SkinMode.Multiplayer,own);ulong local=Token();
            Check(SteamNetworking.Sent.Count>0,"Joining exchanges snapshots with capable peer");
            foreach(Packet packet in SteamNetworking.Sent)Check(packet.User==2&&packet.Channel==19474,"No custom traffic sent to vanilla or native channel");
            SkinProfile remote=new SkinProfile();remote.Flags=SkinProfile.Tail|SkinProfile.Ears;remote.Values[(int)SkinValue.TailLength]=1.7f;
            Queue(2,SkinProtocol.Encode(10,123,local,1,2,remote));Time.realtimeSinceStartup=.02f;sync.Tick(SkinMode.Multiplayer,own);
            SkinProfile applied;
            Check(sync.TryRemote(other,out applied)&&applied.Has(SkinProfile.Tail)&&Math.Abs(applied.Get(SkinValue.TailLength)-1.7f)<.001f,"Peer uses its own independent appearance");
            Check(own.Has(SkinProfile.Cat)&&own.Get(SkinValue.TailLength)==1.32f,"Received data never changes local settings");
            Check(sync.TryRemote(vanilla,out applied)&&!applied.Any,"Vanilla peer keeps original appearance");
            SkinProfile future=new SkinProfile();future.HeadId=500;future.Rabbit=SkinProfile.RabbitTail;
            Queue(2,SkinProtocol.Encode(10,123,local,2,2,future));sync.Tick(SkinMode.Multiplayer,own);
            Check(sync.TryRemote(other,out applied)&&!applied.Has(SkinProfile.Ears)&&applied.HasRabbit(SkinProfile.RabbitTail),"Future head replaces cached old ears with original, preserving known tail");
            Queue(2,SkinProtocol.Encode(10,123,local,3,2,remote));sync.Tick(SkinMode.Multiplayer,own);
            Check(sync.TryRemote(other,out applied)&&applied.Has(SkinProfile.Ears),"Returning from future style restores known style");
            Queue(2,SkinProtocol.Encode(10,123,local,2,1,SkinProfile.Empty));
            Queue(2,SkinProtocol.Encode(10,123,local,0,2,SkinProfile.Empty));
            Queue(2,SkinProtocol.Encode(10,123,local+1,3,2,SkinProfile.Empty));
            Queue(3,SkinProtocol.Encode(10,123,local,3,2,SkinProfile.Empty));
            Queue(2,new byte[SkinProtocol.MaxPacket+1]);sync.Tick(SkinMode.Multiplayer,own);
            Check(sync.TryRemote(other,out applied)&&applied.Any,"Reject spoofed ownership, old revision/session, vanilla and oversized data");
            SteamNetworking.Sent.Clear();
            for(int i=0;i<120;i++){Time.realtimeSinceStartup+=.016f;sync.Tick(SkinMode.Multiplayer,own);}
            Check(SteamNetworking.Sent.Count==0,"No periodic skin broadcasts while unchanged");
            own=new SkinProfile();own.Flags=SkinProfile.Cat;own.Values[(int)SkinValue.CatLength]=.75f;sync.MarkDirty();
            Time.realtimeSinceStartup+=.3f;sync.Tick(SkinMode.Multiplayer,own);
            Check(SteamNetworking.Sent.Count==1,"One compact full update for changed active settings");
            SteamNetworking.Sent.Clear();
            own=new SkinProfile();own.Flags=SkinProfile.Cat;own.Values[(int)SkinValue.CatLength]=.75f;own.Values[(int)SkinValue.HeadScale]=1.8f;
            sync.MarkDirty();Time.realtimeSinceStartup+=.3f;sync.Tick(SkinMode.Multiplayer,own);
            Check(SteamNetworking.Sent.Count==0,"Inactive style edits send nothing");
            Controller respawn=new Controller();MultiplayerManager.Live.ConnectedClients[1].PlayerObject=new GameObject{Player=respawn};
            GameManager.Instance.currentMapInfo=new MapInfo();Time.realtimeSinceStartup+=.3f;sync.Tick(SkinMode.Multiplayer,own);
            Check(sync.TryRemote(respawn,out applied)&&applied.Has(SkinProfile.Ears),"Cached peer skin follows recreated character across maps");
            Check(SteamNetworking.Sent.Count>=2,"Critical lifecycle refresh sends snapshot and requests peer state");
            SteamMatchmaking.Peer(0);Time.realtimeSinceStartup+=.3f;sync.Tick(SkinMode.Multiplayer,own);
            Check(sync.TryRemote(respawn,out applied)&&!applied.Any,"Peer leaving sync restores original appearance");
            SteamMatchmaking.Peer(124);Time.realtimeSinceStartup+=.3f;sync.Tick(SkinMode.Multiplayer,own);
            Queue(2,SkinProtocol.Encode(10,123,local,99,2,remote));sync.Tick(SkinMode.Multiplayer,own);
            Check(sync.TryRemote(respawn,out applied)&&!applied.Any,"Previous capability session cannot resurrect skin");
            Queue(2,SkinProtocol.Encode(10,124,local,1,2,remote));sync.Tick(SkinMode.Multiplayer,own);
            Check(sync.TryRemote(respawn,out applied)&&applied.Any,"New peer session accepts fresh revision");
            SkinProfile rabbitSkin=new SkinProfile();rabbitSkin.Rabbit=7;rabbitSkin.Values[(int)SkinValue.RabbitEarInertia]=8;
            Queue(2,SkinProtocol.Encode(10,124,local,2,2,rabbitSkin));sync.Tick(SkinMode.Multiplayer,own);
            Check(sync.TryRemote(respawn,out applied)&&applied.HasRabbit(SkinProfile.RabbitHead)&&applied.HasRabbit(SkinProfile.RabbitTail)&&applied.Get(SkinValue.RabbitEarInertia)==8,"Rabbit-only profile applies through peer transport");
            SteamNetworking.Incoming.Add(new Packet{User=2,Data=new byte[]{7},Channel=0});sync.Tick(SkinMode.Multiplayer,own);
            Check(SteamNetworking.Incoming.Count==1,"Native packet queue untouched");
            sync.Tick(SkinMode.LocalPrimary,own);
            Check(!sync.Active&&SteamMatchmaking.GetLobbyMemberData(new CSteamID(10),new CSteamID(1),SkinProtocol.Capability)=="","Leaving mode withdraws capability");
            SteamNetworking.Sent.Clear();sync.Tick(SkinMode.LocalAll,own);
            Check(SteamNetworking.Sent.Count==0,"Local mode remains silent after withdrawal");
            sync.Tick(SkinMode.Multiplayer,own);Check(Token()!=local,"Re-entering rotates receiver nonce");
            Queue(2,SkinProtocol.Encode(10,124,local,200,2,remote));sync.Tick(SkinMode.Multiplayer,own);
            Check(sync.TryRemote(respawn,out applied)&&!applied.Any,"Packets queued before local re-enable are rejected");
            sync.Stop();MatchmakingHandler.RunningOnSockets=true;SteamNetworking.Sent.Clear();sync.Tick(SkinMode.Multiplayer,own);
            Check(!sync.Active&&SteamNetworking.Sent.Count==0,"Socket mode does not use Steam transport");
            MatchmakingHandler.RunningOnSockets=false;MultiplayerManager.Live=null;
            SteamNetworking.Sent.Clear();SteamNetworking.Incoming.Clear();Time.realtimeSinceStartup+=.3f;
            SkinSync late=new SkinSync(delegate{});late.Tick(SkinMode.Multiplayer,own);ulong lateToken=Token();
            Queue(2,SkinProtocol.Encode(10,124,lateToken,1,2,remote));late.Tick(SkinMode.Multiplayer,own);
            MultiplayerManager.Live=new MultiplayerManager{ConnectedClients=new ConnectedClientData[]{
                new ConnectedClientData{ClientID=new CSteamID(1),PlayerObject=new GameObject{Player=me}},
                new ConnectedClientData{ClientID=new CSteamID(2),PlayerObject=null}}};
            Time.realtimeSinceStartup+=.3f;late.Tick(SkinMode.Multiplayer,own);
            Queue(2,SkinProtocol.Encode(10,124,lateToken,1,2,remote));late.Tick(SkinMode.Multiplayer,own);
            Controller joined=new Controller();MultiplayerManager.Live.ConnectedClients[1].PlayerObject=new GameObject{Player=joined};
            Time.realtimeSinceStartup+=.3f;late.Tick(SkinMode.Multiplayer,own);
            Check(late.TryRemote(joined,out applied)&&applied.Any,"No characters at startup; snapshot cached until owned character appears");
            SteamNetworking.Fail=true;own=new SkinProfile();own.Flags=SkinProfile.Ears;
            Time.realtimeSinceStartup+=.3f;late.Tick(SkinMode.Multiplayer,own);int sentBeforeRetry=SteamNetworking.Sent.Count;
            SteamNetworking.Fail=false;Time.realtimeSinceStartup+=.3f;late.Tick(SkinMode.Multiplayer,own);
            Check(SteamNetworking.Sent.Count>sentBeforeRetry,"Failed state send is retried without changing settings");
            SteamMatchmaking.Members.Remove(2);Time.realtimeSinceStartup+=.3f;late.Tick(SkinMode.Multiplayer,own);
            Check(late.TryRemote(joined,out applied)&&!applied.Any,"Departed owner cannot retain cached skin");
            late.Stop();
            Check(refreshes>0,"Visual refresh notifications");
            Mixed182Tests.Run();Mixed190Tests.Run();TigerProtocolTests.Run();
            Console.WriteLine("PASS: skin protocol and lifecycle transport doubles; "+checks+" assertions, plus 6000 malformed packets. Not a live Steam session.");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}

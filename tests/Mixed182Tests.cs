using System;
using System.Collections.Generic;
using StickFight.WoofCosmetics;
using Steamworks;
using UnityEngine;

internal static class Mixed182Tests
{
    private static readonly List<Packet> toNew=new List<Packet>(),toOld=new List<Packet>();
    private static int checks,newSnapshots,oldSnapshots;
    private static void Check(bool ok,string name){checks++;if(!ok)throw new Exception(name);}
    private static void Context(ulong id)
    {
        SteamUser.Local=id;SteamNetworking.Incoming.Clear();SteamNetworking.Sent.Clear();
        List<Packet> inbox=id==1?toNew:toOld;SteamNetworking.Incoming.AddRange(inbox);inbox.Clear();
        foreach(ConnectedClientData client in MultiplayerManager.Live.ConnectedClients)
            if(client!=null&&client.PlayerObject!=null)client.PlayerObject.Player.Network.HasLocalControl=client.ClientID.m_SteamID==id;
    }
    private static void Deliver()
    {
        foreach(Packet packet in SteamNetworking.Sent)
        {
            Check(packet.Channel==19474&&(packet.User==1||packet.User==2),"Mixed room never sends to vanilla or native gameplay channels");
            if(packet.Data.Length!=28)
            {
                // Both directions must contain a valid legacy frame when the
                // other endpoint is the real, unchanged 1.8.2 implementation.
                Check(BitConverter.ToUInt32(packet.Data,0)==0x32534657,"Only frozen format is sent to/replied by published 1.8.2");
                if(packet.Sender==1)newSnapshots++;else oldSnapshots++;
            }
            (packet.User==1?toNew:toOld).Add(new Packet{User=packet.Sender,Data=packet.Data,Channel=packet.Channel});
        }
    }
    private static void Pump(SkinSync current,Published182.SkinSync old,SkinProfile own,Published182.SkinProfile theirs,int rounds)
    {
        for(int i=0;i<rounds;i++)
        {
            Time.realtimeSinceStartup+=.05f;
            Context(1);current.Tick(SkinMode.Multiplayer,own);Deliver();
            Context(2);old.Tick(Published182.SkinMode.Multiplayer,theirs);Deliver();
        }
    }
    internal static void Run()
    {
        SteamMatchmaking.Data.Clear();SteamMatchmaking.Members=new List<ulong>(new ulong[]{1,2,3});
        SteamNetworking.Incoming.Clear();SteamNetworking.Sent.Clear();SteamNetworking.Fail=false;
        MatchmakingHandler.RunningOnSockets=false;MatchmakingHandler.Instance.IsInsideLobby=true;
        MatchmakingHandler.Instance.CurrentLobby=new CSteamID(10);Time.realtimeSinceStartup=0;
        Controller one=new Controller(),two=new Controller();
        MultiplayerManager.Live=new MultiplayerManager{ConnectedClients=new ConnectedClientData[]{
            new ConnectedClientData{ClientID=new CSteamID(1),PlayerObject=new GameObject{Player=one}},
            new ConnectedClientData{ClientID=new CSteamID(2),PlayerObject=new GameObject{Player=two}}}};
        SkinSync current=new SkinSync(delegate{});Published182.SkinSync old=new Published182.SkinSync(delegate{});
        SkinProfile own=new SkinProfile();own.Rabbit=7;own.Values[(int)SkinValue.RabbitEarLength]=1.996f;
        Published182.SkinProfile theirs=new Published182.SkinProfile();theirs.Flags=2|8|32|64;theirs.Values[(int)Published182.SkinValue.CatLength]=.879f;
        Pump(current,old,own,theirs,30);
        SkinProfile received;Published182.SkinProfile oldReceived;
        Context(1);Check(current.TryRemote(two,out received)&&received.Has(SkinProfile.Head)&&Math.Abs(received.Get(SkinValue.CatLength)-.879f)<.001f,"Current sees 1.8.2 head and cat tail");
        Context(2);Check(old.TryRemote(one,out oldReceived)&&oldReceived.Rabbit==7&&Math.Abs(oldReceived.Get(Published182.SkinValue.RabbitEarLength)-1.996f)<.001f,"1.8.2 sees current rabbit parts");
        Check(newSnapshots>0&&oldSnapshots>0,"Both published transports exchanged snapshots");
        int quietNew=newSnapshots,quietOld=oldSnapshots;Pump(current,old,own,theirs,80);
        Check(newSnapshots==quietNew&&oldSnapshots==quietOld,"Unchanged mixed session has no periodic snapshots");
        // Future head retains a currently supported tail on the published client.
        own=new SkinProfile();own.Rabbit=7;own.HeadId=500;current.MarkDirty();Pump(current,old,own,theirs,20);
        Context(2);Check(old.TryRemote(one,out oldReceived)&&!oldReceived.HasRabbit(1)&&oldReceived.HasRabbit(2),"Published client drops future head without losing common tail");
        own.TailId=501;current.MarkDirty();Pump(current,old,own,theirs,20);
        Context(2);Check(old.TryRemote(one,out oldReceived)&&!oldReceived.Any,"Future-only appearance clears previous visible parts on published client");
        own=new SkinProfile();own.Rabbit=7;current.MarkDirty();Pump(current,old,own,theirs,20);
        one=new Controller();two=new Controller();
        MultiplayerManager.Live.ConnectedClients[0].PlayerObject=new GameObject{Player=one};
        MultiplayerManager.Live.ConnectedClients[1].PlayerObject=new GameObject{Player=two};GameManager.Instance.currentMapInfo=new MapInfo();
        Pump(current,old,own,theirs,20);
        Context(2);Check(old.TryRemote(one,out oldReceived)&&oldReceived.Rabbit==7,"Published cache follows recreated current player");
        Context(1);Check(current.TryRemote(two,out received)&&received.Has(SkinProfile.Cat),"Current cache follows recreated published player");
        // Corrupt input never removes the last valid skin.
        toNew.Add(new Packet{User=2,Channel=19474,Data=new byte[700]});
        toOld.Add(new Packet{User=1,Channel=19474,Data=new byte[700]});Pump(current,old,own,theirs,2);
        Context(2);Check(old.TryRemote(one,out oldReceived)&&oldReceived.Rabbit==7,"Published reader rejects malformed input without losing valid skin");
        Context(1);Check(current.TryRemote(two,out received)&&received.Has(SkinProfile.Cat),"Current reader rejects malformed input without losing valid skin");
        Context(1);current.Stop();Deliver();
        for(int i=0;i<10;i++){Time.realtimeSinceStartup+=.1f;Context(2);old.Tick(Published182.SkinMode.Multiplayer,theirs);Deliver();}
        Check(old.TryRemote(one,out oldReceived)&&!oldReceived.Any,"Stopping current sync withdraws from published client");
        Check(SteamMatchmaking.GetLobbyMemberData(new CSteamID(10),new CSteamID(1),SkinProtocol.Capability)==""&&SteamMatchmaking.GetLobbyMemberData(new CSteamID(10),new CSteamID(1),SkinProtocol.LegacyCapability)=="","Both discovery aliases withdrawn");
        Context(2);old.Stop();SteamUser.Local=1;
        Console.WriteLine("PASS: actual frozen 1.8.2 and current SkinSync mixed-client simulation; "+checks+" assertions. No live Steam traffic.");
    }
}

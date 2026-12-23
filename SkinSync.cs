using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Steamworks;
using UnityEngine;

namespace StickFight.WoofCosmetics
{
    // Only this private Steam channel and our own member-data key are touched.
    // No native packet, gameplay RPC, transform or configuration is overwritten.
    internal sealed class SkinSync
    {
        private sealed class Peer
        {
            internal ulong Session;
            internal bool Legacy;
            internal bool Received;
            internal uint Revision;
            internal byte Slots;
            internal SkinProfile Skin=SkinProfile.Empty;
            internal bool Pending;
            internal float NextReply;
            internal bool PendingRequest;
            internal float LastRequest=-10;
        }
        private static readonly FieldInfo SteamInstance=typeof(SteamManager).GetField("s_instance",BindingFlags.NonPublic|BindingFlags.Static);
        private static readonly FieldInfo SteamInitialized=typeof(SteamManager).GetField("m_bInitialized",BindingFlags.NonPublic|BindingFlags.Instance);
        private readonly Dictionary<CSteamID,Peer> peers=new Dictionary<CSteamID,Peer>();
        private readonly Dictionary<Controller,SkinProfile> remote=new Dictionary<Controller,SkinProfile>();
        private readonly byte[] buffer=new byte[SkinProtocol.MaxPacket];
        private readonly Action changed;
        private CSteamID lobby,self;
        private ulong session;
        private uint revision;
        private MultiplayerManager manager;
        private MapInfo map;
        private float nextPoll,dirtySince=-1,quietAt;
        private byte publishedSlots;
        private SkinProfile published=SkinProfile.Empty;
        private byte[] lastContent;
        private ulong roster;
        internal SkinSync(Action changed){this.changed=changed;}
        internal bool Active {get{return lobby.IsValid();}}
        private static bool Ready()
        {
            if(SteamInstance==null||SteamInitialized==null)return false;
            SteamManager steam=SteamInstance.GetValue(null) as SteamManager;
            return steam!=null&&(bool)SteamInitialized.GetValue(steam);
        }
        internal bool TryRemote(Controller player,out SkinProfile skin)
        {
            if(remote.TryGetValue(player,out skin))return true;
            if(Active && MatchmakingHandler.IsNetworkMatch)
            {
                NetworkPlayer network=player.GetComponent<NetworkPlayer>();
                if(network!=null&&!network.HasLocalControl){skin=SkinProfile.Empty;return true;}
            }
            skin=null;return false;
        }
        internal void MarkDirty()
        {
            float now=Time.realtimeSinceStartup;
            if(dirtySince<0)dirtySince=now;
            quietAt=now+.18f;
        }
        private void Send(CSteamID target,Peer peer)
        {
            if(peer.Session==0||lastContent==null)return;
            byte[] bytes=peer.Legacy
                ?SkinProtocol.EncodeLegacy(lobby.m_SteamID,session,peer.Session,revision,publishedSlots,published)
                :SkinProtocol.Encode(lobby.m_SteamID,session,peer.Session,revision,publishedSlots,published);
            peer.Pending=!SteamNetworking.SendP2PPacket(target,bytes,(uint)bytes.Length,EP2PSend.k_EP2PSendReliable,SkinProtocol.Channel);
        }
        private void Request(CSteamID target,Peer peer)
        {
            if(peer.Session==0||Time.realtimeSinceStartup-peer.LastRequest<.05f)return;
            byte[] bytes=SkinProtocol.Request(lobby.m_SteamID,session,peer.Session);
            peer.LastRequest=Time.realtimeSinceStartup;
            peer.PendingRequest=!SteamNetworking.SendP2PPacket(target,bytes,(uint)bytes.Length,EP2PSend.k_EP2PSendReliable,SkinProtocol.Channel);
        }
        private void Broadcast(){foreach(KeyValuePair<CSteamID,Peer> peer in peers)Send(peer.Key,peer.Value);}
        private bool InLobby(CSteamID id)
        {
            int count=Math.Min(16,SteamMatchmaking.GetNumLobbyMembers(lobby));
            for(int i=0;i<count;i++)if(SteamMatchmaking.GetLobbyMemberByIndex(lobby,i)==id)return true;
            return false;
        }
        private ulong MemberToken(CSteamID id,string key)
        {
            string value=SteamMatchmaking.GetLobbyMemberData(lobby,id,key);ulong token;
            return value!=null&&value.Length==16&&ulong.TryParse(value,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out token)?token:0;
        }
        private void PollPeers()
        {
            HashSet<CSteamID> seen=new HashSet<CSteamID>();
            int count=Math.Min(16,SteamMatchmaking.GetNumLobbyMembers(lobby));
            for(int i=0;i<count;i++)
            {
                CSteamID id=SteamMatchmaking.GetLobbyMemberByIndex(lobby,i);
                if(id==self||!id.IsValid()||!seen.Add(id))continue;
                ulong token=MemberToken(id,SkinProtocol.Capability);bool legacy=false;
                if(token==0){token=MemberToken(id,SkinProtocol.LegacyCapability);legacy=token!=0;}
                Peer peer;
                if(!peers.TryGetValue(id,out peer)){peer=new Peer();peers.Add(id,peer);}
                if(peer.Session==token)
                {
                    if(peer.Legacy!=legacy){peer.Legacy=legacy;revision++;Send(id,peer);Request(id,peer);}
                    if(peer.Pending)Send(id,peer);
                    if(peer.PendingRequest||(!peer.Received&&Time.realtimeSinceStartup-peer.LastRequest>=2f))Request(id,peer);
                    continue;
                }
                peer.Session=token;peer.Legacy=legacy;peer.Skin=SkinProfile.Empty;peer.Slots=0;peer.Received=false;
                peer.Pending=peer.PendingRequest=false;peer.LastRequest=-10;
                if(token!=0){Send(id,peer);Request(id,peer);}
                changed();
            }
            List<CSteamID> stale=new List<CSteamID>();
            foreach(CSteamID id in peers.Keys)if(!seen.Contains(id))stale.Add(id);
            foreach(CSteamID id in stale){peers.Remove(id);changed();}
        }
        private static bool Owns(ConnectedClientData[] clients,CSteamID sender,byte slots)
        {
            for(int i=0;i<4;i++)
                if((slots&(1<<i))!=0&&(i>=clients.Length||clients[i]==null||clients[i].ClientID!=sender))return false;
            return true;
        }
        private void Receive(ConnectedClientData[] clients)
        {
            uint size;
            for(int count=0;count<16&&SteamNetworking.IsP2PPacketAvailable(out size,SkinProtocol.Channel);count++)
            {
                uint read;CSteamID sender;
                if(!SteamNetworking.ReadP2PPacket(buffer,(uint)buffer.Length,out read,out sender,SkinProtocol.Channel))break;
                Peer peer;
                if(size>buffer.Length||read!=size||!peers.TryGetValue(sender,out peer)||peer.Session==0)continue;
                if(SkinProtocol.IsRequest(buffer,(int)read,lobby.m_SteamID,peer.Session,session))
                {
                    if(Time.realtimeSinceStartup>=peer.NextReply&&InLobby(sender))
                    {peer.NextReply=Time.realtimeSinceStartup+.25f;Send(sender,peer);}
                    continue;
                }
                uint seq;byte slots;SkinProfile skin;
                if(!SkinProtocol.Decode(buffer,(int)read,lobby.m_SteamID,peer.Session,session,out seq,out slots,out skin))continue;
                if(!Owns(clients,sender,slots)||!InLobby(sender)||(peer.Received&&!SkinProtocol.Newer(seq,peer.Revision)))continue;
                peer.Received=true;peer.PendingRequest=false;peer.Revision=seq;peer.Slots=slots;peer.Skin=skin;changed();
            }
        }
        private byte MySlots(ConnectedClientData[] clients,SkinMode mode)
        {
            if(!SkinModes.Shares(mode))return 0;
            Controller[] mine=new Controller[Math.Min(4,clients.Length)];
            for(int i=0;i<mine.Length;i++)
                if(clients[i]!=null&&clients[i].ClientID==self&&clients[i].PlayerObject!=null)
                    mine[i]=clients[i].PlayerObject.GetComponent<Controller>();
            byte mask=0;
            for(int i=0;i<mine.Length;i++)
                if(mine[i]!=null&&!mine[i].isAI)mask|=(byte)(1<<i);
            return mask;
        }
        private void MapPlayers(ConnectedClientData[] clients)
        {
            // Rebind cached settings to newly instantiated characters. Scene
            // changes do not discard a peer's skin or freeze cosmetic animation.
            remote.Clear();
            for(int i=0;i<clients.Length&&i<4;i++)
            {
                ConnectedClientData client=clients[i];
                if(client==null||client.ClientID==self||client.PlayerObject==null)continue;
                Controller player=client.PlayerObject.GetComponent<Controller>();if(player==null)continue;
                Peer peer;SkinProfile skin=SkinProfile.Empty;
                if(peers.TryGetValue(client.ClientID,out peer)&&peer.Session!=0&&peer.Received&&(peer.Slots&(1<<i))!=0)skin=peer.Skin;
                remote[player]=skin;
            }
        }
        internal void Tick(SkinMode mode,SkinProfile own)
        {
            if(!SkinModes.Network(mode)){if(Active)Stop();return;}
            if(MatchmakingHandler.RunningOnSockets||!Ready()||MatchmakingHandler.Instance==null||!MatchmakingHandler.Instance.IsInsideLobby)
            {if(Active)Stop();return;}
            CSteamID current=MatchmakingHandler.Instance.CurrentLobby;
            if(!current.IsValid()){if(Active)Stop();return;}
            if(current!=lobby)
            {
                Stop();lobby=current;self=SteamUser.GetSteamID();session=BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(),0)|1UL;
                SteamMatchmaking.SetLobbyMemberData(lobby,SkinProtocol.Capability,session.ToString("X16",CultureInfo.InvariantCulture));
                SteamMatchmaking.SetLobbyMemberData(lobby,SkinProtocol.LegacyCapability,session.ToString("X16",CultureInfo.InvariantCulture));
                nextPoll=0;changed();
            }
            if(manager==null)manager=UnityEngine.Object.FindObjectOfType<MultiplayerManager>();
            ConnectedClientData[] clients=manager==null?null:manager.ConnectedClients;
            if(clients==null)clients=new ConnectedClientData[0];
            float now=Time.realtimeSinceStartup;
            ulong currentRoster=1469598103934665603UL;
            for(int i=0;i<clients.Length&&i<4;i++)
            {
                ConnectedClientData client=clients[i];
                if(client==null)continue;
                currentRoster=unchecked((currentRoster^client.ClientID.m_SteamID)*1099511628211UL);
                currentRoster=unchecked((currentRoster^(uint)(client.PlayerObject==null?0:client.PlayerObject.GetInstanceID()))*1099511628211UL);
            }
            bool newRoster=roster!=currentRoster;
            if(newRoster){roster=currentRoster;nextPoll=0;changed();}
            MapInfo currentMap=GameManager.Instance==null?null:GameManager.Instance.currentMapInfo;
            bool newMap=currentMap!=map;if(newMap){map=currentMap;nextPoll=0;}
            bool poll=now>=nextPoll;
            if(poll||(dirtySince>=0&&(now>=quietAt||now-dirtySince>=.5f)))
            {
                byte slots=MySlots(clients,mode);
                // Comparison is quantized wire content; sub-quantum changes and
                // edits to inactive modules produce no network packets.
                byte[] content=SkinProtocol.Encode(0,0,0,0,slots,own);
                if(newMap||newRoster||!SkinProtocol.Same(content,lastContent))
                {lastContent=content;publishedSlots=slots;published=own;revision++;Broadcast();}
                if(dirtySince>=0&&(now>=quietAt||now-dirtySince>=.5f))dirtySince=-1;
            }
            if(poll){nextPoll=now+.25f;PollPeers();}
            if(newRoster||newMap)foreach(KeyValuePair<CSteamID,Peer> peer in peers)Request(peer.Key,peer.Value);
            Receive(clients);MapPlayers(clients);
        }
        internal void Stop()
        {
            try
            {
                if(lobby.IsValid()&&Ready())
                {
                    publishedSlots=0;published=SkinProfile.Empty;revision++;Broadcast();
                    if(MatchmakingHandler.Instance!=null&&MatchmakingHandler.Instance.IsInsideLobby&&MatchmakingHandler.Instance.CurrentLobby==lobby)
                    {
                        SteamMatchmaking.SetLobbyMemberData(lobby,SkinProtocol.Capability,"");
                        SteamMatchmaking.SetLobbyMemberData(lobby,SkinProtocol.LegacyCapability,"");
                    }
                }
            }
            finally
            {lobby=new CSteamID(0);manager=null;map=null;roster=0;peers.Clear();remote.Clear();lastContent=null;dirtySince=-1;nextPoll=0;changed();}
        }
    }
}

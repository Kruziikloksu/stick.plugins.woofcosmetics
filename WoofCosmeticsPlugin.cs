using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using StickFight.WoofTail;
using StickFight.Ears;
using StickFight.OptionalIntegration;
using UnityEngine;

namespace StickFight.WoofCosmetics
{
    [BepInPlugin("stick.plugins.woofcosmetics", "Stick Fight Woof Cosmetics", "1.10.10")]
    [BepInDependency("monky.plugins.QOL", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("stick.plugins.avatarheads", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("stick.plugins.charactervisibility", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed partial class WoofCosmeticsPlugin : BaseUnityPlugin
    {
        private readonly Dictionary<Controller, WoofTailVisual> tails=new Dictionary<Controller, WoofTailVisual>();
        private readonly Dictionary<Controller, EarVisual> ears=new Dictionary<Controller, EarVisual>();
        private readonly Dictionary<Controller, CanineHeadVisual> heads=new Dictionary<Controller, CanineHeadVisual>();
        private readonly Dictionary<Controller,RabbitVisual> rabbits=new Dictionary<Controller,RabbitVisual>();
        private readonly HeadRenderScope headMask=new HeadRenderScope();
        private readonly List<Controller> stale=new List<Controller>();
        private Controller primary;
        private OptionalQolCommands commands;
        private float nextScan,nextWarning,saveAt;
        private bool dirty;
        private void Awake()
        {
            BindSettings();
            localSkin=CaptureSkin();
            skinSync=new SkinSync(SkinSyncChanged);
            mode.SettingChanged+=SyncSettingsChanged;
            Config.SettingChanged+=AnySettingChanged;
            Logger.LogInfo("Woof 外观已加载：F4 选择外观模式、头部/尾巴样式及独立参数页签。联机同步仅在“各自外观”模式开启。");
        }
        private void OnEnable()
        {Camera.onPreCull+=BeforeCull;Camera.onPreRender+=BeforeRender;Camera.onPostRender+=AfterRender;nextScan=0;}
        private void Start()
        {
            commands=new OptionalQolCommands(delegate(string message){Logger.LogWarning(message);});
            commands.Register("wooftail",delegate{tailStyle.Value=tailStyle.Value==TailStyle.Woof?TailStyle.None:TailStyle.Woof;});
            commands.Register("wooftailon",delegate{tailStyle.Value=TailStyle.Woof;});
            commands.Register("wooftailoff",delegate{if(tailStyle.Value==TailStyle.Woof)tailStyle.Value=TailStyle.None;});
            commands.Register("cattail",delegate{tailStyle.Value=tailStyle.Value==TailStyle.Cat?TailStyle.None:TailStyle.Cat;});
            commands.Register("cattailon",delegate{tailStyle.Value=TailStyle.Cat;});
            commands.Register("cattailoff",delegate{if(tailStyle.Value==TailStyle.Cat)tailStyle.Value=TailStyle.None;});
            commands.Register("ears",delegate{headStyle.Value=headStyle.Value==HeadStyle.Ears?HeadStyle.Original:HeadStyle.Ears;});
            commands.Register("earson",delegate{headStyle.Value=HeadStyle.Ears;});
            commands.Register("earsoff",delegate{if(headStyle.Value==HeadStyle.Ears)headStyle.Value=HeadStyle.Original;});
            commands.Register("caninehead",delegate{headStyle.Value=headStyle.Value==HeadStyle.Canine?HeadStyle.Original:HeadStyle.Canine;});
            commands.Register("canineheadon",delegate{headStyle.Value=HeadStyle.Canine;});
            commands.Register("canineheadoff",delegate{if(headStyle.Value==HeadStyle.Canine)headStyle.Value=HeadStyle.Original;});
            commands.Register("tigerhead",delegate{headStyle.Value=headStyle.Value==HeadStyle.Tiger?HeadStyle.Original:HeadStyle.Tiger;});
            commands.Register("rabbitears",delegate{headStyle.Value=headStyle.Value==HeadStyle.Rabbit?HeadStyle.Original:HeadStyle.Rabbit;});
            commands.Register("rabbittail",delegate{tailStyle.Value=tailStyle.Value==TailStyle.Rabbit?TailStyle.None:TailStyle.Rabbit;});
            commands.Register("woofsettings",delegate{ToggleMenu();});
        }
        private void AnySettingChanged(object sender,SettingChangedEventArgs args)
        {
            dirty=true;saveAt=Time.realtimeSinceStartup+.6f;
            localSkin=CaptureSkin();nextScan=0;
            if(skinSync!=null)skinSync.MarkDirty();
        }
        private void SaveSettings()
        {
            if(!dirty)return;
            try{Config.Save();dirty=false;}
            catch(Exception ex){saveAt=Time.realtimeSinceStartup+5f;Warn(ex);}
        }
        private void Update()
        {
            headMask.Recover(Time.frameCount);
            try{if(skinSync!=null)skinSync.Tick(mode.Value,localSkin);}catch(Exception ex){Warn(ex);}
            if(dirty&&Time.realtimeSinceStartup>=saveAt)SaveSettings();
            if(captureKey!=null){CaptureKey();return;}
            if(Time.frameCount<=ignoreKeysUntil||ChatManager.isTyping)return;
            if(menuKey.Value!=KeyCode.None&&Input.GetKeyDown(menuKey.Value))ToggleMenu();
        }
        private SkinProfile VisualSkin(Controller player)
        {SkinProfile value;return visualSkins.TryGetValue(player,out value)?value:SkinProfile.Empty;}
        private void LateUpdate()
        {
            if(localSkin==null)return;
            try
            {
                if(SkinModes.PrimaryOnly(mode.Value)&&primary!=null&&!CosmeticTargets.IsLocal(primary,MatchmakingHandler.IsNetworkMatch))nextScan=0;
                if(Time.realtimeSinceStartup>=nextScan){Scan();nextScan=Time.realtimeSinceStartup+.25f;}
            }
            catch(Exception ex){nextScan=Time.realtimeSinceStartup+1f;Warn(ex);}
            Camera camera=Camera.main;
            try
            {
                foreach(KeyValuePair<Controller,WoofTailVisual> pair in tails)
                {
                    SkinProfile p=VisualSkin(pair.Key);WoofTailVisual tail=pair.Value;
                    if(p.Has(SkinProfile.Cat))
                    {
                        tail.ConfigureCatMotion(p.Pose,p.Get(SkinValue.CatVariation),p.Get(SkinValue.CatFlexibility),p.Has(SkinProfile.Gestures),p.Get(SkinValue.CatGestureStrength));
                        tail.ConfigureCatTiming(p.Get(SkinValue.CatGestureMin),p.Get(SkinValue.CatGestureMax),p.Get(SkinValue.CatPostureMin),p.Get(SkinValue.CatPostureMax),p.Get(SkinValue.CatTransition));
                        tail.Tick(p.Get(SkinValue.CatLength),p.Get(SkinValue.CatWidth),p.Get(SkinValue.CatSway),p.Get(SkinValue.CatDepth),p.Get(SkinValue.CatRoot),camera,p.Has(SkinProfile.CatEnvironment),1,p.Get(SkinValue.CatCurl),p.Get(SkinValue.CatResponse),p.Get(SkinValue.CatRootWidth));
                    }
                    else
                        tail.Tick(p.Get(SkinValue.TailLength),p.Get(SkinValue.TailWidth),p.Get(SkinValue.TailSway),p.Get(SkinValue.TailDepth),p.Get(SkinValue.TailRoot),camera,p.Has(SkinProfile.TailEnvironment),p.Get(SkinValue.TailBounce),0,0,0);
                }
            }
            catch(Exception ex){ClearTails();nextScan=Time.realtimeSinceStartup+1f;Warn(ex);}
            try{foreach(KeyValuePair<Controller,EarVisual> pair in ears){pair.Value.Refresh();DrawEar(pair.Value,camera,VisualSkin(pair.Key));}}
            catch(Exception ex){ClearEars();nextScan=Time.realtimeSinceStartup+1f;Warn(ex);}
            try
            {
                foreach(KeyValuePair<Controller,CanineHeadVisual> pair in heads)
                {
                    SkinProfile p=VisualSkin(pair.Key);
                    pair.Value.Tick(camera,p);
                }
            }
            catch(Exception ex){ClearHeads();nextScan=Time.realtimeSinceStartup+1f;Warn(ex);}
            try{foreach(KeyValuePair<Controller,RabbitVisual> pair in rabbits)pair.Value.Tick(VisualSkin(pair.Key),camera);}
            catch(Exception ex){ClearRabbits();nextScan=Time.realtimeSinceStartup+1f;Warn(ex);}
        }
        private void DrawEar(EarVisual ear,Camera camera,SkinProfile p)
        {ear.Draw(camera,p.Get(SkinValue.EarWidth),p.Get(SkinValue.EarHeight),p.Get(SkinValue.EarSpread),p.Get(SkinValue.EarTilt));}
        private void BeforeCull(Camera camera)
        {
            if(localSkin==null||!isActiveAndEnabled)return;
            try
            {
                if(heads.Count>0)
                {
                    headMask.Begin(camera,Time.frameCount);
                    foreach(CanineHeadVisual head in heads.Values)
                        if(head.Valid&&head.Ready){head.Draw(camera);headMask.Hide(head.Original);}
                }
            }
            catch(Exception ex){headMask.End(camera);Warn(ex);}
            BeforeRender(camera);
        }
        private void BeforeRender(Camera camera)
        {
            if(localSkin==null||!isActiveAndEnabled)return;
            try
            {
                foreach(KeyValuePair<Controller,EarVisual> pair in ears)DrawEar(pair.Value,camera,VisualSkin(pair.Key));
                foreach(CanineHeadVisual head in heads.Values)head.Draw(camera);
                foreach(RabbitVisual rabbit in rabbits.Values)rabbit.Draw(camera);
                if(heads.Count>0)headMask.Reapply(camera);
            }
            catch(Exception ex){Warn(ex);}
        }
        private void AfterRender(Camera camera){headMask.End(camera);}
        private void Scan()
        {
            Controller[] players=UnityEngine.Object.FindObjectsOfType<Controller>();
            primary=SkinModes.PrimaryOnly(mode.Value)?CosmeticTargets.FindPrimary(players,MatchmakingHandler.IsNetworkMatch):null;
            visualSkins.Clear();
            foreach(Controller player in players)if(player!=null)visualSkins[player]=SkinFor(player);
            stale.Clear();
            foreach(KeyValuePair<Controller,WoofTailVisual> pair in tails)
            {
                SkinProfile p=VisualSkin(pair.Key);
                if(pair.Key==null||!pair.Value.Valid||!p.Any||(!p.Has(SkinProfile.Tail)&&!p.Has(SkinProfile.Cat))||felineVisuals[pair.Key]!=p.Has(SkinProfile.Cat))stale.Add(pair.Key);
            }
            foreach(Controller player in stale){tails[player].Dispose();tails.Remove(player);felineVisuals.Remove(player);}
            stale.Clear();
            foreach(KeyValuePair<Controller,EarVisual> pair in ears)
                if(pair.Key==null||!pair.Value.Valid||!VisualSkin(pair.Key).Has(SkinProfile.Ears))stale.Add(pair.Key);
            foreach(Controller player in stale){ears[player].Dispose();ears.Remove(player);}
            stale.Clear();
            foreach(KeyValuePair<Controller,CanineHeadVisual> pair in heads)
                if(pair.Key==null||!pair.Value.Valid||(!VisualSkin(pair.Key).MeshHead||pair.Value.IsTiger!=VisualSkin(pair.Key).Tiger))stale.Add(pair.Key);
            if(stale.Count>0)headMask.RestoreAll();
            foreach(Controller player in stale){heads[player].Dispose();heads.Remove(player);}
            stale.Clear();
            foreach(KeyValuePair<Controller,RabbitVisual> pair in rabbits)
                if(pair.Key==null||!pair.Value.Valid||(VisualSkin(pair.Key).Rabbit&3)==0)stale.Add(pair.Key);
            foreach(Controller player in stale){rabbits[player].Dispose();rabbits.Remove(player);}
            foreach(Controller player in players)
            {
                if(player==null)continue;
                SkinProfile p=VisualSkin(player);
                bool needTail=(p.Has(SkinProfile.Tail)||p.Has(SkinProfile.Cat))&&!tails.ContainsKey(player);
                bool needEars=p.Has(SkinProfile.Ears)&&!ears.ContainsKey(player);
                bool needHead=p.MeshHead&&!heads.ContainsKey(player);
                bool needRabbit=(p.Rabbit&3)!=0&&!rabbits.ContainsKey(player);
                if(!needTail&&!needEars&&!needHead&&!needRabbit)continue;
                CharacterInformation info=player.GetComponent<CharacterInformation>();
                Hip hip=player.GetComponentInChildren<Hip>(true);Torso torso=player.GetComponentInChildren<Torso>(true);
                if(info==null||hip==null||torso==null)continue;
                if(needTail)
                {
                    bool feline=p.Has(SkinProfile.Cat);
                    tails.Add(player,new WoofTailVisual(player,info,hip.transform,torso.transform,feline));felineVisuals[player]=feline;
                }
                if(!needEars&&!needHead&&!needRabbit)continue;
                HeadRenderer marker=player.GetComponentInChildren<HeadRenderer>(true);
                SpriteRenderer head=marker==null?null:marker.GetComponent<SpriteRenderer>();
                if(head==null||head.sprite==null)continue;
                LineRenderer line=null;int bestScore=-1;
                foreach(SetLinePositions candidate in player.GetComponentsInChildren<SetLinePositions>(true))
                {
                    LineRenderer renderer=candidate.GetComponent<LineRenderer>();
                    if(renderer==null||candidate.transforms==null)continue;
                    int score=0;
                    foreach(Transform bone in candidate.transforms){if(bone==hip.transform)score+=4;if(bone==torso.transform)score+=4;}
                    if(score>bestScore){line=renderer;bestScore=score;}
                }
                if(line!=null&&line.sharedMaterial!=null)
                {
                    if(needRabbit)rabbits.Add(player,new RabbitVisual(player,head,line,hip.transform,torso.transform));
                    if(needEars)ears.Add(player,new EarVisual(player,info,head,line));
                    if(needHead)heads.Add(player,new CanineHeadVisual(player,head,line,hip.transform,torso.transform,p.Tiger));
                }
            }
        }
        private void Warn(Exception ex)
        {
            if(Time.realtimeSinceStartup<nextWarning)return;nextWarning=Time.realtimeSinceStartup+10f;
            Logger.LogWarning("Woof cosmetics: "+ex);
        }
        private void ClearRabbits(){foreach(RabbitVisual rabbit in rabbits.Values)rabbit.Dispose();rabbits.Clear();}
        private void ClearTails(){foreach(WoofTailVisual tail in tails.Values)tail.Dispose();tails.Clear();felineVisuals.Clear();}
        private void ClearEars(){foreach(EarVisual ear in ears.Values)ear.Dispose();ears.Clear();}
        private void ClearHeads(){headMask.RestoreAll();foreach(CanineHeadVisual head in heads.Values)head.Dispose();heads.Clear();}
        private void OnDisable()
        {
            Camera.onPreCull-=BeforeCull;Camera.onPreRender-=BeforeRender;Camera.onPostRender-=AfterRender;
            try{if(skinSync!=null)skinSync.Stop();}catch(Exception ex){Warn(ex);}
            ClearTails();ClearEars();ClearHeads();ClearRabbits();visualSkins.Clear();captureKey=null;SaveSettings();
        }
        private void OnDestroy()
        {
            OnDisable();
            if(commands!=null)commands.Dispose();
            if(mode!=null)mode.SettingChanged-=SyncSettingsChanged;
            Config.SettingChanged-=AnySettingChanged;
            if(menuSkin!=null)UnityEngine.Object.Destroy(menuSkin);
            if(menuFont!=null)UnityEngine.Object.Destroy(menuFont);
        }
    }
}

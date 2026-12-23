using System;
namespace StickFight.WoofCosmetics
{
    public sealed partial class WoofCosmeticsPlugin
    {
        private SkinProfile localSkin;
        private SkinSync skinSync;
        private readonly System.Collections.Generic.Dictionary<Controller,SkinProfile> visualSkins=new System.Collections.Generic.Dictionary<Controller,SkinProfile>();
        private readonly System.Collections.Generic.Dictionary<Controller,bool> felineVisuals=new System.Collections.Generic.Dictionary<Controller,bool>();
        private SkinProfile CaptureSkin()
        {
            SkinProfile p=new SkinProfile();
            if(headStyle.Value==HeadStyle.Tiger)p.HeadId=4;
            p.Values[(int)SkinValue.TigerScale]=Value(tigerScale);
            p.Values[(int)SkinValue.TigerMuzzleLength]=Value(tigerMuzzleLength);
            p.Values[(int)SkinValue.TigerMuzzleThickness]=Value(tigerMuzzleThickness);
            p.Values[(int)SkinValue.TigerEarHeight]=Value(tigerEarHeight);
            p.Values[(int)SkinValue.TigerEarWidth]=Value(tigerEarWidth);
            p.Values[(int)SkinValue.TigerFollow]=Value(tigerFollow);
            p.Values[(int)SkinValue.TigerResponse]=Value(tigerResponse);
            p.Values[(int)SkinValue.TigerAimStrength]=Value(tigerAimStrength);
            p.Values[(int)SkinValue.TigerAimLimit]=Value(tigerAimLimit);
            p.Values[(int)SkinValue.TigerAimDownLimit]=Value(tigerAimDownLimit);
            p.Values[(int)SkinValue.TigerAimResponse]=Value(tigerAimResponse);
            p.Values[(int)SkinValue.TigerAimTurnResponse]=Value(tigerAimTurnResponse);
            p.Values[(int)SkinValue.TigerFaceWidth]=Value(tigerFaceWidth);
            p.Values[(int)SkinValue.TigerCheekSize]=Value(tigerCheekSize);
            if(tailStyle.Value==TailStyle.Woof)p.Flags|=SkinProfile.Tail;
            if(tailStyle.Value==TailStyle.Cat)p.Flags|=SkinProfile.Cat;
            if(headStyle.Value==HeadStyle.Ears)p.Flags|=SkinProfile.Ears;
            if(headStyle.Value==HeadStyle.Canine)p.Flags|=SkinProfile.Head;
            if(environmentEnabled.Value)p.Flags|=SkinProfile.TailEnvironment;
            if(catEnvironmentEnabled.Value)p.Flags|=SkinProfile.CatEnvironment;
            if(catGestures.Value)p.Flags|=SkinProfile.Gestures;
            if(headStyle.Value==HeadStyle.Rabbit)p.Rabbit|=SkinProfile.RabbitHead;
            if(tailStyle.Value==TailStyle.Rabbit)p.Rabbit|=SkinProfile.RabbitTail;
            if(rabbitEnvironment.Value)p.Rabbit|=SkinProfile.RabbitEnvironment;
            p.Values[(int)SkinValue.RabbitEarLength]=Value(rabbitEarLength);
            p.Values[(int)SkinValue.RabbitEarWidth]=Value(rabbitEarWidth);
            p.Values[(int)SkinValue.RabbitEarSpread]=Value(rabbitEarSpread);
            p.Values[(int)SkinValue.RabbitEarTilt]=Value(rabbitEarTilt);
            p.Values[(int)SkinValue.RabbitEarStiffness]=Value(rabbitEarStiffness);
            p.Values[(int)SkinValue.RabbitEarDamping]=Value(rabbitEarDamping);
            p.Values[(int)SkinValue.RabbitEarInertia]=Value(rabbitEarInertia);
            p.Values[(int)SkinValue.RabbitEarResponse]=Value(rabbitEarResponse);
            p.Values[(int)SkinValue.RabbitTailSize]=Value(rabbitTailSize);
            p.Values[(int)SkinValue.RabbitTailRoot]=Value(rabbitTailRoot);
            p.Values[(int)SkinValue.RabbitTailOffset]=Value(rabbitTailOffset);
            p.Values[(int)SkinValue.RabbitTailResponse]=Value(rabbitTailResponse);
            p.Pose=(byte)catPose.Value;
            p.Values[(int)SkinValue.TailLength]=Value(length);
            p.Values[(int)SkinValue.TailWidth]=Value(width);
            p.Values[(int)SkinValue.TailSway]=Value(sway);
            p.Values[(int)SkinValue.TailDepth]=Value(depth);
            p.Values[(int)SkinValue.TailRoot]=Value(rootHeight);
            p.Values[(int)SkinValue.TailBounce]=Value(bounce);
            p.Values[(int)SkinValue.CatLength]=Value(catLength);
            p.Values[(int)SkinValue.CatWidth]=Value(catWidth);
            p.Values[(int)SkinValue.CatSway]=Value(catSway);
            p.Values[(int)SkinValue.CatDepth]=Value(catDepth);
            p.Values[(int)SkinValue.CatRoot]=Value(catRootHeight);
            p.Values[(int)SkinValue.CatCurl]=Value(catCurl);
            p.Values[(int)SkinValue.CatResponse]=Value(catResponse);
            p.Values[(int)SkinValue.CatRootWidth]=Value(catRootWidth);
            p.Values[(int)SkinValue.CatVariation]=Value(catVariation);
            p.Values[(int)SkinValue.CatFlexibility]=Value(catFlexibility);
            p.Values[(int)SkinValue.CatGestureStrength]=Value(catGestureStrength);
            p.Values[(int)SkinValue.CatGestureMin]=Value(catGesturePauseMin);
            p.Values[(int)SkinValue.CatGestureMax]=Value(catGesturePauseMax);
            p.Values[(int)SkinValue.CatPostureMin]=Value(catPosturePauseMin);
            p.Values[(int)SkinValue.CatPostureMax]=Value(catPosturePauseMax);
            p.Values[(int)SkinValue.CatTransition]=Value(catPostureTransition);
            p.Values[(int)SkinValue.EarWidth]=Value(earWidth);
            p.Values[(int)SkinValue.EarHeight]=Value(earHeight);
            p.Values[(int)SkinValue.EarSpread]=Value(earSpread);
            p.Values[(int)SkinValue.EarTilt]=Value(earTilt);
            p.Values[(int)SkinValue.HeadScale]=Value(headScale);
            p.Values[(int)SkinValue.MuzzleLength]=Value(muzzleLength);
            p.Values[(int)SkinValue.MuzzleThickness]=Value(muzzleThickness);
            p.Values[(int)SkinValue.HeadEarHeight]=Value(headEarHeight);
            p.Values[(int)SkinValue.HeadEarWidth]=Value(headEarWidth);
            p.Values[(int)SkinValue.HeadFollow]=Value(headFollow);
            p.Values[(int)SkinValue.HeadResponse]=Value(headResponse);
            p.Values[(int)SkinValue.HeadAimStrength]=Value(headAimStrength);
            p.Values[(int)SkinValue.HeadAimLimit]=Value(headAimLimit);
            p.Values[(int)SkinValue.HeadAimDownLimit]=Value(headAimDownLimit);
            p.Values[(int)SkinValue.HeadAimResponse]=Value(headAimResponse);
            p.Values[(int)SkinValue.HeadAimTurnResponse]=Value(headAimTurnResponse);
            return p;
        }
        private SkinProfile SkinFor(Controller player)
        {
            SkinProfile remote;
            if(skinSync!=null && skinSync.TryRemote(player,out remote))return remote;
            if(mode.Value==SkinMode.Multiplayer&&!CosmeticTargets.IsLocal(player,MatchmakingHandler.IsNetworkMatch))return SkinProfile.Empty;
            if(SkinModes.PrimaryOnly(mode.Value) && player!=primary)return SkinProfile.Empty;
            return localSkin;
        }
        private void SkinSyncChanged(){nextScan=0;}
        private void SyncSettingsChanged(object sender,EventArgs args)
        { try{if(skinSync!=null&&!SkinModes.Network(mode.Value))skinSync.Stop();}catch(Exception ex){Warn(ex);}primary=null;nextScan=0; }
    }
}

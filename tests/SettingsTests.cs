using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;

internal static class SettingsTestRunner
{
    private static string game;
    public static int Main(string[] args)
    {
        game = args[0];
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs ev)
        {
            string name = new AssemblyName(ev.Name).Name + ".dll";
            foreach (string folder in new string[] { "BepInEx/core", "StickFight_Data/Managed" })
            {
                string path = Path.Combine(Path.Combine(game, folder), name);
                if (File.Exists(path)) return Assembly.LoadFrom(path);
            }
            return null;
        };
        try { InitializePaths(); Run(); Console.WriteLine("PASS: config migration, independent switches, persistence, ranges and old-file preservation."); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void InitializePaths()
    {
        string root = Path.Combine(Path.GetTempPath(), "WoofTestHost-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Type paths = typeof(BepInEx.Paths);
        paths.GetProperty("ConfigPath").GetSetMethod(true).Invoke(null, new object[] { root });
        paths.GetProperty("BepInExConfigPath").GetSetMethod(true).Invoke(null, new object[] { Path.Combine(root, "BepInEx.cfg") });
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Run() { StickFight.WoofCosmetics.WoofCosmeticsPlugin.Test(); }
}

namespace StickFight.WoofCosmetics
{
    // Run the production settings code with the actual BepInEx ConfigFile.
    // Only the Unity plugin host/logger are replaced; this is not a rendering test.
    public sealed partial class WoofCosmeticsPlugin
    {
        private ConfigFile Config;
        private TestLogger Logger = new TestLogger();
        private sealed class TestLogger
        {
            public void LogInfo(object message) { }
            public void LogWarning(object message) { throw new Exception(message.ToString()); }
        }
        private static void Check(bool value, string label) { if (!value) throw new Exception(label); }
        public static void Test()
        {
            string dir = Path.Combine(Path.GetTempPath(), "WoofCosmeticsTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string tailPath = Path.Combine(dir, "stick.plugins.foxtail.cfg");
            string earPath = Path.Combine(dir, "stick.plugins.ears.cfg");
            string path = Path.Combine(dir, "stick.plugins.woofcosmetics.cfg");
            string tailText = "[General]\nEnabled = false\n[Appearance]\nLength = 1.7\nWidth = 0.4\nRootHeight = 0.3\nBehindBodyOffset = 0.08\n[Motion]\nSway = 0.5\n[Hotkeys]\nToggleKey = F6\n";
            string earText = "[General]\nEnabled = true\n[Appearance]\nEarWidth = 0.45\nEarHeight = 0.6\nEarSpread = 0.25\nEarTilt = -10\n[Hotkeys]\nToggleKey = F9\n";
            File.WriteAllText(tailPath, tailText); File.WriteAllText(earPath, earText);
            WoofCosmeticsPlugin first = new WoofCosmeticsPlugin(); first.Config = new ConfigFile(path, false); first.BindSettings();
            Check(!(first.tailStyle.Value == TailStyle.Woof) && !(first.headStyle.Value == HeadStyle.Ears), "Legacy tail switch preserved; default head takes precedence over separate ears");
            Check(first.environmentEnabled.Value && first.bounce.Value == 1.35f, "New avoidance and bounce defaults");
            Check((first.headStyle.Value == HeadStyle.Canine) && first.headFollow.Value == .7f, "Head enabled and torso follow defaults");
            Check(!(first.mode.Value == SkinMode.LocalPrimary) && first.headAimStrength.Value==1 && first.headAimLimit.Value==45 && first.headAimResponse.Value==.08f, "Scope and restrained upward aim defaults");
            Check(first.headAimDownLimit.Value==45 && first.headAimTurnResponse.Value==.18f,"Independent downward limit and frontal turn defaults");
            first.headStyle.Value = HeadStyle.Canine;
            Check(!(first.headStyle.Value == HeadStyle.Ears) && !(first.tailStyle.Value == TailStyle.Woof), "Head disables ears only");
            first.headStyle.Value = HeadStyle.Ears;
            Check(!(first.headStyle.Value == HeadStyle.Canine) && !(first.tailStyle.Value == TailStyle.Woof), "Ears disable head only");
            Check(first.length.Value == 1.7f && first.width.Value == .4f && first.rootHeight.Value == .3f && first.depth.Value == .08f && first.sway.Value == .5f, "Tail migration");
            Check(first.earWidth.Value == .45f && first.earHeight.Value == .6f && first.earSpread.Value == .25f && first.earTilt.Value == -10f, "Ears migration");
            Check(File.ReadAllText(tailPath) == tailText && File.ReadAllText(earPath) == earText, "Old configs unchanged");
            Check(!File.ReadAllText(path).Contains("ToggleKey =") && !File.ReadAllText(path).Contains("TailToggle =") && !File.ReadAllText(path).Contains("EarsToggle ="), "Removed toggle keys");
            first.headStyle.Value = HeadStyle.Original;
            Check(!(first.tailStyle.Value == TailStyle.Woof), "Ear switch must not enable tail");
            first.tailStyle.Value = TailStyle.Woof;
            Check(!(first.headStyle.Value == HeadStyle.Ears), "Tail switch must not enable ears");
            first.length.Value = 99; Check(first.length.Value == 2.5f, "Range clamp");
            first.environmentEnabled.Value = false; first.bounce.Value = 3;
            first.length.Value = .9f; first.Config.Save();
            WoofCosmeticsPlugin second = new WoofCosmeticsPlugin(); second.Config = new ConfigFile(path, false); second.BindSettings();
            Check((second.tailStyle.Value == TailStyle.Woof) && !(second.headStyle.Value == HeadStyle.Ears) && !(second.headStyle.Value == HeadStyle.Canine) && second.length.Value == .9f, "Restart must preserve explicit head-off and other saved values instead of reimporting");
            Check(!second.environmentEnabled.Value && second.bounce.Value == 3, "Environment toggle and bounce persist");
            second.headStyle.Value = HeadStyle.Canine; second.headScale.Value = 1.2f;
            second.mode.Value = SkinMode.LocalPrimary; second.headAimStrength.Value=.8f; second.headAimLimit.Value=42; second.headAimResponse.Value=.2f; second.Config.Save();
            second.headAimDownLimit.Value=30; second.headAimTurnResponse.Value=.22f; second.Config.Save();
            WoofCosmeticsPlugin third = new WoofCosmeticsPlugin(); third.Config = new ConfigFile(path, false); third.BindSettings();
            Check((third.headStyle.Value == HeadStyle.Canine) && !(third.headStyle.Value == HeadStyle.Ears) && (third.tailStyle.Value == TailStyle.Woof) && third.headScale.Value == 1.2f, "Head settings persist independently");
            Check((third.mode.Value == SkinMode.LocalPrimary) && third.headAimStrength.Value==.8f && third.headAimLimit.Value==42 && third.headAimResponse.Value==.2f,"Scope and aim settings persist independently");
            Check(third.headAimDownLimit.Value==30 && third.headAimTurnResponse.Value==.22f,"Downward limit and yaw timing persist independently of upward range");
            string upgradeDir = Path.Combine(dir, "brand-upgrade");
            Directory.CreateDirectory(upgradeDir);
            string previousPath = Path.Combine(upgradeDir, "stick.plugins.foxcosmetics.cfg");
            string previousText = File.ReadAllText(path);
            File.WriteAllText(previousPath, previousText);
            File.WriteAllText(Path.Combine(upgradeDir, "stick.plugins.foxtail.cfg"), tailText);
            WoofCosmeticsPlugin renamed = new WoofCosmeticsPlugin();
            renamed.Config = new ConfigFile(Path.Combine(upgradeDir, "stick.plugins.woofcosmetics.cfg"), false);
            renamed.BindSettings();
            foreach (System.Collections.Generic.KeyValuePair<ConfigDefinition, ConfigEntryBase> entry in third.Config)
                Check(renamed.Config[entry.Key].GetSerializedValue() == entry.Value.GetSerializedValue(), "Full renamed configuration migration: " + entry.Key);
            Check(File.ReadAllText(previousPath) == previousText, "Renaming must not modify old combined config");
            renamed.length.Value = 1.1f; renamed.Config.Save();
            WoofCosmeticsPlugin restarted = new WoofCosmeticsPlugin();
            restarted.Config = new ConfigFile(renamed.Config.ConfigFilePath, false); restarted.BindSettings();
            Check(restarted.length.Value == 1.1f, "Existing Woof config takes precedence over old combined config");
            Check(!File.ReadAllText(restarted.Config.ConfigFilePath).Contains("狐狸"), "New config descriptions use current branding");
            string conflict = Path.Combine(dir, "conflict.cfg");
            File.WriteAllText(conflict, "[CanineHead]\nEnabled = true\n[Ears]\nEnabled = true\n");
            WoofCosmeticsPlugin conflicting = new WoofCosmeticsPlugin(); conflicting.Config = new ConfigFile(conflict, false); conflicting.BindSettings();
            Check((conflicting.headStyle.Value == HeadStyle.Canine) && !(conflicting.headStyle.Value == HeadStyle.Ears), "Conflicting config resolves to head");
            WoofCosmeticsPlugin fresh = new WoofCosmeticsPlugin(); fresh.Config = new ConfigFile(Path.Combine(dir, "fresh/settings.cfg"), false); fresh.BindSettings();
            Check((fresh.tailStyle.Value == TailStyle.Woof) && (fresh.headStyle.Value == HeadStyle.Canine) && !(fresh.headStyle.Value == HeadStyle.Ears) && fresh.length.Value == 1.32f && fresh.earHeight.Value == .7f, "Fresh install enables head and tail, with separate ears off");
            Check(!(fresh.tailStyle.Value == TailStyle.Cat) && fresh.catEnvironmentEnabled.Value, "Cat is opt-in with avoidance enabled");
            Check(fresh.catPose.Value == 0 && fresh.catVariation.Value == .65f && fresh.catFlexibility.Value == 1, "Cat posture defaults are automatic and restrained");
            Check(fresh.catGestures.Value && fresh.catGestureStrength.Value == 2 && fresh.catLength.Value == .9f, "Requested cat length and gesture strength defaults");
            Check(fresh.catGesturePauseMin.Value==2.5f && fresh.catGesturePauseMax.Value==8f && fresh.catPostureTransition.Value==2.5f,"Independent timing defaults");
            fresh.tailStyle.Value = TailStyle.Cat;
            Check(!(fresh.tailStyle.Value == TailStyle.Woof) && (fresh.headStyle.Value == HeadStyle.Canine), "Cat disables canine tail only");
            fresh.catLength.Value = 1.6f; fresh.catCurl.Value = .6f;
            fresh.catPose.Value = 3; fresh.catVariation.Value = .2f; fresh.catFlexibility.Value = 1.4f;
            fresh.catGestures.Value = false; fresh.catGestureStrength.Value = 1.3f;
            fresh.catGesturePauseMin.Value=.1f;fresh.catGesturePauseMax.Value=.3f;
            fresh.catPosturePauseMin.Value=.2f;fresh.catPosturePauseMax.Value=.4f;fresh.catPostureTransition.Value=3.5f;
            fresh.catEnvironmentEnabled.Value = false; fresh.Config.Save();
            WoofCosmeticsPlugin catReload = new WoofCosmeticsPlugin();
            catReload.Config = new ConfigFile(fresh.Config.ConfigFilePath, false); catReload.BindSettings();
            Check((catReload.tailStyle.Value == TailStyle.Cat) && !(catReload.tailStyle.Value == TailStyle.Woof) && catReload.catLength.Value == 1.6f && catReload.catCurl.Value == .6f && !catReload.catEnvironmentEnabled.Value, "Cat settings survive restart");
            Check(catReload.catPose.Value == 3 && catReload.catVariation.Value == .2f && catReload.catFlexibility.Value == 1.4f, "Cat posture and twisting settings survive restart");
            Check(!catReload.catGestures.Value && catReload.catGestureStrength.Value == 1.3f, "Active gesture toggle and strength persist");
            Check(catReload.catGesturePauseMin.Value==.1f && catReload.catGesturePauseMax.Value==.3f && catReload.catPosturePauseMin.Value==.2f && catReload.catPosturePauseMax.Value==.4f && catReload.catPostureTransition.Value==3.5f,"Timing values survive restart");
            catReload.catGesturePauseMin.Value=0;Check(catReload.catGesturePauseMin.Value==.1f,"Minimum pause is 0.1 seconds");
            catReload.catGestureStrength.Value=99;Check(catReload.catGestureStrength.Value==4,"Raised amplitude limit is four");
            catReload.catPose.Value = 99; Check(catReload.catPose.Value == 6, "Posture range clamp including tucked and low");
            catReload.tailStyle.Value = TailStyle.Woof;
            Check(!(catReload.tailStyle.Value == TailStyle.Cat) && (catReload.tailStyle.Value == TailStyle.Woof), "Canine disables cat");
            catReload.tailStyle.Value = TailStyle.None;
            Check(!(catReload.tailStyle.Value == TailStyle.Cat) && !(catReload.tailStyle.Value == TailStyle.Woof), "Both tails can be off");
            catReload.catWidth.Value = 99; Check(catReload.catWidth.Value == .3f, "Cat width range");
            string tailConflict = Path.Combine(dir, "tail-conflict.cfg");
            File.WriteAllText(tailConflict, "[Tail]\nEnabled = true\n[CatTail]\nEnabled = true\n");
            WoofCosmeticsPlugin catConflict = new WoofCosmeticsPlugin(); catConflict.Config = new ConfigFile(tailConflict, false); catConflict.BindSettings();
            Check((catConflict.tailStyle.Value == TailStyle.Cat) && !(catConflict.tailStyle.Value == TailStyle.Woof), "Conflicting config resolves to opt-in cat");

            Check(fresh.mode.Value==SkinMode.LocalAll,"Fresh mode stays local");
            fresh.mode.Value=(SkinMode)99;Check(fresh.mode.Value==SkinMode.LocalAll,"Invalid mode clamps safely");
            fresh.tailStyle.Value=(TailStyle)99;Check(fresh.tailStyle.Value==TailStyle.Woof,"Invalid tail choice clamps safely");
            fresh.headStyle.Value=(HeadStyle)99;Check(fresh.headStyle.Value==HeadStyle.Canine,"Invalid head choice clamps safely");
            ConfigEntry<float>[] wireEntries={fresh.length,fresh.width,fresh.sway,fresh.depth,fresh.rootHeight,fresh.bounce,fresh.catLength,fresh.catWidth,fresh.catSway,fresh.catDepth,fresh.catRootHeight,fresh.catCurl,fresh.catResponse,fresh.catRootWidth,fresh.catVariation,fresh.catFlexibility,fresh.catGestureStrength,fresh.catGesturePauseMin,fresh.catGesturePauseMax,fresh.catPosturePauseMin,fresh.catPosturePauseMax,fresh.catPostureTransition,fresh.earWidth,fresh.earHeight,fresh.earSpread,fresh.earTilt,fresh.headScale,fresh.muzzleLength,fresh.muzzleThickness,fresh.headEarHeight,fresh.headEarWidth,fresh.headFollow,fresh.headResponse,fresh.headAimStrength,fresh.headAimLimit,fresh.headAimDownLimit,fresh.headAimResponse,fresh.headAimTurnResponse,fresh.rabbitEarLength,fresh.rabbitEarWidth,fresh.rabbitEarSpread,fresh.rabbitEarTilt,fresh.rabbitEarStiffness,fresh.rabbitEarDamping,fresh.rabbitEarInertia,fresh.rabbitEarResponse,fresh.rabbitTailSize,fresh.rabbitTailRoot,fresh.rabbitTailOffset,fresh.rabbitTailResponse,fresh.tigerScale,fresh.tigerMuzzleLength,fresh.tigerMuzzleThickness,fresh.tigerEarHeight,fresh.tigerEarWidth,fresh.tigerFollow,fresh.tigerResponse,fresh.tigerAimStrength,fresh.tigerAimLimit,fresh.tigerAimDownLimit,fresh.tigerAimResponse,fresh.tigerAimTurnResponse,fresh.tigerFaceWidth,fresh.tigerCheekSize};
            for(int i=0;i<wireEntries.Length;i++)
            {
                AcceptableValueRange<float> range=(AcceptableValueRange<float>)wireEntries[i].Description.AcceptableValues;
                Check((float)wireEntries[i].DefaultValue==SkinProfile.Defaults[i]&&range.MinValue==SkinProfile.Minimum[i]&&range.MaxValue==SkinProfile.Maximum[i],"Wire schema matches config defaults/ranges: "+wireEntries[i].Definition);
            }
            string legacyMode=Path.Combine(dir,"legacy-modes.cfg");
            File.WriteAllText(legacyMode,"[General]\nOnlyLocalPlayer = true\n[CatTail]\nEnabled = true\nLength = 1.15\n[CanineHead]\nEnabled = false\n[Ears]\nEnabled = true\n");
            WoofCosmeticsPlugin upgraded=new WoofCosmeticsPlugin();upgraded.Config=new ConfigFile(legacyMode,false);upgraded.BindSettings();
            Check(upgraded.mode.Value==SkinMode.LocalPrimary&&upgraded.tailStyle.Value==TailStyle.Cat&&upgraded.headStyle.Value==HeadStyle.Ears,"Legacy scope and independent switches become choices");
            Check(upgraded.catLength.Value==1.15f,"User-selected numeric values survive migration");
            Check(!File.ReadAllText(legacyMode).Contains("OnlyLocalPlayer")&&!File.ReadAllText(legacyMode).Contains("Enabled ="),"Old scope/module toggle entries are removed");
            upgraded.mode.Value=SkinMode.Multiplayer;upgraded.tailStyle.Value=TailStyle.None;upgraded.headStyle.Value=HeadStyle.Original;upgraded.Config.Save();
            WoofCosmeticsPlugin selected=new WoofCosmeticsPlugin();selected.Config=new ConfigFile(legacyMode,false);selected.BindSettings();
            Check(selected.mode.Value==SkinMode.Multiplayer&&selected.tailStyle.Value==TailStyle.None&&selected.headStyle.Value==HeadStyle.Original,"Explicit new modes and original/no-tail choices persist");
            selected.headStyle.Value=HeadStyle.Rabbit;selected.tailStyle.Value=TailStyle.Rabbit;
            selected.rabbitEarStiffness.Value=40;selected.rabbitTailSize.Value=.28f;selected.rabbitEnvironment.Value=false;selected.Config.Save();
            WoofCosmeticsPlugin rabbit=new WoofCosmeticsPlugin();rabbit.Config=new ConfigFile(legacyMode,false);rabbit.BindSettings();
            Check(rabbit.headStyle.Value==HeadStyle.Rabbit&&rabbit.tailStyle.Value==TailStyle.Rabbit&&rabbit.rabbitEarStiffness.Value==40&&rabbit.rabbitTailSize.Value==.28f&&!rabbit.rabbitEnvironment.Value,"Rabbit styles and independent settings persist");
            Check(wireEntries.Length==(int)SkinValue.Count,"All settings represented by wire schema");
            string rabbitOld=Path.Combine(dir,"rabbit-1.8.0.cfg");
            File.WriteAllText(rabbitOld,"[RabbitHead]\nEarLength = 1.35\n[RabbitTail]\nBackOffset = 0.075\n");
            WoofCosmeticsPlugin rabbitUpgrade=new WoofCosmeticsPlugin();rabbitUpgrade.Config=new ConfigFile(rabbitOld,false);rabbitUpgrade.BindSettings();
            Check(rabbitUpgrade.rabbitEarLength.Value==1.996f&&rabbitUpgrade.rabbitTailOffset.Value==.12f,"Previous rabbit defaults adopt longer ears and distinct tail attachment");
            rabbitUpgrade.rabbitEarLength.Value=1.35f;rabbitUpgrade.rabbitTailOffset.Value=.075f;rabbitUpgrade.Config.Save();
            WoofCosmeticsPlugin rabbitAgain=new WoofCosmeticsPlugin();rabbitAgain.Config=new ConfigFile(rabbitOld,false);rabbitAgain.BindSettings();
            Check(rabbitAgain.rabbitEarLength.Value==1.35f&&rabbitAgain.rabbitTailOffset.Value==.075f,"Rabbit migration runs only once");
            string rabbitCustom=Path.Combine(dir,"rabbit-custom.cfg");
            File.WriteAllText(rabbitCustom,"[RabbitHead]\nEarLength = 1.75\n[RabbitTail]\nBackOffset = 0.11\n");
            WoofCosmeticsPlugin customRabbit=new WoofCosmeticsPlugin();customRabbit.Config=new ConfigFile(rabbitCustom,false);customRabbit.BindSettings();
            Check(customRabbit.rabbitEarLength.Value==1.75f&&customRabbit.rabbitTailOffset.Value==.11f,"Custom rabbit size and offset survive upgrade");
            Check(fresh.rabbitEarLength.DefaultValue.Equals(1.996f)&&fresh.rabbitTailSize.DefaultValue.Equals(.178f)&&fresh.rabbitTailRoot.DefaultValue.Equals(0f)&&fresh.rabbitTailOffset.DefaultValue.Equals(.12f),"Rabbit defaults adopt current saved user preset");
            selected.headStyle.Value=HeadStyle.Tiger;selected.tigerMuzzleLength.Value=.39f;selected.tigerCheekSize.Value=1.22f;
            selected.headScale.Value=1.45f;selected.Config.Save();
            WoofCosmeticsPlugin tiger=new WoofCosmeticsPlugin();tiger.Config=new ConfigFile(legacyMode,false);tiger.BindSettings();
            Check(tiger.headStyle.Value==HeadStyle.Tiger&&tiger.tigerMuzzleLength.Value==.39f&&tiger.tigerCheekSize.Value==1.22f,"Tiger selection and settings persist");
            Check(tiger.headScale.Value==1.45f&&tiger.tigerScale.Value==1.35f&&tiger.rabbitEarStiffness.Value==40,"Canine and rabbit parameters remain independent");
            Check(tiger.tailStyle.Value==TailStyle.Rabbit,"Tiger does not change tail selection");
            string tigerOld=Path.Combine(dir,"tiger-1.10.0.cfg");
            File.WriteAllText(tigerOld,"[TigerHead]\nScale = 1\n");
            WoofCosmeticsPlugin larger=new WoofCosmeticsPlugin();larger.Config=new ConfigFile(tigerOld,false);larger.BindSettings();
            Check(larger.tigerScale.Value==1.35f,"Old default tiger scale adopts the requested 1.35 default");
            larger.tigerScale.Value=1f;larger.Config.Save();
            WoofCosmeticsPlugin once=new WoofCosmeticsPlugin();once.Config=new ConfigFile(tigerOld,false);once.BindSettings();
            Check(once.tigerScale.Value==1f,"Explicit scale choices survive subsequent launches");
            string tigerRecent=Path.Combine(dir,"tiger-1.10.1.cfg");
            File.WriteAllText(tigerRecent,"[General]\nTigerScaleRevision = 1\n[TigerHead]\nScale = 1.1\n");
            WoofCosmeticsPlugin recentTiger=new WoofCosmeticsPlugin();recentTiger.Config=new ConfigFile(tigerRecent,false);recentTiger.BindSettings();
            Check(recentTiger.tigerScale.Value==1.35f,"Revision 1 defaults advance to 1.35");
            string tigerCustom=Path.Combine(dir,"tiger-custom.cfg");
            File.WriteAllText(tigerCustom,"[TigerHead]\nScale = 1.25\n");
            WoofCosmeticsPlugin customTiger=new WoofCosmeticsPlugin();customTiger.Config=new ConfigFile(tigerCustom,false);customTiger.BindSettings();
            Check(customTiger.tigerScale.Value==1.25f,"Customized tiger size survives upgrade");
            Check(fresh.catWidth.Value==.131f&&fresh.catRootWidth.Value==1.174f,"Cat defaults adopt the saved user preset");
            Console.WriteLine("Test artifacts: " + dir);
        }
    }
}

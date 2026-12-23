using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace StickFight.WoofCosmetics
{
    public sealed partial class WoofCosmeticsPlugin
    {
        private ConfigEntry<float> tigerScale, tigerMuzzleLength, tigerMuzzleThickness, tigerEarHeight, tigerEarWidth, tigerFollow, tigerResponse, tigerAimStrength, tigerAimLimit, tigerAimDownLimit, tigerAimResponse, tigerAimTurnResponse, tigerFaceWidth, tigerCheekSize;
        private ConfigEntry<bool> rabbitEnvironment;
        private ConfigEntry<float> rabbitEarLength, rabbitEarWidth, rabbitEarSpread, rabbitEarTilt, rabbitEarStiffness, rabbitEarDamping, rabbitEarInertia, rabbitEarResponse, rabbitTailSize, rabbitTailRoot, rabbitTailOffset, rabbitTailResponse;
        private ConfigEntry<bool> environmentEnabled;
        private ConfigEntry<SkinMode> mode;
        private ConfigEntry<TailStyle> tailStyle;
        private ConfigEntry<HeadStyle> headStyle;
        private ConfigEntry<KeyCode> menuKey;
        private ConfigEntry<float> length, width, sway, depth, rootHeight, bounce;
        private ConfigEntry<bool> catEnvironmentEnabled;
        private ConfigEntry<float> catLength, catWidth, catSway, catDepth, catRootHeight, catCurl, catResponse, catRootWidth;
        private ConfigEntry<int> catPose;
        private ConfigEntry<float> catVariation, catFlexibility;
        private ConfigEntry<bool> catGestures;
        private ConfigEntry<float> catGestureStrength;
        private ConfigEntry<float> catGesturePauseMin, catGesturePauseMax, catPosturePauseMin, catPosturePauseMax, catPostureTransition;
        private ConfigEntry<float> earWidth, earHeight, earSpread, earTilt;
        private ConfigEntry<float> headScale, muzzleLength, muzzleThickness, headEarHeight, headEarWidth, headFollow, headResponse;
        private ConfigEntry<float> headAimStrength, headAimLimit, headAimDownLimit, headAimResponse, headAimTurnResponse;

        private ConfigEntry<float> Number(string section, string key, float value, float min, float max, string text)
        {
            return Config.Bind<float>(section, key, value,
                new ConfigDescription(text, new AcceptableValueRange<float>(min, max)));
        }
        private static float Value(ConfigEntry<float> entry)
        {
            float v = entry.Value;
            return float.IsNaN(v) || float.IsInfinity(v) ? (float)entry.DefaultValue : v;
        }
        private void BindSettings()
        {
            Config.SaveOnConfigSet = false;
            // The former combined plugin used a different GUID. Copy its full
            // configuration only on first launch, before binding any defaults.
            // Retain this historical filename solely for upgrade compatibility.
            string previousConfig = Path.Combine(Path.GetDirectoryName(Config.ConfigFilePath), "stick.plugins.foxcosmetics.cfg");
            if (!File.Exists(Config.ConfigFilePath) && File.Exists(previousConfig))
            {
                File.Copy(previousConfig, Config.ConfigFilePath, false);
                Config.Reload();
                Logger.LogInfo("Woof 外观已继承旧版完整配置。");
            }
            tigerScale=Number("TigerHead","Scale",1.35f,0.6f,1.8f,"头部整体大小，默认 1.35，等比放大。独立于犬科头部参数，仅改变显示。");
            ConfigEntry<int> tigerScaleRevision=Config.Bind<int>("General","TigerScaleRevision",0,"虎头默认大小迁移版本，由模组维护。");
            if(tigerScaleRevision.Value<3)
            {
                if(Math.Abs(tigerScale.Value-1f)<.00001f||Math.Abs(tigerScale.Value-1.1f)<.00001f||Math.Abs(tigerScale.Value-1.32f)<.00001f)tigerScale.Value=1.35f;
                tigerScaleRevision.Value=3;
            }
            tigerMuzzleLength=Number("TigerHead","MuzzleLength",0.44f,0.22f,0.6f,"吻部前伸长度（保持向下的鼻梁走势）。独立于犬科头部参数，仅改变显示。");
            tigerMuzzleThickness=Number("TigerHead","MuzzleThickness",1.0f,0.7f,1.3f,"吻部上下厚度。独立于犬科头部参数，仅改变显示。");
            tigerEarHeight=Number("TigerHead","EarHeight",0.44f,0.28f,0.64f,"圆钝耳廓高度。独立于犬科头部参数，仅改变显示。");
            tigerEarWidth=Number("TigerHead","EarWidth",0.28f,0.18f,0.4f,"圆钝耳廓宽度。独立于犬科头部参数，仅改变显示。");
            tigerFollow=Number("TigerHead","Follow",0.7f,0.0f,1.0f,"倾斜跟随（0 颈部 → 1 躯干）。独立于犬科头部参数，仅改变显示。");
            tigerResponse=Number("TigerHead","Response",0.1f,0.02f,0.5f,"身体转向平滑时间（秒）。独立于犬科头部参数，仅改变显示。");
            tigerAimStrength=Number("TigerHead","AimStrength",1.0f,0.0f,1.0f,"瞄准跟随强度（0 关闭）。独立于犬科头部参数，仅改变显示。");
            tigerAimLimit=Number("TigerHead","AimLimit",45.0f,0.0f,120.0f,"抬头角上限（度）。独立于犬科头部参数，仅改变显示。");
            tigerAimDownLimit=Number("TigerHead","AimDownLimit",45.0f,0.0f,70.0f,"低头角上限（度）。独立于犬科头部参数，仅改变显示。");
            tigerAimResponse=Number("TigerHead","AimResponse",0.08f,0.02f,0.5f,"俯仰跟随平滑时间（秒）。独立于犬科头部参数，仅改变显示。");
            tigerAimTurnResponse=Number("TigerHead","AimTurnResponse",0.18f,0.06f,0.6f,"左右转头平滑时间（秒）。独立于犬科头部参数，仅改变显示。");
            tigerFaceWidth=Number("TigerHead","FaceWidth",1.0f,0.8f,1.25f,"脸部宽度倍率。独立于犬科头部参数，仅改变显示。");
            tigerCheekSize=Number("TigerHead","CheekSize",1.0f,0.5f,1.5f,"三角腮毛大小。独立于犬科头部参数，仅改变显示。");
            rabbitEnvironment=Config.Bind<bool>("RabbitHead","EnvironmentAvoidance",true,"兔耳避让环境，只修正耳朵显示，不增加实际关节或碰撞体。");
            rabbitEarLength=Number("RabbitHead","EarLength",1.996f,0.5f,2.5f,"兔耳长度，相对原头部直径。默认 1.996，细耳根、饱满中上段、圆耳尖。");
            rabbitEarWidth=Number("RabbitHead","EarWidth",0.32f,0.15f,0.65f,"兔耳宽度，相对原头部直径。");
            rabbitEarSpread=Number("RabbitHead","EarSpread",0.22f,0.1f,0.4f,"左右耳根距头部中心的距离比例。");
            rabbitEarTilt=Number("RabbitHead","EarTilt",10f,0f,40f,"耳朵向外倾斜角度。");
            rabbitEarStiffness=Number("RabbitHead","Stiffness",30f,8f,80f,"兔耳挺度，越大越挺立、越快回正。默认 30，耳根比耳尖稳定。");
            rabbitEarDamping=Number("RabbitHead","Damping",0.48f,0.12f,1f,"弹晃阻尼，越大越快停止震荡。");
            rabbitEarInertia=Number("RabbitHead","Inertia",1.8f,0f,8f,"移动惯性及重力弯折幅度。默认 1.8，上限 8；与挺度独立，增大可强化弹晃。");
            rabbitEarResponse=Number("RabbitHead","TurnResponse",0.1f,0.04f,0.4f,"身体转动与左右转向的平滑时间（秒）。");
            rabbitTailSize=Number("RabbitTail","Diameter",0.178f,0.08f,0.45f,"兔尾圆球直径（世界单位），不拉伸、不弹动。");
            rabbitTailRoot=Number("RabbitTail","RootHeight",0f,0f,0.65f,"兔尾固定点在髋部到躯干间的高度。");
            rabbitTailOffset=Number("RabbitTail","BackOffset",0.12f,0f,0.2f,"圆球球心到身体固定点的后移距离（世界单位），默认 0.12。范围 0～0.2 完整生效，不再根据尾球大小限制距离，允许球体与躯干之间留空隙。");
            rabbitTailResponse=Number("RabbitTail","TurnResponse",0.13f,0.04f,0.5f,"兔尾左右转向平滑时间（秒），不延迟身体位置跟随。");
            ConfigEntry<int> rabbitShapeRevision=Config.Bind<int>("General","RabbitShapeRevision",0,"兔子默认外观迁移版本，由模组维护。");
            if(rabbitShapeRevision.Value<1)
            {
                // Upgrade only the former defaults once. Custom values and
                // subsequent deliberate selections of old values survive.
                if(Math.Abs(rabbitEarLength.Value-1.35f)<.00001f)rabbitEarLength.Value=(float)rabbitEarLength.DefaultValue;
                if(Math.Abs(rabbitTailOffset.Value-.075f)<.00001f)rabbitTailOffset.Value=.12f;
                rabbitShapeRevision.Value=1;
            }
            bool migrate = !File.Exists(Config.ConfigFilePath);
            ConfigEntry<bool> onlyLocal = Config.Bind<bool>("General", "OnlyLocalPlayer", false, "只修改当前本机主控角色的尾巴、耳朵和犬科头部。优先本地键盘玩家；无键盘时选择本地 playerID 最小的手柄玩家。联机必须有本地控制权，AI 和其他玩家保持本模组修改前的外观。");
            ConfigEntry<bool> tailEnabled = Config.Bind<bool>("Tail", "Enabled", true, "开启犬科尾巴，与猫科尾巴互斥。仅本机视觉效果。");
            ConfigEntry<bool> catEnabled = Config.Bind<bool>("CatTail", "Enabled", false, "开启猫科尾巴，与犬科尾巴互斥。开启一项自动关闭另一项，均可关闭；默认关闭猫尾。");
            catEnvironmentEnabled = Config.Bind<bool>("CatTail", "EnvironmentAvoidance", true, "猫尾避让实体环境，只修正显示形状，不增加碰撞体或影响玩法。");
            catLength = Number("CatTail", "Length", .9f, .25f, 2.5f, "猫尾长度，默认 0.9。自由运动和环境避让均保持配置弧长。");
            catWidth = Number("CatTail", "Width", .131f, .035f, .3f, "猫尾主体宽度。保留较厚尾根，中段略收、后段稍饱满，末端为圆钝的半圆封口。");
            catRootWidth = Number("CatTail", "RootWidthRatio", 1.174f, 1f, 1.4f, "尾根相对于主体的粗细倍率，默认 1.174。最靠近身体的一小段自动埋入躯干后平滑接出，不削细整段尾根。");
            catRootHeight = Number("CatTail", "RootHeight", .16f, 0, 1, "猫尾根在髋部到躯干之间的高度比例。");
            catSway = Number("CatTail", "Sway", .7f, 0, 3, "猫尾自然扫动幅度，主要集中在尾尖；0 仍保留移动惯性。");
            catDepth = Number("CatTail", "BehindBodyOffset", .04f, .01f, .2f, "猫尾向屏幕内偏移的距离。");
            catCurl = Number("CatTail", "TipCurl", 1f, 0, 1.5f, "尾尖弯曲倍率；0 不额外内勾，1 为当前姿态的自然弯曲。尾身不会因此固定上扬。");
            catResponse = Number("CatTail", "FollowResponse", .24f, .1f, .6f, "跟随柔软程度（秒）。越大，转向和尾尖的延迟越明显。");
            catPose = Config.Bind<int>("CatTail", "Posture", 0, new ConfigDescription("姿态：0 随机变化，1 放松下垂，2 轻度上扬，3 好奇弯钩，4 活跃，5 夹尾，6 低垂贴地。随机模式以放松为基础，随机选择姿态和停留时间，平滑衔接；仅为外观表现，不读取真实情绪。", new AcceptableValueRange<int>(0, 6)));
            catVariation = Number("CatTail", "PostureVariation", .65f, 0, 1, "自动姿态变化强度。0 始终以放松姿态为基础，1 完整表现各个姿态；手动姿态不受此项影响。");
            catFlexibility = Number("CatTail", "Flexibility", 1f, 0, 2, "沿尾身传递的柔软扭动与惯性回甩强度。越大弯曲和甩动越明显。0 关闭自然扭动，仍保留基础移动惯性、转向和姿态变化。");
            catGestures = Config.Bind<bool>("CatTail", "ActiveGestures", true, "偶尔主动卷尾、S 形扭动或连续轻甩几下，随机间隔、幅度和次数，默认开启。独立于姿态选择及自然摆动，不影响玩法。");
            catGestureStrength = Number("CatTail", "GestureStrength", 2f, 0, 4, "主动卷尾、轻甩的幅度。默认 2，上限 4；极大幅度柔和限幅，避免卷成局部小结。0 不产生主动动作；仍保留移动惯性与自然摆动。");
            catGesturePauseMin = Number("CatTail", "GesturePauseMin", 2.5f, .1f, 60, "一次主动动作完成后，随机休息的最短秒数，最低 0.1 秒。与最长值填写颠倒时按大小排序使用。");
            catGesturePauseMax = Number("CatTail", "GesturePauseMax", 8f, .1f, 60, "一次主动动作完成后，随机休息的最长秒数。修改时保留正在进行的动作。");
            catPosturePauseMin = Number("CatTail", "PosturePauseMin", 4f, .1f, 60, "随机姿态过渡完成后，保持姿态的最短秒数，最低 0.1 秒。与最长值填写颠倒时按大小排序使用。");
            catPosturePauseMax = Number("CatTail", "PosturePauseMax", 11f, .1f, 60, "随机姿态过渡完成后，保持姿态的最长秒数。不会因间隔很短而打断当前过渡。");
            catPostureTransition = Number("CatTail", "PostureTransition", 2.5f, .5f, 8, "姿态过渡时间（秒）。默认 2.5，越大越缓慢柔和；手动选择和随机姿态均保留平滑响应。");
            environmentEnabled = Config.Bind<bool>("Tail", "EnvironmentAvoidance", true, "尾巴避让实体环境，默认开启。只修正显示形状，不增加碰撞体或影响玩法。");
            bounce = Number("Tail", "Bounce", 1.35f, .25f, 3f, "弹动强度。1 为旧版，上限 3；加强回弹与侧向惯性，不提高最大拉伸长度。");
            ConfigEntry<bool> earsEnabled = Config.Bind<bool>("Ears", "Enabled", false, "独立开启 Woof 耳朵。默认关闭，与自带耳朵的犬科头部互斥。仅本机视觉效果。");
            ConfigEntry<bool> headEnabled = Config.Bind<bool>("CanineHead", "Enabled", true, "开启额外绘制的犬科头部（自带耳朵），默认开启。支持正面、侧面及俯仰的连续转向，与独立耳朵模块互斥。只在渲染时遮蔽原头部，不替换 Sprite 或改变物理结构。");
            headScale = Number("CanineHead", "Scale", 1f, .6f, 1.8f, "头部整体大小，相对于原头部。");
            muzzleLength = Number("CanineHead", "MuzzleLength", .36f, .10f, .65f, "犬科吻部沿头部朝向向前伸出的长度。正面、侧面和俯仰共用同一吻部形状，显示长度随朝向投影变化。");
            muzzleThickness = Number("CanineHead", "MuzzleThickness", 1.25f, .5f, 1.8f, "犬科吻部的上下厚度倍率；调整上缘与下颌之间的厚度，所有朝向共用此形状。");
            headEarHeight = Number("CanineHead", "EarHeight", .75f, .15f, 1.2f, "犬科头部自带耳朵的高度，相对于头部。");
            headEarWidth = Number("CanineHead", "EarWidth", .48f, .25f, .7f, "犬科头部自带耳朵的底部宽度，相对于头部。");
            headFollow = Number("CanineHead", "BodyFollow", .7f, 0f, 1f, "倾斜方向中躯干的权重：0 跟随颈部连线，1 跟随髋部到躯干的连线。均保留翻滚；左右转向读取实际身体关节。");
            headResponse = Number("CanineHead", "TurnResponse", .10f, .02f, .5f, "转向平滑时间（秒）；越大越柔和、延迟越明显。");
            headAimStrength = Number("CanineHead", "AimStrength", 1f, 0f, 1f, "瞄准对头部左右转向和俯仰的影响；1 时左右瞄准呈侧脸，接近正上/正下呈正脸，斜向连续过渡。0 关闭瞄准跟随，仍跟随身体。抬头/低头分别受各自角度上限限制。");
            headAimLimit = Number("CanineHead", "AimPitchLimit", 45f, 0f, 120f, "相对身体的抬头角上限（度）。默认 45，避免瞄准正上方时头部后仰过度；实际幅度再乘以跟随强度。");
            headAimDownLimit = Number("CanineHead", "AimDownLimit", 45f, 0f, 70f, "相对身体的低头角上限（度）。默认 45，避免头部完全朝下导致颈部观感不自然。");
            headAimResponse = Number("CanineHead", "AimResponse", .08f, .02f, .5f, "瞄准跟随平滑时间（秒）。死亡或瞄准源丢失后平滑回到身体朝向。");
            headAimTurnResponse = Number("CanineHead", "AimTurnResponse", .18f, .06f, .6f, "左右转头平滑时间（秒）；经过可见的正脸中间态，俯仰独立平滑，反向切换保留连续速度。");
            menuKey = Config.Bind<KeyCode>("Hotkeys", "Menu", KeyCode.F4, "打开中文设置面板；None 表示禁用快捷键。");
            length = Number("Tail", "Length", 1.32f, .25f, 2.5f, "尾巴长度。");
            width = Number("Tail", "Width", .30f, .08f, .9f, "尾巴最宽处的宽度。");
            rootHeight = Number("Tail", "RootHeight", .16f, 0f, 1f, "尾根在髋部到躯干之间的高度比例。");
            sway = Number("Tail", "Sway", 1f, 0f, 3f, "自然起伏幅度；0 仍保留移动惯性。");
            depth = Number("Tail", "BehindBodyOffset", .04f, .01f, .2f, "向屏幕内偏移的距离。");
            earWidth = Number("Ears", "EarWidth", .50f, .1f, .5f, "单耳底边宽度，相对于头部宽度。");
            earHeight = Number("Ears", "EarHeight", .70f, .2f, .7f, "耳朵高度，相对于头部高度。");
            earSpread = Number("Ears", "EarSpread", .22f, .15f, .4f, "单耳中心到头部中心的距离比例。");
            earTilt = Number("Ears", "EarTilt", 15f, -30f, 30f, "向外倾斜的角度，负数向内。");
            if (migrate)
            {
                ReadLegacy("stick.plugins.foxtail.cfg", delegate(ConfigFile old)
                {
                    Import(old, "General", "Enabled", tailEnabled);
                    Import(old, "Appearance", "Length", length);
                    Import(old, "Appearance", "Width", width);
                    Import(old, "Appearance", "RootHeight", rootHeight);
                    Import(old, "Appearance", "BehindBodyOffset", depth);
                    Import(old, "Motion", "Sway", sway);
                });
                ReadLegacy("stick.plugins.ears.cfg", delegate(ConfigFile old)
                {
                    Import(old, "General", "Enabled", earsEnabled);
                    Import(old, "Appearance", "EarWidth", earWidth);
                    Import(old, "Appearance", "EarHeight", earHeight);
                    Import(old, "Appearance", "EarSpread", earSpread);
                    Import(old, "Appearance", "EarTilt", earTilt);
                });
            }
            bool hadMode=HasSavedSetting("General","AppearanceMode");
            bool hadTail=HasSavedSetting("Appearance","TailStyle");
            bool hadHead=HasSavedSetting("Appearance","HeadStyle");
            mode=Config.Bind<SkinMode>("General","AppearanceMode",SkinMode.LocalAll,
                new ConfigDescription("LocalPrimary 只装扮自己（本机主控、不联网）；LocalAll 统一外观（本地所有角色套用我的设置、不联网）；Multiplayer 各自外观（Steam 联机双向同步，未参与者保持原皮）。",
                new EnumOptions<SkinMode>(SkinMode.LocalAll)));
            tailStyle=Config.Bind<TailStyle>("Appearance","TailStyle",TailStyle.Woof,
                new ConfigDescription("尾巴样式：None 无尾巴，Woof 犬科尾巴，Cat 猫科尾巴，Rabbit 兔子圆球尾巴。各样式参数独立保存。",
                new EnumOptions<TailStyle>(TailStyle.Woof)));
            headStyle=Config.Bind<HeadStyle>("Appearance","HeadStyle",HeadStyle.Canine,
                new ConfigDescription("头部样式：Original 原版，Ears 原版加兽耳，Canine 犬科头部（自带耳朵），Rabbit 原圆头加动态长兔耳，Tiger 猫科虎头（无斑纹、自带耳朵）。各样式参数独立保存。",
                new EnumOptions<HeadStyle>(HeadStyle.Canine)));
            if(!hadMode)mode.Value=onlyLocal.Value?SkinMode.LocalPrimary:SkinMode.LocalAll;
            if(!hadTail)tailStyle.Value=catEnabled.Value?TailStyle.Cat:tailEnabled.Value?TailStyle.Woof:TailStyle.None;
            if(!hadHead)headStyle.Value=headEnabled.Value?HeadStyle.Canine:earsEnabled.Value?HeadStyle.Ears:HeadStyle.Original;
            foreach(ConfigEntryBase old in new ConfigEntryBase[]{onlyLocal,tailEnabled,catEnabled,earsEnabled,headEnabled})Config.Remove(old.Definition);
            Config.Save();
        }
        private bool HasSavedSetting(string section,string key)
        {
            if(!File.Exists(Config.ConfigFilePath))return false;
            bool inside=false;
            foreach(string raw in File.ReadAllLines(Config.ConfigFilePath))
            {
                string line=raw.Trim();
                if(line.StartsWith("[")){inside=line=="["+section+"]";continue;}
                if(!inside||line.StartsWith("#"))continue;
                int equals=line.IndexOf('=');
                if(equals>=0&&line.Substring(0,equals).Trim()==key)return true;
            }
            return false;
        }
        private sealed class EnumOptions<T>:AcceptableValueBase where T:struct
        {
            private readonly T fallback;
            internal EnumOptions(T fallback):base(typeof(T)){this.fallback=fallback;}
            public override bool IsValid(object value){return value is T&&Enum.IsDefined(typeof(T),value);}
            public override object Clamp(object value){return IsValid(value)?value:fallback;}
            public override string ToDescriptionString(){return "# Acceptable values: "+string.Join(", ",Enum.GetNames(typeof(T)));}
        }
        private void ReadLegacy(string name, Action<ConfigFile> read)
        {
            string path = Path.Combine(Path.GetDirectoryName(Config.ConfigFilePath), name);
            if (!File.Exists(path)) return;
            try
            {
                ConfigFile old = new ConfigFile(path, false);
                old.SaveOnConfigSet = false;
                read(old);
                Logger.LogInfo("已迁移旧配置：" + name);
            }
            catch (Exception ex) { Logger.LogWarning("旧配置读取失败，使用默认值：" + name + ": " + ex.Message); }
        }
        private static void Import<T>(ConfigFile old, string section, string key, ConfigEntry<T> target)
        { target.Value = old.Bind<T>(section, key, target.Value, "").Value; }
    }
}

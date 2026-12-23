using System;
using BepInEx.Configuration;
using UnityEngine;

namespace StickFight.WoofCosmetics
{
    public sealed partial class WoofCosmeticsPlugin
    {
        private bool menuOpen, fontAttempted;
        private Rect window = new Rect(32, 32, 470, 650);
        private Vector2 scroll;
        private GUISkin menuSkin;
        private Font menuFont;
        private ConfigEntry<KeyCode> captureKey;
        private int captureAfter, ignoreKeysUntil;
        private static readonly KeyCode[] AllKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
        private static readonly string[] CatPostures = { "随机姿态", "放松下垂", "轻度上扬", "好奇弯钩", "活跃", "夹尾", "低垂贴地" };

        private void ToggleMenu()
        {
            menuOpen = !menuOpen;
            if (!menuOpen) { captureKey = null; SaveSettings(); }
        }
        private void CaptureKey()
        {
            if (Time.frameCount <= captureAfter) return;
            foreach (KeyCode key in AllKeys)
            {
                if (key == KeyCode.None || !Input.GetKeyDown(key)) continue;
                if (key != KeyCode.Escape) captureKey.Value = key == KeyCode.Delete ? KeyCode.None : key;
                captureKey = null; ignoreKeysUntil = Time.frameCount + 1;
                break;
            }
        }
        private void OnGUI()
        {
            if (!menuOpen) return;
            GUISkin previous = GUI.skin;
            try
            {
                EnsureSkin(previous);
                if (menuSkin != null) GUI.skin = menuSkin;
                window.width = Mathf.Min(470, Screen.width);
                window.height = Mathf.Min(650, Screen.height);
                window.x = Mathf.Clamp(window.x, 0, Mathf.Max(0, Screen.width - window.width));
                window.y = Mathf.Clamp(window.y, 0, Mathf.Max(0, Screen.height - window.height));
                window = GUI.Window(19340726, window, DrawWindow, "Woof 外观 · 头部 / 尾巴");
            }
            finally { GUI.skin = previous; }
        }
        private void EnsureSkin(GUISkin source)
        {
            if (fontAttempted) return;
            fontAttempted = true;
            try
            {
                menuFont = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "SimHei", "SimSun", "Arial Unicode MS" }, 14);
                menuSkin = UnityEngine.Object.Instantiate<GUISkin>(source);
                menuSkin.font = menuFont;
                GUIStyle[] styles = { menuSkin.window, menuSkin.label, menuSkin.button, menuSkin.toggle, menuSkin.box };
                foreach (GUIStyle style in styles) { style.font = menuFont; style.fontSize = 14; }
                menuSkin.label.wordWrap = true;
            }
            catch (Exception ex) { Warn(ex); }
        }
        private int settingsTab;
        private static readonly string[] ModeNames={"只装扮自己","统一外观","各自外观 · 联机"};
        private static readonly string[] ModeHelp={
            "只给本机主控角色换装，不发布或接收外观设置。",
            "本地看到的所有角色都套用你的设置，不发布或接收外观设置。",
            "双向分享外观，每位玩家显示自己的设置；未参与同步者保持原皮。支持 Steam 房间。"};
        private static readonly string[] HeadNames={"原版","原版＋兽耳","犬科头部","兔子长耳","猫科虎头"};
        private static readonly string[] TailNames={"无尾巴","犬科尾巴","猫科尾巴","兔子尾巴"};
        private static readonly string[] PageNames={"犬尾","猫尾","兽耳","犬科头部","兔耳","兔尾","猫科虎头","通用"};
        private void DrawWindow(int id)
        {
            GUILayout.Label("显示模式");
            int selected=GUILayout.SelectionGrid((int)mode.Value,ModeNames,3);
            if(selected!=(int)mode.Value)mode.Value=(SkinMode)selected;
            GUILayout.Label(ModeHelp[(int)mode.Value]);
            if(mode.Value==SkinMode.Multiplayer&&MatchmakingHandler.RunningOnSockets)
                GUILayout.Label("当前为 Socket 联机：外观同步不可用，仅显示本机角色的设置。");
            GUILayout.Label("头部样式");
            selected=GUILayout.SelectionGrid((int)headStyle.Value,HeadNames,3);
            if(selected!=(int)headStyle.Value){headStyle.Value=(HeadStyle)selected;if(selected>0)settingsTab=selected==1?2:selected==2?3:selected==3?4:6;scroll=Vector2.zero;}
            GUILayout.Label("尾巴样式");
            selected=GUILayout.SelectionGrid((int)tailStyle.Value,TailNames,4);
            if(selected!=(int)tailStyle.Value){tailStyle.Value=(TailStyle)selected;if(selected>0)settingsTab=selected==3?5:selected-1;scroll=Vector2.zero;}
            GUILayout.Space(6);
            int tab=GUILayout.SelectionGrid(settingsTab,PageNames,4);
            if(tab!=settingsTab){settingsTab=tab;scroll=Vector2.zero;}
            scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("各样式参数独立保存；查看页签不会切换角色样式。");
            switch(settingsTab)
            {
                case 0: DrawWoofPage();break;
                case 1: DrawCatPage();break;
                case 2: DrawEarsPage();break;
                case 3: DrawHeadPage();break;
                case 4: DrawRabbitHeadPage();break;
                case 5: DrawRabbitTailPage();break;
                case 6: DrawTigerPage();break;
                default:
                    GUILayout.Label("快捷键（点击修改，Esc 取消，Delete 清空）");
                    KeyButton(menuKey,"打开设置");
                    GUILayout.Label("改动实时生效并自动保存。联机只传送所选样式的参数，不传贴图或逐帧动作。");
                    break;
            }
            GUILayout.EndScrollView();
            if(GUILayout.Button("保存并关闭",GUILayout.Height(28)))ToggleMenu();
            GUI.DragWindow(new Rect(0,0,window.width,22));
        }
        private void DrawWoofPage()
        {
            Toggle(environmentEnabled, "环境避让（仅视觉，不影响玩法）");
            Slider(length, "尾巴长度");
            Slider(width, "尾巴宽度");
            Slider(rootHeight, "尾根高度（髋部 → 躯干）");
            Slider(sway, "自然起伏幅度");
            Slider(bounce, "弹动强度（1 为旧版，上限 3）");
            Slider(depth, "向屏幕内偏移");
            if (GUILayout.Button("恢复犬尾外观默认值")) Reset(length, width, rootHeight, sway, depth, bounce);
        }
        private void DrawCatPage()
        {
            GUILayout.Label("以放松姿态为主，尾身柔软扭动、尾尖轻甩；可自动变化或选定姿态。上方选择“无尾巴”即可关闭尾部显示。");
            int pose = GUILayout.SelectionGrid(catPose.Value, CatPostures, 3);
            if (pose != catPose.Value) catPose.Value = pose;
            Slider(catVariation, "自动姿态变化强度");
            Slider(catPosturePauseMin, "姿态保持：最短秒数");
            Slider(catPosturePauseMax, "姿态保持：最长秒数");
            Slider(catPostureTransition, "姿态过渡时间（秒）");
            Slider(catFlexibility, "柔软扭动强度");
            Toggle(catGestures, "偶尔卷尾、S 形扭动、甩尾（随机间隔）");
            Slider(catGestureStrength, "主动动作幅度");
            Slider(catGesturePauseMin, "动作后休息：最短秒数");
            Slider(catGesturePauseMax, "动作后休息：最长秒数");
            GUILayout.Label("间隔在最短与最长之间随机选择，最低 0.1 秒；完成当前动作或过渡后才开始计时。");
            Toggle(catEnvironmentEnabled, "猫尾环境避让（仅视觉）");
            Slider(catLength, "猫尾长度");
            Slider(catWidth, "猫尾主体宽度");
            Slider(catRootWidth, "尾根粗细倍率");
            Slider(catRootHeight, "尾根高度（髋部 → 躯干）");
            Slider(catCurl, "尾尖弯钩程度");
            Slider(catSway, "自然扫动幅度");
            Slider(catResponse, "跟随柔软程度（秒）");
            Slider(catDepth, "向屏幕内偏移");
            if (GUILayout.Button("恢复猫尾外观默认值"))
            { catPose.Value = (int)catPose.DefaultValue; catGestures.Value = (bool)catGestures.DefaultValue; Reset(catLength, catWidth, catRootWidth, catRootHeight, catCurl, catSway, catResponse, catDepth, catVariation, catFlexibility, catGestureStrength, catGesturePauseMin, catGesturePauseMax, catPosturePauseMin, catPosturePauseMax, catPostureTransition); }
        }
        private void DrawEarsPage()
        {
            Slider(earWidth, "耳朵宽度（相对头部）");
            Slider(earHeight, "耳朵高度（相对头部）");
            Slider(earSpread, "耳朵与头部中心的距离");
            Slider(earTilt, "向外倾斜角度（度）");
            if (GUILayout.Button("恢复耳朵外观默认值")) Reset(earWidth, earHeight, earSpread, earTilt);
        }
        private void DrawHeadPage()
        {
            Slider(headScale, "头部整体大小");
            Slider(muzzleLength, "吻部前伸长度");
            Slider(muzzleThickness, "吻部上下厚度");
            Slider(headEarHeight, "自带耳朵高度");
            Slider(headEarWidth, "自带耳朵宽度");
            Slider(headFollow, "倾斜跟随（0 颈部 → 1 躯干）");
            Slider(headResponse, "转向平滑时间（秒）");
            Slider(headAimStrength, "瞄准跟随强度（0 关闭）");
            Slider(headAimLimit, "抬头角上限（度）");
            Slider(headAimDownLimit, "低头角上限（度）");
            Slider(headAimResponse, "俯仰跟随平滑时间（秒）");
            Slider(headAimTurnResponse, "左右转头平滑时间（秒）");
            if (GUILayout.Button("恢复犬科头部外观默认值")) Reset(headScale, muzzleLength, muzzleThickness, headEarHeight, headEarWidth, headFollow, headResponse, headAimStrength, headAimLimit, headAimDownLimit, headAimResponse, headAimTurnResponse);
        }
        private void DrawTigerPage()
        {
            GUILayout.Label("写实简化虎头：圆钝耳廓、向下的鼻梁和吻部、两层宽三角腮毛。额外网格绘制，无斑纹；与其他头部样式互斥。旧版联机玩家显示原头部，已支持的尾巴仍正常显示。");
            Slider(tigerScale,"头部整体大小");
            Slider(tigerMuzzleLength,"吻部前伸长度（保持向下的鼻梁走势）");
            Slider(tigerMuzzleThickness,"吻部上下厚度");
            Slider(tigerEarHeight,"圆钝耳廓高度");
            Slider(tigerEarWidth,"圆钝耳廓宽度");
            Slider(tigerFollow,"倾斜跟随（0 颈部 → 1 躯干）");
            Slider(tigerResponse,"身体转向平滑时间（秒）");
            Slider(tigerAimStrength,"瞄准跟随强度（0 关闭）");
            Slider(tigerAimLimit,"抬头角上限（度）");
            Slider(tigerAimDownLimit,"低头角上限（度）");
            Slider(tigerAimResponse,"俯仰跟随平滑时间（秒）");
            Slider(tigerAimTurnResponse,"左右转头平滑时间（秒）");
            Slider(tigerFaceWidth,"脸部宽度倍率");
            Slider(tigerCheekSize,"三角腮毛大小");
            if(GUILayout.Button("恢复猫科虎头默认参数")) Reset(tigerScale, tigerMuzzleLength, tigerMuzzleThickness, tigerEarHeight, tigerEarWidth, tigerFollow, tigerResponse, tigerAimStrength, tigerAimLimit, tigerAimDownLimit, tigerAimResponse, tigerAimTurnResponse, tigerFaceWidth, tigerCheekSize);
        }
        private void DrawRabbitHeadPage()
        {
            GUILayout.Label("保留原圆头，额外绘制长圆兔耳。耳根挺立，耳尖保留弹晃；跟随趴下、翻滚和死亡布娃娃。过短的耳朵会自动限制宽度，避免弯折处挤压。");
            Toggle(rabbitEnvironment,"兔耳环境避让（仅视觉）");
            Slider(rabbitEarLength,"兔耳长度（相对头部）");
            Slider(rabbitEarWidth,"兔耳宽度（相对头部）");
            Slider(rabbitEarSpread,"耳根间距");
            Slider(rabbitEarTilt,"向外倾斜角度");
            Slider(rabbitEarStiffness,"挺度（越大越挺立）");
            Slider(rabbitEarDamping,"阻尼（越大越快停止弹晃）");
            Slider(rabbitEarInertia,"移动惯性幅度");
            Slider(rabbitEarResponse,"转向平滑时间（秒）");
            if(GUILayout.Button("恢复兔耳默认参数")) Reset(rabbitEarLength,rabbitEarWidth,rabbitEarSpread,rabbitEarTilt,rabbitEarStiffness,rabbitEarDamping,rabbitEarInertia,rabbitEarResponse);
        }
        private void DrawRabbitTailPage()
        {
            GUILayout.Label("独立绘制的小圆球，固定尺寸、不弹动，左右转向平滑。距离表示球心到身体固定点的后移量，可调出空隙。");
            Slider(rabbitTailSize,"圆球直径");
            Slider(rabbitTailRoot,"固定点高度（髋部 → 躯干）");
            Slider(rabbitTailOffset,"离躯干距离（球心后移）");
            Slider(rabbitTailResponse,"转向平滑时间（秒）");
            if(GUILayout.Button("恢复兔尾默认参数")) Reset(rabbitTailSize,rabbitTailRoot,rabbitTailOffset,rabbitTailResponse);
        }
        private static void Toggle(ConfigEntry<bool> entry, string label)
        {
            bool value = GUILayout.Toggle(entry.Value, label);
            if (value != entry.Value) entry.Value = value;
        }
        private static void Slider(ConfigEntry<float> entry, string label)
        {
            AcceptableValueRange<float> range = (AcceptableValueRange<float>)entry.Description.AcceptableValues;
            float current = Value(entry);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label);
            GUILayout.Label(current.ToString("0.###"), GUILayout.Width(52));
            GUILayout.EndHorizontal();
            float result = GUILayout.HorizontalSlider(current, range.MinValue, range.MaxValue);
            if (Mathf.Abs(result - current) > .00001f) entry.Value = (float)Math.Round(result, 3);
        }
        private static void Reset(params ConfigEntry<float>[] entries)
        { foreach (ConfigEntry<float> entry in entries) entry.Value = (float)entry.DefaultValue; }
        private void KeyButton(ConfigEntry<KeyCode> entry, string label)
        {
            string value = captureKey == entry ? "请按键…" : entry.Value == KeyCode.None ? "未绑定" : entry.Value.ToString();
            if (GUILayout.Button(label + "：" + value))
            { captureKey = entry; captureAfter = Time.frameCount + 1; }
        }
    }
}

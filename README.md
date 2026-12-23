# Woof Cosmetics · 角色外观

为《Stick Fight: The Game》额外绘制头部和尾巴。按 **F4** 打开中文设置面板，头部和尾巴可以自由搭配。外观不会给角色增加碰撞体或改变角色受力。

## 安装

1. 退出游戏，确认已安装 [BepInEx 5](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5)。本版使用 5.4.23.5 编译和测试。
2. 从 [Releases](https://github.com/Kruziikloksu/stick.plugins.woofcosmetics/releases/latest) 下载 `WoofCosmetics-版本号.zip`，将压缩包中的 `BepInEx` 文件夹合并到含有 `StickFight.exe` 的游戏目录。
3. 核对安装位置为 `BepInEx/plugins/stick.plugins.woofcosmetics/stick.plugins.woofcosmetics.dll`。若装过旧版，请将旧的 `stick.plugins.foxtail.dll`、`stick.plugins.ears.dll`、`stick.plugins.foxcosmetics.dll` 和重复的 Woof DLL 移出整个 `plugins` 目录。可以保留旧配置供迁移。

## 换装

| 部位 | 可选样式 |
| --- | --- |
| 头部 | 原版、原版加兽耳、犬科头部、兔子长耳、猫科虎头 |
| 尾巴 | 无尾巴、犬科尾巴、猫科尾巴、兔子尾巴 |

各样式有独立设置页。猫尾支持随机姿态和主动摆动，兔耳会随角色运动弹晃。犬尾、猫尾和兔耳支持环境避让。点「保存并关闭」保存设置。快捷键可在通用设置中修改，默认配置文件为 `BepInEx/config/stick.plugins.woofcosmetics.cfg`。

## 谁能看到外观

| 模式 | 效果 |
| --- | --- |
| 只装扮自己 | 只在自己的画面里改变本机主控角色，不收发外观设置。 |
| 统一外观 | 本机画面里的所有角色使用同一套外观，不收发外观设置。全新安装默认为此模式。 |
| 各自外观 · 联机 | 同一个 Steam 房间里，安装兼容版本且选择此模式的玩家可以互相看到各自的设置。其他玩家保留原外观。 |

未安装插件的玩家看不到额外绘制的皮肤。Socket 联机不支持外观同步。同步发送样式和参数，动画在各自客户端计算。详见 [同步协议与旧版兼容](SKIN_PROTOCOL.md)。

## 构建与测试

需要 Windows、PowerShell、.NET Framework 3.5 编译器及已安装 BepInEx 5 的游戏目录。将下方的示例路径换成本机游戏目录。

```powershell
$env:STICKFIGHT_GAME_DIR = 'D:\SteamLibrary\steamapps\common\StickFightTheGame'
.\build.ps1
.\test.ps1
```

默认只在项目目录生成 DLL。可单独运行 `test-sync.ps1` 检查协议兼容性。动作与协议测试使用模拟环境，实际渲染和 Steam 多客户端表现需在游戏中验证。

## 使用许可 / License

© 2026 Kruziikloksu。本项目采用[个人非商业使用许可（中英双语）](LICENSE.md)。允许个人非商业使用、学习和本地修改。可免费转发完整、未改动的官方安装压缩包，须注明插件名、作者和本仓库链接。发布修改版、重新打包或商用须先取得作者明确书面许可。

Personal, non-commercial use, study and local modification are permitted. You may share the complete, unchanged official installation archive for free with the plugin name, author credit and repository link. Modified releases, repackaging and commercial use require prior written permission. See the [full bilingual license](LICENSE.md).

## 依赖

游戏、Unity、BepInEx 和可选插件均由各自权利方提供，未打包分发。QOL 命令集成为可选功能，不要求安装 QOL。

# 低模之战（The Battle of Polytopia）简体中文汉化 v2.1.0

面向 Steam 版《低模之战》（`The Battle of Polytopia`，AppID `874390`，已适配 **2.18.3.16970**，Unity 6000.3 IL2CPP x64）的 **非破坏式简体中文汉化插件 + 桌面安装配置器**。

## v2.0.0 核心优化

- **多行中文行距与排版优化（v2.1.0）**：在 `TextPatch.Postfix`、`TextUtil` 与 `LegacyFont` 三处即时检测多行中文（保留单行按钮原样），自动提升 `TMP_Text.lineSpacing >= 28f`、`paragraphSpacing >= 12f` 与 `Text.lineSpacing >= 1.30f`，并微调 SDF `faceInfo` 比例与行高，彻底解决弹窗与卡片多行文字贴合问题。
- **彻底消除主菜单/部落选择白框**：改用 `TMP_FontAsset.CreateFontAsset(fontPath, ...)` 完整 9 参数路径重载生成 **2048×2048** 高清动态 SDF 图集（`sampling=44`，`padding=9`），并自动清洗 fallback `TMP_SubMeshUI` 继承的异常描边/尺寸材质参数。
- **I2 源头注入（Key 级零损耗翻译）**：新增 `I2Patch.cs`，在游戏加载完 I2 语言源后直接按 `TermData.Term` Key 注入中文译文，避免模板拼接漏翻与 Harmony `ref/out` 签名风险。
- **全面适配 2.18.3 新版词条**：补齐 57 条 2.18.3 增量词条与全部 **36 条成就标题/描述/进度/状态词条**（共 **2,096 条** I2 Key 全覆盖 + **2,007 条**精确匹配兜底 + **23 条**正则规则 + **382 条**安全模板），修复 `Poor`/`Horrible` 译名重复及 `Permafrost` 模板误匹配问题。
- **现代无衬线字体与自选切换**：默认优先加载系统自带 `HarmonyOS Sans SC` → `Noto Sans SC` → `Microsoft YaHei UI` → `DengXian` → `SimHei` → `FangSong`，并优化多行中文弹窗行距；可在 `config.json` 或桌面安装器中自由切换字体。
- **零垃圾刷盘 & 零云存档干扰**：移除旧版定时写 `screen_dump.txt` 与日志刷屏，正式版仅在 `debugMode: true` 时记录调试信息；不修改游戏本体任何文件，不向存档目录写入任何文件。

## 快速安装

### 方式一：桌面安装器（推荐）

1. 确保游戏根目录已安装 [BepInEx 6 (Unity.IL2CPP win-x64)](https://builds.bepinex.dev/projects/bepinex_be)。
2. 前往本仓库 [Releases](https://github.com/yizang215/polytopia-cn/releases) 下载 `Polytopia-CN-Installer-v2.1.0.exe`。
3. 双击运行，点击「安装 / 更新汉化」，然后点击「Steam 启动」即可。

### 方式二：手动安装插件包

下载 Releases 中的 `PolytopiaChinese-v2.1.0-plugin.zip`，解压至 `<游戏目录>\BepInEx\plugins\PolytopiaChinese\` 即可。

### 命令行模式

```powershell
python polytopia_cn_gui.py --install
python polytopia_cn_gui.py --uninstall
python polytopia_cn_gui.py --launch
```

## 卸载与还原

- 在桌面安装器中点击「卸载汉化」即可仅移除 `BepInEx\plugins\PolytopiaChinese\`（不会误删 BepInEx 框架或同装的 `PolytopiaTrainer` 单人修改器）。
- 游戏原始文件从未被修改，完全无损。

## 配置文件说明（`config.json`）

```json
{
  "enabled": true,
  "forceEnglish": true,
  "fontName": "",
  "fontPath": "",
  "debugMode": false
}
```

- `enabled`：是否启用汉化插件。
- `forceEnglish`：是否自动将源语言设为 English（保持 `true` 可确保 I2 Key 注入完整生效）。
- `fontName` / `fontPath`：留空为自动优选无衬线字体，也可填入系统字体名或 `.ttf/.otf/.ttc` 路径。
- `debugMode`：仅调试时设为 `true`（开启未译词记录 `seen_untranslated.txt` 与 `F9` 诊断导出）。

## 自行编译与打包

需要本地已安装游戏与 BepInEx 6（提供编译引用）及 .NET 6 SDK：

```powershell
# 自动探测 Steam 目录并编译插件至 dist\PolytopiaChinese\
.\build.ps1

# 打包单文件桌面安装器
pip install pyinstaller
pyinstaller --noconfirm --onefile --windowed --name "Polytopia-CN-Installer-v2.1.0" `
  --add-data "dist\PolytopiaChinese;payload\PolytopiaChinese" polytopia_cn_gui.py
```

## 许可与声明

- 源代码与自研译文采用 [MIT License](LICENSE)。
- 本仓库**不包含**任何游戏本体文件、BepInEx 本体、系统字体文件或个人存档。
- 本项目与 Midjiwan AB 无关，仅用于单机本地化学习与交流。

# -*- coding: utf-8 -*-
"""
低模之战（The Battle of Polytopia）简体中文汉化 v2.0.0 —— 桌面安装与配置器（GUI + CLI）
========================================================================================

功能：
  1. 自动探测 Steam 游戏目录（AppID 874390）与游戏版本（version.txt）
  2. 检测 BepInEx 6 IL2CPP 安装状态与共存插件（PolytopiaTrainer）
  3. 一键安装 / 更新 / 卸载 PolytopiaChinese（卸载绝不误删修改器或 BepInEx 框架）
  4. 可视化配置 config.json：启用开关、字体偏好（鸿蒙黑体 / 微软雅黑 / 思源黑体 / 等线 / 仿宋）、调试模式
  5. 默认通过 steam://rungameid/874390 启动游戏，确保 Steam 云存档正常工作

命令行模式：
    python polytopia_cn_gui.py --install [--game-dir <目录>]
    python polytopia_cn_gui.py --uninstall [--game-dir <目录>]
    python polytopia_cn_gui.py --launch
"""
from __future__ import annotations

import json
import os
import re
import shutil
import subprocess
import sys
import webbrowser

try:
    import winreg
except ImportError:
    winreg = None

APP_VERSION = "2.1.0"
APP_ID = "874390"
GAME_FOLDER_NAME = "The Battle of Polytopia"
GAME_EXE_NAME = "Polytopia.exe"
PLUGIN_DIR_NAME = "PolytopiaChinese"
PLUGIN_FILES = (
    "PolytopiaChinese.dll",
    "zh-CN.terms.json",
    "zh-CN.json",
    "extra.zh.json",
    "zh-CN.rules.json",
    "templates.json",
)
BEPINEX_URL = "https://builds.bepinex.dev/projects/bepinex_be"

FONT_OPTIONS = [
    ("自动优选无衬线（推荐）", ""),
    ("鸿蒙黑体 (HarmonyOS Sans SC)", "HarmonyOS Sans SC"),
    ("思源黑体 (Noto Sans SC)", "Noto Sans SC"),
    ("微软雅黑 UI (Microsoft YaHei UI)", "Microsoft YaHei UI"),
    ("等线 (DengXian)", "DengXian"),
    ("黑体 (SimHei)", "SimHei"),
    ("仿宋 (FangSong)", "FangSong"),
]

# 统一视觉风格（浅纸色 + 青绿主色 + 仿宋 / Times New Roman）
COLOR_BG = "#F6F5F0"
COLOR_CARD = "#FFFFFF"
COLOR_BORDER = "#DDD8CE"
COLOR_PRIMARY = "#2F645E"
COLOR_PRIMARY_DARK = "#244E49"
COLOR_DANGER = "#A63D3D"
COLOR_TEXT = "#1E1E1E"
COLOR_MUTED = "#5A5A5A"

FONT_CN = "FangSong"
FONT_EN = "Times New Roman"


def resource_path(rel_path: str) -> str:
    base = getattr(sys, "_MEIPASS", os.path.dirname(os.path.abspath(__file__)))
    return os.path.join(base, rel_path)


def find_payload_dir() -> str | None:
    for cand in (
        resource_path(os.path.join("payload", PLUGIN_DIR_NAME)),
        resource_path(os.path.join("dist", PLUGIN_DIR_NAME)),
    ):
        if os.path.isfile(os.path.join(cand, "PolytopiaChinese.dll")):
            return cand
    return None


def _steam_libs() -> list[str]:
    libs: list[str] = []
    if winreg is not None:
        for hive, subkey in (
            (winreg.HKEY_CURRENT_USER, r"Software\Valve\Steam"),
            (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\WOW6432Node\Valve\Steam"),
            (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\Valve\Steam"),
        ):
            try:
                with winreg.OpenKey(hive, subkey) as k:
                    for val_name in ("SteamPath", "InstallPath"):
                        try:
                            val, _ = winreg.QueryValueEx(k, val_name)
                            if val:
                                p = os.path.normpath(val.replace("/", os.sep))
                                if p not in libs and os.path.isdir(p):
                                    libs.append(p)
                        except OSError:
                            pass
            except OSError:
                pass
    extra: list[str] = []
    for root in libs:
        vdf = os.path.join(root, "steamapps", "libraryfolders.vdf")
        if os.path.isfile(vdf):
            try:
                txt = open(vdf, "r", encoding="utf-8", errors="ignore").read()
                for m in re.finditer(r'"path"\s+"([^"]+)"', txt):
                    p = os.path.normpath(m.group(1).replace("\\\\", "\\"))
                    if p not in libs and p not in extra and os.path.isdir(p):
                        extra.append(p)
            except OSError:
                pass
    return libs + extra


def detect_game_dir() -> str:
    for lib in _steam_libs():
        cand = os.path.join(lib, "steamapps", "common", GAME_FOLDER_NAME)
        if os.path.isfile(os.path.join(cand, GAME_EXE_NAME)):
            return cand
    return ""


def get_game_version(game_dir: str) -> str:
    vp = os.path.join(game_dir, "version.txt")
    if os.path.isfile(vp):
        try:
            return open(vp, "r", encoding="utf-8", errors="ignore").read().strip()
        except OSError:
            pass
    return "未知"


def has_bepinex6(game_dir: str) -> bool:
    return bool(game_dir) and os.path.isfile(
        os.path.join(game_dir, "BepInEx", "core", "BepInEx.Unity.IL2CPP.dll")
    )


def plugin_dir(game_dir: str) -> str:
    return os.path.join(game_dir, "BepInEx", "plugins", PLUGIN_DIR_NAME)


def config_path(game_dir: str) -> str:
    return os.path.join(plugin_dir(game_dir), "config.json")


def is_installed(game_dir: str) -> bool:
    return bool(game_dir) and os.path.isfile(os.path.join(plugin_dir(game_dir), "PolytopiaChinese.dll"))


def load_config(game_dir: str) -> dict:
    default = {
        "enabled": True,
        "forceEnglish": True,
        "fontName": "",
        "fontPath": "",
        "debugMode": False,
    }
    cp = config_path(game_dir)
    if os.path.isfile(cp):
        try:
            data = json.load(open(cp, "r", encoding="utf-8"))
            if isinstance(data, dict):
                default.update(data)
        except (OSError, ValueError):
            pass
    return default


def save_config(game_dir: str, cfg: dict) -> None:
    os.makedirs(plugin_dir(game_dir), exist_ok=True)
    with open(config_path(game_dir), "w", encoding="utf-8", newline="\n") as f:
        json.dump(cfg, f, ensure_ascii=False, indent=2)


def install_plugin(game_dir: str, cfg: dict | None = None) -> tuple[bool, str]:
    if not game_dir or not os.path.isfile(os.path.join(game_dir, GAME_EXE_NAME)):
        return False, "未找到有效的《低模之战》游戏目录。"
    if not has_bepinex6(game_dir):
        return False, "未检测到 BepInEx 6 (Unity.IL2CPP x64)。请先安装 BepInEx 6 后重试。"
    payload = find_payload_dir()
    if not payload:
        return False, "未找到内置汉化文件包（dist/PolytopiaChinese）。"
    dst = plugin_dir(game_dir)
    os.makedirs(dst, exist_ok=True)
    for fn in PLUGIN_FILES:
        src = os.path.join(payload, fn)
        if not os.path.isfile(src):
            return False, f"缺少文件：{fn}"
        shutil.copy2(src, os.path.join(dst, fn))
    # Merge config preserving existing preference if caller didn't pass one
    final_cfg = cfg if cfg is not None else load_config(game_dir)
    save_config(game_dir, final_cfg)
    return True, f"已成功安装汉化 v{APP_VERSION} 至 {dst}"


def uninstall_plugin(game_dir: str) -> tuple[bool, str]:
    if not game_dir:
        return False, "游戏目录为空。"
    dst = plugin_dir(game_dir)
    if not os.path.isdir(dst):
        return True, "当前未安装 PolytopiaChinese 插件。"
    shutil.rmtree(dst, ignore_errors=False)
    return True, "已卸载 PolytopiaChinese 插件（保留 BepInEx 框架与修改器等其他插件）。"


def launch_game_steam() -> None:
    os.startfile(f"steam://rungameid/{APP_ID}")


def run_cli(argv: list[str]) -> int:
    game_dir = ""
    if "--game-dir" in argv:
        idx = argv.index("--game-dir")
        if idx + 1 < len(argv):
            game_dir = argv[idx + 1]
    if not game_dir:
        game_dir = detect_game_dir()

    if "--install" in argv:
        ok, msg = install_plugin(game_dir)
        print(msg)
        return 0 if ok else 1
    if "--uninstall" in argv:
        ok, msg = uninstall_plugin(game_dir)
        print(msg)
        return 0 if ok else 1
    if "--launch" in argv:
        launch_game_steam()
        print(f"Launched steam://rungameid/{APP_ID}")
        return 0
    if "--help" in argv or "-h" in argv:
        print(__doc__)
        return 0
    return -1


def main() -> int:
    if len(sys.argv) > 1:
        rc = run_cli(sys.argv[1:])
        if rc >= 0:
            return rc

    import tkinter as tk
    from tkinter import filedialog, messagebox, ttk

    root = tk.Tk()
    root.title(f"低模之战（Polytopia）简体中文汉化安装器 v{APP_VERSION}")
    root.geometry("690x540")
    root.resizable(False, False)
    root.configure(bg=COLOR_BG)

    style = ttk.Style()
    style.theme_use("clam")
    style.configure("TCombobox", fieldbackground="#FFFFFF", background="#FFFFFF")

    font_title = (FONT_CN, 18)
    font_sub = (FONT_EN, 10)
    font_h = (FONT_CN, 11)
    font_body = (FONT_CN, 10)
    font_btn = (FONT_CN, 10)

    # Header
    hdr = tk.Frame(root, bg=COLOR_PRIMARY, height=74)
    hdr.pack(fill="x")
    hdr.pack_propagate(False)
    tk.Label(
        hdr, text="低模之战 · 简体中文汉化安装器",
        font=font_title, bg=COLOR_PRIMARY, fg="#FFFFFF",
    ).pack(anchor="w", padx=22, pady=(14, 0))
    tk.Label(
        hdr, text=f"The Battle of Polytopia (Steam AppID {APP_ID})  |  v{APP_VERSION}  |  HarmonyOS Sans SDF",
        font=font_sub, bg=COLOR_PRIMARY, fg="#E0ECE9",
    ).pack(anchor="w", padx=24, pady=(2, 0))

    body = tk.Frame(root, bg=COLOR_BG, padx=20, pady=14)
    body.pack(fill="both", expand=True)

    # Card 1: Game directory & status
    c1 = tk.Frame(body, bg=COLOR_CARD, highlightbackground=COLOR_BORDER, highlightthickness=1, padx=14, pady=10)
    c1.pack(fill="x", pady=(0, 10))
    tk.Label(c1, text="游戏目录与环境检测", font=font_h, bg=COLOR_CARD, fg=COLOR_PRIMARY).grid(row=0, column=0, columnspan=3, sticky="w", pady=(0, 6))

    var_dir = tk.StringVar(value=detect_game_dir())
    tk.Entry(c1, textvariable=var_dir, font=(FONT_EN, 9), width=62, relief="solid", bd=1).grid(row=1, column=0, columnspan=2, sticky="we", ipady=4)

    def browse_dir():
        d = filedialog.askdirectory(title="选择《低模之战》游戏根目录")
        if d:
            var_dir.set(os.path.normpath(d))
            refresh_status()

    tk.Button(c1, text="浏览…", command=browse_dir, font=font_btn, bg="#EEECE6", fg=COLOR_TEXT, relief="flat", padx=12, pady=3, cursor="hand2").grid(row=1, column=2, padx=(8, 0))
    lbl_status = tk.Label(c1, text="", font=font_body, bg=COLOR_CARD, fg=COLOR_MUTED, justify="left", anchor="w")
    lbl_status.grid(row=2, column=0, columnspan=3, sticky="w", pady=(8, 0))
    c1.columnconfigure(0, weight=1)

    # Card 2: Config
    c2 = tk.Frame(body, bg=COLOR_CARD, highlightbackground=COLOR_BORDER, highlightthickness=1, padx=14, pady=10)
    c2.pack(fill="x", pady=(0, 10))
    tk.Label(c2, text="汉化与字体配置", font=font_h, bg=COLOR_CARD, fg=COLOR_PRIMARY).grid(row=0, column=0, columnspan=2, sticky="w", pady=(0, 6))

    var_enabled = tk.BooleanVar(value=True)
    var_force_en = tk.BooleanVar(value=True)
    var_debug = tk.BooleanVar(value=False)
    var_font_label = tk.StringVar(value=FONT_OPTIONS[0][0])

    tk.Checkbutton(c2, text="启用简体中文汉化", variable=var_enabled, font=font_body, bg=COLOR_CARD, activebackground=COLOR_CARD).grid(row=1, column=0, sticky="w", pady=2)
    tk.Checkbutton(c2, text="强制源语言为 English（推荐，确保完整注入）", variable=var_force_en, font=font_body, bg=COLOR_CARD, activebackground=COLOR_CARD).grid(row=2, column=0, sticky="w", pady=2)
    tk.Checkbutton(c2, text="调试模式（记录未译英文并开启 F9 导出）", variable=var_debug, font=font_body, bg=COLOR_CARD, activebackground=COLOR_CARD).grid(row=3, column=0, sticky="w", pady=2)

    frow = tk.Frame(c2, bg=COLOR_CARD)
    frow.grid(row=4, column=0, columnspan=2, sticky="w", pady=(8, 2))
    tk.Label(frow, text="游戏内中文字体：", font=font_body, bg=COLOR_CARD, fg=COLOR_TEXT).pack(side="left")
    cb_font = ttk.Combobox(frow, textvariable=var_font_label, values=[x[0] for x in FONT_OPTIONS], state="readonly", width=34, font=font_body)
    cb_font.pack(side="left", padx=(6, 0))

    # Card 3: Actions & notes
    c3 = tk.Frame(body, bg=COLOR_CARD, highlightbackground=COLOR_BORDER, highlightthickness=1, padx=14, pady=10)
    c3.pack(fill="x", pady=(0, 10))
    tk.Label(c3, text="说明与云存档安全", font=font_h, bg=COLOR_CARD, fg=COLOR_PRIMARY).pack(anchor="w", pady=(0, 4))
    tk.Label(
        c3,
        text="• 本汉化零改包运行，仅置于 BepInEx\\plugins\\PolytopiaChinese\\，绝不触碰存档与云同步目录。\n"
             "• 卸载操作仅移除汉化插件本身，保留 BepInEx 框架与同装的其他插件（如单人修改器）。\n"
             "• 仓库不含任何系统字体或游戏本体文件；字体在运行时直接加载自 Windows 系统字体库。",
        font=font_body, bg=COLOR_CARD, fg=COLOR_MUTED, justify="left",
    ).pack(anchor="w")

    var_msg = tk.StringVar(value="就绪。")

    def current_cfg() -> dict:
        fn = ""
        sel = var_font_label.get()
        for label, val in FONT_OPTIONS:
            if label == sel:
                fn = val
                break
        return {
            "enabled": bool(var_enabled.get()),
            "forceEnglish": bool(var_force_en.get()),
            "fontName": fn,
            "fontPath": "",
            "debugMode": bool(var_debug.get()),
        }

    def refresh_status():
        g = var_dir.get().strip()
        if not g or not os.path.isfile(os.path.join(g, GAME_EXE_NAME)):
            lbl_status.config(text="状态：未检测到有效的 Polytopia.exe，请手动选择游戏根目录。", fg=COLOR_DANGER)
            return
        ver = get_game_version(g)
        bep = "已安装" if has_bepinex6(g) else "未安装（需先安装 BepInEx 6 IL2CPP x64）"
        inst = "已安装" if is_installed(g) else "未安装"
        trainer = "已共存" if os.path.isfile(os.path.join(g, "BepInEx", "plugins", "PolytopiaTrainer", "PolytopiaTrainer.dll")) else "未安装"
        lbl_status.config(
            text=f"游戏版本：{ver}   |   BepInEx 6：{bep}\n汉化状态：{inst}   |   单人修改器：{trainer}",
            fg=COLOR_TEXT if has_bepinex6(g) else COLOR_DANGER,
        )
        cfg = load_config(g)
        var_enabled.set(bool(cfg.get("enabled", True)))
        var_force_en.set(bool(cfg.get("forceEnglish", True)))
        var_debug.set(bool(cfg.get("debugMode", False)))
        cur_fn = cfg.get("fontName", "")
        for label, val in FONT_OPTIONS:
            if val == cur_fn:
                var_font_label.set(label)
                break

    def on_install():
        g = var_dir.get().strip()
        ok, msg = install_plugin(g, current_cfg())
        var_msg.set(msg)
        refresh_status()
        if ok:
            messagebox.showinfo("安装成功", msg + "\n\n点击「Steam 启动」即可体验新版汉化。")
        else:
            if "BepInEx 6" in msg and messagebox.askyesno("缺少 BepInEx 6", msg + "\n\n是否打开 BepInEx 6 官方下载页？"):
                webbrowser.open(BEPINEX_URL)
            else:
                messagebox.showerror("安装失败", msg)

    def on_save_cfg():
        g = var_dir.get().strip()
        if not is_installed(g):
            messagebox.showwarning("提示", "请先安装汉化插件后再保存配置。")
            return
        save_config(g, current_cfg())
        var_msg.set("配置已保存，重启游戏后生效。")
        messagebox.showinfo("已保存", "配置已写入 config.json，重启游戏后生效。")

    def on_uninstall():
        g = var_dir.get().strip()
        if not messagebox.askyesno("确认卸载", "仅卸载 PolytopiaChinese 汉化插件（保留 BepInEx 与其他插件），是否继续？"):
            return
        ok, msg = uninstall_plugin(g)
        var_msg.set(msg)
        refresh_status()
        messagebox.showinfo("卸载完成" if ok else "卸载失败", msg)

    def on_open_log():
        g = var_dir.get().strip()
        lp = os.path.join(g, "BepInEx", "LogOutput.log")
        if os.path.isfile(lp):
            os.startfile(lp)
        else:
            messagebox.showinfo("提示", "尚未生成 BepInEx\\LogOutput.log。")

    # Buttons bar
    btns = tk.Frame(body, bg=COLOR_BG)
    btns.pack(fill="x", pady=(2, 6))
    tk.Button(btns, text="安装 / 更新汉化", command=on_install, font=font_btn, bg=COLOR_PRIMARY, fg="#FFFFFF", activebackground=COLOR_PRIMARY_DARK, relief="flat", padx=16, pady=7, cursor="hand2").pack(side="left", padx=(0, 8))
    tk.Button(btns, text="保存配置", command=on_save_cfg, font=font_btn, bg="#E7E3D8", fg=COLOR_TEXT, relief="flat", padx=14, pady=7, cursor="hand2").pack(side="left", padx=(0, 8))
    tk.Button(btns, text="Steam 启动", command=launch_game_steam, font=font_btn, bg="#3B6E8C", fg="#FFFFFF", relief="flat", padx=14, pady=7, cursor="hand2").pack(side="left", padx=(0, 8))
    tk.Button(btns, text="查看日志", command=on_open_log, font=font_btn, bg="#E7E3D8", fg=COLOR_TEXT, relief="flat", padx=12, pady=7, cursor="hand2").pack(side="left", padx=(0, 8))
    tk.Button(btns, text="卸载汉化", command=on_uninstall, font=font_btn, bg="#F2E2E2", fg=COLOR_DANGER, relief="flat", padx=12, pady=7, cursor="hand2").pack(side="right")

    tk.Label(body, textvariable=var_msg, font=font_body, bg=COLOR_BG, fg=COLOR_MUTED, anchor="w").pack(fill="x", pady=(2, 0))

    refresh_status()
    root.mainloop()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())

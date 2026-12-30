using System;
using System.IO;
using System.Text;
using System.Text.Json;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PolytopiaChinese
{
    [BepInPlugin(Guid, "Polytopia Simplified Chinese", Version)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "com.mwj.polytopia.zhcn";
        public const string Version = "2.1.0";

        internal new static ManualLogSource Log;
        internal static string DataDir;
        internal static bool Enabled = true;
        internal static bool ForceEnglish = true;
        internal static bool DebugMode = false;
        internal static string FontName = "";
        internal static string FontPath = "";

        public override void Load()
        {
            Log = BepInEx.Logging.Logger.CreateLogSource("PolytopiaCN");
            var asmDir = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            DataDir = asmDir ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BepInEx", "plugins", "PolytopiaChinese");
            Directory.CreateDirectory(DataDir);

            LoadConfig();
            if (!Enabled)
            {
                Log.LogInfo("disabled by config.json");
                return;
            }

            Loc.Load(DataDir, Log);
            if (DebugMode) Seen.Init(Path.Combine(DataDir, "seen_untranslated.txt"));

            var harmony = new Harmony(Guid);
            PatchTmpText(harmony);
            PatchLegacyText(harmony);

            try
            {
                ClassInjector.RegisterTypeInIl2Cpp<Sweeper>();
                var go = new GameObject("PolytopiaChinese");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                go.AddComponent<Sweeper>();
            }
            catch (Exception e)
            {
                Log.LogError("failed to start sweeper: " + e);
            }

            FontInjector.EnsureCreated(Log);
            FontInjector.EnsureAll();
            I2Patch.TryInject(Log);

            Log.LogInfo($"PolytopiaCN v{Version} ready (terms={Loc.TermCount}, exact={Loc.EntryCount}, font='{FontInjector.ActiveFontName}', debug={DebugMode})");
        }

        public override bool Unload()
        {
            if (DebugMode) Seen.Flush(true);
            return true;
        }

        private void PatchTmpText(Harmony harmony)
        {
            try
            {
                System.Reflection.MethodInfo setter = null;
                foreach (var m in typeof(TMP_Text).GetMethods(
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance))
                {
                    if (m.Name == "set_text") { setter = m; break; }
                }
                setter ??= AccessTools.PropertySetter(typeof(TMP_Text), "text");
                if (setter != null)
                {
                    var prefix = typeof(TextPatch).GetMethod(nameof(TextPatch.Prefix),
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                    var postfix = typeof(TextPatch).GetMethod(nameof(TextPatch.Postfix),
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                    harmony.Patch(setter, prefix: new HarmonyMethod(prefix), postfix: new HarmonyMethod(postfix));
                    Log.LogInfo("patched TMP_Text.set_text");
                }
                else
                {
                    Log.LogWarning("TMP_Text.set_text not found; using sweeper fallback");
                }
            }
            catch (Exception e) { Log.LogWarning("TMP patch failed: " + e.Message); }
        }

        private void PatchLegacyText(Harmony harmony)
        {
            try
            {
                var legacySetter = AccessTools.PropertySetter(typeof(UnityEngine.UI.Text), "text")
                                   ?? AccessTools.Method(typeof(UnityEngine.UI.Text), "set_text");
                if (legacySetter != null)
                {
                    var prefix = typeof(LegacyTextPatch).GetMethod(nameof(LegacyTextPatch.Prefix),
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                    harmony.Patch(legacySetter, prefix: new HarmonyMethod(prefix));
                    Log.LogInfo("patched UGUI Text.set_text");
                }
            }
            catch (Exception e) { Log.LogWarning("legacy text patch failed: " + e.Message); }
        }

        private void LoadConfig()
        {
            var path = Path.Combine(DataDir, "config.json");
            if (!File.Exists(path)) return;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path, Encoding.UTF8));
                var root = doc.RootElement;
                if (root.TryGetProperty("enabled", out var e) && e.ValueKind == JsonValueKind.False) Enabled = false;
                if (root.TryGetProperty("forceEnglish", out var f) && f.ValueKind == JsonValueKind.False) ForceEnglish = false;
                if (root.TryGetProperty("debugMode", out var d) && d.ValueKind == JsonValueKind.True) DebugMode = true;
                if (root.TryGetProperty("fontName", out var fn) && fn.ValueKind == JsonValueKind.String) FontName = fn.GetString() ?? "";
                if (root.TryGetProperty("fontPath", out var fp) && fp.ValueKind == JsonValueKind.String) FontPath = fp.GetString() ?? "";
            }
            catch (Exception ex) { Log.LogWarning("config.json: " + ex.Message); }
        }
    }

    internal static class TextPatch
    {
        internal static void Prefix(TMP_Text __instance, ref string __0)
        {
            if (string.IsNullOrEmpty(__0)) return;
            try { if (__instance != null) FontInjector.AttachFont(__instance); } catch { }
            if (TextUtil.HasCjk(__0)) return;
            var tr = Loc.Translate(__0);
            if (tr == null)
            {
                if (Plugin.DebugMode && TextUtil.LooksTranslatable(__0)) Seen.Record(__0);
                return;
            }
            __0 = tr;
        }

        internal static void Postfix(TMP_Text __instance)
        {
            if (__instance == null) return;
            try
            {
                var s = __instance.text;
                if (!string.IsNullOrEmpty(s) && TextUtil.HasCjk(s))
                    TextUtil.ImproveCjkLineSpacing(__instance, s);
            }
            catch { }
        }
    }

    internal static class LegacyTextPatch
    {
        internal static void Prefix(UnityEngine.UI.Text __instance, ref string __0)
        {
            if (string.IsNullOrEmpty(__0)) return;
            if (TextUtil.HasCjk(__0))
            {
                try
                {
                    LegacyFont.EnsureCreated(Plugin.Log);
                    if (LegacyFont.Cjk != null && __instance != null) __instance.font = LegacyFont.Cjk;
                    if (__instance != null && __instance.lineSpacing < 1.30f) __instance.lineSpacing = 1.30f;
                }
                catch { }
                return;
            }
            var tr = Loc.Translate(__0);
            if (tr == null)
            {
                if (Plugin.DebugMode && TextUtil.LooksTranslatable(__0)) Seen.Record(__0);
                return;
            }
            try
            {
                LegacyFont.EnsureCreated(Plugin.Log);
                if (LegacyFont.Cjk != null && __instance != null) __instance.font = LegacyFont.Cjk;
                if (__instance != null && __instance.lineSpacing < 1.30f) __instance.lineSpacing = 1.30f;
            }
            catch { }
            __0 = tr;
        }
    }

    public class Sweeper : MonoBehaviour
    {
        public Sweeper(IntPtr ptr) : base(ptr) { }

        private float _timer;
        private int _tick;
        private float _bootTime;
        private string _lastScene = "";
        private bool _diagDumped;

        private void Start()
        {
            _bootTime = Time.realtimeSinceStartup;
        }

        private void Update()
        {
            _timer += Time.unscaledDeltaTime;
            float interval = (Time.realtimeSinceStartup - _bootTime < 15f) ? 0.5f : 1.5f;
            if (_timer < interval) return;
            _timer = 0f;
            _tick++;

            // Retry I2 source injection until I2 finishes loading its LanguageSource
            if (!I2Patch.Applied)
            {
                I2Patch.TryInject(Plugin.Log);
            }

            // Force source language to English if configured
            if (Plugin.ForceEnglish && (_tick == 3 || _tick == 12))
            {
                try
                {
                    var cur = I2.Loc.LocalizationManager.CurrentLanguage;
                    if (cur != "English")
                    {
                        I2.Loc.LocalizationManager.CurrentLanguage = "English";
                        if (I2Patch.Applied) I2.Loc.LocalizationManager.LocalizeAll(true);
                    }
                }
                catch { }
            }

            // Detect scene transitions for immediate font/material refresh
            bool sceneChanged = false;
            try
            {
                var sc = SceneManager.GetActiveScene().name ?? "";
                if (sc != _lastScene)
                {
                    _lastScene = sc;
                    sceneChanged = true;
                }
            }
            catch { }

            try
            {
                if (FontInjector.Cjk == null) FontInjector.EnsureCreated(Plugin.Log);
                if (sceneChanged) FontInjector.EnsureAll();

                // Light sweep during boot, scene change, or debug mode
                if (sceneChanged || _tick <= 20 || _tick % 2 == 0)
                {
                    var texts = UnityEngine.Object.FindObjectsOfType<TMP_Text>(true);
                    for (int i = 0; i < texts.Length; i++)
                    {
                        var t = texts[i];
                        TextUtil.Apply(t);
                    }

                    // Sanitize TMP_SubMeshUI materials so fallback CJK glyphs never inherit
                    // parent Outline/Shadow preset atlas metrics (eliminates white box borders)
                    FontInjector.SanitizeSubMeshes();

                    var legacy = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Text>(true);
                    for (int i = 0; i < legacy.Length; i++) LegacyFont.Apply(legacy[i]);
                }
            }
            catch (Exception e)
            {
                if (Plugin.DebugMode && _tick % 20 == 0) Plugin.Log.LogWarning("sweep: " + e.Message);
            }

            if (!Plugin.DebugMode) return;

            Seen.Flush(false);
            if (!_diagDumped && _tick >= 10)
            {
                _diagDumped = true;
                FontInjector.DumpFontDiagnostics(Plugin.Log);
            }

            try
            {
                if (Input.GetKeyDown(KeyCode.F9))
                {
                    DumpActiveTexts();
                    FontInjector.DumpFontDiagnostics(Plugin.Log);
                }
                var trig = Path.Combine(Plugin.DataDir, "dump_now.txt");
                if (File.Exists(trig))
                {
                    File.Delete(trig);
                    DumpActiveTexts();
                    FontInjector.DumpFontDiagnostics(Plugin.Log);
                }
            }
            catch { }
        }

        private void DumpActiveTexts()
        {
            try
            {
                var texts = UnityEngine.Object.FindObjectsOfType<TMP_Text>(false);
                var sb = new StringBuilder();
                sb.AppendLine($"--- screen dump (TMP {texts.Length}) ---");
                for (int i = 0; i < texts.Length; i++)
                {
                    var t = texts[i];
                    if (t == null) continue;
                    string s;
                    try { s = t.text; } catch { continue; }
                    if (string.IsNullOrEmpty(s)) continue;
                    string pos = "";
                    try
                    {
                        var v = t.rectTransform.position;
                        pos = $"({(int)v.x},{(int)v.y})";
                    }
                    catch { }
                    sb.AppendLine($"{pos}\t{((UnityEngine.Object)t).name}\t{s.Replace("\n", "\\n")}");
                }
                var path = Path.Combine(Plugin.DataDir, "screen_dump.txt");
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                Plugin.Log.LogInfo($"screen dump written: {path}");
            }
            catch (Exception e) { Plugin.Log.LogWarning("dump failed: " + e.Message); }
        }
    }
}

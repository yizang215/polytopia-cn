using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace PolytopiaChinese
{
    /// <summary>
    /// Creates a high-resolution dynamic TextMeshPro SDF font asset from a Windows CJK
    /// sans-serif system font (no font files are redistributed) and ensures fallback
    /// sub-meshes keep clean, matching atlas shader parameters so glyphs render crisply
    /// without white box artifacts around characters.
    /// </summary>
    internal static class FontInjector
    {
        internal static TMP_FontAsset Cjk;
        internal static string ActiveFontName = "";
        private static bool _created;

        private static readonly int ID_MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int ID_TextureWidth = Shader.PropertyToID("_TextureWidth");
        private static readonly int ID_TextureHeight = Shader.PropertyToID("_TextureHeight");
        private static readonly int ID_GradientScale = Shader.PropertyToID("_GradientScale");
        private static readonly int ID_OutlineWidth = Shader.PropertyToID("_OutlineWidth");
        private static readonly int ID_OutlineColor = Shader.PropertyToID("_OutlineColor");
        private static readonly int ID_FaceDilate = Shader.PropertyToID("_FaceDilate");
        private static readonly int ID_WeightNormal = Shader.PropertyToID("_WeightNormal");
        private static readonly int ID_WeightBold = Shader.PropertyToID("_WeightBold");
        private static readonly int ID_ScaleRatioA = Shader.PropertyToID("_ScaleRatioA");
        private static readonly int ID_ScaleRatioB = Shader.PropertyToID("_ScaleRatioB");
        private static readonly int ID_ScaleRatioC = Shader.PropertyToID("_ScaleRatioC");
        private static readonly int ID_UnderlayColor = Shader.PropertyToID("_UnderlayColor");
        private static readonly int ID_FaceColor = Shader.PropertyToID("_FaceColor");

        private const int AtlasWidth = 2048;
        private const int AtlasHeight = 2048;
        private const int SamplingSize = 44;
        private const int AtlasPadding = 9;

        private static readonly (string Name, string[] Files)[] PresetCandidates =
        {
            ("HarmonyOS Sans SC", new[] { "HarmonyOS_Sans_SC_Regular.ttf" }),
            ("Noto Sans SC", new[] { "NotoSansSC-VF.ttf", "NotoSansSC-Regular.otf", "NotoSansSC-Regular.ttf" }),
            ("Microsoft YaHei UI", new[] { "msyh.ttc" }),
            ("Microsoft YaHei", new[] { "msyh.ttc" }),
            ("DengXian", new[] { "Deng.ttf" }),
            ("SimHei", new[] { "simhei.ttf" }),
            ("FangSong", new[] { "simfang.ttf" }),
            ("Microsoft JhengHei UI", new[] { "msjh.ttc" }),
            ("SimSun", new[] { "simsun.ttc" }),
        };

        internal static string[] BuildNameOrder()
        {
            var list = new List<string>();
            if (!string.IsNullOrWhiteSpace(Plugin.FontName)) list.Add(Plugin.FontName.Trim());
            foreach (var p in PresetCandidates)
            {
                if (!list.Contains(p.Name)) list.Add(p.Name);
            }
            return list.ToArray();
        }

        private static string FindSystemFontFile(string fontName)
        {
            var fontsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts");
            if (!Directory.Exists(fontsDir)) return null;

            foreach (var p in PresetCandidates)
            {
                if (!string.Equals(p.Name, fontName, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var fn in p.Files)
                {
                    var full = Path.Combine(fontsDir, fn);
                    if (File.Exists(full)) return full;
                }
            }

            // Fallback: exact filename if user put e.g. "custom.ttf"
            var direct = Path.Combine(fontsDir, fontName);
            if (File.Exists(direct)) return direct;
            return null;
        }

        internal static void EnsureCreated(ManualLogSource log)
        {
            if (Cjk != null || _created) return;
            _created = true;

            // 1. Try explicit fontPath first
            if (!string.IsNullOrWhiteSpace(Plugin.FontPath) && File.Exists(Plugin.FontPath))
            {
                if (TryCreateFromFile(Plugin.FontPath, Path.GetFileNameWithoutExtension(Plugin.FontPath), log))
                    return;
            }

            // 2. Try prioritized system font files (9-arg CreateFontAsset produces crisp 2048x2048 SDF with full padding)
            foreach (var name in BuildNameOrder())
            {
                var file = FindSystemFontFile(name);
                if (file != null && TryCreateFromFile(file, name, log))
                    return;
            }

            // 3. Fallback to OS font family loading (8-arg overload)
            foreach (var name in BuildNameOrder())
            {
                if (TryCreateFromOsFont(name, log))
                    return;
            }

            log.LogError("no CJK system font could be loaded");
        }

        private static bool TryCreateFromFile(string path, string displayName, ManualLogSource log)
        {
            try
            {
                var fa = TMP_FontAsset.CreateFontAsset(
                    path, 0, SamplingSize, AtlasPadding,
                    GlyphRenderMode.SDFAA, AtlasWidth, AtlasHeight,
                    AtlasPopulationMode.Dynamic, true);
                if (fa == null) return false;

                ConfigureFontAsset(fa, displayName, log, path);
                Cjk = fa;
                ActiveFontName = displayName;
                return true;
            }
            catch (Exception e)
            {
                if (Plugin.DebugMode) log.LogWarning($"font file '{path}' failed: {e.Message}");
                return false;
            }
        }

        private static bool TryCreateFromOsFont(string name, ManualLogSource log)
        {
            try
            {
                var f = Font.CreateDynamicFontFromOSFont(name, SamplingSize);
                if (f == null) return false;

                var fa = TMP_FontAsset.CreateFontAsset(
                    f, SamplingSize, AtlasPadding,
                    GlyphRenderMode.SDFAA, AtlasWidth, AtlasHeight,
                    AtlasPopulationMode.Dynamic, true);
                if (fa == null)
                {
                    fa = TMP_FontAsset.CreateFontAsset(name, null, SamplingSize);
                }
                if (fa == null) return false;

                ConfigureFontAsset(fa, name, log, "OSFont");
                Cjk = fa;
                ActiveFontName = name;
                return true;
            }
            catch (Exception e)
            {
                if (Plugin.DebugMode) log.LogWarning($"OS font '{name}' failed: {e.Message}");
                return false;
            }
        }

        private static void ConfigureFontAsset(TMP_FontAsset fa, string displayName, ManualLogSource log, string source)
        {
            fa.name = "PolytopiaCN SDF (" + displayName + ")";
            fa.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            fa.isMultiAtlasTexturesEnabled = true;

            try
            {
                var fi = fa.faceInfo;
                if (fi.pointSize > 0f)
                {
                    fi.scale = fi.scale > 0f ? Math.Min(fi.scale, 0.92f) : 0.92f;
                    fi.lineHeight = Math.Max(fi.lineHeight, fi.pointSize * 1.35f);
                    fa.faceInfo = fi;
                }
            }
            catch { }

            EnsureCleanMaterial(fa, log);

            // Warm up common glyphs so menu renders instantly on frame 1 without stale atlas queries
            try { fa.TryAddCharacters("低模之战新游戏继续多人退出设置排行榜王座厅关于部落选择常规特殊随机", out _); } catch { }

            int w = 0, h = 0, pad = 0;
            try { w = fa.atlasWidth; h = fa.atlasHeight; pad = fa.atlasPadding; } catch { }
            log.LogInfo($"CJK font ready: '{displayName}' ({source}), atlas={w}x{h}, padding={pad}, multi={fa.isMultiAtlasTexturesEnabled}, shader='{fa.material?.shader?.name}'");
        }

        private static void EnsureCleanMaterial(TMP_FontAsset fa, ManualLogSource log)
        {
            try
            {
                var mat = fa.material;
                if (mat == null || mat.shader == null)
                {
                    var shader = Shader.Find("TextMeshPro/Distance Field") ?? Shader.Find("TextMeshPro/Mobile/Distance Field");
                    if (shader != null)
                    {
                        mat = new Material(shader);
                        mat.name = fa.name + " Material";
                        if (fa.atlasTextures != null && fa.atlasTextures.Length > 0 && fa.atlasTextures[0] != null)
                            mat.SetTexture(ID_MainTex, fa.atlasTextures[0]);
                        fa.material = mat;
                    }
                }
                if (mat != null)
                {
                    mat.name = fa.name + " Material";
                    SyncAtlasMaterialProps(mat, fa);
                }
            }
            catch (Exception e)
            {
                log.LogWarning("EnsureCleanMaterial: " + e.Message);
            }
        }

        internal static void SyncAtlasMaterialProps(Material mat, TMP_FontAsset fa)
        {
            if (mat == null || fa == null) return;
            try
            {
                int w = fa.atlasWidth;
                int h = fa.atlasHeight;
                float grad = Math.Max(1, fa.atlasPadding) + 1f;

                if (mat.HasProperty(ID_TextureWidth) && w > 0) mat.SetFloat(ID_TextureWidth, w);
                if (mat.HasProperty(ID_TextureHeight) && h > 0) mat.SetFloat(ID_TextureHeight, h);
                if (mat.HasProperty(ID_GradientScale)) mat.SetFloat(ID_GradientScale, grad);
                if (mat.HasProperty(ID_OutlineWidth)) mat.SetFloat(ID_OutlineWidth, 0f);
                if (mat.HasProperty(ID_OutlineColor)) mat.SetColor(ID_OutlineColor, new Color(0f, 0f, 0f, 0f));
                if (mat.HasProperty(ID_FaceDilate)) mat.SetFloat(ID_FaceDilate, 0f);
                if (mat.HasProperty(ID_ScaleRatioA)) mat.SetFloat(ID_ScaleRatioA, 1f);
                if (mat.HasProperty(ID_ScaleRatioB)) mat.SetFloat(ID_ScaleRatioB, 1f);
                if (mat.HasProperty(ID_ScaleRatioC)) mat.SetFloat(ID_ScaleRatioC, 1f);
                if (mat.HasProperty(ID_UnderlayColor)) mat.SetColor(ID_UnderlayColor, new Color(0f, 0f, 0f, 0f));
                if (mat.HasProperty(ID_FaceColor)) mat.SetColor(ID_FaceColor, Color.white);
            }
            catch { }
        }

        internal static void EnsureAll()
        {
            if (Cjk == null) EnsureCreated(Plugin.Log);
            if (Cjk == null) return;
            try
            {
                var list = TMP_Settings.fallbackFontAssets;
                if (list != null && !Contains(list, Cjk)) list.Add(Cjk);
            }
            catch { }

            try
            {
                var assets = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                for (int i = 0; i < assets.Length; i++)
                {
                    var fa = assets[i];
                    if (fa == null || fa == Cjk) continue;
                    try { Attach(fa); } catch { }
                }
            }
            catch (Exception e) { if (Plugin.DebugMode) Plugin.Log.LogWarning("EnsureAll: " + e.Message); }
        }

        internal static void AttachFont(TMP_Text text)
        {
            if (Cjk == null)
            {
                EnsureCreated(Plugin.Log);
                if (Cjk == null) return;
            }
            try
            {
                var fa = text.font;
                if (fa != null && fa != Cjk) Attach(fa);
            }
            catch { }

            try
            {
                var list = TMP_Settings.fallbackFontAssets;
                if (list != null && !Contains(list, Cjk)) list.Add(Cjk);
            }
            catch { }
        }

        /// <summary>
        /// Ensures TMP_SubMeshUI fallback renderers using our CJK atlas do not inherit
        /// mismatched shader metrics (_GradientScale, _TextureWidth, _OutlineWidth, etc.)
        /// from a parent font material preset (e.g. Josefin Outline / Shadow on menu buttons).
        /// </summary>
        internal static void SanitizeSubMeshes()
        {
            if (Cjk == null) return;
            try
            {
                var subs = UnityEngine.Object.FindObjectsOfType<TMP_SubMeshUI>(true);
                for (int i = 0; i < subs.Length; i++)
                {
                    var sm = subs[i];
                    if (sm == null || sm.fontAsset != Cjk) continue;
                    try
                    {
                        var mat = sm.sharedMaterial;
                        if (mat == null) continue;
                        // Avoid cloning per frame: only fix when atlas/outline/gradient differs
                        bool dirty = false;
                        float gradTarget = Math.Max(1, Cjk.atlasPadding) + 1f;
                        if (mat.HasProperty(ID_TextureWidth) && Math.Abs(mat.GetFloat(ID_TextureWidth) - Cjk.atlasWidth) > 1f) dirty = true;
                        if (mat.HasProperty(ID_GradientScale) && Math.Abs(mat.GetFloat(ID_GradientScale) - gradTarget) > 0.1f) dirty = true;
                        if (mat.HasProperty(ID_OutlineWidth) && mat.GetFloat(ID_OutlineWidth) > 0.001f) dirty = true;

                        if (dirty)
                        {
                            // Point directly at Cjk's clean atlas material (or match atlas texture page)
                            Texture tex = null;
                            try { tex = mat.GetTexture(ID_MainTex); } catch { }
                            var clean = new Material(Cjk.material);
                            clean.name = Cjk.name + " SubMesh Clean";
                            if (tex != null) clean.SetTexture(ID_MainTex, tex);
                            SyncAtlasMaterialProps(clean, Cjk);
                            sm.sharedMaterial = clean;
                            if (Plugin.DebugMode)
                            {
                                Plugin.Log.LogInfo($"sanitized TMP_SubMeshUI on '{sm.textComponent?.name}' (old shader='{mat.shader?.name}')");
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        internal static void DumpFontDiagnostics(ManualLogSource log)
        {
            try
            {
                log.LogInfo("=== FONT DIAGNOSTICS ===");
                if (Cjk != null && Cjk.material != null)
                {
                    var cm = Cjk.material;
                    log.LogInfo($"CJK mat='{cm.name}' shader='{cm.shader?.name}' " +
                        $"W={SafeFloat(cm, ID_TextureWidth)} H={SafeFloat(cm, ID_TextureHeight)} " +
                        $"GS={SafeFloat(cm, ID_GradientScale)} OW={SafeFloat(cm, ID_OutlineWidth)} " +
                        $"FD={SafeFloat(cm, ID_FaceDilate)} SRA={SafeFloat(cm, ID_ScaleRatioA)}");
                }
                var texts = UnityEngine.Object.FindObjectsOfType<TMP_Text>(false);
                int shown = 0;
                for (int i = 0; i < texts.Length && shown < 20; i++)
                {
                    var t = texts[i];
                    if (t == null || string.IsNullOrEmpty(t.text) || !TextUtil.HasCjk(t.text)) continue;
                    var m = t.fontSharedMaterial;
                    log.LogInfo($"  TMP '{t.name}' text='{t.text.Replace("\n", "\\n")}' font='{t.font?.name}' " +
                        $"mat='{m?.name}' shader='{m?.shader?.name}' " +
                        $"W={SafeFloat(m, ID_TextureWidth)} GS={SafeFloat(m, ID_GradientScale)} OW={SafeFloat(m, ID_OutlineWidth)}");
                    shown++;
                }
                var subs = UnityEngine.Object.FindObjectsOfType<TMP_SubMeshUI>(false);
                log.LogInfo($"Active TMP_SubMeshUI count: {subs.Length}");
                for (int i = 0; i < subs.Length && i < 20; i++)
                {
                    var sm = subs[i];
                    if (sm == null) continue;
                    var m = sm.sharedMaterial;
                    log.LogInfo($"  SUB owner='{sm.textComponent?.name}' fa='{sm.fontAsset?.name}' " +
                        $"mat='{m?.name}' shader='{m?.shader?.name}' " +
                        $"W={SafeFloat(m, ID_TextureWidth)} H={SafeFloat(m, ID_TextureHeight)} " +
                        $"GS={SafeFloat(m, ID_GradientScale)} OW={SafeFloat(m, ID_OutlineWidth)} " +
                        $"FD={SafeFloat(m, ID_FaceDilate)} SRA={SafeFloat(m, ID_ScaleRatioA)} " +
                        $"pad={sm.padding}");
                }
                log.LogInfo("=== END FONT DIAGNOSTICS ===");
            }
            catch (Exception e) { log.LogWarning("DumpFontDiagnostics: " + e.Message); }
        }

        private static string SafeFloat(Material m, int id)
        {
            if (m == null || !m.HasProperty(id)) return "?";
            try { return m.GetFloat(id).ToString("0.###"); } catch { return "err"; }
        }

        private static void Attach(TMP_FontAsset fa)
        {
            var list = fa.fallbackFontAssetTable;
            if (list == null)
            {
                list = new Il2CppSystem.Collections.Generic.List<TMP_FontAsset>();
                fa.fallbackFontAssetTable = list;
            }
            if (Contains(list, Cjk)) return;
            list.Add(Cjk);

            for (int i = 0; i < list.Count; i++)
            {
                var child = list[i];
                if (child != null && child != Cjk && child != fa) Attach(child);
            }
        }

        private static bool Contains(Il2CppSystem.Collections.Generic.List<TMP_FontAsset> list, TMP_FontAsset fa)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == fa) return true;
            return false;
        }
    }
}

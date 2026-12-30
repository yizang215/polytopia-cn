using System;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.UI;

namespace PolytopiaChinese
{
    /// <summary>
    /// Legacy UnityEngine.UI.Text support using the same font priority order.
    /// </summary>
    internal static class LegacyFont
    {
        internal static Font Cjk;
        private static bool _tried;

        internal static void EnsureCreated(ManualLogSource log)
        {
            if (Cjk != null || _tried) return;
            _tried = true;
            foreach (var name in FontInjector.BuildNameOrder())
            {
                try
                {
                    var f = Font.CreateDynamicFontFromOSFont(name, 22);
                    if (f == null) continue;
                    Cjk = f;
                    log.LogInfo($"legacy CJK font ready: '{name}'");
                    return;
                }
                catch (Exception e)
                {
                    if (Plugin.DebugMode) log.LogWarning($"legacy font '{name}' failed: {e.Message}");
                }
            }
            log.LogWarning("legacy CJK font unavailable");
        }

        internal static bool Apply(Text t)
        {
            if (t == null) return false;
            string cur;
            try { cur = t.text; } catch { return false; }
            if (string.IsNullOrEmpty(cur)) return false;

            if (TextUtil.HasCjk(cur))
            {
                try
                {
                    EnsureCreated(Plugin.Log);
                    if (Cjk != null && t.font != Cjk) t.font = Cjk;
                    if (t.lineSpacing < 1.30f) t.lineSpacing = 1.30f;
                }
                catch { }
                return false;
            }

            var tr = Loc.Translate(cur);
            if (tr == null)
            {
                if (Plugin.DebugMode && TextUtil.LooksTranslatable(cur)) Seen.Record(cur);
                return false;
            }
            if (tr == cur) return true;

            try
            {
                EnsureCreated(Plugin.Log);
                if (Cjk != null && t.font != Cjk) t.font = Cjk;
                if (t.lineSpacing < 1.30f) t.lineSpacing = 1.30f;
                t.text = tr;
                return true;
            }
            catch (Exception e)
            {
                if (Plugin.DebugMode) Plugin.Log.LogWarning("legacy text apply failed: " + e.Message);
                return false;
            }
        }
    }
}

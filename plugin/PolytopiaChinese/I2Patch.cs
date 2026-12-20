using System;
using BepInEx.Logging;
using I2.Loc;

namespace PolytopiaChinese
{
    /// <summary>
    /// Injects Simplified Chinese translations directly into I2 Localization's in-memory
    /// English term column by exact Term key (zero Harmony ref/out ABI risk).
    /// This guarantees that runtime string.Format / rich-text formatting receive Chinese
    /// text directly from the source, eliminating template mismatches and partial translations.
    /// </summary>
    internal static class I2Patch
    {
        internal static bool Applied { get; private set; }
        internal static int InjectedCount { get; private set; }

        internal static bool TryInject(ManualLogSource log)
        {
            if (Applied) return true;
            try
            {
                var sources = LocalizationManager.Sources;
                if (sources == null || sources.Count == 0) return false;

                int totalInjected = 0;
                int sourcesTouched = 0;

                for (int si = 0; si < sources.Count; si++)
                {
                    var src = sources[si];
                    if (src == null || src.mTerms == null || src.mTerms.Count == 0) continue;

                    int enIdx = -1;
                    try { enIdx = src.GetLanguageIndex("English", false, false); } catch { }
                    if (enIdx < 0) enIdx = 0;

                    int injectedHere = 0;
                    for (int ti = 0; ti < src.mTerms.Count; ti++)
                    {
                        var td = src.mTerms[ti];
                        if (td == null || string.IsNullOrEmpty(td.Term)) continue;
                        var langs = td.Languages;
                        if (langs == null || enIdx >= langs.Length) continue;

                        string zh = null;
                        if (!Loc.Terms.TryGetValue(td.Term, out zh))
                        {
                            var en = langs[enIdx];
                            if (!string.IsNullOrEmpty(en) && !TextUtil.HasCjk(en))
                            {
                                Loc.Exact.TryGetValue(en, out zh);
                            }
                        }

                        if (!string.IsNullOrEmpty(zh) && langs[enIdx] != zh)
                        {
                            langs[enIdx] = zh;
                            injectedHere++;
                        }
                    }

                    if (injectedHere > 0)
                    {
                        try { src.UpdateDictionary(false); } catch { }
                        totalInjected += injectedHere;
                        sourcesTouched++;
                    }
                }

                if (sourcesTouched > 0)
                {
                    Applied = true;
                    InjectedCount = totalInjected;
                    try
                    {
                        if (Plugin.ForceEnglish && LocalizationManager.CurrentLanguage != "English")
                            LocalizationManager.CurrentLanguage = "English";
                        LocalizationManager.LocalizeAll(true);
                    }
                    catch (Exception ex)
                    {
                        log.LogWarning("I2 LocalizeAll warning: " + ex.Message);
                    }
                    log.LogInfo($"I2 source injection complete: {totalInjected} terms injected across {sourcesTouched} source(s)");
                    return true;
                }
            }
            catch (Exception e)
            {
                if (Plugin.DebugMode) log.LogWarning("I2Patch.TryInject: " + e.Message);
            }
            return false;
        }
    }
}

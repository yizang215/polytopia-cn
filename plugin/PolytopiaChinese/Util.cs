using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace PolytopiaChinese
{
    internal static class TextUtil
    {
        private static readonly Regex Cjk = new Regex("[\u3400-\u9fff\uf900-\ufaff\u3000-\u303f]", RegexOptions.Compiled);
        private static readonly Regex Letters = new Regex("[A-Za-z]{2,}", RegexOptions.Compiled);

        internal static bool HasCjk(string s) => s != null && Cjk.IsMatch(s);
        internal static bool LooksTranslatable(string s) => !string.IsNullOrEmpty(s) && s.Length > 1 && Letters.IsMatch(s) && !HasCjk(s);

        internal static bool Apply(TMP_Text t)
        {
            if (t == null) return false;
            string cur;
            try { cur = t.text; } catch { return false; }
            if (string.IsNullOrEmpty(cur)) return false;

            try { FontInjector.AttachFont(t); } catch { }

            if (HasCjk(cur))
            {
                ImproveCjkLineSpacing(t, cur);
                return false;
            }

            var tr = Loc.Translate(cur);
            if (tr == null)
            {
                if (Plugin.DebugMode && LooksTranslatable(cur)) Seen.Record(cur);
                return false;
            }
            if (tr == cur) return true;
            try
            {
                t.text = tr;
                ImproveCjkLineSpacing(t, tr);
                return true;
            }
            catch { return false; }
        }

        internal static void ImproveCjkLineSpacing(TMP_Text t, string text)
        {
            if (t == null || string.IsNullOrEmpty(text)) return;
            try
            {
                bool multi = text.IndexOf('\n') >= 0;
                if (!multi)
                {
                    try { multi = t.textInfo != null && t.textInfo.lineCount > 1; } catch { }
                }
                if (!multi)
                {
                    bool canWrap = true;
                    try { canWrap = t.textWrappingMode != TextWrappingModes.NoWrap; } catch { }
                    if (canWrap && text.Length >= 7) multi = true;
                }
                if (!multi) return;

                if (t.lineSpacing < 28f) t.lineSpacing = 28f;
                if ((text.Contains("\n\n") || text.Length >= 20) && t.paragraphSpacing < 12f)
                    t.paragraphSpacing = 12f;
            }
            catch { }
        }
    }

    /// <summary>Debug-only collector for untranslated English UI strings (enabled only when debugMode=true).</summary>
    internal static class Seen
    {
        private static readonly HashSet<string> _seen = new(StringComparer.Ordinal);
        private static readonly HashSet<string> _pending = new(StringComparer.Ordinal);
        private static string _path;
        private static float _lastFlush;

        internal static void Init(string path)
        {
            _path = path;
            if (_path != null && File.Exists(_path))
            {
                try { foreach (var l in File.ReadAllLines(_path, Encoding.UTF8)) if (l.Length > 0) _seen.Add(l); } catch { }
            }
        }

        internal static void Record(string s)
        {
            if (!Plugin.DebugMode || s == null) return;
            s = s.Trim();
            if (s.Length < 2 || s.Length > 400) return;
            lock (_pending)
            {
                if (_seen.Contains(s) || !_pending.Add(s)) return;
            }
        }

        internal static void Flush(bool force)
        {
            if (!Plugin.DebugMode) return;
            var now = Time.realtimeSinceStartup;
            if (!force && now - _lastFlush < 5f) return;
            _lastFlush = now;
            if (_path == null) return;
            List<string> batch;
            lock (_pending)
            {
                if (_pending.Count == 0 && !force) return;
                batch = new List<string>(_pending);
                _pending.Clear();
                foreach (var s in batch) _seen.Add(s);
            }
            if (batch.Count == 0) return;
            try
            {
                using var w = new StreamWriter(_path, true, new UTF8Encoding(false));
                foreach (var s in batch) w.WriteLine(s);
            }
            catch { }
        }
    }
}

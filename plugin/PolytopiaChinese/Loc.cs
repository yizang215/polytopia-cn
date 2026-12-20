using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PolytopiaChinese
{
    /// <summary>
    /// Translation store:
    /// 1. Key-indexed I2 term dictionary (zh-CN.terms.json) for lossless source-level injection.
    /// 2. Exact English fallback dictionary (zh-CN.json + extra.zh.json) for hard-coded UI strings.
    /// 3. Regex rules (zh-CN.rules.json) and placeholder templates (templates.json) for dynamic text.
    /// </summary>
    internal static class Loc
    {
        internal static readonly Dictionary<string, string> Terms = new(StringComparer.Ordinal);
        internal static readonly Dictionary<string, string> Exact = new(StringComparer.Ordinal);
        internal static readonly Dictionary<string, string> ExactCi = new(StringComparer.OrdinalIgnoreCase);
        internal static readonly List<(Regex rx, string repl)> Rules = new();
        internal static readonly List<(Regex rx, string zh)> Templates = new();

        internal static int TermCount => Terms.Count;
        internal static int EntryCount => Exact.Count;
        internal static int TemplateCount => Templates.Count;

        internal static void Load(string dir, BepInEx.Logging.ManualLogSource log)
        {
            Terms.Clear();
            Exact.Clear();
            ExactCi.Clear();
            Rules.Clear();
            Templates.Clear();

            LoadInto(Path.Combine(dir, "zh-CN.terms.json"), Terms, log);
            LoadInto(Path.Combine(dir, "zh-CN.json"), Exact, log);
            LoadInto(Path.Combine(dir, "extra.zh.json"), Exact, log);

            foreach (var kv in Exact)
            {
                if (!ExactCi.ContainsKey(kv.Key)) ExactCi[kv.Key] = kv.Value;
            }

            var rulesPath = Path.Combine(dir, "zh-CN.rules.json");
            if (File.Exists(rulesPath))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(rulesPath, Encoding.UTF8));
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        var pat = el.GetProperty("pattern").GetString();
                        var rep = el.GetProperty("replacement").GetString();
                        if (string.IsNullOrEmpty(pat) || rep == null) continue;
                        Rules.Add((new Regex(pat, RegexOptions.CultureInvariant), rep));
                    }
                }
                catch (Exception e)
                {
                    log.LogError($"failed to read {rulesPath}: {e.Message}");
                }
            }

            var tplPath = Path.Combine(dir, "templates.json");
            if (File.Exists(tplPath))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(tplPath, Encoding.UTF8));
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        var re = el.GetProperty("re").GetString();
                        var zh = el.GetProperty("zh").GetString();
                        if (string.IsNullOrEmpty(re) || zh == null) continue;
                        Templates.Add((new Regex(re, RegexOptions.CultureInvariant), zh));
                    }
                }
                catch (Exception e)
                {
                    log.LogError($"failed to read {tplPath}: {e.Message}");
                }
            }

            log.LogInfo($"dictionary loaded: {Terms.Count} I2 terms, {Exact.Count} exact, {Rules.Count} rules, {Templates.Count} templates");
        }

        private static void LoadInto(string path, Dictionary<string, string> target, BepInEx.Logging.ManualLogSource log)
        {
            if (!File.Exists(path)) return;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path, Encoding.UTF8));
                foreach (var p in doc.RootElement.EnumerateObject())
                {
                    if (p.Name.Length == 0) continue;
                    var v = p.Value.GetString();
                    if (string.IsNullOrEmpty(v)) continue;
                    target[p.Name] = v;
                }
            }
            catch (Exception e)
            {
                log.LogError($"failed to read {path}: {e.Message}");
            }
        }

        internal static string Translate(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var r = TranslateCore(s);
            return r == null ? null : NormalizeCjk(r);
        }

        private static readonly Regex CjkSpace = new Regex(
            @"(?<=[\u3400-\u9fff\u3000-\u303f\uff00-\uffef])[ \t]+(?=[\u3400-\u9fff\u3000-\u303f\uff00-\uffef])",
            RegexOptions.Compiled);

        private static string NormalizeCjk(string s)
        {
            if (s.IndexOf(' ') < 0 && s.IndexOf('\t') < 0) return s;
            try { return CjkSpace.Replace(s, ""); } catch { return s; }
        }

        private static string TranslateCore(string s, int depth = 0)
        {
            if (string.IsNullOrEmpty(s)) return null;
            if (Exact.TryGetValue(s, out var hit)) return hit;

            var trimmed = s.Trim();
            if (trimmed.Length != s.Length && trimmed.Length > 0 && Exact.TryGetValue(trimmed, out hit))
                return s.Replace(trimmed, hit);

            if (ExactCi.TryGetValue(s, out hit)) return hit;

            foreach (var (rx, repl) in Rules)
            {
                if (rx.IsMatch(s))
                {
                    try { return rx.Replace(s, repl); } catch { }
                }
            }

            if (depth < 3)
            {
                var lead = Regex.Match(s, @"^(.*?)(\s*(?:\.\s*){3,})$");
                if (lead.Success)
                {
                    var word = LookupOnly(lead.Groups[1].Value.Trim());
                    if (word != null) return word + lead.Groups[2].Value;
                }

                foreach (var (rx, zh) in Templates)
                {
                    Match m;
                    try { m = rx.Match(s); } catch { continue; }
                    if (!m.Success || m.Groups.Count < 2) continue;
                    var args = new object[m.Groups.Count - 1];
                    for (int i = 1; i < m.Groups.Count; i++)
                    {
                        var part = m.Groups[i].Value;
                        args[i - 1] = TranslateCore(part, depth + 1) ?? part;
                    }
                    try { return string.Format(zh, args); } catch { }
                }
            }

            var composed = TryCompose(s);
            if (composed != null) return composed;

            var split = TryParagraphs(s, depth);
            if (split != null) return split;

            return null;
        }

        private static readonly string[] MultiSeparators = { ", ", " / ", " - ", " · " };

        private static string TryCompose(string s)
        {
            foreach (var sep in MultiSeparators)
            {
                int i = s.IndexOf(sep, StringComparison.Ordinal);
                if (i <= 0 || i + sep.Length >= s.Length) continue;
                var a = s.Substring(0, i);
                var b = s.Substring(i + sep.Length);
                var ta = LookupOnly(a);
                var tb = LookupOnly(b);
                if (ta != null && tb != null) return ta + "·" + tb;
            }

            var mp = Regex.Match(s, @"^(.*?)\s*\((.+)\)$");
            if (mp.Success)
            {
                var ta = LookupOnly(mp.Groups[1].Value.Trim()) ?? LookupOnly(TrimParens(mp.Groups[1].Value));
                var tb = LookupOnly("(" + mp.Groups[2].Value + ")") ?? LookupOnly(mp.Groups[2].Value);
                if (ta != null && tb != null) return ta + tb;
            }

            var m = Regex.Match(s, @"^(.*\D)\s*(\d+\s*/\s*\d+|\(\+\d+\)|\+\d+|-\d+|\d+%)$");
            if (m.Success)
            {
                var tp = LookupOnly(m.Groups[1].Value.TrimEnd());
                if (tp != null) return tp + " " + m.Groups[2].Value.Replace(" ", "");
            }

            if (s.Length > 3 && s.EndsWith("s", StringComparison.Ordinal))
            {
                var ts = LookupOnly(s.Substring(0, s.Length - 1));
                if (ts != null) return ts;
            }
            return null;
        }

        private static string TrimParens(string s) => s.Trim().TrimEnd('(').Trim();

        private static string TryParagraphs(string s, int depth)
        {
            if (s.IndexOf('\n') < 0) return null;
            var parts = s.Split(new[] { "\n\n" }, StringSplitOptions.None);
            if (parts.Length < 2) parts = s.Split('\n');
            var sb = new StringBuilder();
            foreach (var raw in parts)
            {
                var part = raw;
                bool trailingNewline = part.EndsWith("\n", StringComparison.Ordinal);
                if (trailingNewline) part = part.Substring(0, part.Length - 1);
                var t = TranslateCore(part, depth + 1);
                if (t == null) return null;
                if (sb.Length > 0) sb.Append("\n\n");
                sb.Append(t);
                if (trailingNewline) sb.Append('\n');
            }
            return sb.Length > 0 ? sb.ToString() : null;
        }

        private static string LookupOnly(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            if (Exact.TryGetValue(s, out var v)) return v;
            if (ExactCi.TryGetValue(s, out v)) return v;
            return null;
        }
    }
}

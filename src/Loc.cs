using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Poe2Optimizer
{
    public sealed class LangInfo
    {
        public readonly string Code;
        public readonly string ShortLabel;
        public readonly string NativeName;

        public LangInfo(string code, string shortLabel, string nativeName)
        {
            Code = code;
            ShortLabel = shortLabel;
            NativeName = nativeName;
        }
    }

    /// <summary>Лёгкая локализация UI и отчётов без внешних файлов.</summary>
    public static partial class Loc
    {
        public static readonly LangInfo[] Languages =
        {
            new LangInfo("ru",    "RU",    "Русский"),
            new LangInfo("en",    "EN",    "English"),
            new LangInfo("zh",    "中文",   "简体中文"),
            new LangInfo("ko",    "한국어", "한국어"),
            new LangInfo("ja",    "日本語", "日本語"),
            new LangInfo("de",    "DE",    "Deutsch"),
            new LangInfo("pt-BR", "PT",    "Português (BR)"),
            new LangInfo("es",    "ES",    "Español"),
            new LangInfo("fr",    "FR",    "Français"),
            new LangInfo("pl",    "PL",    "Polski")
        };

        static readonly Dictionary<string, Dictionary<string, string>> Tables =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        static string current = "ru";
        static bool initialized;

        public static event EventHandler Changed;

        public static string Current { get { return current; } }

        static string LangFilePath { get { return Path.Combine(Util.AppDataRoot, "language.txt"); } }

        static Loc()
        {
            InitTables();
        }

        static void Reg(string lang, string[,] pairs)
        {
            Dictionary<string, string> d;
            if (!Tables.TryGetValue(lang, out d))
            {
                d = new Dictionary<string, string>(StringComparer.Ordinal);
                Tables[lang] = d;
            }
            int len = pairs.GetLength(0);
            for (int i = 0; i < len; i++)
                d[pairs[i, 0]] = pairs[i, 1];
        }

        public static string Normalize(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            string c = code.Trim().Replace('_', '-');
            foreach (var li in Languages)
                if (string.Equals(li.Code, c, StringComparison.OrdinalIgnoreCase))
                    return li.Code;
            string lo = c.ToLowerInvariant();
            if (lo.StartsWith("ru") || lo.StartsWith("be") || lo.StartsWith("kk")) return "ru";
            if (lo.StartsWith("en")) return "en";
            if (lo.StartsWith("zh")) return "zh";
            if (lo.StartsWith("ko")) return "ko";
            if (lo.StartsWith("ja")) return "ja";
            if (lo.StartsWith("de")) return "de";
            if (lo.StartsWith("pt")) return "pt-BR";
            if (lo.StartsWith("es")) return "es";
            if (lo.StartsWith("fr")) return "fr";
            if (lo.StartsWith("pl")) return "pl";
            return null;
        }

        public static LangInfo CurrentInfo
        {
            get
            {
                foreach (var li in Languages)
                    if (string.Equals(li.Code, current, StringComparison.OrdinalIgnoreCase))
                        return li;
                return Languages[0];
            }
        }

        public static void Init(string cliOverride)
        {
            string norm = Normalize(cliOverride);
            if (norm != null)
            {
                current = norm;
                initialized = true;
                return;
            }
            if (initialized) return;
            initialized = true;
            try
            {
                if (File.Exists(LangFilePath))
                {
                    string saved = Normalize(File.ReadAllText(LangFilePath, Encoding.UTF8));
                    if (saved != null) { current = saved; return; }
                }
            }
            catch { }
            string sys = Normalize(CultureInfo.CurrentUICulture.Name);
            current = sys ?? "en";
        }

        public static void Set(string code, bool save)
        {
            string norm = Normalize(code);
            if (norm == null) return;
            bool changed = !string.Equals(current, norm, StringComparison.OrdinalIgnoreCase);
            current = norm;
            initialized = true;
            if (save)
            {
                try
                {
                    Directory.CreateDirectory(Util.AppDataRoot);
                    File.WriteAllText(LangFilePath, current, Encoding.UTF8);
                }
                catch { }
            }
            if (changed && Changed != null) Changed(null, EventArgs.Empty);
        }

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            Dictionary<string, string> d;
            string v;
            if (Tables.TryGetValue(current, out d) && d.TryGetValue(key, out v)) return v;
            if (!string.Equals(current, "en", StringComparison.OrdinalIgnoreCase) && Tables.TryGetValue("en", out d) && d.TryGetValue(key, out v)) return v;
            if (!string.Equals(current, "ru", StringComparison.OrdinalIgnoreCase) && Tables.TryGetValue("ru", out d) && d.TryGetValue(key, out v)) return v;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            string fmt = T(key);
            try { return string.Format(CultureInfo.InvariantCulture, fmt, args); }
            catch { return fmt; }
        }

        public static string Plural(int n, string baseKey)
        {
            if (current == "ru" || current == "pl")
            {
                int m100 = Math.Abs(n) % 100;
                int m10 = m100 % 10;
                string suf;
                if (m100 >= 11 && m100 <= 19) suf = "_5";
                else if (m10 == 1) suf = "_1";
                else if (m10 >= 2 && m10 <= 4) suf = "_2";
                else suf = "_5";
                return n.ToString(CultureInfo.InvariantCulture) + " " + T(baseKey + suf);
            }
            if (current == "zh" || current == "ko" || current == "ja")
                return n.ToString(CultureInfo.InvariantCulture) + " " + T(baseKey + "_5");
            return n.ToString(CultureInfo.InvariantCulture) + " " + T(baseKey + (Math.Abs(n) == 1 ? "_1" : "_5"));
        }

        public static string[] ByteUnits()
        {
            if (current == "ru") return new[] { "Б", "КБ", "МБ", "ГБ", "ТБ" };
            return new[] { "B", "KB", "MB", "GB", "TB" };
        }
    }
}

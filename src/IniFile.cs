using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Poe2Optimizer
{
    /// <summary>INI-файл с сохранением порядка строк, комментариев, кодировки и переводов строк.</summary>
    public class IniFile
    {
        class Line { public string Raw; public string Section; public string Key; public string Value; }

        readonly List<Line> lines = new List<Line>();
        Encoding encoding = new UTF8Encoding(false);
        string newline = "\r\n";

        public static IniFile Load(string path)
        {
            var ini = new IniFile();
            byte[] data = File.ReadAllBytes(path);
            string text;
            if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF) { ini.encoding = new UTF8Encoding(true); text = Encoding.UTF8.GetString(data, 3, data.Length - 3); }
            else if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE) { ini.encoding = Encoding.Unicode; text = Encoding.Unicode.GetString(data, 2, data.Length - 2); }
            else { ini.encoding = new UTF8Encoding(false); text = Encoding.UTF8.GetString(data); }
            ini.newline = text.Contains("\r\n") ? "\r\n" : "\n";
            string section = "";
            foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                var l = new Line { Raw = raw, Section = section };
                string t = raw.Trim();
                if (t.StartsWith("[") && t.EndsWith("]")) { section = t.Substring(1, t.Length - 2).Trim(); l.Section = section; }
                else if (!t.StartsWith(";") && !t.StartsWith("#"))
                {
                    int eq = raw.IndexOf('=');
                    if (eq > 0) { l.Key = raw.Substring(0, eq).Trim(); l.Value = raw.Substring(eq + 1).Trim(); }
                }
                ini.lines.Add(l);
            }
            if (ini.lines.Count > 0 && ini.lines[ini.lines.Count - 1].Raw == "") ini.lines.RemoveAt(ini.lines.Count - 1);
            return ini;
        }

        /// <summary>Находит первый существующий ключ из списка алиасов. Возвращает (секция, ключ, значение) или null.</summary>
        public bool Find(string[] aliases, out string section, out string key, out string value)
        {
            section = key = value = null;
            foreach (var a in aliases)
            {
                foreach (var l in lines)
                {
                    if (l.Key != null && string.Equals(l.Key, a, StringComparison.OrdinalIgnoreCase))
                    { section = l.Section; key = l.Key; value = l.Value; return true; }
                }
            }
            return false;
        }

        public string Get(string section, string key)
        {
            foreach (var l in lines)
                if (l.Key != null && string.Equals(l.Section, section, StringComparison.OrdinalIgnoreCase) && string.Equals(l.Key, key, StringComparison.OrdinalIgnoreCase)) return l.Value;
            return null;
        }

        /// <summary>Меняет значение только существующего ключа.</summary>
        public bool Set(string section, string key, string value)
        {
            foreach (var l in lines)
            {
                if (l.Key != null && string.Equals(l.Section, section, StringComparison.OrdinalIgnoreCase) && string.Equals(l.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    l.Value = value;
                    l.Raw = l.Key + "=" + value;
                    return true;
                }
            }
            return false;
        }

        public int KeyCount { get { int c = 0; foreach (var l in lines) if (l.Key != null) c++; return c; } }

        public IEnumerable<KeyValuePair<string, string>> AllKeys(string section)
        {
            foreach (var l in lines)
                if (l.Key != null && (section == null || l.Section == section)) yield return new KeyValuePair<string, string>(l.Section + "/" + l.Key, l.Value);
        }

        public void Save(string path)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Count; i++) { sb.Append(lines[i].Raw); sb.Append(newline); }
            string tmp = path + ".poe2opt.tmp";
            try
            {
                File.WriteAllText(tmp, sb.ToString(), encoding);
                if (File.Exists(path))
                {
                    var attr = File.GetAttributes(path);
                    if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(path, attr & ~FileAttributes.ReadOnly);
                    File.Replace(tmp, path, null);
                }
                else File.Move(tmp, path);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                throw;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Fbt.Core
{
    /// <summary>
    /// Parser for Source 2 KV3 text (.vmdl, .vpcf). Objects become Dictionary&lt;string, object&gt;,
    /// arrays List&lt;object&gt;, numbers double, true/false bool, null null, everything else string.
    /// Typed values like resource:"x" keep only the string.
    /// </summary>
    public static class Kv3
    {
        public static object ParseValue(string text)
        {
            var p = new Reader(text ?? throw new ArgumentNullException(nameof(text)));
            p.SkipSpace();
            return p.ReadValue();
        }

        public static Dictionary<string, object> Parse(string text) =>
            ParseValue(text) as Dictionary<string, object>
                ?? throw new FormatException("KV3 root must be an object.");

        /// <summary>Every object in the tree whose _class equals <paramref name="cls"/>, depth first.</summary>
        public static IEnumerable<Dictionary<string, object>> FindClass(object node, string cls)
        {
            if (node is Dictionary<string, object> d)
            {
                if (d.TryGetValue("_class", out var c) && (c as string) == cls) yield return d;
                foreach (var v in d.Values)
                    foreach (var r in FindClass(v, cls)) yield return r;
            }
            else if (node is List<object> l)
            {
                foreach (var v in l)
                    foreach (var r in FindClass(v, cls)) yield return r;
            }
        }

        sealed class Reader
        {
            readonly string s;
            int i;

            public Reader(string text) { s = text; }

            public void SkipSpace()
            {
                while (i < s.Length)
                {
                    if (char.IsWhiteSpace(s[i])) i++;
                    else if (At("//")) while (i < s.Length && s[i] != '\n') i++;
                    else if (At("/*")) i = End("*/");
                    else if (At("<!--")) i = End("-->");
                    else break;
                }
            }

            public object ReadValue()
            {
                if (i >= s.Length) throw Error("unexpected end");
                char c = s[i];
                if (c == '{') return ReadObject();
                if (c == '[') return ReadArray();
                if (c == '"') return ReadString();
                string word = ReadWord();
                if (i < s.Length && s[i] == ':' ) { i++; return ReadValue(); } // type prefix
                if (word == "true") return true;
                if (word == "false") return false;
                if (word == "null") return null;
                if (double.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return n;
                return word;
            }

            Dictionary<string, object> ReadObject()
            {
                var d = new Dictionary<string, object>();
                i++;
                while (true)
                {
                    SkipSpace();
                    if (i >= s.Length) throw Error("unclosed object");
                    if (s[i] == '}') { i++; return d; }
                    string key = s[i] == '"' ? ReadString() : ReadWord();
                    SkipSpace();
                    if (i >= s.Length || (s[i] != '=' && s[i] != ':')) throw Error($"expected '=' or ':' after {key}");
                    i++;
                    SkipSpace();
                    d[key] = ReadValue();
                    SkipSpace();
                    if (i < s.Length && s[i] == ',') i++;
                }
            }

            List<object> ReadArray()
            {
                var l = new List<object>();
                i++;
                while (true)
                {
                    SkipSpace();
                    if (i >= s.Length) throw Error("unclosed array");
                    if (s[i] == ']') { i++; return l; }
                    l.Add(ReadValue());
                    SkipSpace();
                    if (i < s.Length && s[i] == ',') i++;
                }
            }

            string ReadString()
            {
                if (At("\"\"\""))
                {
                    int start = i + 3, end = s.IndexOf("\"\"\"", start, StringComparison.Ordinal);
                    if (end < 0) throw Error("unclosed multi-line string");
                    i = end + 3;
                    return s.Substring(start, end - start).Trim('\r', '\n');
                }
                i++;
                int startPos = i;
                while (i < s.Length)
                {
                    char c = s[i];
                    if (c == '"')
                    {
                        string plain = s.Substring(startPos, i - startPos);
                        i++;
                        return plain;
                    }
                    if (c == '\\')
                        break;
                    i++;
                }
                if (i >= s.Length) throw Error("unclosed string");
                var sb = new StringBuilder(i - startPos + 16);
                if (i > startPos) sb.Append(s, startPos, i - startPos);
                while (i < s.Length && s[i] != '"')
                {
                    char c = s[i++];
                    if (c != '\\' || i >= s.Length) { sb.Append(c); continue; }
                    char esc = s[i++];
                    switch (esc)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u' when i + 4 <= s.Length && int.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp):
                            sb.Append((char)cp);
                            i += 4;
                            break;
                        default: sb.Append(esc); break;
                    }
                }
                if (i >= s.Length) throw Error("unclosed string");
                i++;
                return sb.ToString();
            }

            string ReadWord()
            {
                int start = i;
                while (i < s.Length && !char.IsWhiteSpace(s[i]) && "={}[],:\"".IndexOf(s[i]) < 0) i++;
                if (i == start) throw Error($"unexpected '{s[i]}'");
                return s.Substring(start, i - start);
            }

            bool At(string t) => string.CompareOrdinal(s, i, t, 0, t.Length) == 0;

            int End(string t)
            {
                int e = s.IndexOf(t, i, StringComparison.Ordinal);
                if (e < 0) throw Error($"unclosed comment, expected {t}");
                return e + t.Length;
            }

            FormatException Error(string what) => new FormatException($"KV3 at {i}: {what}");
        }
    }
}

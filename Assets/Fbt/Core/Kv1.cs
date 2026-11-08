using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Fbt.Core
{
    /// <summary>
    /// Parser for Valve KeyValues text, the addon's npc .kv files: "key" "value" pairs and
    /// "key" { ... } blocks, // comments. Blocks become Dictionary&lt;string, object&gt; (later
    /// duplicate keys win), values stay strings. #base and conditionals are not supported.
    /// </summary>
    public static class Kv1
    {
        public static Dictionary<string, object> Parse(string text)
        {
            int i = 0;
            var root = ReadBlock(text, ref i, topLevel: true);
            return root;
        }

        public static Dictionary<string, object> Block(Dictionary<string, object> node, string key) =>
            node.TryGetValue(key, out var v) && v is Dictionary<string, object> d ? d
                : throw new KeyNotFoundException($"KV block '{key}' not found.");

        public static float Float(Dictionary<string, object> node, string key) =>
            node.TryGetValue(key, out var v) && v is string s && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f
                : throw new KeyNotFoundException($"KV number '{key}' not found.");

        public static float Float(Dictionary<string, object> node, string key, float def) =>
            node.TryGetValue(key, out var v) && v is string s && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : def;

        static Dictionary<string, object> ReadBlock(string t, ref int i, bool topLevel)
        {
            var block = new Dictionary<string, object>();
            while (true)
            {
                string key = ReadToken(t, ref i, out bool keyQuoted);
                if (key == null)
                {
                    if (topLevel) return block;
                    throw new FormatException("KV: unexpected end of text inside a block.");
                }
                if (!keyQuoted && key == "}" && !topLevel) return block;
                if (!keyQuoted && (key == "{" || key == "}")) throw new FormatException($"KV: unexpected '{key}' at {i}.");
                string next = ReadToken(t, ref i, out bool valueQuoted) ?? throw new FormatException($"KV: key '{key}' has no value.");
                block[key] = !valueQuoted && next == "{" ? ReadBlock(t, ref i, topLevel: false) : (object)next;
            }
        }

        // A quoted string, an unquoted word, "{" or "}"; null at the end. Quoted tokens never read as braces.
        static string ReadToken(string t, ref int i, out bool quoted)
        {
            quoted = false;
            while (i < t.Length)
            {
                char c = t[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '/' && i + 1 < t.Length && t[i + 1] == '/')
                {
                    while (i < t.Length && t[i] != '\n') i++;
                    continue;
                }
                break;
            }
            if (i >= t.Length) return null;
            if (t[i] == '{' || t[i] == '}') return t[i++].ToString();
            var sb = new StringBuilder();
            if (t[i] == '"')
            {
                quoted = true;
                i++;
                while (i < t.Length && t[i] != '"')
                {
                    if (t[i] == '\\' && i + 1 < t.Length) { i++; sb.Append(t[i] == 'n' ? '\n' : t[i]); }
                    else sb.Append(t[i]);
                    i++;
                }
                if (i >= t.Length) throw new FormatException("KV: unterminated string.");
                i++;
                return sb.ToString();
            }
            while (i < t.Length && !char.IsWhiteSpace(t[i]) && t[i] != '{' && t[i] != '}' && t[i] != '"') sb.Append(t[i++]);
            return sb.ToString();
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Fbt.Vfx
{
    /// <summary>
    /// Records which .vpcf fields the port reads, so the importer can list fields that are set in
    /// the data but never read: every one is either ported or marked with <see cref="Kv.Ignore"/>.
    /// </summary>
    public static class KvAudit
    {
        public static bool Enabled;
        static readonly ConditionalWeakTable<Dictionary<string, object>, HashSet<string>> reads =
            new ConditionalWeakTable<Dictionary<string, object>, HashSet<string>>();

        internal static void Mark(Dictionary<string, object> data, string key)
        {
            if (Enabled && data != null) reads.GetOrCreateValue(data).Add(key);
        }

        /// <summary>A deliberately unused field: read, and its contents are not audited.</summary>
        internal static void MarkIgnored(Dictionary<string, object> data, string key)
        {
            if (Enabled && data != null) { reads.GetOrCreateValue(data).Add(key); ignored.GetOrCreateValue(data).Add(key); }
        }

        static readonly ConditionalWeakTable<Dictionary<string, object>, HashSet<string>> ignored =
            new ConditionalWeakTable<Dictionary<string, object>, HashSet<string>>();

        static bool Touched(Dictionary<string, object> d) => reads.TryGetValue(d, out var s) && s.Count > 0;

        /// <summary>
        /// Paths ("m_TextureControls.m_bClampUVs") of fields under <paramref name="node"/> that were
        /// never read. Input blocks (with m_nType) read only what their type needs and are skipped;
        /// a nested object nobody opened is reported once by its own key.
        /// </summary>
        public static IEnumerable<string> Unread(Dictionary<string, object> node, string prefix = "", ICollection<string> skip = null)
        {
            reads.TryGetValue(node, out var read);
            ignored.TryGetValue(node, out var ignoredKeys);
            foreach (var kv in node)
            {
                if (kv.Key == "_class" || kv.Key == "m_Notes" || (skip != null && skip.Contains(kv.Key))) continue;
                bool wasRead = read != null && read.Contains(kv.Key);
                if (!wasRead) { yield return prefix + kv.Key; continue; }
                if (ignoredKeys != null && ignoredKeys.Contains(kv.Key)) continue;
                foreach (var child in Children(kv.Value))
                {
                    if (child.ContainsKey("m_nType")) continue;
                    if (!Touched(child)) { yield return prefix + kv.Key + ".*"; continue; }
                    foreach (var u in Unread(child, prefix + kv.Key + ".")) yield return u;
                }
            }
        }

        static IEnumerable<Dictionary<string, object>> Children(object value)
        {
            if (value is Dictionary<string, object> d) yield return d;
            else if (value is List<object> l)
                foreach (var o in l.OfType<Dictionary<string, object>>()) yield return o;
        }
    }
}

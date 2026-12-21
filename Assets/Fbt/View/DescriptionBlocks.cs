using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    /// <summary>
    /// Unified 3-part description builder and UI Toolkit renderer for abilities, items, and talents:
    /// 1. Concise summary paragraph (what the button does right now)
    /// 2. Recessed key-value stats card (color-coded damage, stun, range, timings)
    /// 3. Optional stance/condition notes and color-accented talent callout cards
    /// Plain strings without the structured header fall back to a regular Label unchanged.
    /// </summary>
    internal static class DescriptionBlocks
    {
        const string Header = "@@STRUCT";
        const char Sep = '\u001E';
        const char BulletSep = '\u001D';
        const char InlineNewline = '\u001F';

        static Texture2D LoadIcon(string path) => HudAssets.LoadTexture(path);

        public const string ColorValue = "#F6F9FF";
        public const string ColorMuted = "#95A2B8";
        public const string ColorMagical = "#7EC8FF";
        public const string ColorPure = "#FFD86E";
        public const string ColorControl = "#F5B971";
        public const string ColorGuard = "#7DE2B8";
        public const string ColorAccent = "#FFE08A";

        public static bool IsStructured(string text) =>
            !string.IsNullOrEmpty(text) && text.StartsWith(Header, StringComparison.Ordinal);

        public static Builder Create() => new Builder();

        public static string Val(string text) => $"<b><color={ColorValue}>{text}</color></b>";
        public static string Ctrl(string text) => $"<b><color={ColorControl}>{text}</color></b>";
        public static string Guard(string text) => $"<b><color={ColorGuard}>{text}</color></b>";
        public static string Accent(string text) => $"<b><color={ColorAccent}>{text}</color></b>";
        public static string Muted(string text) => $"<color={ColorMuted}>{text}</color>";

        public static string Num(float value, string fmt = "0.##") =>
            value.ToString(fmt, CultureInfo.InvariantCulture);

        public static string Sec(float seconds, string fmt = "0.##") =>
            seconds.ToString(fmt, CultureInfo.InvariantCulture) + "\u00A0с";

        public static string Damage(float computed, string formula, bool isPure)
        {
            string color = isPure ? ColorPure : ColorMagical;
            string kind = isPure ? "чист." : "маг.";
            if (computed > 0.5f)
            {
                string num = Mathf.RoundToInt(computed).ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');
                return string.IsNullOrEmpty(formula)
                    ? $"<b><color={color}>{num}</color></b> <color={ColorMuted}>({kind})</color>"
                    : $"<b><color={color}>{num}</color></b> <color={ColorMuted}>({formula} · {kind})</color>";
            }
            return $"<b><color={color}>{formula}</color></b> <color={ColorMuted}>({kind})</color>";
        }

        public static string DamageRange(float minComputed, float maxComputed, string formula, bool isPure)
        {
            string color = isPure ? ColorPure : ColorMagical;
            string kind = isPure ? "чист." : "маг.";
            if (maxComputed > 0.5f)
            {
                string minStr = Mathf.RoundToInt(minComputed).ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');
                string maxStr = Mathf.RoundToInt(maxComputed).ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');
                return $"<b><color={color}>{minStr}–{maxStr}</color></b> <color={ColorMuted}>({formula} · {kind})</color>";
            }
            return $"<b><color={color}>{formula}</color></b> <color={ColorMuted}>({kind})</color>";
        }

        public static string AppendHint(string existing, string hint)
        {
            if (string.IsNullOrEmpty(hint)) return existing ?? "";
            if (IsStructured(existing))
                return existing + "\nH" + Sep + EncodeInline(hint);
            return string.IsNullOrEmpty(existing) ? hint : $"{existing}\n{hint}";
        }

        static string EncodeInline(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (text.IndexOf('\n') < 0 && text.IndexOf('\r') < 0) return text;
            return text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\n', InlineNewline);
        }

        static string DecodeInline(string text) =>
            !string.IsNullOrEmpty(text) && text.IndexOf(InlineNewline) >= 0
                ? text.Replace(InlineNewline, '\n')
                : text;

        public static VisualElement Build(string text, bool compact = false)
        {
            var root = new VisualElement { pickingMode = PickingMode.Ignore };
            Populate(root, text, compact);
            return root;
        }

        public static VisualElement EnsureStructuredHost(VisualElement container, string name = "tooltip-structured-body")
        {
            if (container == null) return null;
            var host = container.Q(name);
            if (host == null)
            {
                host = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
                host.style.display = DisplayStyle.None;
                container.Add(host);
            }
            return host;
        }

        public static void PopulateHost(VisualElement structuredHost, Label plainBody, string text, bool compact = false)
        {
            text ??= "";
            if (structuredHost != null && IsStructured(text))
            {
                if (plainBody != null && plainBody.style.display != DisplayStyle.None)
                    plainBody.style.display = DisplayStyle.None;
                if (structuredHost.style.display != DisplayStyle.Flex)
                    structuredHost.style.display = DisplayStyle.Flex;
                if (!string.Equals(structuredHost.userData as string, text, StringComparison.Ordinal))
                {
                    structuredHost.userData = text;
                    Populate(structuredHost, text, compact);
                }
            }
            else
            {
                if (structuredHost != null && structuredHost.style.display != DisplayStyle.None)
                    structuredHost.style.display = DisplayStyle.None;
                if (plainBody != null)
                {
                    if (plainBody.style.display != DisplayStyle.Flex)
                        plainBody.style.display = DisplayStyle.Flex;
                    if (plainBody.text != text)
                        plainBody.text = text;
                }
            }
        }

        public static void Populate(VisualElement root, string text, bool compact = false)
        {
            root.Clear();
            root.AddToClassList("desc-root");
            root.EnableInClassList("compact", compact);
            root.pickingMode = PickingMode.Ignore;

            if (string.IsNullOrEmpty(text)) return;
            if (!IsStructured(text))
            {
                var fallback = CreateRichLabel(text, compact ? "kit-card-desc" : "tooltip-body");
                root.Add(fallback);
                return;
            }

            VisualElement currentStats = null;
            VisualElement lastStatRow = null;
            VisualElement currentIcons = null;

            void FlushStats()
            {
                if (lastStatRow != null) lastStatRow.AddToClassList("last");
                currentStats = null;
                lastStatRow = null;
            }

            void FlushIcons()
            {
                currentIcons = null;
            }

            int pos = Header.Length;
            while (pos < text.Length && (text[pos] == '\r' || text[pos] == '\n')) pos++;

            while (pos < text.Length)
            {
                int nl = text.IndexOf('\n', pos);
                int end = nl >= 0 ? nl : text.Length;
                int trimEnd = end;
                if (trimEnd > pos && text[trimEnd - 1] == '\r') trimEnd--;
                string line = text.Substring(pos, trimEnd - pos);
                pos = nl >= 0 ? nl + 1 : text.Length;
                if (line.Length < 2) continue;

                char kind = line[0];
                if (line[1] != Sep) continue;

                if (kind == 'I')
                {
                    FlushStats();
                    int sep2 = line.IndexOf(Sep, 2);
                    if (sep2 < 0) continue;
                    int sep3 = line.IndexOf(Sep, sep2 + 1);
                    string key = line.Substring(2, sep2 - 2);
                    string iconPath = sep3 >= 0 ? line.Substring(sep2 + 1, sep3 - sep2 - 1) : line.Substring(sep2 + 1);
                    string name = sep3 >= 0 ? line.Substring(sep3 + 1) : "";

                    if (currentIcons == null)
                    {
                        currentIcons = new VisualElement { pickingMode = PickingMode.Ignore };
                        currentIcons.AddToClassList("desc-icons-row");
                        root.Add(currentIcons);
                    }
                    currentIcons.Add(CreateIconChip(key, iconPath, name));
                }
                else if (kind == 'P')
                {
                    FlushStats();
                    FlushIcons();
                    root.Add(CreateRichLabel(line.Substring(2), "desc-summary"));
                }
                else if (kind == 'S')
                {
                    FlushIcons();
                    int sep2 = line.IndexOf(Sep, 2);
                    if (sep2 < 0) continue;
                    string label = line.Substring(2, sep2 - 2);
                    string value = line.Substring(sep2 + 1);

                    if (currentStats == null)
                    {
                        currentStats = new VisualElement { pickingMode = PickingMode.Ignore };
                        currentStats.AddToClassList("desc-stats");
                        root.Add(currentStats);
                    }
                    var row = new VisualElement { pickingMode = PickingMode.Ignore };
                    row.AddToClassList("desc-stat-row");
                    row.Add(CreateRichLabel(label, "desc-stat-label"));
                    row.Add(CreateRichLabel(value, "desc-stat-val"));
                    currentStats.Add(row);
                    lastStatRow = row;
                }
                else if (kind == 'N')
                {
                    FlushStats();
                    FlushIcons();
                    root.Add(CreateRichLabel(line.Substring(2), "desc-note"));
                }
                else if (kind == 'H')
                {
                    FlushStats();
                    FlushIcons();
                    root.Add(CreateRichLabel(line.Substring(2), "desc-hint"));
                }
                else if (kind == 'T')
                {
                    FlushStats();
                    FlushIcons();
                    int sep2 = line.IndexOf(Sep, 2);
                    if (sep2 < 0) continue;
                    int sep3 = line.IndexOf(Sep, sep2 + 1);
                    if (sep3 < 0) continue;
                    int sep4 = line.IndexOf(Sep, sep3 + 1);
                    string tier = line.Substring(2, sep2 - 2);
                    string title = line.Substring(sep2 + 1, sep3 - sep2 - 1);
                    string body = sep4 >= 0 ? line.Substring(sep3 + 1, sep4 - sep3 - 1) : line.Substring(sep3 + 1);
                    string iconPath = sep4 >= 0 ? line.Substring(sep4 + 1) : null;

                    var box = new VisualElement { pickingMode = PickingMode.Ignore };
                    box.AddToClassList("desc-callout");
                    box.AddToClassList("tier-" + tier);

                    void AppendCalloutBody(VisualElement parent, string bodyText)
                    {
                        if (bodyText.IndexOf(BulletSep) < 0)
                        {
                            parent.Add(CreateRichLabel(bodyText, "desc-callout-body"));
                            return;
                        }
                        var parts = bodyText.Split(BulletSep);
                        for (int p = 0; p < parts.Length; p++)
                        {
                            if (string.IsNullOrEmpty(parts[p])) continue;
                            var lbl = CreateRichLabel($"<color={ColorMuted}>•</color> {parts[p]}", "desc-callout-point");
                            if (p == parts.Length - 1) lbl.AddToClassList("last");
                            parent.Add(lbl);
                        }
                    }

                    Texture2D tex = LoadIcon(iconPath);
                    if (tex != null)
                    {
                        var row = new VisualElement { pickingMode = PickingMode.Ignore };
                        row.AddToClassList("desc-callout-row");
                        var iconEl = new VisualElement { pickingMode = PickingMode.Ignore };
                        iconEl.AddToClassList("desc-callout-icon");
                        iconEl.style.backgroundImage = new StyleBackground(tex);
                        var contentCol = new VisualElement { pickingMode = PickingMode.Ignore };
                        contentCol.AddToClassList("desc-callout-content");
                        if (!string.IsNullOrEmpty(title))
                            contentCol.Add(CreateRichLabel(title, "desc-callout-title"));
                        AppendCalloutBody(contentCol, body);
                        row.Add(iconEl);
                        row.Add(contentCol);
                        box.Add(row);
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(title))
                            box.Add(CreateRichLabel(title, "desc-callout-title"));
                        AppendCalloutBody(box, body);
                    }
                    root.Add(box);
                }
            }

            FlushStats();
            FlushIcons();
            if (root.childCount > 0)
                root[root.childCount - 1].AddToClassList("last-block");
        }

        static VisualElement CreateIconChip(string key, string iconPath, string name)
        {
            var chip = new VisualElement { pickingMode = PickingMode.Ignore };
            chip.AddToClassList("desc-icon-chip");

            var img = new VisualElement { pickingMode = PickingMode.Ignore };
            img.AddToClassList("desc-icon-img");
            var tex = LoadIcon(iconPath);
            if (tex != null)
                img.style.backgroundImage = new StyleBackground(tex);

            if (!string.IsNullOrEmpty(key))
            {
                var keyLbl = new Label(key) { pickingMode = PickingMode.Ignore };
                keyLbl.AddToClassList("desc-icon-key");
                img.Add(keyLbl);
            }
            chip.Add(img);

            if (!string.IsNullOrEmpty(name))
                chip.Add(CreateRichLabel(name, "desc-icon-name"));

            return chip;
        }

        static Label CreateRichLabel(string text, string className)
        {
            var lbl = new Label(DecodeInline(text))
            {
                pickingMode = PickingMode.Ignore,
                enableRichText = true,
            };
            lbl.AddToClassList(className);
            return lbl;
        }

        public sealed class Builder
        {
            readonly StringBuilder sb = new StringBuilder(320);

            public Builder()
            {
                sb.Append(Header);
            }

            public Builder AbilityIcon(string key, string iconPath, string name = "")
            {
                sb.Append('\n').Append('I').Append(Sep).Append(EncodeInline(key)).Append(Sep).Append(EncodeInline(iconPath));
                if (!string.IsNullOrEmpty(name))
                    sb.Append(Sep).Append(EncodeInline(name));
                return this;
            }

            public Builder Summary(string text)
            {
                sb.Append('\n').Append('P').Append(Sep).Append(EncodeInline(text));
                return this;
            }

            public Builder Stat(string label, string value)
            {
                sb.Append('\n').Append('S').Append(Sep).Append(EncodeInline(label)).Append(Sep).Append(EncodeInline(value));
                return this;
            }

            public Builder Note(string text)
            {
                sb.Append('\n').Append('N').Append(Sep).Append(EncodeInline(text));
                return this;
            }

            public Builder Talent(string tier, string title, string body, string iconPath = null)
            {
                sb.Append('\n').Append('T').Append(Sep).Append(EncodeInline(tier)).Append(Sep).Append(EncodeInline(title)).Append(Sep).Append(EncodeInline(body));
                if (!string.IsNullOrEmpty(iconPath))
                    sb.Append(Sep).Append(EncodeInline(iconPath));
                return this;
            }

            public Builder TalentPoints(string tier, string title, string iconPath, params string[] points)
            {
                sb.Append('\n').Append('T').Append(Sep).Append(EncodeInline(tier)).Append(Sep).Append(EncodeInline(title)).Append(Sep);
                if (points != null)
                {
                    for (int i = 0; i < points.Length; i++)
                    {
                        if (i > 0) sb.Append(BulletSep);
                        sb.Append(EncodeInline(points[i]));
                    }
                }
                if (!string.IsNullOrEmpty(iconPath))
                    sb.Append(Sep).Append(EncodeInline(iconPath));
                return this;
            }

            public Builder Recast(string title, string body, string iconPath = null) => Talent("recast", title, body, iconPath);

            public Builder RecastPoints(string title, string iconPath, params string[] points) => TalentPoints("recast", title, iconPath, points);

            public Builder Section(string title, string iconPath, params string[] points) => TalentPoints("white", title, iconPath, points);

            public override string ToString() => sb.ToString();
        }
    }
}

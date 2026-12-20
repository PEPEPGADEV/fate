using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    public enum CombatCalloutKind : byte
    {
        Block,
        Parry,
        Pierce,
        Clash,
        TremorBurst,
        Evade,
        Graze,
        Read,
        CounterHit,
        Overheat,
        Crit,
        WardDestroyed,
        Headshot,
        Incision,
    }

    public readonly struct CombatCallout
    {
        public readonly int UnitId;
        public readonly Vector3 WorldPosition;
        public readonly CombatCalloutKind Kind;

        public CombatCallout(int unitId, Vector3 worldPosition, CombatCalloutKind kind)
        {
            UnitId = unitId;
            WorldPosition = worldPosition;
            Kind = kind;
        }
    }

    /// <summary>Text and style class of every combat callout popup.</summary>
    static class CombatCalloutText
    {
        public static void Apply(Label label, CombatCalloutKind kind)
        {
            var (text, style) = kind switch
            {
                CombatCalloutKind.Parry => ("ПАРИРОВАНИЕ!", "pop-parry"),
                CombatCalloutKind.Block => ("БЛОК", "pop-block"),
                CombatCalloutKind.Pierce => ("ПРОБИТИЕ!", "pop-pierce"),
                CombatCalloutKind.TremorBurst => ("TREMOR BURST!", "pop-tremor"),
                CombatCalloutKind.Evade => ("УКЛОНЕНИЕ", "pop-parry"),
                CombatCalloutKind.Graze => ("ВСКОЛЬЗЬ", "pop-block"),
                CombatCalloutKind.Read => ("ПРОЧИТАНО!", "pop-parry"),
                CombatCalloutKind.CounterHit => ("ВСТРЕЧНЫЙ УДАР!", "pop-clash"),
                CombatCalloutKind.Overheat => ("ПЕРЕГРЕВ!", "pop-pierce"),
                CombatCalloutKind.Crit => ("КРИТ!", "pop-heavy"),
                CombatCalloutKind.WardDestroyed => ("!", "pop-ward-alert"),
                CombatCalloutKind.Incision => ("ВСКРЫТИЕ!", "pop-heavy"),
                CombatCalloutKind.Headshot => ("ХЕДШОТ!", "pop-headshot"),
                _ => ("КЛЭШ!", "pop-clash"),
            };
            label.text = text;
            label.AddToClassList(style);
        }
    }
}

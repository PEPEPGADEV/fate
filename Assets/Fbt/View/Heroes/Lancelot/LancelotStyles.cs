using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>What a thing does to a body; the blow is drawn by it.</summary>
    enum LancelotBlow { Cut, Pierce, Crush, Fist }

    /// <summary>
    /// How the thing in Lancelot's hands sounds and strikes. A stolen weapon or shape keeps the sounds of its owner, a street prop
    /// has the sounds of its material.
    /// </summary>
    // shortcut: the project has no blows of wood, rubber or plastic, so trees, benches, crates, tires and cones use the nearest dull ones.
    static class LancelotStyles
    {
        internal sealed class Style
        {
            public LancelotBlow Blow;
            /// <summary>Light swings, the one strong blow of Q and R, and what is heard on a body.</summary>
            public string[] Swings, Strong, Hits;
            /// <summary>Sounds of the owner's own move, played by the move itself.</summary>
            public string[] Signature = System.Array.Empty<string>();
            public float SwingVolume = 0.85f, HitVolume = 0.9f;
        }

        const string Own = "Lancelot/Sfx/", Bat = "MetalBat/Sfx/mb_sfx_", Limbus = "Valencina/Sfx/thumbfather_", Capo = "LeiHeng/Sfx/eomcapo_",
            Knives = "Billy/Knives/", Metal = "Kira/Sfx/S_";

        /// <summary>Sounds of the moves stolen with a blade, from the same owners.</summary>
        public const string ShadowRun = "Ikki/YH-D", ShadowOut = "Ikki/YH-D2", Vanish = "Okada/okada_blink", WebLeap = "TohnoShiki/nanaya_jump", WebCuts = "TohnoShiki/YY-W",
            Beat = Limbus + "1_1-1", BeatHit = Limbus + "3_1-1", HarpoonPlant = "Vespa/vespa_r_hit", HarpoonFly = "Vespa/vespa_e2_dash", WireYank = "Vespa/vespa_r_recall", Ricochet = "Billy/billy_ricochet";
        public static readonly string[] Shots = { "Billy/billy_shot_1", "Billy/billy_shot_2", "Billy/billy_shot_3", "Billy/billy_shot_4" };

        static readonly string[] OwnSwings = { Own + "swing_1", Own + "swing_2", Own + "swing_3" }, OwnHeavySwing = { Own + "swing_heavy_1" };
        static readonly string[] VespaSlashes = { "Vespa/vespa_slash_1", "Vespa/vespa_slash_2", "Vespa/vespa_slash_3", "Vespa/vespa_slash_4" };

        /// <summary>His own black sword, for heroes without a listed weapon.</summary>
        public static readonly Style Sword = new Style
        {
            Blow = LancelotBlow.Cut, Swings = new[] { Own + "swing_ring_1", Own + "swing_ring_2", Own + "swing_ring_3" }, Strong = new[] { Own + "thrust_1" },
            Hits = new[] { Own + "flesh_1", Own + "flesh_2", Own + "flesh_3" },
        };

        public static readonly Style Fists = new Style
        {
            Blow = LancelotBlow.Fist, Swings = OwnSwings, Strong = OwnSwings, Hits = new[] { Own + "heavy_hit_1", Own + "heavy_hit_2" },
        };

        static readonly Style Knife = new Style
        {
            Blow = LancelotBlow.Cut, Swings = new[] { "TohnoShiki/214-KJ", "TohnoShiki/QY-F" }, Strong = new[] { "TohnoShiki/4D-Q" },
            Hits = new[] { "TohnoShiki/YY-W2", "TohnoShiki/QY-W2" }, Signature = new[] { WebLeap, WebCuts },
        };

        // By the name of the model, like LancelotTrophies and LancelotDouble.
        static readonly Dictionary<string, Style> owners = new Dictionary<string, Style>
        {
            ["htyh2222"] = new Style { Blow = LancelotBlow.Cut, Swings = new[] { "Ikki/YH-Q", "Ikki/YH-E" }, Strong = new[] { "Ikki/YH-R-Q" }, Hits = new[] { "Ikki/YH-hit" }, Signature = new[] { ShadowRun, ShadowOut } },
            ["HeroGmZenitsu"] = new Style
            {
                Blow = LancelotBlow.Cut, Swings = new[] { "Zenitsu/zenitsu_q", "Zenitsu/zenitsu_R" }, Strong = new[] { "Zenitsu/zenitsu_q2" }, Hits = new[] { "Zenitsu/zenitsu_e_hit", "Ikki/YH-hit" },
            },
            ["okada"] = new Style
            {
                Blow = LancelotBlow.Cut, Swings = new[] { "Okada/okada_dash_slash_1", "Okada/okada_dash_slash_2", "Okada/okada_e_slash" }, Strong = new[] { "Okada/okada_pierce" },
                Hits = new[] { "Okada/okada_dash_slash_enemy" }, Signature = new[] { Vanish },
            },
            ["toono_shiki2"] = Knife,
            ["tohno_saju"] = Knife,
            ["valencina"] = new Style
            {
                Blow = LancelotBlow.Cut, Swings = new[] { Limbus + "1_1-2", Limbus + "1_2" }, Strong = new[] { Limbus + "2_3" }, Hits = new[] { Limbus + "3_2-2" }, SwingVolume = 0.7f, HitVolume = 0.6f,
                Signature = new[] { Beat, BeatHit },
            },
            ["lei_heng"] = new Style
            {
                Blow = LancelotBlow.Cut, Swings = new[] { Capo + "1_1-2", Capo + "1_2" }, Strong = new[] { Capo + "3_1-2" }, Hits = new[] { Capo + "2_1-1" }, SwingVolume = 0.75f, HitVolume = 0.7f,
            },
            ["vespa"] = new Style { Blow = LancelotBlow.Pierce, Swings = VespaSlashes, Strong = new[] { "Vespa/vespa_pierce_1_1" }, Hits = new[] { "Vespa/vespa_pierce_2", "Vespa/vespa_flurry_hit" }, Signature = new[] { HarpoonPlant, HarpoonFly } },
            ["hei"] = new Style
            {
                Blow = LancelotBlow.Pierce, Swings = VespaSlashes, Strong = new[] { "Vespa/vespa_pierce_1_1" }, Hits = new[] { "Vespa/vespa_flurry_hit", Knives + "knife_hit_light1", Knives + "knife_hit_light2" }, Signature = new[] { WireYank },
            },
            ["metal_bat"] = new Style { Blow = LancelotBlow.Crush, Swings = new[] { Bat + "swing_whip", Bat + "swing_light" }, Strong = new[] { Bat + "swing_homerun" }, Hits = new[] { Bat + "hit_thwack", Bat + "hit_heavy" } },
            // Only the stolen shot fires; with everything else he strikes with the gun itself.
            ["Billy_model"] = new Style { Blow = LancelotBlow.Crush, Swings = new[] { Knives + "knife_heavy_swing" }, Strong = new[] { Knives + "push_heavy" }, Hits = new[] { "Billy/billy_impact" }, Signature = new[] { Shots[0], Shots[1], Shots[2], Shots[3], Ricochet } },

            ["li_shuwen"] = new Style { Blow = LancelotBlow.Fist, Swings = OwnSwings, Strong = new[] { "LiShuwen/K-UW-DHB" }, Hits = new[] { "LiShuwen/K-UW-FHit", "LiShuwen/K-UW-HitDuang" } },
            ["ricardo"] = new Style
            {
                Blow = LancelotBlow.Fist, Swings = new[] { "Ricardo/Sfx/ricardo_3_1-1" }, Strong = new[] { "Ricardo/Sfx/ricardo_3_1-1" },
                Hits = new[] { "Ricardo/Sfx/ricardo_1_1", "Ricardo/Sfx/ricardo_1_2", "Ricardo/Sfx/ricardo_2_1" },
            },
            ["bruno"] = JoJo("Bruno", "Bruno/Sfx/S_5bct_zipper1", "Bruno/Sfx/S_5bct_zipper3", Metal + "gim_thunder_hit"),
            ["rohan"] = JoJo("Rohan", "Rohan/Sfx/S_page_rip"),
            ["kira"] = JoJo("Kira", Metal + "flash1", Metal + "kira", Metal + "fireHit", Metal + "fire2"),
        };

        static Style JoJo(string hero, params string[] signature) => new Style
        {
            Signature = signature,
            Blow = LancelotBlow.Fist, Swings = new[] { $"{hero}/Sfx/S_std_swing02", $"{hero}/Sfx/S_std_swing04" }, Strong = new[] { $"{hero}/Sfx/S_std_swing05" },
            Hits = new[] { $"{hero}/Sfx/S_hit_std_M", $"{hero}/Sfx/S_hit_std_L" },
        };

        static readonly Style Machine = Prop(OwnHeavySwing, Bat + "wall_crash", Bat + "prop_shatter"), Pole = Prop(OwnHeavySwing, Own + "club_hit_1", Bat + "bat_pang"),
            Tin = Prop(OwnSwings, Metal + "metalfall_L", Metal + "metalfall_S"), Iron = Prop(OwnHeavySwing, Metal + "steelball_hit_S", Own + "club_hit_1"),
            Plate = Prop(OwnSwings, Bat + "grand_bell", Metal + "steelball_hit_L"), Wood = Prop(OwnHeavySwing, Bat + "prop_clack", Bat + "slam_crash"),
            Soft = Prop(OwnSwings, Bat + "hit_heavy");

        static Style Prop(string[] swings, params string[] hits) => new Style { Blow = LancelotBlow.Crush, Swings = swings, Strong = swings, Hits = hits };

        public static Style Of(GameObject owner) => owner != null && owners.TryGetValue(owner.name, out var style) ? style : Sword;

        public static Style Of(in LancelotProp prop) => prop.IsNone ? Pole : prop.Kind switch
        {
            MapPropKind.VendingMachine => Machine,
            MapPropKind.TrashBin => Tin,
            MapPropKind.Hydrant => Iron,
            MapPropKind.Manhole => Plate,
            MapPropKind.Tree or MapPropKind.Bench or MapPropKind.Crate => Wood,
            MapPropKind.Tire or MapPropKind.Cone => Soft,
            _ => Pole,
        };

        /// <summary>The clips of another hero are not in memory by themselves; load them while the thing is still on its way to the hand.</summary>
        public static void Prewarm(Style style)
        {
            foreach (var pool in new[] { style.Swings, style.Strong, style.Hits, style.Signature })
                foreach (var name in pool)
                {
                    var clip = UnitViews.LoadClip(name);
                    if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                }
        }
    }
}

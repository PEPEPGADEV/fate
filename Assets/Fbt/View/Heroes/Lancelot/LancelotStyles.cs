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

        // Many clips of the older heroes carry a spoken line together with the blow (Ikki YH-D, YH-D2, YH-E, Zenitsu q, q2, R, e_hit, Tohno Shiki
        // YY-W, QY-F). A stolen weapon has no voice of its owner, so these are never used here.
        /// <summary>Sounds of the moves stolen with a blade.</summary>
        public const string ShadowRun = Own + "shadow_run_1", ShadowOut = Own + "shadow_out_1", Vanish = "Okada/okada_blink", WebLeap = "TohnoShiki/nanaya_jump", WebCuts = Own + "web_cuts_1",
            Beat = Limbus + "1_1-1", BeatHit = Limbus + "3_1-1", HarpoonPlant = "Vespa/vespa_r_hit", HarpoonFly = "Vespa/vespa_e2_dash", WireYank = "Vespa/vespa_r_recall", Ricochet = "Billy/billy_ricochet";
        public static readonly string[] Shots = { "Billy/billy_shot_1", "Billy/billy_shot_2", "Billy/billy_shot_3", "Billy/billy_shot_4" };

        /// <summary>One-shots of Madness and of the body thrown into the ground.</summary>
        public const string MadRise = Own + "mad_rise_1", MadBurst = Own + "mad_burst_1", MadBreak = Own + "mad_break_1", MadYank = Own + "mad_yank_1", MadCharge = Own + "mad_charge_1", MadOverload = Own + "mad_overload_1",
            GroundSlam = Own + "ground_slam_1";
        public static readonly string[] MadDashes = { Own + "mad_dash_1", Own + "mad_dash_2" };

        static readonly string[] OwnSwings = { Own + "swing_1", Own + "swing_2", Own + "swing_3" }, OwnHeavySwing = { Own + "swing_heavy_1" };
        static readonly string[] VespaSlashes = { "Vespa/vespa_slash_1", "Vespa/vespa_slash_2", "Vespa/vespa_slash_3", "Vespa/vespa_slash_4" };

        /// <summary>His own black sword, for heroes without a listed weapon.</summary>
        public static readonly Style Sword = new Style
        {
            Blow = LancelotBlow.Cut, Swings = new[] { Own + "swing_ring_1", Own + "swing_ring_2", Own + "swing_ring_3" }, Strong = new[] { Own + "thrust_1" },
            Hits = new[] { Own + "flesh_1", Own + "flesh_2", Own + "flesh_3" },
        };

        /// <summary>The real Arondight in Madness: lower, longer and heavier than any stolen blade.</summary>
        public static readonly Style Arondight = new Style
        {
            Blow = LancelotBlow.Cut, Swings = new[] { Own + "mad_slash_1", Own + "mad_slash_2", Own + "mad_slash_3" }, Strong = new[] { Own + "mad_heavy_1", Own + "mad_heavy_2" },
            Hits = new[] { Own + "mad_hit_1", Own + "mad_hit_2" }, SwingVolume = 1f, HitVolume = 1f,
            Signature = new[] { MadRise, MadBurst, MadDashes[0], MadDashes[1], MadBreak, MadYank, MadCharge, MadOverload },
        };

        /// <summary>T. The rifle in close fight is a club of iron; everything it fires is played by its cues.</summary>
        public const string GunDraw = Own + "gun_draw_1", GatlingSpin = Own + "gatling_spin_1", GatlingStop = Own + "gatling_stop_1", FogPart = Own + "fog_part_1", FogBurst = Own + "fog_burst_1", RifleBlast = Own + "rifle_blast_1";
        public static readonly string[] AutoShots = { Own + "auto_shot_1", Own + "auto_shot_2", Own + "auto_shot_3", Own + "auto_shot_4" }, RifleShots = { Own + "rifle_shot_1", Own + "rifle_shot_2" },
            GatlingFire = { Own + "gatling_fire_1", Own + "gatling_fire_2", Own + "gatling_fire_3", Own + "gatling_fire_4" }, Bullets = { Own + "bullet_hit_1", Own + "bullet_hit_2", Own + "bullet_hit_3" };
        public static readonly Style Gun = new Style
        {
            Blow = LancelotBlow.Crush, Swings = OwnHeavySwing, Strong = OwnHeavySwing, Hits = new[] { Own + "heavy_hit_1", Own + "heavy_hit_2" },
            Signature = new[] { AutoShots[0], AutoShots[1], AutoShots[2], AutoShots[3], RifleShots[0], RifleShots[1], GatlingFire[0], GatlingFire[1], GatlingFire[2], GatlingFire[3], Bullets[0], Bullets[1], Bullets[2], GatlingSpin, GatlingStop, RifleBlast },
        };

        public static readonly Style Fists = new Style
        {
            Blow = LancelotBlow.Fist, Swings = OwnSwings, Strong = OwnSwings, Hits = new[] { Own + "heavy_hit_1", Own + "heavy_hit_2" },
        };

        static readonly Style Knife = new Style
        {
            Blow = LancelotBlow.Cut, Swings = new[] { "TohnoShiki/214-KJ", Own + "swing_ring_3" }, Strong = new[] { "TohnoShiki/4D-Q" },
            Hits = new[] { "TohnoShiki/YY-W2", "TohnoShiki/QY-W2" }, Signature = new[] { WebLeap, WebCuts },
        };

        // By the name of the model, like LancelotTrophies and LancelotDouble.
        static readonly Dictionary<string, Style> owners = new Dictionary<string, Style>
        {
            ["htyh2222"] = new Style { Blow = LancelotBlow.Cut, Swings = new[] { "Ikki/YH-Q", "Ikki/YH-R-W" }, Strong = new[] { "Ikki/YH-R-Q" }, Hits = new[] { "Ikki/YH-hit" }, Signature = new[] { ShadowRun, ShadowOut } },
            ["HeroGmZenitsu"] = new Style
            {
                Blow = LancelotBlow.Cut, Swings = new[] { "Zenitsu/zenitsu_d_clear2", "Zenitsu/zenitsu_e_lift" }, Strong = new[] { "Zenitsu/harpystorm_transfer_01", "Zenitsu/harpystorm_transfer_03" }, Hits = new[] { "Ikki/YH-hit", Own + "flesh_1" },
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

        public static Style Of(GameObject owner)
        {
            if (owner == null) return Sword;
            if (owner == asked) return askedStyle; // asked every frame, and a name is a new string every time
            asked = owner;
            return askedStyle = owners.TryGetValue(owner.name, out var style) ? style : Sword;
        }

        static GameObject asked;
        static Style askedStyle;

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

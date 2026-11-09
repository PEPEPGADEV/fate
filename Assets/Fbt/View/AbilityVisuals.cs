using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// What an ability looks like, from its Lua: the cast clip and its rate (CustomCastVisual), how long
    /// the clip keeps playing after the cast (keep_on_complete tail), the effect on completion; for a
    /// dash, its clip (CustomModel:PlaySequence) and the effects of its hit and finish.
    /// </summary>
    public sealed class AbilityVisual
    {
        /// <summary>HUD: icon texture under Resources, slot name, and the tooltip text from the ability's own numbers.</summary>
        public string Icon;
        public string Title;
        public System.Func<Ability, string> Describe;

        public string Clip;
        public float Rate = 1f;
        /// <summary>Seconds (caster's clock) the clip keeps playing after the cast completes.</summary>
        public float Tail;
        /// <summary>
        /// After the tail (or the dash recovery) the clip plays on at this rate until the unit gets an
        /// order or the clip ends, as a WC3 animation runs until the next order; negative: it stops.
        /// </summary>
        public float PlayOutRate = -1f;
        /// <summary>Camera shake for the caster's own player at completion (WC3 CameraSetEQNoiseForPlayer magnitude, seconds).</summary>
        public float Shake, ShakeSeconds;
        public string Effect;
        /// <summary>The completion effect's CP0 follows the caster (PATTACH_ABSORIGIN_FOLLOW).</summary>
        public bool EffectFollows;
        /// <summary>The completion effect starts this many game units ahead of the caster.</summary>
        public float EffectAhead;
        /// <summary>Drawn on each projectile this ability launches (Lua particle_name: CP0/CP3 position, CP1 ahead, CP2 speed).</summary>
        public string ProjectileEffect;
        /// <summary>Sets the effect's control points beyond CP0 (position and facing).</summary>
        public System.Action<VfxPlayer.Effect, Unit> SetControlPoints;

        /// <summary>Clip from the dash start; frozen at DashFreezeAt seconds of the dash (negative: never).</summary>
        public string DashClip;
        public float DashRate = 1f;
        public float DashFreezeAt = -1f;
        /// <summary>After a dash that completed or hit: clip rate during the recovery lock, then PlayOutRate.</summary>
        public float RecoveryRate = 1f;
        public float RecoveryLock;
        /// <summary>Camera shake for the caster's own player when the dash completed or hit.</summary>
        public float FinishShake, FinishShakeSeconds;
        /// <summary>On the dash's hit, following the caster.</summary>
        public string HitEffect;
        /// <summary>When the dash completed or hit, at the caster.</summary>
        public string FinishEffect;
        public System.Action<VfxPlayer.Effect, Unit> SetFinishControlPoints;

        /// <summary>Used instead while the caster is under Ikki's Combat Boost (F).</summary>
        public AbilityVisual Boosted;
        /// <summary>Kept on the unit while its Combat Boost lasts, following it (null: none yet).</summary>
        public string BoostEffect;
        /// <summary>At the departure point of each Combat Boost blink, facing the blink (null: none yet).</summary>
        public string BlinkEffect;

        AbilityVisual With(System.Action<AbilityVisual> change)
        {
            var v = (AbilityVisual)MemberwiseClone();
            v.Boosted = null;
            change(v);
            return v;
        }

        const string Slash = "particles/main/heroes/ikki/ikki_q/ikki_slash.vpcf";

        // ikki_q.lua PlaySlashParticle: CP2 = (facing angle in degrees, 0, variant); W uses variant 0.1.
        static System.Action<VfxPlayer.Effect, Unit> SlashPoints(float variant) => (effect, caster) =>
        {
            float angle = Mathf.Atan2(caster.Facing.Y, caster.Facing.X) * Mathf.Rad2Deg;
            VfxPlayer.SetControlPointValue(effect, 2, new Vector3((angle % 360f + 360f) % 360f, 0f, variant));
        };

        // Staging from WC3 Trig_YH_Q: attack 2 at 1.25 from the cast, held through the 0.14 s pause, then
        // at rate 1 until an order (SetUnitTimeScale 1 at unpause); camera shake 10.5 for 0.3 s; ikki_slash.
        // shortcut: the Ikki.YH-Q sound is not played (no audio yet).
        static readonly AbilityVisual IkkiQ = new AbilityVisual
        {
            Icon = "Hud/ikki_q",
            Title = "Удар",
            Describe = a => a is Core.IkkiQ q
                ? $"Удар перед Икки на {q.HitRadius:0}: ловкость × {q.DamageMultiplier:0.##} урона, оглушение {q.StunDuration:0.##} с " +
                  $"и отталкивание. Направление — по взгляду героя."
                : null,
            Clip = "attack_2",
            Rate = 1.25f,
            Tail = Core.IkkiQ.PostCastLock,
            PlayOutRate = 1f,
            Shake = 10.5f,
            ShakeSeconds = 0.3f,
            Effect = Slash,
            SetControlPoints = SlashPoints(0f),
        };

        // Staging from WC3 Trig_YH_W: spell ready at 1.5 for the 0.40 s stance, spell two at 2 for the dash.
        // ikki_w.lua: spell_ready for the stance (no keep_on_complete: CustomCastVisual stops it when the cast
        // ends, so its duration's recovery part never plays); at the dash, ikki_w_maybe following
        // Ikki and spell_two, frozen after ANIMATION_FREEZE_DELAY 0.2 s of the dash; a dash that
        // completed or hit resumes it at 1.5 (WC3 Trig_YH_W_Duang) and plays it on until an order, with
        // ikki_slash and a camera shake of 8.5 for 0.3 s; a hit adds ikki_w_hit. Any other end drops the clip.
        // shortcut: the Ikki.ikki_W / Ikki.YH-Q sounds are not played.
        static readonly AbilityVisual IkkiW = new AbilityVisual
        {
            Icon = "Hud/ikki_w",
            Title = "Рывок",
            Describe = a => a is Core.IkkiW w
                ? $"Защитная стойка {w.CastTime:0.##} с, затем рывок на {w.DashDistance:0} вперёд: ловкость × {w.DamageMultiplier:0.##} " +
                  $"и оглушение {w.StunDuration:0.##} с. Парирование в стойке разворачивает рывок на атакующего, LVL +1."
                : null,
            Clip = "spell_ready",
            Rate = 1.5f,
            Effect = "particles/main/heroes/ikki/ikki_w/ikki_w_maybe.vpcf",
            EffectFollows = true,
            DashClip = "spell_two",
            DashRate = 2f,
            DashFreezeAt = 0.2f,
            RecoveryRate = 1.5f,
            RecoveryLock = Core.IkkiW.PostCastLock,
            PlayOutRate = 1.5f,
            FinishShake = 8.5f,
            FinishShakeSeconds = 0.3f,
            HitEffect = "particles/main/heroes/ikki/ikki_w/ikki_w_hit.vpcf",
            FinishEffect = Slash,
            SetFinishControlPoints = SlashPoints(0.1f),
        };

        // ikki_e.lua: no cast animation (ACT_DOTA_DISABLED, no CustomCastVisual); the marker draws ikki_e_main.
        // shortcut: WC3's ghost clone running the line and the Ikki.YH-E sound are not drawn or played.
        static readonly AbilityVisual IkkiE = new AbilityVisual
        {
            Icon = "Hud/ikki_e",
            Title = "Метка",
            Describe = a => a is Core.IkkiE e
                ? $"Метка летит к курсору на {e.ProjectileDistance + e.SlowSpeed * e.SlowDuration:0}, Икки невидим {e.InvisibilityDuration:0.##} с. " +
                  "Пока метка летит, нажмите E ещё раз, чтобы прыгнуть к ней и ударить."
                : null,
            ProjectileEffect = "particles/main/heroes/ikki/ikki_e/ikki_e_main.vpcf",
        };

        // Staging from WC3 Trig_YH_E2: animation at 1.5 from the landing, strike at 0.28 with a camera shake
        // of 8.5 for 0.4 s, pause to 0.40, the clip runs on (no time scale reset). Clip spell_four and the
        // ikki_e_hit burst from ikki_e.lua; the burst sits at the strike centre (Lua: the sword attachment).
        // shortcut: WC3's afterimage at the landing and the Ikki.YH-E2 / Ikki.YH-Q sounds are not drawn or played.
        static readonly AbilityVisual IkkiEE = new AbilityVisual
        {
            Icon = "Hud/ikki_e",
            Title = "Прыжок",
            Describe = a => a is Core.IkkiEE ee
                ? $"Икки появляется на метке и бьёт вокруг клинка на {ee.HitRadius:0}: ловкость × {ee.DamageMultiplier:0.##} " +
                  $"и оглушение {ee.StunDuration:0.##} с. Защита врага того же LVL блокирует удар."
                : null,
            Clip = "spell_four",
            Rate = 1.5f,
            Tail = Core.IkkiEE.PostCastLock,
            PlayOutRate = 1.5f,
            Shake = 8.5f,
            ShakeSeconds = 0.4f,
            Effect = "particles/main/heroes/ikki/ikki_e/ikki_e_hit.vpcf",
            EffectAhead = Core.IkkiEE.StrikeOffset,
        };

        // Staging from WC3 Trig_YH_F: paused 1.5 s in the stance (Dota clip spell_channel at 1), then a camera
        // noise of 30 for 0.7 s. Effects are the user's own Unity particles (DECISIONS.md): Effect at the
        // stance end, BoostEffect while the buff lasts, BlinkEffect per blink; none exist yet.
        // shortcut: WC3's end-of-buff 0.5 s pause and cripple are a mechanic the Dota copy dropped; not staged.
        static readonly AbilityVisual IkkiF = new AbilityVisual
        {
            Icon = "Hud/ikki_f",
            Title = "Шура",
            Describe = a => a is Core.IkkiF f
                ? $"Стойка {f.CastTime:0.##} с, затем на {f.Duration:0} с: +{f.BonusAgility:0} ловкости, скорость {f.MoveSpeed:0}, " +
                  $"LVL способностей +{f.LevelBonus}, быстрее Q, W и E. A + ЛКМ — блинк до {f.TeleportRange:0} к курсору " +
                  $"раз в {f.TeleportCooldown:0} с; попадание Q сразу перезаряжает блинк."
                : null,
            Clip = "spell_channel",
            Rate = 1f,
            Shake = 30f,
            ShakeSeconds = 0.7f,
        };

        // Combat Boost staging from WC3 (B00A branches): Q at 1.5 with a 0.12 s pause (Trig_YH_Q); W's dash
        // end resumes at 2 with a 0.06 s pause (Trig_YH_W_Duang); E2 at 1.75 (Trig_YH_E2).
        static AbilityVisual()
        {
            IkkiQ.Boosted = IkkiQ.With(v => { v.Rate = 1.5f; v.Tail = Core.IkkiQ.BoostedPostCastLock; });
            IkkiW.Boosted = IkkiW.With(v => { v.RecoveryRate = 2f; v.PlayOutRate = 2f; v.RecoveryLock = Core.IkkiW.BoostedPostCastLock; });
            IkkiEE.Boosted = IkkiEE.With(v => { v.Rate = 1.75f; v.PlayOutRate = 1.75f; });
        }

        /// <summary>DashManager:Parry's burst at the deflected dasher.</summary>
        public const string ParryEffect = "particles/main/vfx/parry/parry_ember.vpcf";

        public static AbilityVisual For(Ability ability, bool boosted = false)
        {
            var visual = ability switch
            {
                Core.IkkiQ _ => IkkiQ,
                Core.IkkiW _ => IkkiW,
                Core.IkkiE _ => IkkiE,
                Core.IkkiEE _ => IkkiEE,
                Core.IkkiF _ => IkkiF,
                _ => null,
            };
            return boosted && visual?.Boosted != null ? visual.Boosted : visual;
        }

        /// <summary>The look of the ability a slot casts now (E's slot shows the recast while the marker flies).</summary>
        public static AbilityVisual ForSlot(Simulation world, Unit unit, int index, out Ability shown)
        {
            shown = world.ActiveForm(unit, index);
            return For(shown);
        }

        /// <summary>The Combat Boost look of a unit (its F's visual), or null.</summary>
        public static AbilityVisual BoostOf(Unit unit)
        {
            foreach (var a in unit.Abilities) if (a is Core.IkkiF) return IkkiF;
            return null;
        }
    }

    /// <summary>A hero's HUD look by loadout: display name and portrait texture under Resources.</summary>
    public sealed class HeroVisual
    {
        public string Name;
        public string Portrait;

        static readonly HeroVisual Ikki = new HeroVisual { Name = "КУРОГАНЭ ИККИ", Portrait = "Hud/ikki_portrait" };
        static readonly HeroVisual Unknown = new HeroVisual { Name = "ГЕРОЙ" };

        public static HeroVisual For(string loadout) => loadout == Loadouts.Ikki ? Ikki : Unknown;
    }
}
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

        const string Slash = "particles/main/heroes/ikki/ikki_q/ikki_slash.vpcf";

        // ikki_q.lua PlaySlashParticle: CP2 = (facing angle in degrees, 0, variant); W uses variant 0.1.
        static System.Action<VfxPlayer.Effect, Unit> SlashPoints(float variant) => (effect, caster) =>
        {
            float angle = Mathf.Atan2(caster.Facing.Y, caster.Facing.X) * Mathf.Rad2Deg;
            VfxPlayer.SetControlPointValue(effect, 2, new Vector3((angle % 360f + 360f) % 360f, 0f, variant));
        };

        // Staging from WC3 Trig_YH_Q: attack 2 at 1.25 from the cast, held through the 0.14 s pause, then
        // at rate 1 until an order (SetUnitTimeScale 1 at unpause); camera shake 10.5 for 0.3 s; ikki_slash.
        // shortcut: Combat Boost's 1.5 rate and the Ikki.YH-Q sound are not played (no F, no audio yet).
        static readonly AbilityVisual IkkiQ = new AbilityVisual
        {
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
        // shortcut: Combat Boost rates (2, recovery 0.1 s) and the Ikki.ikki_W / Ikki.YH-Q sounds are not played.
        static readonly AbilityVisual IkkiW = new AbilityVisual
        {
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
            ProjectileEffect = "particles/main/heroes/ikki/ikki_e/ikki_e_main.vpcf",
        };

        // Staging from WC3 Trig_YH_E2: animation at 1.5 from the landing, strike at 0.28 with a camera shake
        // of 8.5 for 0.4 s, pause to 0.40, the clip runs on (no time scale reset). Clip spell_four and the
        // ikki_e_hit burst from ikki_e.lua; the burst sits at the strike centre (Lua: the sword attachment).
        // shortcut: WC3's afterimage at the landing and the Ikki.YH-E2 / Ikki.YH-Q sounds are not drawn or played.
        static readonly AbilityVisual IkkiEE = new AbilityVisual
        {
            Clip = "spell_four",
            Rate = 1.5f,
            Tail = Core.IkkiEE.PostCastLock,
            PlayOutRate = 1.5f,
            Shake = 8.5f,
            ShakeSeconds = 0.4f,
            Effect = "particles/main/heroes/ikki/ikki_e/ikki_e_hit.vpcf",
            EffectAhead = Core.IkkiEE.StrikeOffset,
        };

        /// <summary>DashManager:Parry's burst at the deflected dasher.</summary>
        public const string ParryEffect = "particles/main/vfx/parry/parry_ember.vpcf";

        public static AbilityVisual For(Ability ability) => ability switch
        {
            Core.IkkiQ _ => IkkiQ,
            Core.IkkiW _ => IkkiW,
            Core.IkkiE _ => IkkiE,
            Core.IkkiEE _ => IkkiEE,
            _ => null,
        };
    }
}

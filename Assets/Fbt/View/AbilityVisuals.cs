using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// What an ability looks like, from its Lua: the cast clip and its rate (CustomCastVisual), how long
    /// the clip keeps playing after the cast (keep_on_complete tail), the effect on completion.
    /// </summary>
    public sealed class AbilityVisual
    {
        public string Clip;
        public float Rate = 1f;
        /// <summary>Seconds (caster's clock) the clip keeps playing after the cast completes.</summary>
        public float Tail;
        public string Effect;
        /// <summary>Sets the effect's control points beyond CP0 (position and facing).</summary>
        public System.Action<VfxPlayer.Effect, Unit> SetControlPoints;

        // ikki_q.lua: attack_2 at 1.25, kept for POST_CAST_LOCK_DURATION; ikki_slash with CP2 = (facing angle, 0, 0).
        // shortcut: Combat Boost's 1.5 rate and the Ikki.YH-Q sound are not played (no F, no audio yet).
        static readonly AbilityVisual IkkiQ = new AbilityVisual
        {
            Clip = "attack_2",
            Rate = 1.25f,
            Tail = Core.IkkiQ.PostCastLock,
            Effect = "particles/main/heroes/ikki/ikki_q/ikki_slash.vpcf",
            SetControlPoints = (effect, caster) =>
            {
                float angle = Mathf.Atan2(caster.Facing.Y, caster.Facing.X) * Mathf.Rad2Deg;
                VfxPlayer.SetControlPointValue(effect, 2, new Vector3((angle % 360f + 360f) % 360f, 0f, 0f));
            },
        };

        public static AbilityVisual For(Ability ability) => ability switch
        {
            Core.IkkiQ _ => IkkiQ,
            _ => null,
        };
    }
}

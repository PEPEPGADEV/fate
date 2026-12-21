using System;
using System.Collections.Generic;

namespace Fbt.Core
{
    // Her basic attack, two saber cuts in one swing, and the pace that Accelerating Future gives her legs and her blade.
    public sealed partial class ValencinaD : IBasicAttackOverride, IPassiveStatsAbility
    {
        public const int BasicCuts = 2;

        /// <summary>Walk speed per AF stack.</summary>
        public float FutureMoveSpeed { get; private set; } = 25f;
        /// <summary>Basic attack pace per AF stack.</summary>
        public float FutureAttackSpeedPct { get; private set; } = 5f;

        readonly float[] basicAt = { 0.28f, 0.48f };
        readonly float[] basicDamage = { 0.6f, 0.6f };
        readonly int[] basicTremor = { 1, 0 };
        readonly int[] basicBurn = { 0, 1 };

        public float BasicCutAt(int cut) => basicAt[Math.Clamp(cut, 0, BasicCuts - 1)];
        public float BasicCutDamage(int cut) => basicDamage[Math.Clamp(cut, 0, BasicCuts - 1)];

        void LoadBasic(Dictionary<string, object> v)
        {
            FutureMoveSpeed = Math.Max(0f, Kv1.Float(v, "future_move_speed", 25f));
            FutureAttackSpeedPct = Math.Max(0f, Kv1.Float(v, "future_attack_speed_pct", 5f));
            float from = 0.05f;
            for (int i = 0; i < BasicCuts; i++)
            {
                basicAt[i] = from = Math.Clamp(Kv1.Float(v, $"basic{i + 1}_at", basicAt[i]), from, Simulation.HeroAttackInterval);
                basicDamage[i] = Math.Max(0f, Kv1.Float(v, $"basic{i + 1}_damage_multiplier", basicDamage[i]));
                basicTremor[i] = Math.Max(0, (int)Kv1.Float(v, $"basic{i + 1}_tremor_stacks", basicTremor[i]));
                basicBurn[i] = Math.Max(0, (int)Kv1.Float(v, $"basic{i + 1}_burn_stacks", basicBurn[i]));
            }
        }

        float IPassiveStatsAbility.MoveSpeedBonus(Unit owner) =>
            owner == null || owner.ArePassivesDisabled
                ? 0f
                : Future * FutureMoveSpeed + (InStepRemaining > 0f ? ValencinaTalents.InStepSpeed : 0f);

        float IPassiveStatsAbility.MoveSpeedCap(Unit owner) =>
            owner != null && !owner.ArePassivesDisabled && (Future > 0 || InStepRemaining > 0f)
                ? owner.MoveSpeed + FutureMax * FutureMoveSpeed + ValencinaTalents.InStepSpeed
                : 0f;

        int IBasicAttackOverride.BasicHitCount => BasicCuts;
        float IBasicAttackOverride.BasicHitAt(int hit) => basicAt[hit];
        float IBasicAttackOverride.BasicHitDamage(int hit) => basicDamage[hit];
        float IBasicAttackOverride.BasicAttackRate(Unit owner) =>
            owner == null || owner.ArePassivesDisabled ? 1f : 1f + Future * FutureAttackSpeedPct * 0.01f;

        float IBasicAttackOverride.BasicReach(Unit owner, Unit target) =>
            owner.FindAbility<ValencinaE>() is ValencinaE read && read.SlashReady(owner) ? read.SlashRange : Simulation.WardAttackRange;

        bool IBasicAttackOverride.TryBeginBasic(Simulation sim, Unit owner, Unit target) =>
            owner.FindAbility<ValencinaE>()?.TryBeginSlash(sim, owner, target) == true;

        /// <summary>Both cuts in one pass through everyone in the way, on each a Tremor Burst that takes the new stack too. Damage of a basic attack: nothing evades or meets it.</summary>
        internal void StrikeReadSlash(Simulation sim, Unit owner, Unit target)
        {
            Cue(sim, owner, ValencinaCue.ReadSlashHit, at: target.Position);
            var previous = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.BasicAttack;
            bool blocked;
            try { blocked = sim.WasHitCountered(owner, target, sim.ApplyDamage(owner, target, owner.Agility * (basicDamage[0] + basicDamage[1]), isDirect: true)); }
            finally { sim.activeDamageSource = previous; }
            if (blocked) return;
            if (!owner.ArePassivesDisabled) LightCandle(target);
            Cue(sim, owner, ValencinaCue.ReadSlashMark, at: target.Position);
            if (!sim.IsAuthority || !target.IsAlive) return;
            StatusEffects.AddTremor(sim, owner, target, basicTremor[0] + basicTremor[1], Tremor, isDirect: true);
            StatusEffects.ApplyBurn(sim, owner, target, basicBurn[0] + basicBurn[1], Burn, isDirect: true, source: this);
            float stun = sim.DetonateTremorBurst(owner, target, allowFriendly: false, forceScorch: false, BurstMaxStun, out bool scorched);
            if (stun > 0f) CueBurst(sim, owner, target, part: 0, scorched);
        }

        // The Burn of a basic attack costs no round; overheated she burns nobody.
        void IBasicAttackOverride.OnBasicHit(Simulation sim, Unit owner, Unit target, int hit, bool blocked)
        {
            Cue(sim, owner, (ValencinaCue)((int)ValencinaCue.Slash1 + hit), at: target.Position);
            if (blocked) return;
            if (!owner.ArePassivesDisabled) LightCandle(target);
            Cue(sim, owner, (ValencinaCue)((int)ValencinaCue.SlashMark1 + hit), at: target.Position);
            if (!sim.IsAuthority || !target.IsAlive || owner.ArePassivesDisabled) return;
            StatusEffects.AddTremor(sim, owner, target, basicTremor[hit], Tremor, isDirect: true);
            if (!Overheated) StatusEffects.ApplyBurn(sim, owner, target, basicBurn[hit], Burn, isDirect: true, source: this);
        }
    }
}

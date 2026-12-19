using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// Tohno Shiki D (<c>tohno_shiki_d</c>): active instant stance toggle swapping Q/W/E/R/G between
    /// the Tohno skillset and the Nanaya skillset, while tracking match-persistent Tohno and Nanaya
    /// personality stacks (each 0–100):
    /// <list type="bullet">
    /// <item>Tohno: +1 per enemy hit per Tohno skill cast, +1 per second while Mystic Eyes (G) is active, −15 on hero kill.</item>
    /// <item>Nanaya: +1 per enemy hit per Nanaya skill cast, +15 on hero kill, −15 on death, and a permanent non-burnable +25 bonus while paired with Master Len.</item>
    /// </list>
    /// Cooldowns on both skillsets continue ticking independently while swapped out.
    /// </summary>
    public sealed class TohnoShikiD : Ability, IHeroKillListener
    {
        public const string Name = "tohno_shiki_d";
        public const int CueSwapToNanaya = 1;
        public const int CueSwapToTohno = 2;
        public const int DefaultMaxStacks = 100;

        public int MaxStacks { get; private set; } = DefaultMaxStacks;
        public int SkillHitStacks { get; private set; } = 1;
        public int KillTohnoPenalty { get; private set; } = 15;
        public int KillNanayaGain { get; private set; } = 15;
        public int DeathNanayaPenalty { get; private set; } = 15;
        public float MysticEyesStackInterval { get; private set; } = 1.0f;
        public int LenMasterNanayaBonus { get; private set; } = 25;

        public bool NanayaStance { get; internal set; }
        public int TohnoStacks { get; internal set; }
        public int NanayaBaseStacks { get; internal set; }
        public float MysticEyesStackTimer { get; internal set; }

        internal Ability[] NanayaSkills { get; set; }

        public static TohnoShikiD Of(Unit caster) => caster?.FindAbility<TohnoShikiD>();

        public static bool IsNanayaStance(Unit caster) => Of(caster)?.NanayaStance == true;

        public static bool HasMasterLen(Unit caster) => LenPassiveModifier.Of(caster) != null;

        public int NanayaFloor(Unit caster) => HasMasterLen(caster) ? Math.Clamp(LenMasterNanayaBonus, 0, MaxStacks) : 0;

        public int NanayaStacks(Unit caster)
        {
            int floor = NanayaFloor(caster);
            return Math.Clamp(NanayaBaseStacks + floor, floor, MaxStacks);
        }

        public static TohnoShikiD FromData()
        {
            var kv = HeroData.Ability(Name);
            var values = Kv1.Block(kv, "AbilityValues");
            int maxStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "max_stacks", DefaultMaxStacks)), 1, 1000);
            return new TohnoShikiD
            {
                CastTime = Math.Max(0f, Kv1.Float(values, "custom_cast_time", 0f)),
                Cooldown = Math.Max(0f, Kv1.Float(values, "custom_cooldown", 0.5f)),
                MaxStacks = maxStacks,
                SkillHitStacks = Math.Clamp((int)MathF.Round(Kv1.Float(values, "skill_hit_stacks", 1f)), 0, maxStacks),
                KillTohnoPenalty = Math.Clamp((int)MathF.Round(Kv1.Float(values, "kill_tohno_penalty", 15f)), 0, maxStacks),
                KillNanayaGain = Math.Clamp((int)MathF.Round(Kv1.Float(values, "kill_nanaya_gain", 15f)), 0, maxStacks),
                DeathNanayaPenalty = Math.Clamp((int)MathF.Round(Kv1.Float(values, "death_nanaya_penalty", 15f)), 0, maxStacks),
                MysticEyesStackInterval = Math.Max(0.1f, Kv1.Float(values, "mystic_eyes_stack_interval", 1.0f)),
                LenMasterNanayaBonus = Math.Clamp((int)MathF.Round(Kv1.Float(values, "len_master_nanaya_bonus", 25f)), 0, maxStacks),
            };
        }

        public override bool IsInstantToggle => true;
        public override bool CanUseWhileStunned => true;
        public override bool UsableInBuyPhase => true;
        internal override bool BypassesOrderBuffer => true;
        internal override bool BreaksInvisibilityOnCast => false;

        public override bool IsToggleOn(Unit caster) => NanayaStance;

        public override bool CanUseInCurrentState(Simulation sim, Unit caster) =>
            caster != null && caster.IsAlive && !caster.HasModifierActionBlocker
            && !IsStanceSwapLocked(caster)
            && (sim == null || !sim.IsAbilityBlockedInDuel(caster, this))
            && IsReadyFor(sim, caster) && CanCast(sim, caster);

        public override bool TryGetResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster == null)
            {
                state = default;
                return false;
            }
            state = new ResourceBarState(ResourceBarStyle.Tohno, TohnoStacks, 0f, MaxStacks, stepTick: 25f);
            return true;
        }

        public override bool TryGetSecondaryResourceBar(Unit caster, out ResourceBarState state)
        {
            if (caster == null)
            {
                state = default;
                return false;
            }
            int floor = NanayaFloor(caster);
            state = new ResourceBarState(ResourceBarStyle.Nanaya, NanayaStacks(caster), 0f, MaxStacks, t1: floor, stepTick: 25f);
            return true;
        }

        internal void ModifyTohnoStacks(int delta)
        {
            if (delta == 0) return;
            TohnoStacks = Math.Clamp(TohnoStacks + delta, 0, MaxStacks);
        }

        internal void ModifyNanayaStacks(Unit caster, int delta)
        {
            if (delta == 0) return;
            int floor = NanayaFloor(caster);
            int cur = Math.Clamp(NanayaBaseStacks + floor, floor, MaxStacks);
            int next = Math.Clamp(cur + delta, floor, MaxStacks);
            NanayaBaseStacks = next - floor;
        }

        internal static void RecordTohnoSkillHit(Simulation sim, Unit caster, Unit target, int preTohnoStacks = -1, bool killedByHit = false)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null
                || target == caster || target.Team == caster.Team || target.Kind == UnitKind.Ward)
                return;
            var d = Of(caster);
            if (d == null || d.SkillHitStacks <= 0) return;
            if (killedByHit && preTohnoStacks >= 0 && Simulation.IsRoundHero(target))
            {
                int afterHit = Math.Min(d.MaxStacks, preTohnoStacks + d.SkillHitStacks);
                d.TohnoStacks = Math.Clamp(afterHit - d.KillTohnoPenalty, 0, d.MaxStacks);
            }
            else
            {
                d.ModifyTohnoStacks(d.SkillHitStacks);
            }
        }

        internal static void RecordNanayaSkillHit(Simulation sim, Unit caster, Unit target)
        {
            if (sim == null || !sim.IsAuthority || caster == null || target == null
                || target == caster || target.Team == caster.Team || target.Kind == UnitKind.Ward)
                return;
            var d = Of(caster);
            if (d == null || d.SkillHitStacks <= 0) return;
            d.ModifyNanayaStacks(caster, d.SkillHitStacks);
        }

        static bool IsStanceSwapLocked(Unit caster) =>
            NanayaCombo.Of(caster)?.Active == true
            || caster.Casting is TohnoShikiCombo
            || caster.Casting is NanayaCombo;

        internal bool Toggle(Simulation sim, Unit caster)
        {
            if (caster == null || !caster.IsAlive || caster.HasModifierActionBlocker)
                return false;
            if (IsStanceSwapLocked(caster))
                return false;
            if (!IsReadyFor(sim, caster) || !CanCast(sim, caster))
                return false;

            NanayaStance = !NanayaStance;
            ApplyCompleteCooldown(sim, caster);

            if (sim != null)
            {
                int selfIdx = caster.abilities.IndexOf(this);
                if (selfIdx >= 0)
                    sim.EmitEvent(caster.Id, SimEventKind.AbilityCue, selfIdx,
                        position: caster.Position,
                        secondaryId: NanayaStance ? CueSwapToNanaya : CueSwapToTohno);
            }
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) => Toggle(sim, caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = Toggle(sim, caster);
            return true;
        }

        protected internal override Ability OverrideSlotForm(Simulation sim, Unit caster, Ability slot)
        {
            if (!NanayaStance || NanayaSkills == null || slot == null)
                return null;
            for (int i = 0; i < NanayaSkills.Length; i++)
            {
                if (NanayaSkills[i] != null && NanayaSkills[i].CastFrom == slot)
                    return NanayaSkills[i];
            }
            return null;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (caster != null && caster.IsAlive && TohnoShikiCombo.IsActive(caster) && MysticEyesStackInterval > 0.01f)
            {
                MysticEyesStackTimer += dt;
                while (MysticEyesStackTimer + 1e-5f >= MysticEyesStackInterval)
                {
                    MysticEyesStackTimer = Math.Max(0f, MysticEyesStackTimer - MysticEyesStackInterval);
                    if (sim != null && sim.IsAuthority)
                        ModifyTohnoStacks(1);
                }
            }
            else if (MysticEyesStackTimer != 0f)
            {
                MysticEyesStackTimer = 0f;
            }
        }

        void IHeroKillListener.OnAnyHeroKilled(Simulation sim, Unit owner, Unit victim, Unit killer, IReadOnlyList<int> assisterIds)
        {
            if (sim == null || !sim.IsAuthority || owner == null || victim == null) return;
            if (killer == owner && victim != owner && victim.Team != owner.Team)
            {
                ModifyTohnoStacks(-KillTohnoPenalty);
                ModifyNanayaStacks(owner, KillNanayaGain);
            }
        }

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            NanayaStance = false;
            MysticEyesStackTimer = 0f;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            NanayaStance = false;
            MysticEyesStackTimer = 0f;
            if (sim != null && sim.IsAuthority && caster != null)
                ModifyNanayaStacks(caster, -DeathNanayaPenalty);
        }

        internal override bool HasSnapshotState =>
            NanayaStance || TohnoStacks != 0 || NanayaBaseStacks != 0 || MysticEyesStackTimer != 0f;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(NanayaStance);
            w.Write(TohnoStacks);
            w.Write(NanayaBaseStacks);
            w.Write(MysticEyesStackTimer);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            bool stance = r.ReadBoolean();
            int tohno = r.ReadInt32();
            int nanayaBase = r.ReadInt32();
            float timer = r.ReadSingle();
            if (tohno < 0 || tohno > MaxStacks
                || nanayaBase < 0 || nanayaBase > MaxStacks
                || !float.IsFinite(timer) || timer < 0f || timer > 10f)
                throw new InvalidDataException("Bad TohnoShikiD state.");
            NanayaStance = stance;
            TohnoStacks = tohno;
            NanayaBaseStacks = nanayaBase;
            MysticEyesStackTimer = timer;
        }

        internal override void ResetSnapshotState()
        {
            NanayaStance = false;
            TohnoStacks = 0;
            NanayaBaseStacks = 0;
            MysticEyesStackTimer = 0f;
        }
    }
}

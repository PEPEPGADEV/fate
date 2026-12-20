using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// Valencina G, Disposal: a pass and four strikes after it, each pressed on the rhythm scale itself. The first three push
    /// the target a little and stagger it, the fourth leaves the blade in it and holds it stunned, the fifth empties the drum
    /// point-blank. Once per round, open from the end of her first overheat. No control stops a started series: a strike
    /// pressed under control only deals less.
    /// </summary>
    public sealed class ValencinaG : ValencinaSeries, ICastsThroughControl, IKillListener
    {
        public const string Name = "valencina_g";
        const int MarkSalt = 2;

        /// <summary>Damage share at an empty eye, and what each point of eye adds to it; the share of AF multiplies it.</summary>
        public float EyeBasePct { get; private set; } = 40f;
        public float EyePct { get; private set; } = 2f;
        public float FutureBasePct { get; private set; } = 40f;
        public float FuturePct { get; private set; } = 6f;
        public float ExecuteHealthPct { get; private set; } = 50f;
        /// <summary>The same threshold for the Game Target of T.</summary>
        public float ExecutePreyHealthPct { get; private set; } = 60f;
        public float ExecuteBonusPct { get; private set; } = 50f;
        public float Stagger { get; private set; } = 0.3f;
        /// <summary>Total stun of the triple Tremor Burst of the last strike.</summary>
        public float FinaleMaxStun { get; private set; } = 1f;
        /// <summary>The stance after a first pass that met no hero.</summary>
        public float EmptyStance { get; private set; } = 0.35f;
        /// <summary>Game Target on another enemy hero after a kill.</summary>
        public float KillMarkDuration { get; private set; } = 8f;

        // ---- State (snapshot) ----
        /// <summary>The next G may start: opened by the end of an overheat or by a kill with G.</summary>
        public bool Open { get; internal set; }
        public bool UsedThisRound { get; internal set; }
        /// <summary>The kill reset of this round is spent.</summary>
        public bool ResetGiven { get; internal set; }
        /// <summary>From the start of the pass to the end of the last strike or of the window.</summary>
        public bool Running { get; internal set; }
        /// <summary>The pass met a hero, so the series is open.</summary>
        internal bool Met { get; set; }
        /// <summary>Eye and AF at the first press: the damage of the whole series.</summary>
        public int EyeAtStart { get; internal set; }
        public int FutureAtStart { get; internal set; }

        // Authority only: who is held on the blade, and a kill that ends the series with the running strike.
        int pinnedId = -1;
        bool killed;

        public static ValencinaG Of(Unit unit) => unit?.FindAbility<ValencinaG>();

        internal override ValencinaRhythmChain Chain => ValencinaRhythmChain.G;
        internal override ValencinaCue FirstCue => ValencinaCue.Disposal1;
        private protected override bool EndsOnMiss => true;
        internal override bool HeroesOnly => true;

        internal static void AddTo(Unit unit)
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            var g = new ValencinaG
            {
                EyeBasePct = Math.Max(0f, Kv1.Float(v, "eye_base_pct", 40f)),
                EyePct = Math.Max(0f, Kv1.Float(v, "eye_pct", 2f)),
                FutureBasePct = Math.Max(0f, Kv1.Float(v, "future_base_pct", 40f)),
                FuturePct = Math.Max(0f, Kv1.Float(v, "future_pct", 6f)),
                ExecuteHealthPct = Math.Clamp(Kv1.Float(v, "execute_health_pct", 50f), 0f, 100f),
                ExecutePreyHealthPct = Math.Clamp(Kv1.Float(v, "execute_prey_health_pct", 60f), 0f, 100f),
                ExecuteBonusPct = Math.Max(0f, Kv1.Float(v, "execute_bonus_pct", 50f)),

                Stagger = Math.Clamp(Kv1.Float(v, "stagger", 0.3f), 0f, 5f),
                FinaleMaxStun = Math.Clamp(Kv1.Float(v, "finale_max_stun", 1f), 0.1f, 5f),
                EmptyStance = Math.Clamp(Kv1.Float(v, "empty_stance", 0.35f), 0f, 5f),
                KillMarkDuration = Math.Max(0f, Kv1.Float(v, "kill_mark_duration", 8f)),
            };
            g.LoadSeries(kv, v);
            // Never struck in overheat, so it has no window of its own.
            if (ValencinaD.Of(unit) is ValencinaD d) g.RecastWindow = d.RhythmLength;
            unit.AddAbility(g);
            g.AddStrikes(unit, "valencina_g_2", "valencina_g_3", "valencina_g_4", "valencina_g_5");
        }

        // ---- When it may start ----

        public override bool IsCombo => true;
        public override bool IsLocked(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && (caster == null || !caster.HasItem(ItemId.ValencinaRelic));
        public override bool IsExhausted(Simulation sim, Unit caster) =>
            sim != null && sim.Rounds.Enabled && !sim.Wtf && UsedThisRound && !Open && !Running;
        public override bool IsOpen(Simulation sim, Unit caster) => Open || Running || sim?.Wtf == true;
        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            float window = base.ActiveWindowFraction(sim, caster, out remainingSeconds);
            return Running ? Math.Max(0f, window) : window;
        }
        /// <summary>An open G waits through a second overheat; on an empty eye it is about to begin.</summary>
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !Running && (Open || sim.Wtf) && !IsLocked(sim, caster) && (!(ValencinaD.Of(caster) is ValencinaD d) || (!d.Overheated && d.Eye > 0));

        /// <summary>Her overheat has ended. Without rounds (training) every overheat opens G anew.</summary>
        internal void OnOverheatEnd(Simulation sim)
        {
            if (sim.Rounds.Enabled && UsedThisRound) return;
            Open = true;
            if (!sim.Rounds.Enabled) ResetGiven = false;
        }

        internal override void ResetRoundUsage()
        {
            if (!UsedThisRound) return;
            UsedThisRound = ResetGiven = false;
            Open = true;
        }

        internal override bool CastsThroughControl(Unit caster) => Running && RecastRemaining > 0f;
        bool ICastsThroughControl.CastsThroughControl(Unit caster) => Running;

        // ---- The series ----

        protected internal override void OnCastStart(Simulation sim, Unit caster)
        {
            base.OnCastStart(sim, caster);
            if (!(ValencinaD.Of(caster) is ValencinaD d)) return;
            EyeAtStart = d.Eye;
            FutureAtStart = d.Future;
        }

        protected internal override void OnCastInterrupted(Simulation sim, Unit caster)
        {
            base.OnCastInterrupted(sim, caster);
            EyeAtStart = FutureAtStart = 0;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            Open = Met = killed = false;
            UsedThisRound = Running = true;
            base.Execute(sim, caster, target);
        }

        // A Master on the way is hit but is no prey: a pass that met only Masters is a miss.
        private protected override bool MetSomeone(Simulation sim, DashState dash)
        {
            for (int i = 0; i < dash.hitIds.Count; i++)
                if (sim.GetUnit(dash.hitIds[i])?.Kind == UnitKind.Hero) return true;
            return false;
        }

        private protected override void OnMiss(Unit caster) => caster.LockRemaining = Math.Max(caster.LockRemaining, EmptyStance);

        internal override bool OpenStrike(Simulation sim, Unit caster, int strike, DashEnd reason)
        {
            if (killed || !base.OpenStrike(sim, caster, strike, reason)) return false;
            Met = true;
            return true;
        }

        /// <summary>The blade leaves the target and the drum is full again, unless the pass met nobody.</summary>
        internal override void OnSeriesEnd(Simulation sim, Unit caster)
        {
            if (!Running) return;
            bool reload = (Met || killed) && caster.IsAlive;
            Stop(sim, caster);
            if (reload) ValencinaD.Of(caster)?.ReloadDrum();
        }

        internal override float DamageOf(ValencinaPass strike, float multiplier, Unit caster, Unit target)
        {
            multiplier *= PowerShare(EyeAtStart, FutureAtStart);
            bool prey = ValencinaT.Of(caster) is ValencinaT hunt && hunt.PreyId == target.Id;
            if (target.Health <= target.MaxHealth * (prey ? ExecutePreyHealthPct : ExecuteHealthPct) * 0.01f) multiplier *= 1f + ExecuteBonusPct * 0.01f;
            return multiplier;
        }

        /// <summary>Share of the full damage that G has with this eye and AF: both are needed, so it is best on a fresh peak.</summary>
        public float PowerShare(int eye, int future) => (EyeBasePct + eye * EyePct) * (FutureBasePct + future * FuturePct) * 1e-4f;

        // Weakened strikes keep their control: a lost clash and a press under control cost damage only.
        internal override bool OnStrikeLanded(Simulation sim, Unit caster, Unit target, ValencinaPass strike)
        {
            if (target.Kind != UnitKind.Hero) return true;
            if (strike.EmptiesDrum)
            {
                ReleasePinned(sim, caster);
                sim.ApplyKnockback(target, caster, Simulation.SafeForward(caster), strike.Push, strike.PushDuration, source: strike);
                ValencinaD.Of(caster)?.StartBursts(sim, caster, target, strike, 3, FinaleMaxStun / 3f, strike.Scorch);
                return true;
            }
            if (strike.Pins)
            {
                // Long enough for the whole scale and the last strike; the end of the series takes the rest away.
                float hold = RecastWindow + FollowUpSeconds(StrikeCount);
                if (sim.ApplyModifier<StunModifier>(target, caster, hold) != null) pinnedId = target.Id;
                return true;
            }
            if (strike.Push > 0f) sim.ApplyKnockback(target, caster, Simulation.SafeForward(caster), strike.Push, strike.PushDuration, source: strike);
            if (Stagger > 0f) sim.ApplyModifier<StunModifier>(target, caster, Stagger);
            return true;
        }

        void ReleasePinned(Simulation sim, Unit caster)
        {
            if (pinnedId < 0) return;
            sim?.GetUnit(pinnedId)?.modifiers.RemoveAll(m => m is StunModifier && m.Caster == caster);
            pinnedId = -1;
        }

        // ---- On kill ----

        void IKillListener.OnOwnerKilledUnit(Simulation sim, Unit owner, Unit victim, int abilityIndex)
        {
            // Her Burn may kill during a strike: that is no kill of G.
            if (sim.activeDamageSource == DamageSourceKind.DamageOverTime) return;
            // The later parts of the last Burst scorch after the series is over: still a kill of G.
            bool late = !Running && sim.activeDamageSource == DamageSourceKind.Proc;
            if ((!Running && !late) || abilityIndex < 0 || abilityIndex >= owner.abilities.Count) return;
            var source = owner.abilities[abilityIndex];
            if (source != this && (source as ValencinaSeriesStrike)?.Series != this) return;
            // The blow that kills is the last of its series.
            if (!late)
            {
                killed = true;
                if (!ValencinaD.IsDashing(owner)) DropSeries(sim, owner);
            }
            if (ResetGiven) return;
            ResetGiven = Open = true;
            MarkAnother(sim, owner);
        }

        // Overheat takes the mark of T away, so it gives none here either.
        void MarkAnother(Simulation sim, Unit owner)
        {
            if (KillMarkDuration <= 0f || !(ValencinaT.Of(owner) is ValencinaT hunt) || !(ValencinaD.Of(owner) is ValencinaD d) || d.Overheated) return;
            int count = 0;
            for (int i = 0; i < sim.Units.Count; i++)
                if (CanMark(owner, sim.Units[i])) count++;
            if (count == 0) return;
            int pick = (int)(sim.Roll(owner, MarkSalt) * count);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var prey = sim.Units[i];
                if (!CanMark(owner, prey) || pick-- > 0) continue;
                hunt.Mark(prey, KillMarkDuration);
                d.Cue(sim, owner, ValencinaCue.Hunt, at: prey.Position);
                return;
            }
        }

        static bool CanMark(Unit owner, Unit unit) => unit.IsAlive && unit.Team != owner.Team && Simulation.IsRoundHero(unit);

        // ---- Resets and snapshot ----

        void Stop(Simulation sim, Unit caster)
        {
            ReleasePinned(sim, caster);
            Running = Met = killed = false;
            EyeAtStart = FutureAtStart = 0;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            Stop(sim, caster);
            base.CancelActive(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            Stop(sim, caster);
            base.OnOwnerKilled(sim, caster);
        }

        /// <summary>An unused G, reset or not, does not pass into the next round.</summary>
        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
            ResetSnapshotState();
        }

        internal override bool HasSnapshotState => Open || UsedThisRound || ResetGiven || Running || EyeAtStart != 0 || FutureAtStart != 0 || base.HasSnapshotState;

        internal override void WriteState(BinaryWriter w)
        {
            base.WriteState(w);
            w.Write((byte)((Open ? 1 : 0) | (UsedThisRound ? 2 : 0) | (ResetGiven ? 4 : 0) | (Running ? 8 : 0) | (Met ? 16 : 0)));
            w.Write((byte)EyeAtStart);
            w.Write((byte)FutureAtStart);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            base.ReadState(r, sim, caster);
            byte flags = r.ReadByte(), eye = r.ReadByte(), future = r.ReadByte();
            var d = ValencinaD.Of(caster);
            if (flags > 31 || eye > (d?.EyeMax ?? byte.MaxValue) || future > (d?.FutureMax ?? byte.MaxValue)) throw new InvalidDataException("Bad ValencinaG snapshot state.");
            Open = (flags & 1) != 0;
            UsedThisRound = (flags & 2) != 0;
            ResetGiven = (flags & 4) != 0;
            Running = (flags & 8) != 0;
            Met = (flags & 16) != 0;
            EyeAtStart = eye;
            FutureAtStart = future;
        }

        internal override void ResetSnapshotState()
        {
            base.ResetSnapshotState();
            Open = UsedThisRound = ResetGiven = Running = Met = killed = false;
            EyeAtStart = FutureAtStart = 0;
            pinnedId = -1;
        }
    }
}

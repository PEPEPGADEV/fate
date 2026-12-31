using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Valencina E, Precognition: for a short window reads one enemy skill, targeted ones included, up to a LVL set by the
    /// eye. A window nobody hit costs eye. The read is decided in <see cref="ValencinaD"/>
    /// and answered with a free first pass of <see cref="ValencinaW"/>, aimed by itself at the attacker; after it her next basic attack is a dash through
    /// its target (<see cref="ValencinaD.StrikeReadSlash"/>), which this ability owns: it neither clashes nor meets a defense.
    /// With Contrappunto a press on an open scale makes the next strike of that chain and reads until it ends; a read there gives E back at once.
    /// </summary>
    public sealed class ValencinaE : Ability
    {
        public const string Name = "valencina_e";

        public float Window { get; private set; } = 0.4f;
        public int MissEye { get; private set; } = 3;
        public int ReadLevelClear { get; private set; } = 3;
        public int ReadLevelDim { get; private set; } = 2;
        public int ReadLevelLow { get; private set; } = 1;

        public float SlashWindow { get; private set; } = 3f;
        public float SlashRange { get; private set; } = 600f;
        /// <summary>How far behind the target the slash ends.</summary>
        public float SlashOvershoot { get; private set; } = 100f;
        public float SlashSpeed { get; private set; } = 2000f;
        public float SlashHitRadius { get; private set; } = 110f;

        public float WindowRemaining { get; internal set; }
        /// <summary>Contrappunto: the window runs beside a strike of this chain, and a miss ends that series. None = she stands and reads.</summary>
        public ValencinaRhythmChain Chain { get; internal set; }
        /// <summary>How long the next basic attack stays empowered. Stands still during her dashes, so the free pass does not eat it.</summary>
        public float SlashRemaining { get; internal set; }
        /// <summary>The unit the running slash was aimed at, or -1. Everyone else in its way is hit too.</summary>
        internal int SlashTargetId { get; private set; } = -1;
        // Authority only: standalone E arrived right after a readable enemy hit that happened after the player's ViewTick.
        bool forgiveEmptyRead;

        public bool WindowOpen => WindowRemaining > 0f;
        public override bool IsDefensiveAbility(Unit caster) => true;
        public override float EmpoweredAttackRange => SlashRemaining > 0f ? SlashRange : 0f;

        public static ValencinaE FromData()
        {
            var v = Kv1.Block(HeroData.Ability(Name), "AbilityValues");
            return new ValencinaE
            {
                Cooldown = Kv1.Float(v, "custom_cooldown", 9f),
                Window = Math.Clamp(Kv1.Float(v, "window", 0.4f), 0.05f, 10f),
                MissEye = Math.Max(0, (int)Kv1.Float(v, "miss_eye", 3f)),
                ReadLevelClear = (int)Kv1.Float(v, "read_level_clear", 3f),
                ReadLevelDim = (int)Kv1.Float(v, "read_level_dim", 2f),
                ReadLevelLow = (int)Kv1.Float(v, "read_level_low", 1f),
                SlashWindow = Math.Clamp(Kv1.Float(v, "slash_window", 3f), 0f, 30f),
                SlashRange = Math.Max(Simulation.WardAttackRange, Kv1.Float(v, "slash_range", 600f)),
                SlashOvershoot = Math.Max(1f, Kv1.Float(v, "slash_overshoot", 100f)),
                SlashSpeed = Math.Max(1f, Kv1.Float(v, "slash_speed", 2000f)),
                SlashHitRadius = Math.Max(1f, Kv1.Float(v, "slash_hit_radius", 110f)),
            };
        }

        /// <summary>Highest LVL the eye can read now, or -1 for none.</summary>
        public int ReadLevel(ValencinaD d) =>
            d.Overheated || d.Eye <= 0 ? -1 : d.Eye >= d.EyeClear ? ReadLevelClear : d.Eye >= d.EyeDim ? ReadLevelDim : ReadLevelLow;

        // Not inside G: she would stand and read while the scale of the series runs out, and that would end it.
        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !WindowOpen && !(caster.Casting is ValencinaG) && ValencinaG.Of(caster)?.Running != true && ValencinaD.Of(caster) is ValencinaD d && !d.Overheated && d.Eye > 0;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            remainingSeconds = WindowRemaining;
            return WindowOpen ? Math.Clamp(WindowRemaining / Window, 0f, 1f) : -1f;
        }

        internal override bool BlocksActions(Unit caster) => WindowOpen && Chain == ValencinaRhythmChain.None;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            var d = ValencinaD.Of(caster);
            var chain = d?.CounterpointChain(sim, caster) ?? ValencinaRhythmChain.None;
            if (chain != ValencinaRhythmChain.None && d.StrikeFromRead(sim, caster, chain, target, out bool golden))
            {
                if (!golden) return; // a missed press has its own price and reads nothing
                forgiveEmptyRead = false;
                Chain = chain;
                WindowRemaining = Window;
                d.TakeReadCredit(sim, caster, this); // her last strike has already broken something: that is the read
                return;
            }
            forgiveEmptyRead = d != null && d.WasHitAfterPress(sim, caster);
            WindowRemaining = Window;
        }

        // Like the read itself, only the authority knows; the mirror gets the empowerment with its snapshot.
        internal void Succeed(Simulation sim)
        {
            // Contrappunto: a read inside a series gives E back, so the next scale of the same series may read again.
            if (Chain != ValencinaRhythmChain.None) CooldownRemaining = 0f;
            WindowRemaining = 0f;
            Chain = ValencinaRhythmChain.None;
            forgiveEmptyRead = false;
            if (sim.IsAuthority) Empower();
        }

        internal void Empower() => SlashRemaining = SlashWindow;

        // ---- The empowered basic attack ----

        /// <summary>Out of the usual pause between attacks: until then she walks up as for a normal one.</summary>
        internal bool SlashReady(Unit caster) => SlashRemaining > 0f && caster.WardAttackCooldown <= 0f && !caster.IsComboAnchored && !caster.IsRooted;

        internal bool TryBeginSlash(Simulation sim, Unit caster, Unit target)
        {
            if (!SlashReady(caster) || caster.IsRooted || !(ValencinaD.Of(caster) is ValencinaD d)) return false;
            var seen = sim.SeenPosition(caster, target);
            var dir = Simulation.SafeDirection(caster.Position, seen, caster.Facing, out _);
            float distance = Vector2.Distance(caster.Position, seen) + SlashOvershoot;
            SlashRemaining = 0f;
            SlashTargetId = target.Id;
            caster.Knockback = null;
            // LVL 0: a basic attack gives no clash and no defense answers it.
            sim.StartDash(caster, this, caster.Position + dir * distance, SlashSpeed, new DashParams
            {
                Duration = distance / SlashSpeed, HitRadius = SlashHitRadius, ForwardRadius = -1f, CollisionRadius = SlashHitRadius,
                Level = 0, TerrainMode = DashTerrainMode.Slide,
            });
            if (caster.Dash == null)
            {
                SlashTargetId = -1;
                return false;
            }
            d.Cue(sim, caster, ValencinaCue.ReadSlash, at: target.Position);
            return true;
        }

        internal void DropSlash() => SlashRemaining = 0f;

        internal override bool IsDirectDashHitFor(DashState dash, int targetId) => targetId == SlashTargetId;
        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) => ValencinaD.Of(caster)?.StrikeReadSlash(sim, caster, target);
        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) => SlashTargetId = -1;

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Chain != ValencinaRhythmChain.None) StepWindow(sim, caster, dt);
            if (SlashRemaining <= 0f || ValencinaD.IsDashing(caster)) return;
            SlashRemaining -= dt;
            if (SlashRemaining <= 1e-4f) SlashRemaining = 0f;
        }

        internal override bool StepPostTurn(Simulation sim, Unit caster, float dt)
        {
            if (!WindowOpen || Chain != ValencinaRhythmChain.None) return false;
            StepWindow(sim, caster, dt);
            return true;
        }

        void StepWindow(Simulation sim, Unit caster, float dt)
        {
            WindowRemaining -= dt;
            if (WindowRemaining > 1e-4f) return;
            // Contrappunto: the read lasts as long as the strike it rides on.
            if (Chain != ValencinaRhythmChain.None && ValencinaD.Of(caster)?.IsMakingStrike(caster) == true)
            {
                WindowRemaining = 1e-3f;
                return;
            }
            Miss(sim, caster);
        }

        // Only the authority knows that nothing was read; the mirror waits for its snapshot.
        void Miss(Simulation sim, Unit caster)
        {
            var chain = Chain;
            bool forgiveEye = forgiveEmptyRead && chain == ValencinaRhythmChain.None;
            forgiveEmptyRead = false;
            WindowRemaining = 0f;
            Chain = ValencinaRhythmChain.None;
            if (!sim.IsAuthority || !(ValencinaD.Of(caster) is ValencinaD d)) return;
            d.Cue(sim, caster, ValencinaCue.ReadMiss);
            if (chain != ValencinaRhythmChain.None && !d.Overheated) d.CutChain(sim, caster, chain);
            if (!forgiveEye) d.LoseEyeInFight(sim, caster, MissEye);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (WindowOpen && Simulation.IsEffectivelyStunned(caster)) Miss(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster) => ResetSnapshotState();
        // A death drops the dash without OnDashFinish.
        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState => WindowOpen || SlashRemaining > 0f || SlashTargetId >= 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(WindowRemaining);
            w.Write((byte)Chain);
            w.Write(SlashRemaining);
            w.Write(SlashTargetId);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            float remaining = r.ReadSingle();
            byte chain = r.ReadByte();
            float slash = r.ReadSingle();
            int target = r.ReadInt32();
            if (!(remaining >= 0f && remaining <= Window + 1e-3f) || !(slash >= 0f && slash <= SlashWindow + 1e-3f)
                || chain >= (byte)ValencinaRhythmChain.G || (chain != 0 && remaining <= 0f) || target < -1 || (target >= 0 && sim.GetUnit(target) == null))
                throw new InvalidDataException("Bad ValencinaE snapshot state.");
            WindowRemaining = remaining;
            Chain = (ValencinaRhythmChain)chain;
            SlashRemaining = slash;
            SlashTargetId = target;
        }

        internal override void ResetSnapshotState()
        {
            WindowRemaining = SlashRemaining = 0f;
            Chain = ValencinaRhythmChain.None;
            SlashTargetId = -1;
            forgiveEmptyRead = false;
        }
    }
}

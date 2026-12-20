using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    /// <summary>
    /// Generic combat hooks (CombatHooks.cs): clash outcomes for both sides with the opponent's cast, unbreakable
    /// dashes, incoming-hit interceptors, kill listeners, dash target filters and their snapshot state.
    /// </summary>
    public sealed class CombatHooksTests
    {
        // A plain dash that opts into every hook; behavior per test is set through its fields.
        sealed class HookDash : Ability, IClashOutcomeListener, IUnbreakableAttack, IIncomingHitInterceptor, IKillListener, IDashTargetFilter
        {
            public int Level = 2;
            public float Speed = 1200f, Range = 600f, Damage = 100f;
            public bool Unbreakable, StopOnHit;
            public int HitOnlyUnitId = -1;
            public bool Evade;
            public float Graze = 1f;
            public int DefenseBlockedCount;
            public readonly List<(Ability own, ClashInfo info)> Outcomes = new List<(Ability, ClashInfo)>();
            public readonly List<IncomingHit> Incoming = new List<IncomingHit>();
            public readonly List<(int victimId, int abilityIndex)> Kills = new List<(int, int)>();

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                if (!Simulation.TryDirection(caster.Position, target.Point, out var dir, out _)) return;
                // Narrow hit reach, wide body: attacks meet well before the bodies hit.
                var p = DashParams.Default(40f);
                p.CollisionRadius = 160f;
                p.Level = Level;
                p.StopOnHit = StopOnHit;
                sim.StartDash(caster, this, caster.Position + dir * Range, Speed, p);
            }

            protected internal override void OnDefenseBlocked(Simulation sim, Unit defender, Unit attacker, bool parried) =>
                DefenseBlockedCount++;

            protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) =>
                sim.ApplyDamage(caster, target, Damage * (caster.Dash?.ClashDamageScale ?? 1f));

            void IClashOutcomeListener.OnClashOutcome(Simulation sim, Unit owner, Ability ownAbility, in ClashInfo info) =>
                Outcomes.Add((ownAbility, info));

            bool IUnbreakableAttack.IsUnbreakable(Unit caster, DashState dash) => Unbreakable;
            float IUnbreakableAttack.LostClashDamageScale(Unit caster, DashState dash) => 0.5f;

            bool IIncomingHitInterceptor.InterceptHit(Simulation sim, Unit owner, in IncomingHit hit, ref float amount)
            {
                Incoming.Add(hit);
                amount *= Graze;
                return Evade;
            }

            void IKillListener.OnOwnerKilledUnit(Simulation sim, Unit owner, Unit victim, int abilityIndex) =>
                Kills.Add((victim.Id, abilityIndex));

            bool IDashTargetFilter.DashCanHit(Simulation sim, Unit caster, DashState dash, Unit target) =>
                HitOnlyUnitId < 0 || target.Id == HitOnlyUnitId;
        }

        Simulation sim;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        static (Unit unit, HookDash hook) Spawn(Simulation world, int team, Vector2 at, int level, float health = 2000f)
        {
            var u = world.Spawn(team, at, health, 300f);
            var hook = u.AddAbility(new HookDash { Level = level });
            return (u, hook);
        }

        void Cast(Unit u, Vector2 point) => Assert.IsTrue(sim.Apply(u, Order.Cast(0, point)), "Cast must be accepted.");

        void StepUntil(System.Func<bool> done, int maxTicks = 60)
        {
            for (int i = 0; i < maxTicks && !done(); i++) sim.Step();
            Assert.IsTrue(done(), "Condition not reached in time.");
        }

        void Steps(int ticks)
        {
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        // ---- Clash outcomes ----

        [TestCase(2, 2, ClashOutcome.Tied, ClashOutcome.Tied)]
        [TestCase(2, 3, ClashOutcome.Lost, ClashOutcome.Won)]
        [TestCase(3, 2, ClashOutcome.Won, ClashOutcome.Lost)]
        public void AttackClash_BothSidesGetOneOutcome_WithOpponentAndItsCast(int levelA, int levelB, ClashOutcome expectA, ClashOutcome expectB)
        {
            var (a, ha) = Spawn(sim, 0, Vector2.Zero, levelA);
            var (b, hb) = Spawn(sim, 1, new Vector2(800f, 0f), levelB);
            Cast(a, new Vector2(800f, 0f));
            Cast(b, Vector2.Zero);
            sim.Step();
            Assert.IsNotNull(a.Dash);
            Assert.IsNotNull(b.Dash);
            var castA = a.Dash.Cast;
            var castB = b.Dash.Cast;
            Assert.IsTrue(castA.IsValid && castB.IsValid);
            Assert.AreEqual(sim.CurrentCast(a, 0), castA, "A dash carries its cast's identity.");
            Assert.AreEqual(new CastRef(b.Id, 0, (int)b.LastCastTick), castB);

            StepUntil(() => ha.Outcomes.Count > 0);
            Steps(10);

            Assert.AreEqual(1, ha.Outcomes.Count, "One clash, one outcome.");
            Assert.AreEqual(1, hb.Outcomes.Count, "Both sides hear the outcome.");
            var (ownA, infoA) = ha.Outcomes[0];
            var (ownB, infoB) = hb.Outcomes[0];
            Assert.AreSame(ha, ownA);
            Assert.AreSame(hb, ownB);
            Assert.AreEqual(b.Id, infoA.OpponentId);
            Assert.AreEqual(0, infoA.OpponentAbilityIndex);
            Assert.AreEqual(castB, infoA.OpponentCast);
            Assert.AreEqual(expectA, infoA.Outcome);
            Assert.IsFalse(infoA.ViaDefense);
            Assert.AreEqual(a.Id, infoB.OpponentId);
            Assert.AreEqual(castA, infoB.OpponentCast);
            Assert.AreEqual(expectB, infoB.Outcome);
        }

        [Test]
        public void CastRef_FollowUpDashOfOneCastSharesIt_NewCastDoesNot()
        {
            var (a, ha) = Spawn(sim, 0, Vector2.Zero, 2);
            ha.Range = 100f;
            Cast(a, new Vector2(600f, 0f));
            sim.Step();
            var first = a.Dash.Cast;
            StepUntil(() => a.Dash == null);
            Steps(5);

            // A follow-up dash of the same cast (no new cast in between).
            sim.StartDash(a, ha, a.Position + new Vector2(100f, 0f), 1200f, DashParams.Default(40f));
            Assert.AreEqual(first, a.Dash.Cast, "Every dash of one cast shares its CastRef.");
            StepUntil(() => a.Dash == null);

            Steps(5);
            Cast(a, new Vector2(1200f, 0f));
            sim.Step();
            Assert.AreNotEqual(first, a.Dash.Cast, "A new cast has a new identity.");
        }

        // ---- Defense clashes ----

        [TestCase(3, 2, ClashOutcome.Lost)]
        [TestCase(1, 2, ClashOutcome.Won)]
        public void DashMeetsDefense_ReportsOutcomeToAttackerAndDefender(int defenseLevel, int dashLevel, ClashOutcome expectAttacker)
        {
            var (a, ha) = Spawn(sim, 0, Vector2.Zero, dashLevel);
            var (b, hb) = Spawn(sim, 1, new Vector2(300f, 0f), 1);
            Assert.IsNotNull(sim.ApplyDefense(b, b, defenseLevel, 5f, 360f, ParryKind.None, hb));
            Cast(a, new Vector2(600f, 0f));
            sim.Step();
            var castA = a.Dash.Cast;

            StepUntil(() => ha.Outcomes.Count > 0);

            Assert.AreEqual(1, ha.Outcomes.Count);
            Assert.AreEqual(1, hb.Outcomes.Count);
            var infoA = ha.Outcomes[0].info;
            var infoB = hb.Outcomes[0].info;
            Assert.IsTrue(infoA.ViaDefense && infoB.ViaDefense);
            Assert.AreEqual(expectAttacker, infoA.Outcome);
            Assert.AreEqual(b.Id, infoA.OpponentId);
            Assert.AreEqual(0, infoA.OpponentAbilityIndex, "The defense's source ability is the opponent's ability.");
            Assert.AreSame(hb, hb.Outcomes[0].own);
            Assert.AreEqual(castA, infoB.OpponentCast);
            Assert.AreEqual(expectAttacker == ClashOutcome.Won ? ClashOutcome.Lost : ClashOutcome.Won, infoB.Outcome);
        }

        // ---- Unbreakable attacks ----

        [Test]
        public void UnbreakableDash_LostClashGoesOnAtHalfDamage_AndResolvesThePairOnce()
        {
            var (a, ha) = Spawn(sim, 0, Vector2.Zero, 2);
            var (b, hb) = Spawn(sim, 1, new Vector2(800f, 0f), 3);
            ha.Unbreakable = true;
            ha.Range = hb.Range = 1200f;
            Cast(a, new Vector2(800f, 0f));
            Cast(b, Vector2.Zero);
            sim.Step();
            var dashA = a.Dash;
            var dashB = b.Dash;

            StepUntil(() => ha.Outcomes.Count > 0);
            Assert.AreEqual(ClashOutcome.Lost, ha.Outcomes[0].info.Outcome);
            Assert.AreSame(dashA, a.Dash, "A lost clash does not cancel an unbreakable dash.");
            Assert.AreEqual(0.5f, a.Dash.ClashDamageScale, 1e-6f);
            Assert.AreSame(dashB, b.Dash, "The winner goes on as usual.");

            StepUntil(() => b.Health < b.MaxHealth);
            Steps(30);
            Assert.AreEqual(1, ha.Outcomes.Count, "Overlapping attacks resolve once per pair.");
            Assert.AreEqual(1, hb.Outcomes.Count);
            Assert.AreEqual(ha.Damage * 0.5f, b.MaxHealth - b.Health, 1e-3f, "The ability applies the lost-clash scale to its hits.");
        }

        [Test]
        public void UnbreakableDash_TiedClashGoesOnWithoutPenalty_OpponentCancelled()
        {
            var (a, ha) = Spawn(sim, 0, Vector2.Zero, 2);
            var (b, hb) = Spawn(sim, 1, new Vector2(800f, 0f), 2);
            ha.Unbreakable = true;
            Cast(a, new Vector2(800f, 0f));
            Cast(b, Vector2.Zero);
            sim.Step();
            var dashA = a.Dash;

            StepUntil(() => ha.Outcomes.Count > 0);
            sim.Step();
            Assert.AreEqual(ClashOutcome.Tied, ha.Outcomes[0].info.Outcome);
            Assert.AreEqual(ClashOutcome.Tied, hb.Outcomes[0].info.Outcome);
            Assert.AreSame(dashA, a.Dash);
            Assert.AreEqual(1f, a.Dash.ClashDamageScale);
            Assert.IsNull(b.Dash, "The breakable side of a tie is cancelled.");
        }

        [Test]
        public void UnbreakableDash_PassesABlockingDefense_WithoutHittingTheDefender()
        {
            var (a, ha) = Spawn(sim, 0, Vector2.Zero, 2);
            var (b, hb) = Spawn(sim, 1, new Vector2(300f, 0f), 1);
            ha.Unbreakable = true;
            sim.ApplyDefense(b, b, 4, 5f, 360f, ParryKind.None, hb);
            Cast(a, new Vector2(600f, 0f));
            sim.Step();
            var dashA = a.Dash;

            StepUntil(() => ha.Outcomes.Count > 0);
            Assert.AreEqual(ClashOutcome.Lost, ha.Outcomes[0].info.Outcome);
            Assert.AreSame(dashA, a.Dash, "A block neither stops nor reflects an unbreakable dash.");
            Assert.AreEqual(0.5f, a.Dash.ClashDamageScale, 1e-6f);
            StepUntil(() => a.Dash == null);
            Assert.Greater(a.Position.X, b.Position.X, "The dash went on past the defender.");
            Assert.AreEqual(b.MaxHealth, b.Health, "The defender that beat it is not hit.");
        }

        // ---- Incoming hit interceptors ----

        [Test]
        public void IncomingHit_DashHitCarriesSourceLevelAndCast_EvasionNegatesIt()
        {
            var (a, _) = Spawn(sim, 0, Vector2.Zero, 2);
            var (b, hb) = Spawn(sim, 1, new Vector2(300f, 0f), 1);
            hb.Evade = true;
            Cast(a, new Vector2(600f, 0f));
            sim.Step();
            var castA = a.Dash.Cast;

            StepUntil(() => hb.Incoming.Count > 0);
            var hit = hb.Incoming[0];
            Assert.AreSame(a, hit.Source);
            Assert.AreEqual(0, hit.AbilityIndex);
            Assert.AreEqual(2, hit.Level);
            Assert.AreEqual(castA, hit.Cast);
            Assert.IsFalse(hit.Targeted, "A dash hit is not a unit-targeted cast.");
            Assert.AreEqual(DamageSourceKind.Ability, hit.SourceKind);
            Assert.AreEqual(b.MaxHealth, b.Health, "An evaded hit deals no damage.");
        }

        [Test]
        public void IncomingHit_GrazeScalesDamage_DamageOverTimeIsNeverAsked()
        {
            var (a, ha) = Spawn(sim, 0, Vector2.Zero, 2);
            var (b, hb) = Spawn(sim, 1, new Vector2(300f, 0f), 1);
            hb.Graze = 0.5f;
            Cast(a, new Vector2(600f, 0f));
            StepUntil(() => b.Health < b.MaxHealth);
            Assert.AreEqual(1, hb.Incoming.Count);
            Assert.AreEqual(ha.Damage * 0.5f, b.MaxHealth - b.Health, 1e-3f);

            float before = b.Health;
            var prev = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.DamageOverTime;
            try { sim.ApplyDamage(a, b, 40f); }
            finally { sim.activeDamageSource = prev; }
            Assert.AreEqual(1, hb.Incoming.Count, "Damage over time never asks interceptors.");
            Assert.AreEqual(40f, before - b.Health, 1e-3f);
        }

        // ---- Kill listeners ----

        [Test]
        public void KillListener_KillerHearsTheKillOnce_WithTheKillingAbility()
        {
            var (a, ha) = Spawn(sim, 0, Vector2.Zero, 2);
            var (b, _) = Spawn(sim, 1, new Vector2(300f, 0f), 1, health: 150f);
            var (c, _) = Spawn(sim, 1, new Vector2(0f, 900f), 1);
            ha.Damage = 100f;

            sim.ApplyDamage(a, c, 50f);
            Assert.AreEqual(0, ha.Kills.Count, "A non-lethal hit is not a kill.");

            sim.ApplyDamage(a, b, 60f);
            Cast(a, new Vector2(600f, 0f));
            StepUntil(() => !b.IsAlive);
            Steps(5);

            Assert.AreEqual(1, ha.Kills.Count);
            Assert.AreEqual(b.Id, ha.Kills[0].victimId);
            Assert.AreEqual(0, ha.Kills[0].abilityIndex);
        }

        // ---- Dash target filter ----

        [Test]
        public void DashTargetFilter_PassesThroughOthers_StopsOnlyOnTheChosenTarget()
        {
            var (a, ha) = Spawn(sim, 0, Vector2.Zero, 2);
            var (other, _) = Spawn(sim, 1, new Vector2(200f, 0f), 1);
            var (prey, _) = Spawn(sim, 1, new Vector2(450f, 0f), 1);
            ha.StopOnHit = true;
            ha.HitOnlyUnitId = prey.Id;
            Cast(a, new Vector2(600f, 0f));

            StepUntil(() => a.Dash == null);
            Assert.AreEqual(other.MaxHealth, other.Health, "The filtered unit is passed through untouched.");
            Assert.Less(prey.Health, prey.MaxHealth, "The chosen target is hit.");
            Assert.Less(a.Position.X, 450f, "StopOnHit ends the dash on the chosen target.");
        }

        // ---- Snapshot ----

        [Test]
        public void DashHookState_RoundTripsSnapshot()
        {
            var (a, ha) = Spawn(sim, 0, Vector2.Zero, 2);
            var (b, _) = Spawn(sim, 1, new Vector2(800f, 0f), 3);
            ha.Unbreakable = true;
            Cast(a, new Vector2(800f, 0f));
            Cast(b, Vector2.Zero);
            StepUntil(() => ha.Outcomes.Count > 0);
            Assert.IsNotNull(a.Dash);
            Assert.AreEqual(1, a.Dash.clashedAttackIds.Count);

            var mirror = new Simulation(isAuthority: false);
            Spawn(mirror, 0, Vector2.Zero, 2);
            Spawn(mirror, 1, new Vector2(800f, 0f), 3);
            byte[] bytes;
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms)) sim.WriteState(w);
                bytes = ms.ToArray();
            }
            using (var ms = new MemoryStream(bytes))
            using (var r = new BinaryReader(ms))
                mirror.ReadState(r);

            var md = mirror.GetUnit(a.Id).Dash;
            Assert.IsNotNull(md);
            Assert.AreEqual(a.Dash.Cast, md.Cast);
            Assert.AreEqual(a.Dash.ClashDamageScale, md.ClashDamageScale);
            CollectionAssert.AreEqual(a.Dash.clashedAttackIds, md.clashedAttackIds);
        }

        [Test]
        public void ResolveDefenseInternal_PiercedRegularShieldAndAirbornePropShield_DoesNotLeakPiercedShield()
        {
            var (a, ha) = Spawn(sim, 0, Vector2.Zero, 2);
            var (b, hb) = Spawn(sim, 1, new Vector2(400f, 0f), 1);
            Assert.IsNotNull(sim.ApplyDefense(b, b, level: 1, duration: 5f, angle: 360f, ParryKind.None, hb));
            Assert.IsNotNull(sim.SpawnAirborneProp(b, MapPropKind.Car, new Vector2(200f, 0f), 0f, airDuration: 5f, peakHeight: 100f, shieldLevel: 3));

            var result = sim.ResolveDefense(b, attackLevel: 2, Vector2.UnitX, a.Position, canParry: false, out _, b.Position,
                blockedDamage: 100f, attackerAbility: ha, attacker: a);

            Assert.AreEqual(DefenseResult.Blocked, result, "LVL 3 airborne prop shield must block the LVL 2 attack after LVL 1 regular shield is pierced.");
            Assert.IsNull(b.FindModifier<DefenseModifier>(), "Pierced LVL 1 regular shield must be removed.");
            Assert.AreEqual(0, hb.DefenseBlockedCount, "Pierced regular shield must not receive OnDefenseBlocked from the airborne prop block.");
            Assert.AreEqual(0, hb.Outcomes.Count, "Pierced regular shield must not leak into ReportDefenseClash.");
        }

        [Test]
        public void ServerInputQueue_MonotonicViewTick_BlocksDownwardSpoofing()
        {
            var u = sim.Spawn(0, Vector2.Zero, 2000f, 310f, Loadouts.Valencina);
            Steps(30); // sim.Tick == 30
            var queue = new ServerInputQueue();

            // Normal frame at ViewTick 26 -> PressLag = 4.
            queue.Enqueue(new InputFrame(1, Order.Move(new Vector2(100f, 0f)), viewTick: 26.0));
            queue.ApplyTick(sim, u);
            Assert.AreEqual(4, u.PressLag);

            // Next tick (31): spoofed downward ViewTick 10 must clamp to monotonic floor 26 -> PressLag = 5, not 21.
            sim.Step();
            queue.Enqueue(new InputFrame(2, Order.Move(new Vector2(200f, 0f)), viewTick: 10.0));
            queue.ApplyTick(sim, u);
            Assert.AreEqual(5, u.PressLag, "Downward-spoofed ViewTick must not increase PressLag past monotonic maxViewTick.");

            // Next tick (32): spoofed future ViewTick 999 clamps to current tick (PressLag 0) without poisoning monotonic floor.
            sim.Step();
            queue.Enqueue(new InputFrame(3, Order.Move(new Vector2(300f, 0f)), viewTick: 999.0));
            queue.ApplyTick(sim, u);
            Assert.AreEqual(0, u.PressLag);

            // Next tick (33): legitimate ViewTick 28 still works (not poisoned by 999).
            sim.Step();
            queue.Enqueue(new InputFrame(4, Order.Move(new Vector2(400f, 0f)), viewTick: 28.0));
            queue.ApplyTick(sim, u);
            Assert.AreEqual(5, u.PressLag, "Future ViewTick spoof must not poison maxViewTick.");
        }
    }
}

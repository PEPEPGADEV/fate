using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public class ProjectileCombatTests
    {
        sealed class TestProjectileAbility : Ability
        {
            public float Speed = 1200f, Distance = 1200f, Duration = 2f, Damage = 100f;
            public ProjectileParams Params = ProjectileParams.Linear(radius: 64f, level: 1);
            public bool DestroyOnParry;
            public bool SlowImmune;
            public readonly List<int> Hits = new List<int>();
            public readonly List<int> Parriers = new List<int>();
            public readonly List<ProjectileEnd> Ends = new List<ProjectileEnd>();
            public Projectile LastProjectile;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                if (target.Unit != null)
                    LastProjectile = sim.LaunchTrackingProjectile(caster, this, target.Unit, Speed, Duration, Params, slowImmune: SlowImmune);
                else
                {
                    var dir = target.Point - caster.Position;
                    LastProjectile = sim.LaunchProjectile(caster, this, dir, Speed, Distance, Duration, Params, slowImmune: SlowImmune);
                }
            }

            protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
            {
                Hits.Add(target.Id);
                sim.ApplyDamage(source, target, Damage);
            }

            protected internal override bool OnProjectileParried(Simulation sim, Unit source, Projectile projectile, Unit parrier)
            {
                Parriers.Add(parrier?.Id ?? -1);
                return DestroyOnParry;
            }

            protected internal override void OnProjectileFinish(Simulation sim, Unit source, Projectile projectile, ProjectileEnd reason) =>
                Ends.Add(reason);
        }

        Simulation sim;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }

        static byte[] Snapshot(Simulation world)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) world.WriteState(w);
            return ms.ToArray();
        }

        [Test]
        public void LinearProjectile_HitsEnemy_AppliesDamage_AndDestroysOnHit()
        {
            var a = sim.Spawn(0, Vector2.Zero, 1000f, 300f);
            var b = sim.Spawn(1, new Vector2(300f, 0f), 1000f, 300f);
            var skill = a.AddAbility(new TestProjectileAbility { Damage = 250f });

            Assert.IsTrue(sim.IssueCast(a, skill, CastTarget.At(b.Position)));
            Run(0.35);

            Assert.AreEqual(new[] { b.Id }, skill.Hits);
            Assert.AreEqual(750f, b.Health);
            Assert.AreEqual(0, sim.Projectiles.Count);
            Assert.AreEqual(new[] { ProjectileEnd.Hit }, skill.Ends);
        }

        [Test]
        public void LinearProjectile_PiercingWithRehitDelay_HitsMultipleTimesOnInterval()
        {
            var a = sim.Spawn(0, Vector2.Zero, 1000f, 300f);
            var b = sim.Spawn(1, new Vector2(100f, 0f), 1000f, 300f);
            var p = ProjectileParams.Linear(radius: 150f, level: 1, destroyOnHit: false);
            p.RehitDelay = 0.2f;
            var skill = a.AddAbility(new TestProjectileAbility { Speed = 200f, Distance = 400f, Duration = 1f, Params = p });

            Assert.IsTrue(sim.IssueCast(a, skill, CastTarget.At(new Vector2(400f, 0f))));
            Run(0.6);

            Assert.GreaterOrEqual(skill.Hits.Count, 2);
            Assert.Less(b.Health, 850f);
        }

        [Test]
        public void LinearProjectile_BlockedByEqualDefense_PiercesAndBreaksLowerDefense()
        {
            var a = sim.Spawn(0, Vector2.Zero, 1000f, 300f);
            var b = sim.Spawn(1, new Vector2(200f, 0f), 1000f, 300f);
            Simulation.Face(b, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(b, b, level: 2, duration: 2f, angle: 180f, ParryKind.None);

            var skill1 = a.AddAbility(new TestProjectileAbility { Params = ProjectileParams.Linear(64f, level: 2) });
            Assert.IsTrue(sim.IssueCast(a, skill1, CastTarget.At(b.Position)));
            Run(0.25);
            Assert.AreEqual(1000f, b.Health, "equal LVL defense blocks");
            Assert.AreEqual(new[] { ProjectileEnd.Blocked }, skill1.Ends);

            var skill2 = a.AddAbility(new TestProjectileAbility { Params = ProjectileParams.Linear(64f, level: 3) });
            Assert.IsTrue(sim.IssueCast(a, skill2, CastTarget.At(b.Position)));
            Run(0.25);
            Assert.AreEqual(900f, b.Health, "higher LVL pierces");
            Assert.AreEqual(new[] { ProjectileEnd.Hit }, skill2.Ends);
            Assert.IsEmpty(b.Modifiers, "pierced defense is broken");
        }

        [Test]
        public void LinearProjectile_ParriedByReflectDefense_FlipsTeamAndHitsOriginalSource()
        {
            var a = sim.Spawn(0, Vector2.Zero, 1000f, 300f);
            var b = sim.Spawn(1, new Vector2(250f, 0f), 1000f, 300f);
            Simulation.Face(b, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(b, b, level: 1, duration: 2f, angle: 180f, ParryKind.Reflect);

            var skill = a.AddAbility(new TestProjectileAbility { Distance = 1000f, Damage = 150f });
            Assert.IsTrue(sim.IssueCast(a, skill, CastTarget.At(b.Position)));
            Run(0.6);

            Assert.AreEqual(1000f, b.Health, "parrier takes no damage");
            Assert.AreEqual(850f, a.Health, "reflected projectile flies back and hits its original caster");
            Assert.AreEqual(new[] { b.Id }, skill.Parriers);
            Assert.AreEqual(new[] { a.Id }, skill.Hits);
        }

        [Test]
        public void TrackingProjectile_PingPongsOnParry_AndGoesLinearWhenSenderDead()
        {
            var a = sim.Spawn(0, Vector2.Zero, 1000f, 300f);
            var b = sim.Spawn(1, new Vector2(300f, 0f), 1000f, 300f);
            Simulation.Face(b, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(b, b, level: 1, duration: 2f, angle: 180f, ParryKind.Reflect);

            var skill = a.AddAbility(new TestProjectileAbility { Speed = 1000f, Duration = 2f, Damage = 200f, Params = ProjectileParams.Tracking(b.Id, 64f, 1) });
            Assert.IsTrue(sim.IssueCast(a, skill, CastTarget.On(b)));
            // Move caster perpendicular so only a re-homed tracking projectile hits them.
            sim.IssueMove(a, new Vector2(0f, 200f));
            Run(0.8);

            Assert.AreEqual(1000f, b.Health);
            Assert.AreEqual(800f, a.Health, "parried tracking projectile re-homed on its sender");

            // Now test when sender dies before parry: projectile turns linear instead of homing.
            var c = sim.Spawn(0, Vector2.Zero, 1000f, 300f);
            var d = sim.Spawn(1, new Vector2(300f, 0f), 1000f, 300f);
            Simulation.Face(d, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(d, d, level: 1, duration: 2f, angle: 180f, ParryKind.Reflect);
            var skill2 = c.AddAbility(new TestProjectileAbility { Speed = 1000f, Duration = 2f, Params = ProjectileParams.Tracking(d.Id, 64f, 1) });
            Assert.IsTrue(sim.IssueCast(c, skill2, CastTarget.On(d)));
            Run(0.1);
            sim.ApplyDamage(d, c, 2000f); // sender dies while projectile is mid-flight
            Run(0.25);
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.IsTrue(sim.Projectiles[0].Parried);
            Assert.AreEqual(-1, sim.Projectiles[0].TargetUnitId, "turns linear when sender is dead");
        }

        [Test]
        public void ProjectileVsProjectile_ClashesByLevel()
        {
            var a = sim.Spawn(0, Vector2.Zero, 1000f, 300f);
            var b = sim.Spawn(1, new Vector2(400f, 0f), 1000f, 300f);
            var sa = a.AddAbility(new TestProjectileAbility { Params = ProjectileParams.Linear(64f, level: 2) });
            var sb = b.AddAbility(new TestProjectileAbility { Params = ProjectileParams.Linear(64f, level: 2) });

            sim.IssueCast(a, sa, CastTarget.At(b.Position));
            sim.IssueCast(b, sb, CastTarget.At(a.Position));
            Run(0.3);
            Assert.AreEqual(0, sim.Projectiles.Count, "equal LVL projectiles shatter each other");
            Assert.AreEqual(new[] { ProjectileEnd.Collide }, sa.Ends);
            Assert.AreEqual(new[] { ProjectileEnd.Collide }, sb.Ends);

            // Higher LVL pierces lower LVL and continues to hit.
            var sc = a.AddAbility(new TestProjectileAbility { Params = ProjectileParams.Linear(64f, level: 3), Damage = 120f });
            var sd = b.AddAbility(new TestProjectileAbility { Params = ProjectileParams.Linear(64f, level: 1) });
            sim.IssueCast(a, sc, CastTarget.At(b.Position));
            sim.IssueCast(b, sd, CastTarget.At(a.Position));
            Run(0.45);
            Assert.AreEqual(new[] { ProjectileEnd.Collide }, sd.Ends);
            Assert.AreEqual(new[] { ProjectileEnd.Hit }, sc.Ends);
            Assert.AreEqual(880f, b.Health);
        }

        [Test]
        public void BookW_DeflectsEqualAndLowerProjectiles_EndsOnEqual_PassesHigherThrough()
        {
            var ikki = sim.Spawn(0, new Vector2(300f, 0f), 2000f, 300f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, Vector2.Zero, 2000f, 300f);
            Simulation.Face(ikki, -Vector2.UnitX, instant: true); // Book W retreats toward +X

            // Open book (slot 5) and cast Book W (slot 1, LVL 1).
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));

            // Equal LVL 1 projectile -> deflected ~90 deg aside, team flipped to Ikki, Book W ends with Parried.
            var eqSkill = enemy.AddAbility(new TestProjectileAbility { Speed = 2000f, Distance = 1200f, SlowImmune = true, Params = ProjectileParams.Linear(64f, level: 1) });
            Assert.IsTrue(sim.IssueCast(enemy, eqSkill, CastTarget.At(ikki.Position)));
            Run(0.35);

            Assert.AreEqual(2000f, ikki.Health, "Book W spares Ikki from deflected projectile");
            Assert.AreEqual(DashEnd.Parried, ikki.LastDashEnd, "equal LVL projectile ends Book W");
            Assert.AreEqual(1, sim.Projectiles.Count);
            var p = sim.Projectiles[0];
            Assert.IsTrue(p.Parried);
            Assert.AreEqual(ikki.Team, p.Team);
            Assert.That(Vector2.Dot(p.Direction, Vector2.UnitX), Is.EqualTo(0f).Within(0.05f), "deflected 90 deg aside");

            // Higher LVL 3 projectile -> passes through Book W without clashing it, and area projectile skips Ikki (IsDirectOnly).
            sim = new Simulation();
            ikki = sim.Spawn(0, new Vector2(250f, 0f), 2000f, 300f, Loadouts.Ikki);
            enemy = sim.Spawn(1, Vector2.Zero, 2000f, 300f);
            Simulation.Face(ikki, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            var hiSkill = enemy.AddAbility(new TestProjectileAbility { Speed = 2000f, Distance = 1200f, SlowImmune = true, Params = ProjectileParams.Linear(64f, level: 3) });
            Assert.IsTrue(sim.IssueCast(enemy, hiSkill, CastTarget.At(ikki.Position)));
            Run(0.2);

            Assert.IsNotNull(ikki.Dash, "higher LVL projectile passes through Book W without cancelling it");
            Assert.AreEqual(2000f, ikki.Health, "area projectile skips DirectOnly Book W");
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.IsFalse(sim.Projectiles[0].Parried);

            // Lower LVL 1 projectile vs boosted Book W (LVL 2) -> deflects projectile AND Book W continues!
            sim = new Simulation();
            ikki = sim.Spawn(0, new Vector2(250f, 0f), 2000f, 300f, Loadouts.Ikki);
            enemy = sim.Spawn(1, Vector2.Zero, 2000f, 300f);
            Simulation.Face(ikki, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(IkkiF.StanceTime + 0.05); // F raises Book W to LVL 2
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));
            var loSkill = enemy.AddAbility(new TestProjectileAbility { Speed = 2000f, Distance = 1200f, SlowImmune = true, Params = ProjectileParams.Linear(64f, level: 1) });
            Assert.IsTrue(sim.IssueCast(enemy, loSkill, CastTarget.At(ikki.Position)));
            Run(0.2);

            Assert.IsNotNull(ikki.Dash, "lower LVL projectile lets Book W continue");
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.IsTrue(sim.Projectiles[0].Parried);
            Assert.AreEqual(ikki.Team, sim.Projectiles[0].Team);
        }

        [Test]
        public void ProjectileVsDash_ClashesByLevel_AndRespectsZenitsuFullDashFloor()
        {
            var a = sim.Spawn(0, Vector2.Zero, 2000f, 300f);
            var b = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Ikki);
            Simulation.Face(b, -Vector2.UnitX, instant: true);

            // Ikki W dash (LVL 1) vs LVL 1 projectile -> equal clash cancels both!
            Assert.IsTrue(sim.Apply(b, Order.Cast(1, Vector2.Zero)));
            Run(IkkiW.StanceTime + 0.01); // W dash starts
            var skill = a.AddAbility(new TestProjectileAbility { Speed = 2000f, Params = ProjectileParams.Linear(64f, level: 1) });
            Assert.IsTrue(sim.IssueCast(a, skill, CastTarget.At(b.Position)));
            Run(0.15);
            Assert.AreEqual(DashEnd.Collide, b.LastDashEnd);
            Assert.AreEqual(new[] { ProjectileEnd.Collide }, skill.Ends);

            // Zenitsu full-charge Q (LVL 2) wins clash against LVL 1 projectile, destroying it without taking damage.
            sim = new Simulation();
            var z = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);
            var shooter = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 300f);
            var pSkill = shooter.AddAbility(new TestProjectileAbility { Speed = 2000f, Params = ProjectileParams.Linear(64f, level: 1) });
            Assert.IsTrue(sim.Apply(z, Order.Cast(0, new Vector2(1200f, 0f))));
            Run(3.01); // full charge Q releases (LVL 2)
            Assert.IsTrue(sim.IssueCast(shooter, pSkill, CastTarget.At(z.Position)));
            Run(0.3);
            Assert.AreEqual(DashEnd.Completed, z.LastDashEnd, "full-charge LVL 2 Zenitsu dash beats LVL 1 projectile and continues");
            Assert.AreEqual(new[] { ProjectileEnd.Collide }, pSkill.Ends, "LVL 1 projectile is destroyed by LVL 2 dash clash");
            Assert.AreEqual(2000f, z.Health, "destroyed LVL 1 projectile must not damage LVL 2 dasher");

            // With LightningForm, LVL 2 Zenitsu Q still destroys LVL 1 projectile cleanly in clash.
            sim = new Simulation();
            z = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);
            sim.AddTalentCurrency(z, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(z, ZenitsuTalents.LightningForm));
            shooter = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 300f);
            pSkill = shooter.AddAbility(new TestProjectileAbility { Speed = 2000f, Params = ProjectileParams.Linear(64f, level: 1) });
            Assert.IsTrue(sim.Apply(z, Order.Cast(0, new Vector2(1200f, 0f))));
            Run(3.01); // full charge Q releases (LVL 2)
            Assert.IsTrue(sim.IssueCast(shooter, pSkill, CastTarget.At(z.Position)));
            Run(0.3);
            Assert.AreEqual(2000f, z.Health, "destroyed LVL 1 projectile must not damage LVL 2 dasher");
            Assert.AreEqual(new[] { ProjectileEnd.Collide }, pSkill.Ends);
            Assert.AreEqual(DashEnd.Completed, z.LastDashEnd);
        }

        [Test]
        public void IkkiD_SlowsAttackingProjectile_AndRespectsParriedTeam()
        {
            var shooter = sim.Spawn(1, Vector2.Zero, 2000f, 300f);
            var ikki = sim.Spawn(0, new Vector2(400f, 0f), 2000f, 300f, Loadouts.Ikki);
            var skill = shooter.AddAbility(new TestProjectileAbility { Speed = 1000f, Distance = 1000f, Params = ProjectileParams.Linear(64f, level: 1) });
            Assert.IsTrue(sim.IssueCast(shooter, skill, CastTarget.At(ikki.Position)));
            Run(0.2);
            Assert.AreEqual(1, sim.Projectiles.Count);
            Assert.That(sim.Projectiles[0].Traveled, Is.LessThan(60f), "Ikki D slows incoming attacking projectile by 85%");
            Assert.Greater(IkkiD.Of(ikki).CooldownRemaining, 10f);
        }

        [Test]
        public void AttackingProjectiles_RoundTripThroughSnapshots()
        {
            var a = sim.Spawn(0, Vector2.Zero, 1000f, 300f, Loadouts.Ikki);
            var b = sim.Spawn(1, new Vector2(200f, 0f), 1000f, 300f, Loadouts.Ikki);
            Simulation.Face(b, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(b, b, level: 3, duration: 2f, angle: 180f, ParryKind.Reflect);
            sim.LaunchProjectile(a, a.Abilities[2], Vector2.UnitX, 1000f, 1000f, 2f,
                ProjectileParams.Linear(radius: 72f, level: 3, destroyOnHit: false), slowImmune: true);
            Run(0.25); // parried by b's defense

            var mirror = new Simulation(isAuthority: false);
            using (var r = new BinaryReader(new MemoryStream(Snapshot(sim)))) mirror.ReadState(r);

            Assert.AreEqual(1, mirror.Projectiles.Count);
            var mp = mirror.Projectiles[0];
            Assert.AreEqual(b.Team, mp.Team);
            Assert.IsTrue(mp.Parried);
            Assert.AreEqual(b.Id, mp.SenderId);
            Assert.AreEqual(3, mp.Params.Level);
            Assert.AreEqual(72f, mp.Params.Radius);
            Assert.IsFalse(mp.Params.DestroyOnHit);
        }
    }
}

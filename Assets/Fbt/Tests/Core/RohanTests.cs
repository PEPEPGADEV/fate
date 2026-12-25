using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class RohanTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnRohan(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 1950f, 325f, Loadouts.Rohan);

        static int AbilityIndexOf(Unit u, Ability a)
        {
            for (int i = 0; i < u.Abilities.Count; i++)
                if (u.Abilities[i] == a) return i;
            return -1;
        }

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds) + 1;
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        [Test]
        public void Stand_SharesHealth_SplitsAoE_ProxiesAutoAttacks_NoDBlock()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(280f, 0f), 2000f, 320f, Loadouts.Ikki);

            var standCtrl = RohanStandController.Of(rohan);
            Assert.IsNotNull(standCtrl);
            Assert.IsFalse(standCtrl.IsPassive, "Rohan D must be active Heaven's Door Command Book (while managing Stand passively)");
            Assert.IsTrue(standCtrl.ShouldOpenCommandBookOnPress(sim, rohan), "Pressing D without a prepared command must open the Command Book");
            var slots = Loadouts.Slots(Loadouts.Rohan);
            Assert.AreEqual(AbilityIndexOf(rohan, standCtrl), slots[3], "D slot must map to RohanStandController");

            // Summon Stand via self-cast F (Inspiration)
            var f = RohanF.Of(rohan);
            int fIdx = AbilityIndexOf(rohan, f);
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(fIdx, rohan.Id, rohan.Position)));
            StepSeconds(sim, f.CastTime + 0.04f);

            var stand = standCtrl.GetActiveStand(sim);
            Assert.IsNotNull(stand, "Heaven's Door must summon when Rohan casts a skill");
            Assert.AreEqual(Loadouts.RohanStand, stand.Loadout);
            Assert.AreEqual(0.30f, stand.MagicResistance, 1e-4f);
            Assert.AreEqual(rohan.Health, stand.Health, 1e-3f);

            // Same-tick AoE hitting both Rohan and Heaven's Door splits 50/50
            float hpBefore = rohan.Health;
            sim.ApplyMagicalDamage(enemy, rohan, 200f);
            sim.ApplyMagicalDamage(enemy, stand, 200f);
            // 100 raw to Rohan (10% MR = 90) + 100 raw to Stand (30% MR = 70) = 160 total (instead of 180 + 140 = 320)
            Assert.AreEqual(hpBefore - 160f, rohan.Health, 1.5f, "Same-tick AoE on Rohan + Stand must split 50/50");
            Assert.AreEqual(rohan.Health, stand.Health, 1e-3f);

            // Stand proxies auto-attacks at 280 u (> melee 150 u, <= 340 u Stand range)
            float enemyHpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(rohan, Order.AttackUnit(enemy.Id, enemy.Position)));
            StepSeconds(sim, Simulation.HeroAttackPoint + 0.08f);
            Assert.Less(enemy.Health, enemyHpBefore, "Heaven's Door must proxy Rohan's basic attacks up to 340 u");
        }

        [Test]
        public void RipPageE_TargetedMelee_StunsKnocksBackRipsRandomQwer_NoRecast_RespectsShield()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(140f, 0f), 2000f, 320f, Loadouts.Ikki);

            var e = RohanE.Of(rohan);
            Assert.IsNotNull(e);
            Assert.AreEqual(1, e.CombatLevel);
            Assert.AreEqual(12f, e.Cooldown, 1e-3f);
            int eIdx = AbilityIndexOf(rohan, e);

            float enemyHp0 = enemy.Health;
            float enemyX0 = enemy.Position.X;
            float rohanX0 = rohan.Position.X;
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(eIdx, enemy.Id, enemy.Position)));
            StepSeconds(sim, e.CastTime + 0.04f);

            // Grab connected: Rohan is now slowly ripping the page across the entire 0.50 s stun!
            Assert.IsTrue(e.IsRipping, "E must enter active page-ripping phase across the 0.50 s stun");
            Assert.IsTrue(enemy.IsStunned, "E must stun target for 0.5 s");
            Assert.IsNull(enemy.Knockback, "Victim must stay in front of Rohan while page is being ripped, not knocked away prematurely");
            Assert.Less(enemy.Health, enemyHp0, "E grab contact must deal initial damage share");
            Assert.Greater(e.CooldownRemaining, 10f, "E must go straight on cooldown with no recast");

            // While ripping, Rohan stays planted in place
            float hpMidRip = enemy.Health;
            sim.Apply(rohan, Order.Move(new Vector2(-400f, 0f)));
            StepSeconds(sim, 0.18f);
            Assert.AreEqual(rohanX0, rohan.Position.X, 1e-3f, "Rohan must stay planted while ripping the page");
            Assert.IsTrue(e.IsRipping);

            // Wait for the 0.50 s rip to complete -> SNAP! Burst damage + knockback + disabled QWER slot
            StepSeconds(sim, 0.30f);
            Assert.IsFalse(e.IsRipping, "Rip phase must end right when the 0.50 s stun completes");
            Assert.Less(enemy.Health, hpMidRip, "Tear snap must deal remaining burst damage");
            Assert.IsNotNull(enemy.Knockback, "E must sharply knock the enemy back right when the page snaps free");

            RohanRippedPageModifier ripMod = null;
            for (int i = 0; i < enemy.Modifiers.Count; i++)
                if (enemy.Modifiers[i] is RohanRippedPageModifier m) ripMod = m;
            Assert.IsNotNull(ripMod, "E must apply RohanRippedPageModifier on rip completion");
            Assert.AreEqual(1, ripMod.Count, "Rip must disable 1 basic QWER skill");
            Assert.IsTrue(ripMod.TryGetSlot(0, out int firstAbIdx, out int firstHudSlot, out float firstRem, out _));
            Assert.That(firstHudSlot, Is.EqualTo(0).Or.EqualTo(1).Or.EqualTo(2).Or.EqualTo(5), "Ripped skill must be Q/W/E/R");
            Assert.AreEqual(e.DisableDuration, firstRem, 0.25f);
            Assert.IsTrue(enemy.IsAbilityDisabled(firstAbIdx), "Ripped slot must report disabled");

            // Wait for knockback to finish and verify displacement + disabled skill
            StepSeconds(sim, 0.22f);
            Assert.Greater(enemy.Position.X, enemyX0 + 80f, "E must jolt victim sharply backward on rip snap");
            Assert.IsFalse(enemy.IsStunned);
            Assert.IsFalse(sim.Apply(enemy, Order.Cast(firstAbIdx, rohan.Position)), "Disabled QWER skill must be rejected");

            // Interrupt-safety: stunning Rohan mid-rip aborts cleanly without knockback or ripping a skill
            var simInt = new Simulation();
            var rohanInt = SpawnRohan(simInt, 0, Vector2.Zero);
            var enemyInt = simInt.Spawn(1, new Vector2(140f, 0f), 2000f, 320f, Loadouts.Ikki);
            var allyInterrupter = simInt.Spawn(1, new Vector2(-120f, 0f), 2000f, 320f, Loadouts.Bruno);
            var eInt = RohanE.Of(rohanInt);
            Assert.IsTrue(simInt.Apply(rohanInt, Order.CastOn(AbilityIndexOf(rohanInt, eInt), enemyInt.Id, enemyInt.Position)));
            StepSeconds(simInt, eInt.CastTime + 0.08f);
            Assert.IsTrue(eInt.IsRipping);
            simInt.ApplyModifier<StunModifier>(rohanInt, allyInterrupter, 0.6f);
            StepSeconds(simInt, 0.55f);
            Assert.IsFalse(eInt.IsRipping, "Stunning Rohan mid-rip must abort the page rip");
            Assert.AreEqual(140f, enemyInt.Position.X, 1e-2f, "Aborted rip must not apply finish knockback");
            for (int i = 0; i < enemyInt.Modifiers.Count; i++)
                Assert.IsNotInstanceOf<RohanRippedPageModifier>(enemyInt.Modifiers[i], "Aborted rip must not disable a skill");

            // LVL 1 shield blocks E
            var sim2 = new Simulation();
            var rohan2 = SpawnRohan(sim2, 0, Vector2.Zero);
            var shielded = sim2.Spawn(1, new Vector2(140f, 0f), 2000f, 320f, Loadouts.Ikki);
            sim2.ApplyDefense(shielded, shielded, level: 1, duration: 2f, angle: 360f, parry: ParryKind.None);
            var e2 = RohanE.Of(rohan2);
            Assert.IsTrue(sim2.Apply(rohan2, Order.CastOn(AbilityIndexOf(rohan2, e2), shielded.Id, shielded.Position)));
            StepSeconds(sim2, e2.CastTime + 0.04f);
            Assert.AreEqual(2000f, shielded.Health, 1e-3f, "LVL 1 shield must block Rohan E");
            Assert.IsFalse(shielded.IsStunned);
            Assert.IsFalse(e2.IsRipping);
        }

        sealed class TestLinearProjectile : Ability
        {
            public int Hits;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                var p = ProjectileParams.Linear(radius: 75f, level: 1, destroyOnHit: true);
                sim.LaunchProjectile(caster, this, target.Point - caster.Position, speed: 2000f, distance: 800f, duration: 1f, p);
            }
            protected internal override void OnProjectileHit(Simulation sim, Unit caster, Projectile proj, Unit target)
            {
                Hits++;
                sim.ApplyDamage(caster, target, 150f);
            }
        }

        sealed class TestDashSkill : Ability
        {
            public int Hits;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                var dir = Simulation.SafeDirection(caster.Position, target.Point, caster.Facing, out _);
                var p = new DashParams
                {
                    HitRadius = 90f,
                    Level = 1,
                    StopOnHit = true,
                    Duration = 0.4f,
                };
                sim.StartDash(caster, this, caster.Position + dir * 600f, 2000f, p);
            }
            protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
            {
                Hits++;
                sim.ApplyDamage(caster, target, 150f);
            }
        }

        sealed class TestTargetedSkill : Ability
        {
            public override bool RequiresUnitTarget => true;
            public override float UnitCastRange => 600f;
            public override DamageKind DamageKind => DamageKind.Magical;
            protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
                target.Unit != null && target.Unit.IsAlive && target.Unit.Team != caster.Team;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                if (target.Unit != null) sim.ApplyDamage(caster, target.Unit, 100f);
            }
        }

        sealed class TestGroundAoeSkill : Ability
        {
            public override bool AimOnHudClick => true;
            public override DamageKind DamageKind => DamageKind.Magical;
            public override float RangeHint => 800f;
            public override float AreaHint => 220f;
            public int Casts;
            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) => Casts++;
        }

        [Test]
        public void SafetyLockR_AlsoFiltersSharedCompanionHitsUntilDispel()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = SpawnRohan(sim, 1, new Vector2(260f, 0f));
            var f = RohanF.Of(enemy);
            Assert.IsTrue(sim.Apply(enemy, Order.CastOn(AbilityIndexOf(enemy, f), enemy.Id, enemy.Position)));
            StepSeconds(sim, f.CastTime + 0.04f);
            var attacker = RohanStandController.Of(enemy).GetActiveStand(sim);
            Assert.IsNotNull(attacker);
            var r = RohanR.Of(rohan);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(AbilityIndexOf(rohan, r), enemy.Position)));
            StepSeconds(sim, r.CastTime + 0.16f);
            var stand = RohanStandController.Of(rohan).GetActiveStand(sim);
            Assert.IsNotNull(stand);
            Assert.IsTrue(sim.IsHarmPrevented(attacker, stand));
            float before = rohan.Health;
            sim.ApplyDamage(attacker, rohan, 100f);
            Assert.AreEqual(before, rohan.Health);
            sim.Dispel(enemy, strong: true);
            Assert.IsFalse(sim.IsHarmPrevented(attacker, stand));
            sim.ApplyDamage(attacker, rohan, 100f);
            Assert.Less(rohan.Health, before);
        }

        [Test]
        public void SafetyLockR_StunsAndBlocksAttacks_ProjectilesAndDashesPassThrough_BlocksTargetedAndAoe()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(260f, 0f), 2000f, 320f, Loadouts.Proto);
            var projAb = enemy.AddAbility(new TestLinearProjectile());
            var dashAb = enemy.AddAbility(new TestDashSkill());
            var tgtAb = enemy.AddAbility(new TestTargetedSkill());
            var aoeAb = enemy.AddAbility(new TestGroundAoeSkill());

            var r = RohanR.Of(rohan);
            Assert.IsNotNull(r);
            Assert.AreEqual(2, r.CombatLevel);
            Assert.IsFalse(r.RequiresUnitTarget, "Rohan R must be a non-targeted point Stand dash");
            Assert.AreEqual(24f, r.Cooldown, 1e-3f);
            Assert.AreEqual(440f, r.DashDistance, 1e-3f);
            int rIdx = AbilityIndexOf(rohan, r);

            float enemyHp0 = enemy.Health;
            float enemyX0 = enemy.Position.X;
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(rIdx, enemy.Position)));
            // Mid-windup: Heaven's Door should be preparing in front of Rohan
            sim.Step();
            var rushingStand = RohanStandController.Of(rohan).GetActiveStand(sim);
            Assert.IsNotNull(rushingStand);
            Assert.AreEqual(RohanStandAction.RushToTarget, RohanStandCore.Of(rushingStand).Action);
            Assert.Less(rushingStand.Position.X, enemyX0 - 80f, "Heaven's Door must launch from Rohan and dash into the enemy");

            // After cast time, Stand starts dashing toward the target point before contacting the enemy.
            StepSeconds(sim, r.CastTime + 0.02f);
            Assert.IsTrue(r.IsDashing || r.IsFlexing, "Heaven's Door must dash toward the aimed point after windup");

            // Step right onto impact (260 u at 1950 u/s reaches contact in ~0.05 s) so initial knockback is active.
            StepSeconds(sim, 0.06f);

            Assert.Less(enemy.Health, enemyHp0, "R must deal INT-scaled magical damage");
            Assert.IsTrue(enemy.IsStunned, "R must stun target for 1.0 s");
            Assert.IsNotNull(enemy.Knockback, "Heaven's Door slam must knock the enemy back on impact");
            Assert.IsTrue(r.IsFlexing, "Rohan must be locked in flex pose while Heaven's Door executes R");
            Assert.IsTrue(sim.IsHarmPrevented(enemy, rohan), "R must apply Safety Lock preventing harming Rohan");
            var stand = RohanStandController.Of(rohan).GetActiveStand(sim);
            Assert.IsNotNull(stand, "Heaven's Door must appear to open the enemy like a book");
            Assert.IsTrue(sim.IsHarmPrevented(enemy, stand), "Safety Lock must also protect Rohan's Stand");

            // While Heaven's Door executes R (1.0 s), Rohan MUST NOT move and Stand lands micro-knockbacks + finisher knockback
            float rohanX0 = rohan.Position.X;
            sim.Apply(rohan, Order.Move(new Vector2(-400f, 0f)));
            // Right after weak initial slam (0.10 s): light knockback only (< 80 u)
            StepSeconds(sim, 0.08f);
            float xAfterInitial = enemy.Position.X;
            Assert.Greater(xAfterInitial, enemyX0 + 30f, "Initial R slam must nudge the enemy back lightly");
            Assert.Less(xAfterInitial, enemyX0 + 80f, "Initial R slam knockback must be weaker than the finisher");

            // Mid-flurry (0.46 s): Stand micro-punches push the enemy further while Rohan stays planted
            StepSeconds(sim, 0.42f);
            Assert.AreEqual(rohanX0, rohan.Position.X, 1e-3f, "Rohan must stay planted flexing while Heaven's Door performs R");
            Assert.IsTrue(r.IsFlexing);
            Assert.Greater(r.FlurryBeatsDone, 1, "Stand flurry must land micro-punch beats during R");
            float xMidFlurry = enemy.Position.X;
            Assert.Greater(xMidFlurry, xAfterInitial + 25f, "Stand micro-punches must apply micro-knockbacks during R");

            // Wait for remaining 1.0 s stun, finisher knockback (0.86 s + 0.16 s), and flex to end while Safety Lock (6 s) remains active
            StepSeconds(sim, 0.65f);
            Assert.IsFalse(r.IsFlexing, "Rohan must regain control once Heaven's Door finishes R");
            Assert.Greater(enemy.Position.X, xMidFlurry + 100f, "R Stand finisher must apply a strong finishing knockback");
            Assert.IsFalse(enemy.IsStunned);
            Assert.IsTrue(sim.IsHarmPrevented(enemy, rohan));

            // Stop buffered move so Rohan stays at X <= 0 for Safety Lock projectile/dash tests
            sim.Apply(rohan, Order.Stop());
            rohan.Position = Vector2.Zero;

            // 1. Auto-attack against Rohan and Stand is rejected
            Assert.IsFalse(sim.Apply(enemy, Order.AttackUnit(rohan.Id, rohan.Position)), "Enemy must not auto-attack Rohan under Safety Lock");
            Assert.IsFalse(sim.Apply(enemy, Order.AttackUnit(stand.Id, stand.Position)), "Enemy must not auto-attack Rohan's Stand under Safety Lock");

            // 2. Targeted spell on Rohan is rejected
            int tgtIdx = AbilityIndexOf(enemy, tgtAb);
            Assert.IsFalse(sim.Apply(enemy, Order.CastOn(tgtIdx, rohan.Id, rohan.Position)), "Targeted spells on Rohan must be rejected");

            // 3. AoE aimed so Rohan is inside expected radius is rejected, while AoE aimed away succeeds
            int aoeIdx = AbilityIndexOf(enemy, aoeAb);
            Assert.IsFalse(sim.Apply(enemy, Order.Cast(aoeIdx, new Vector2(100f, 0f))), "AoE covering Rohan must be rejected");
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(aoeIdx, new Vector2(700f, 0f))), "AoE away from Rohan must still cast");
            Assert.AreEqual(1, aoeAb.Casts);

            // 4. Projectile aimed straight through Rohan passes harmlessly through him
            float rohanHpBefore = rohan.Health;
            int projIdx = AbilityIndexOf(enemy, projAb);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(projIdx, rohan.Position)));
            StepSeconds(sim, 0.35f);
            Assert.AreEqual(0, projAb.Hits, "Projectile must fly through Rohan without hitting");
            Assert.AreEqual(rohanHpBefore, rohan.Health, 1e-3f);

            // 5. Dash aimed straight through Rohan passes through without hitting or stopping on him
            int dashIdx = AbilityIndexOf(enemy, dashAb);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(dashIdx, new Vector2(-300f, 0f))));
            StepSeconds(sim, 0.35f);
            Assert.AreEqual(0, dashAb.Hits, "Dash must fly through Rohan without hitting");
            Assert.Less(enemy.Position.X, -50f, "Dash must pass straight past Rohan instead of stopping on him");
            Assert.AreEqual(rohanHpBefore, rohan.Health, 1e-3f);
        }

        [Test]
        public void InspirationF_AppliesToAllyOrSelf_DispelsDebuffs_GrantsSpeedAndAllStats()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(520f, 0f), 2000f, 320f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(900f, 0f), 2000f, 320f, Loadouts.Bruno);

            var f = RohanF.Of(rohan);
            Assert.IsNotNull(f);
            Assert.AreEqual(20f, f.Cooldown, 1e-3f);
            Assert.AreEqual(600f, f.CastRange, 1e-3f);
            int fIdx = AbilityIndexOf(rohan, f);

            // Debuff ally with stun
            sim.ApplyModifier<StunModifier>(ally, enemy, 3.0f);
            Assert.IsTrue(ally.IsStunned);

            float str0 = ally.Strength;
            float agi0 = ally.Agility;
            float int0 = ally.Intelligence;
            float ms0 = ally.CurrentMoveSpeed;

            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(fIdx, ally.Id, ally.Position)));
            StepSeconds(sim, f.CastTime + 0.04f);

            Assert.IsFalse(ally.IsStunned, "Inspiration must dispel debuffs on target");
            Assert.AreEqual(ms0 + f.MoveSpeedBonus, ally.CurrentMoveSpeed, 1e-3f, "Inspiration must grant move speed bonus");
            Assert.AreEqual(str0 + f.AllStatsBonus, ally.Strength, 1e-3f, "Inspiration must grant STR bonus");
            Assert.AreEqual(agi0 + f.AllStatsBonus, ally.Agility, 1e-3f, "Inspiration must grant AGI bonus");
            Assert.AreEqual(int0 + f.AllStatsBonus, ally.Intelligence, 1e-3f, "Inspiration must grant INT bonus");

            // Also works on self!
            f.CooldownRemaining = 0f;
            float rStr0 = rohan.Strength;
            float rMs0 = rohan.CurrentMoveSpeed;
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(fIdx, rohan.Id, rohan.Position)));
            StepSeconds(sim, f.CastTime + 0.04f);
            Assert.AreEqual(rMs0 + f.MoveSpeedBonus, rohan.CurrentMoveSpeed, 1e-3f, "Inspiration must work on Rohan himself");
            Assert.AreEqual(rStr0 + f.AllStatsBonus, rohan.Strength, 1e-3f);
        }

        [Test]
        public void Snapshot_RoundTripsAllRohanState()
        {
            var src = new Simulation();
            var rohan = SpawnRohan(src, 0, Vector2.Zero);
            var enemy = src.Spawn(1, new Vector2(150f, 0f), 2000f, 320f, Loadouts.Ikki);

            var e = RohanE.Of(rohan);
            var r = RohanR.Of(rohan);
            var f = RohanF.Of(rohan);

            // Trigger E (active grab-rip -> snapshot mid-rip), finish rip, then R (flex + safety lock -> snapshot mid-flex), then F (inspiration)
            Assert.IsTrue(src.Apply(rohan, Order.CastOn(AbilityIndexOf(rohan, e), enemy.Id, enemy.Position)));
            StepSeconds(src, e.CastTime + 0.08f);
            Assert.IsTrue(e.IsRipping);

            // Round-trip snapshot while mid-rip
            byte[] midRipBytes;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                src.WriteState(w);
                midRipBytes = ms.ToArray();
            }
            var dstRip = new Simulation();
            using (var ms = new MemoryStream(midRipBytes))
            using (var rdr = new BinaryReader(ms))
                dstRip.ReadState(rdr);
            var dstRipE = RohanE.Of(dstRip.GetUnit(rohan.Id));
            Assert.IsTrue(dstRipE.IsRipping);
            Assert.AreEqual(e.RipVictimId, dstRipE.RipVictimId);
            Assert.AreEqual(e.RipRemaining, dstRipE.RipRemaining, 1e-4f);

            // Finish E rip, cast F (self-buff), then cast R so Rohan is mid-flex for the full snapshot
            StepSeconds(src, e.StunDuration + 0.05f);
            Assert.IsFalse(e.IsRipping);
            Assert.IsTrue(src.Apply(rohan, Order.CastOn(AbilityIndexOf(rohan, f), rohan.Id, rohan.Position)));
            StepSeconds(src, f.CastTime + 0.04f);
            Assert.IsTrue(src.Apply(rohan, Order.Cast(AbilityIndexOf(rohan, r), enemy.Position)));
            StepSeconds(src, r.CastTime + 0.02f);
            Assert.IsTrue(r.IsDashing, "Heaven's Door must enter Stand dash after R cast time");

            // Round-trip snapshot mid-dash (verifies RohanR.IsDashing serialization).
            byte[] midDashBytes;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                src.WriteState(w);
                midDashBytes = ms.ToArray();
            }
            var dstDash = new Simulation();
            using (var ms = new MemoryStream(midDashBytes))
            using (var rdr = new BinaryReader(ms))
                dstDash.ReadState(rdr);
            Assert.IsTrue(RohanR.Of(dstDash.GetUnit(rohan.Id)).IsDashing);

            // Advance until Stand connects (even if IkkiD slowed the dash clock) so Rohan enters flex pose.
            for (int tick = 0; tick < TestTime.Ticks(1.5f) && !r.IsFlexing; tick++)
                src.Step();
            Assert.IsTrue(r.IsFlexing);

            byte[] bytes;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                src.WriteState(w);
                bytes = ms.ToArray();
            }

            var dst = new Simulation();
            using (var ms = new MemoryStream(bytes))
            using (var rdr = new BinaryReader(ms))
                dst.ReadState(rdr);

            var dstRohan = dst.GetUnit(rohan.Id);
            var dstEnemy = dst.GetUnit(enemy.Id);
            Assert.IsNotNull(dstRohan);
            Assert.IsNotNull(dstEnemy);
            Assert.AreEqual(RohanStandController.Of(rohan).StandUnitId, RohanStandController.Of(dstRohan).StandUnitId);
            Assert.IsNotNull(RohanStandController.Of(dstRohan).GetActiveStand(dst));
            Assert.IsTrue(RohanR.Of(dstRohan).IsFlexing);
            Assert.AreEqual(r.FlexRemaining, RohanR.Of(dstRohan).FlexRemaining, 1e-4f);
            Assert.AreEqual(r.FlurryVictimId, RohanR.Of(dstRohan).FlurryVictimId);
            Assert.AreEqual(r.FlurryBeatsDone, RohanR.Of(dstRohan).FlurryBeatsDone);
            Assert.IsTrue(dst.IsHarmPrevented(dstEnemy, dstRohan));
            Assert.AreEqual(rohan.CurrentMoveSpeed, dstRohan.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(rohan.Intelligence, dstRohan.Intelligence, 1e-3f);
        }

        [Test]
        public void BeautifulArtT_ConeGazeSilenceMute_DurationAndFilters()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            // Inside 150 deg / 700 u cone, facing Rohan
            var lookingInCone = sim.Spawn(1, new Vector2(520f, 180f), 2000f, 320f, Loadouts.Ikki);
            Simulation.Face(lookingInCone, Vector2.Normalize(rohan.Position - lookingInCone.Position), instant: true);
            Assert.IsTrue(sim.TryAddItem(lookingInCone, ItemId.BlinkDagger));
            int blinkSlot = lookingInCone.FindItemSlot(ItemId.BlinkDagger);

            // Near cone edge (70 deg < 75 deg half-angle, distance 660 u <= 700 u), facing Rohan
            float edgeRad = 70f * (MathF.PI / 180f);
            var nearEdge = sim.Spawn(1, new Vector2(MathF.Cos(edgeRad) * 660f, MathF.Sin(edgeRad) * 660f), 2000f, 320f, Loadouts.Ikki);
            Simulation.Face(nearEdge, Vector2.Normalize(rohan.Position - nearEdge.Position), instant: true);

            // Inside cone, facing AWAY from Rohan
            var facingAway = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 320f, Loadouts.Ikki);
            Simulation.Face(facingAway, Vector2.UnitX, instant: true);

            // Outside cone angle (95 deg > 75 deg half-angle), facing Rohan
            float outRad = 95f * (MathF.PI / 180f);
            var outsideAngle = sim.Spawn(1, new Vector2(MathF.Cos(outRad) * 350f, MathF.Sin(outRad) * 350f), 2000f, 320f, Loadouts.Ikki);
            Simulation.Face(outsideAngle, Vector2.Normalize(rohan.Position - outsideAngle.Position), instant: true);

            // Beyond range (760 u > 700 u), facing Rohan
            var outOfRange = sim.Spawn(1, new Vector2(760f, 0f), 2000f, 320f, Loadouts.Ikki);
            Simulation.Face(outOfRange, -Vector2.UnitX, instant: true);

            var t = RohanT.Of(rohan);
            Assert.IsNotNull(t);
            Assert.AreEqual(AbilityIndexOf(rohan, t), Loadouts.Slots(Loadouts.Rohan)[6], "T slot must map to RohanT");
            Assert.AreEqual(150f, t.ConeAngle, 1e-3f);
            Assert.AreEqual(700f, t.ConeRange, 1e-3f);
            Assert.AreEqual(3.0f, t.Duration, 1e-3f);

            int tIdx = AbilityIndexOf(rohan, t);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(tIdx, new Vector2(500f, 0f))));
            StepSeconds(sim, t.CastTime + 0.04f);
            Assert.IsTrue(t.IsShowingArt, "RohanT must enter active 3 s art-showing state");

            // After 0.70 s: still building gaze, not yet turned into a book
            StepSeconds(sim, 0.70f);
            Assert.IsNull(RohanArtBookModifier.Of(lookingInCone), "Must require full 1.0 s of looking before silencing");
            Assert.IsTrue(t.TryGetGazeProgress(lookingInCone.Id, out float prog, out bool isLooking, out bool trig));
            Assert.IsTrue(isLooking);
            Assert.IsFalse(trig);
            Assert.Greater(prog, 0.65f);

            // After 0.35 s more (total ~1.05 s): looking enemies in cone turn into books!
            StepSeconds(sim, 0.35f);
            var bookMod = RohanArtBookModifier.Of(lookingInCone);
            Assert.IsNotNull(bookMod, "Enemy looking for >= 1.0 s in cone must get RohanArtBookModifier");
            Assert.AreEqual(2.0f, bookMod.Remaining, 0.15f);
            Assert.IsTrue(lookingInCone.IsSilenced);
            Assert.IsFalse(sim.Apply(lookingInCone, Order.Cast(0, rohan.Position)), "Book-faced enemy must be silenced (cannot cast skills)");
            Assert.IsFalse(sim.Apply(lookingInCone, Order.UseItem(blinkSlot, new Vector2(200f, 0f))), "Book-faced enemy must be muted (cannot use items)");

            Assert.IsNotNull(RohanArtBookModifier.Of(nearEdge), "Enemy at 70 deg / 660 u inside 150 deg / 700 u cone must also be affected");
            Assert.IsNull(RohanArtBookModifier.Of(facingAway), "Enemy looking away must not be affected");
            Assert.IsNull(RohanArtBookModifier.Of(outsideAngle), "Enemy outside 150 deg cone must not be affected");
            Assert.IsNull(RohanArtBookModifier.Of(outOfRange), "Enemy beyond 700 u must not be affected");

            // After remaining ~2.0 s, T ends naturally and debuff expires cleanly
            StepSeconds(sim, 2.05f);
            Assert.IsFalse(t.IsShowingArt, "RohanT must end after 3.0 s");
            Assert.IsNull(RohanArtBookModifier.Of(lookingInCone), "Book-Face Silence+Mute must expire after 2.0 s");
            Assert.IsFalse(lookingInCone.IsSilenced);
        }

        [Test]
        public void BeautifulArtT_WindupAimSurvivesSnapshotAndChannelStart()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var t = RohanT.Of(rohan);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(AbilityIndexOf(rohan, t), Vector2.UnitX * 500f)));
            StepSeconds(sim, t.CastTime * 0.5f);
            Assert.AreSame(t, rohan.Casting);
            Assert.IsTrue(sim.Apply(rohan, Order.Aim(Vector2.UnitY * 500f)));

            var copy = new Simulation();
            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                    sim.WriteState(writer);
                stream.Position = 0;
                using (var reader = new BinaryReader(stream))
                    copy.ReadState(reader);
            }
            foreach (var world in new[] { sim, copy })
            {
                StepSeconds(world, t.CastTime);
                var owner = world.GetUnit(rohan.Id);
                Assert.IsTrue(RohanT.Of(owner).IsShowingArt);
                Assert.Greater(owner.Facing.Y, 0.99f, "Opening the page must keep the last windup aim.");
            }
        }

        [Test]
        public void BeautifulArtT_LookAwayResetHalfSecond_AndRotationDuringCast()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var shortLookAway = sim.Spawn(1, new Vector2(360f, 0f), 2000f, 320f, Loadouts.Ikki);
            var longLookAway = sim.Spawn(1, new Vector2(420f, 80f), 2000f, 320f, Loadouts.Ikki);
            Simulation.Face(shortLookAway, Vector2.Normalize(rohan.Position - shortLookAway.Position), instant: true);
            Simulation.Face(longLookAway, Vector2.Normalize(rohan.Position - longLookAway.Position), instant: true);

            var t = RohanT.Of(rohan);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(AbilityIndexOf(rohan, t), new Vector2(500f, 0f))));
            StepSeconds(sim, t.CastTime + 0.03f);
            Assert.IsTrue(t.IsShowingArt);

            // Both stare for 0.60 s
            StepSeconds(sim, 0.60f);
            Assert.IsNull(RohanArtBookModifier.Of(shortLookAway));
            Assert.IsNull(RohanArtBookModifier.Of(longLookAway));

            // Both turn away for 0.30 s (< 0.5 s): timer must NOT reset!
            Simulation.Face(shortLookAway, Vector2.UnitX, instant: true);
            Simulation.Face(longLookAway, Vector2.UnitX, instant: true);
            StepSeconds(sim, 0.30f);

            // shortLookAway turns back -> only needs ~0.40 s more to hit 1.0 s!
            Simulation.Face(shortLookAway, Vector2.Normalize(rohan.Position - shortLookAway.Position), instant: true);
            // longLookAway stays looking away for 0.25 s more (total 0.55 s >= 0.5 s) -> resets!
            StepSeconds(sim, 0.25f);
            Assert.IsFalse(t.TryGetGazeProgress(longLookAway.Id, out float resetProg, out _, out _) && resetProg > 0.01f,
                "Looking away for >= 0.5 s must reset the gaze timer to 0");

            // longLookAway turns back now, while shortLookAway finishes its remaining 0.15 s -> triggers!
            Simulation.Face(longLookAway, Vector2.Normalize(rohan.Position - longLookAway.Position), instant: true);
            StepSeconds(sim, 0.20f);
            Assert.IsNotNull(RohanArtBookModifier.Of(shortLookAway), "Short look-away (< 0.5 s) must preserve accumulated gaze");
            Assert.IsNull(RohanArtBookModifier.Of(longLookAway), "Reset enemy must start from 0 and not trigger after only 0.20 s");

            // After 0.55 s more (total 0.75 s since reset): still not triggered
            StepSeconds(sim, 0.55f);
            Assert.IsNull(RohanArtBookModifier.Of(longLookAway), "Reset enemy still needs full 1.0 s of fresh gaze");

            // After 0.30 s more (total 1.05 s since reset): now triggers!
            StepSeconds(sim, 0.30f);
            Assert.IsNotNull(RohanArtBookModifier.Of(longLookAway), "Reset enemy must trigger after a fresh 1.0 s of staring");

            // Verify Rohan can smoothly rotate while casting T via Order.Aim to catch a hero to the north!
            var simRot = new Simulation();
            var rRot = SpawnRohan(simRot, 0, Vector2.Zero);
            var northEnemy = simRot.Spawn(1, new Vector2(0f, 400f), 2000f, 320f, Loadouts.Ikki);
            Simulation.Face(northEnemy, -Vector2.UnitY, instant: true);
            var tRot = RohanT.Of(rRot);
            Assert.IsTrue(simRot.Apply(rRot, Order.Cast(AbilityIndexOf(rRot, tRot), new Vector2(500f, 0f))));
            StepSeconds(simRot, tRot.CastTime + 0.03f);
            Assert.IsTrue(tRot.IsShowingArt);
            Assert.IsTrue(tRot.CanSteerActive(rRot));

            // Aim north while holding the sheet
            Assert.IsTrue(simRot.Apply(rRot, Order.Aim(new Vector2(0f, 500f))));
            StepSeconds(simRot, 1.35f);
            Assert.Greater(rRot.Facing.Y, 0.90f, "Rohan must rotate toward Aim orders while holding his art");
            Assert.IsNotNull(RohanArtBookModifier.Of(northEnemy), "Rotating the cone onto northEnemy must trigger Book-Face");
        }

        [Test]
        public void BeautifulArtT_MasterDispel_InterruptSafety_AndSnapshot()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(320f, 0f), 2000f, 320f, Loadouts.Ikki);
            var master = sim.SpawnMaster(enemy, Loadouts.Rin);
            master.MasterMana = 5;
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.BlinkDagger));
            int blinkSlot = enemy.FindItemSlot(ItemId.BlinkDagger);

            var t = RohanT.Of(rohan);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(AbilityIndexOf(rohan, t), enemy.Position)));
            StepSeconds(sim, t.CastTime + 0.03f);
            StepSeconds(sim, 0.50f);

            // Snapshot mid-channel with partial gaze progress
            byte[] midBytes;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                sim.WriteState(w);
                midBytes = ms.ToArray();
            }
            var dstMid = new Simulation();
            using (var ms = new MemoryStream(midBytes))
            using (var rdr = new BinaryReader(ms))
                dstMid.ReadState(rdr);
            var dstT = RohanT.Of(dstMid.GetUnit(rohan.Id));
            Assert.IsTrue(dstT.IsShowingArt);
            Assert.AreEqual(t.ActiveRemaining, dstT.ActiveRemaining, 1e-4f);
            Assert.IsTrue(dstT.TryGetGazeProgress(enemy.Id, out float dstProg, out bool dstLooking, out _));
            Assert.IsTrue(dstLooking);
            Assert.Greater(dstProg, 0.45f);

            // Finish 1.0 s gaze -> Book-Face applied
            StepSeconds(sim, 0.55f);
            Assert.IsNotNull(RohanArtBookModifier.Of(enemy));
            Assert.IsFalse(sim.Apply(enemy, Order.UseItem(blinkSlot, new Vector2(600f, 0f))));

            // Snapshot with active RohanArtBookModifier
            byte[] bookBytes;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                sim.WriteState(w);
                bookBytes = ms.ToArray();
            }
            var dstBook = new Simulation();
            using (var ms = new MemoryStream(bookBytes))
            using (var rdr = new BinaryReader(ms))
                dstBook.ReadState(rdr);
            Assert.IsNotNull(RohanArtBookModifier.Of(dstBook.GetUnit(enemy.Id)));
            Assert.IsTrue(dstBook.GetUnit(enemy.Id).IsSilenced);

            // Master casts SealRecoveryBurst (E, index 2) while hero is silenced+muted -> dispels Book-Face!
            var sealE = SealRecoveryBurst.Of(master);
            Assert.IsNotNull(sealE);
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(AbilityIndexOf(master, sealE), enemy.Position).WithMaster(true)));
            Assert.IsNull(RohanArtBookModifier.Of(enemy), "Master dispel must immediately remove RohanArtBookModifier");
            Assert.IsFalse(enemy.IsSilenced);
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(blinkSlot, new Vector2(650f, 0f))), "After Master dispel, enemy must regain items immediately");

            // Stop cancels RohanT early cleanly (after 0.5 s active)
            Assert.IsTrue(t.IsShowingArt);
            Assert.IsTrue(sim.Apply(rohan, Order.Stop()));
            Assert.IsFalse(t.IsShowingArt, "Stop order must cancel RohanT early after 0.5 s");

            // Cannot cancel RohanT before 0.5 s via Stop or recast T; CAN cancel via recast T at 0.5 s+
            t.CooldownRemaining = 0f;
            int tIdx = AbilityIndexOf(rohan, t);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(tIdx, new Vector2(400f, 0f))));
            StepSeconds(sim, t.CastTime + 0.25f);
            Assert.IsTrue(t.IsShowingArt);
            Assert.IsFalse(t.CanCancelNow, "RohanT must not be cancellable before 0.5 s");
            sim.Apply(rohan, Order.Stop());
            Assert.IsTrue(t.IsShowingArt, "Early Stop before 0.5 s must not cancel RohanT");
            sim.Apply(rohan, Order.Cast(tIdx, new Vector2(400f, 0f)));
            Assert.IsTrue(t.IsShowingArt, "Early recast T before 0.5 s must not cancel RohanT");
            StepSeconds(sim, 0.30f);
            Assert.IsTrue(t.CanCancelNow, "RohanT must become cancellable after 0.5 s");
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(tIdx, new Vector2(400f, 0f))));
            Assert.IsFalse(t.IsShowingArt, "Recast T after 0.5 s must cancel RohanT cleanly");

            // Stunning Rohan cancels RohanT cleanly
            t.CooldownRemaining = 0f;
            var stunner = sim.Spawn(1, new Vector2(-150f, 0f), 2000f, 320f, Loadouts.Bruno);
            Assert.IsTrue(sim.Apply(rohan, Order.Cast(AbilityIndexOf(rohan, t), new Vector2(400f, 0f))));
            StepSeconds(sim, t.CastTime + 0.04f);
            Assert.IsTrue(t.IsShowingArt);
            sim.ApplyModifier<StunModifier>(rohan, stunner, 0.5f);
            StepSeconds(sim, 0.05f);
            Assert.IsFalse(t.IsShowingArt, "Stunning Rohan must interrupt RohanT");
        }

        [Test]
        public void ScruffThrowW_SelfAndAllyVectorThrow_DistanceUpTo500_LandingAoEDamageAnd50PctSlow()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(180f, 0f), 2000f, 320f, Loadouts.Ikki);
            var enemy1 = sim.Spawn(1, new Vector2(0f, 300f), 2000f, 320f, Loadouts.Ikki);
            var enemy2 = sim.Spawn(1, new Vector2(80f, 340f), 2000f, 320f, Loadouts.Bruno);
            var farEnemy = sim.Spawn(1, new Vector2(0f, 700f), 2000f, 320f, Loadouts.Ikki);

            var w = RohanW.Of(rohan);
            Assert.IsNotNull(w);
            Assert.AreEqual(AbilityIndexOf(rohan, w), Loadouts.Slots(Loadouts.Rohan)[1], "W slot must map to RohanW");
            Assert.AreEqual(500f, w.MaxThrowDistance, 1e-3f);
            Assert.AreEqual(50f, w.SlowPercent, 1e-3f);
            Assert.AreEqual(1.5f, w.SlowDuration, 1e-3f);

            int wIdx = AbilityIndexOf(rohan, w);
            float rohanHp0 = rohan.Health;
            float e1Hp0 = enemy1.Health;
            float e2Hp0 = enemy2.Health;
            float farHp0 = farEnemy.Health;
            float e1Speed0 = enemy1.CurrentMoveSpeed;

            // Self-throw north by custom shorter distance (280 u < 500 u)
            var selfLand = new Vector2(0f, 280f);
            Assert.IsTrue(sim.Apply(rohan, Order.CastUnitVector(wIdx, rohan.Id, selfLand, MathF.PI * 0.5f)));
            StepSeconds(sim, w.CastTime + 0.04f);

            var carry = RohanThrowCarryModifier.Of(rohan);
            Assert.IsNotNull(carry, "W must attach RohanThrowCarryModifier during scruff-grab");
            Assert.AreEqual(RohanThrowCarryModifier.ThrowPhase.GrabHold, carry.Phase);
            Assert.Greater(sim.UnitHeight(rohan), 5f, "Grabbed unit must be lifted by the scruff");

            // Advance into flight phase and verify airborne parabolic height
            StepSeconds(sim, w.GrabHoldDuration + 0.08f);
            Assert.AreEqual(RohanThrowCarryModifier.ThrowPhase.Flight, carry.Phase);
            Assert.Greater(sim.UnitHeight(rohan), 50f, "Thrown unit must fly along an elevated arc");

            // Complete flight and verify landing position, AoE damage, and 50% slow for 1.5 s
            StepSeconds(sim, 0.45f);
            Assert.IsNull(RohanThrowCarryModifier.Of(rohan), "Carry modifier must finish on landing");
            Assert.AreEqual(0f, rohan.Position.X, 2f);
            Assert.AreEqual(280f, rohan.Position.Y, 2f, "Custom vector distance (280 u) must be respected");
            Assert.AreEqual(rohanHp0, rohan.Health, 1e-3f, "Self-throw must not damage Rohan");
            Assert.IsNull(RohanThrowSlowModifier.Of(rohan), "Self-throw must not slow Rohan");

            Assert.Less(enemy1.Health, e1Hp0, "Landing AoE must damage enemy1");
            Assert.Less(enemy2.Health, e2Hp0, "Landing AoE must damage enemy2");
            Assert.AreEqual(farHp0, farEnemy.Health, 1e-3f, "Enemy outside landing radius must not take damage");

            var slow1 = RohanThrowSlowModifier.Of(enemy1);
            var slow2 = RohanThrowSlowModifier.Of(enemy2);
            Assert.IsNotNull(slow1, "Landing AoE must slow enemy1");
            Assert.IsNotNull(slow2, "Landing AoE must slow enemy2");
            Assert.AreEqual(50f, slow1.SlowPercent, 1e-3f);
            Assert.AreEqual(e1Speed0 * 0.5f, enemy1.CurrentMoveSpeed, 1.5f, "Slow must reduce move speed by 50%");

            // Slow expires after 1.5 s
            StepSeconds(sim, 1.55f);
            Assert.IsNull(RohanThrowSlowModifier.Of(enemy1), "50% slow must expire after 1.5 s");
            Assert.AreEqual(e1Speed0, enemy1.CurrentMoveSpeed, 1.5f);

            // Ally throw attempting 900 u -> clamped to 500 u max distance, ally unharmed
            w.CooldownRemaining = 0f;
            rohan.Position = Vector2.Zero;
            ally.Position = new Vector2(180f, 0f);
            var allyTargetEnemy = sim.Spawn(1, new Vector2(680f, 0f), 2000f, 320f, Loadouts.Ikki);
            float allyHp0 = ally.Health;
            float ateHp0 = allyTargetEnemy.Health;
            Assert.IsTrue(sim.Apply(rohan, Order.CastUnitVector(wIdx, ally.Id, new Vector2(1080f, 0f), 0f)));
            StepSeconds(sim, w.CastTime + w.GrabHoldDuration + 0.55f);
            Assert.AreEqual(680f, ally.Position.X, 2f, "Throw distance > 500 must clamp to exactly 500 u");
            Assert.AreEqual(allyHp0, ally.Health, 1e-3f, "Ally must not be damaged by Rohan W");
            Assert.IsNull(RohanThrowSlowModifier.Of(ally), "Ally must not be slowed by Rohan W");
            Assert.Less(allyTargetEnemy.Health, ateHp0, "Enemies at ally landing zone must take damage");
            Assert.IsNotNull(RohanThrowSlowModifier.Of(allyTargetEnemy), "Enemies at ally landing zone must be slowed");
        }

        [Test]
        public void ScruffThrowW_EnemyThrow_HitsThrownEnemyAndBystanders_PendingChasePreservesVector()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            // Enemy initially outside 450 u cast range (at 560 u) -> triggers chase!
            var enemy = sim.Spawn(1, new Vector2(560f, 0f), 2000f, 320f, Loadouts.Ikki);
            var bystander = sim.Spawn(1, new Vector2(560f, 420f), 2000f, 320f, Loadouts.Bruno);

            var w = RohanW.Of(rohan);
            int wIdx = AbilityIndexOf(rohan, w);
            float enemyHp0 = enemy.Health;
            float bystanderHp0 = bystander.Health;

            // Cast north (+Y) by 420 u while out of range: Rohan chases into 450 u range and still throws north by 420 u!
            var desiredLand = enemy.Position + new Vector2(0f, 420f);
            Assert.IsTrue(sim.Apply(rohan, Order.CastUnitVector(wIdx, enemy.Id, desiredLand, MathF.PI * 0.5f)));
            Assert.IsTrue(rohan.HasPendingCast, "Out-of-range W must queue pending chase cast");
            Assert.IsTrue(rohan.PendingCastIsVector, "Pending cast must preserve vector flag");

            // Step long enough for Rohan to walk 110 u (~0.35 s), wind up, grab, fly, and land
            StepSeconds(sim, 1.35f);
            Assert.AreEqual(560f, enemy.Position.X, 3f);
            Assert.AreEqual(420f, enemy.Position.Y, 3f, "Chased pending vector cast must throw in the chosen angle & distance");
            Assert.Less(enemy.Health, enemyHp0, "Thrown enemy must take landing damage");
            Assert.Less(bystander.Health, bystanderHp0, "Nearby enemy at landing zone must also take damage");
            Assert.IsNotNull(RohanThrowSlowModifier.Of(enemy), "Thrown enemy must receive 50% slow");
            Assert.IsNotNull(RohanThrowSlowModifier.Of(bystander), "Bystander enemy must receive 50% slow");
        }

        [Test]
        public void ScruffThrowW_InterruptSafety_ShieldReactionCharmComboStandStunAndDispel()
        {
            // 1. LVL 1 shield blocks enemy grab
            var sim1 = new Simulation();
            var rohan1 = SpawnRohan(sim1, 0, Vector2.Zero);
            var shielded = sim1.Spawn(1, new Vector2(220f, 0f), 2000f, 320f, Loadouts.Ikki);
            sim1.ApplyDefense(shielded, shielded, level: 1, duration: 2f, angle: 360f, parry: ParryKind.None);
            var w1 = RohanW.Of(rohan1);
            Assert.IsTrue(sim1.Apply(rohan1, Order.CastUnitVector(AbilityIndexOf(rohan1, w1), shielded.Id, new Vector2(600f, 0f), 0f)));
            StepSeconds(sim1, w1.CastTime + 0.60f);
            Assert.AreEqual(220f, shielded.Position.X, 1e-2f, "LVL 1 defense must block Rohan W enemy grab");
            Assert.AreEqual(2000f, shielded.Health, 1e-3f);

            // 2. Reaction Charm (stun-guarded) prevents enemy grab/throw
            var sim2 = new Simulation();
            var rohan2 = SpawnRohan(sim2, 0, Vector2.Zero);
            var charmed = sim2.Spawn(1, new Vector2(220f, 0f), 2000f, 320f, Loadouts.Ikki);
            var charm = sim2.ApplyModifier<ReactionCharmModifier>(charmed, charmed, 4f);
            charm.StunGuardActive = true;
            var w2 = RohanW.Of(rohan2);
            Assert.IsTrue(sim2.Apply(rohan2, Order.CastUnitVector(AbilityIndexOf(rohan2, w2), charmed.Id, new Vector2(600f, 0f), 0f)));
            StepSeconds(sim2, w2.CastTime + 0.60f);
            Assert.IsNull(RohanThrowCarryModifier.Of(charmed), "Reaction Charm must prevent enemy grab/throw");
            Assert.AreEqual(220f, charmed.Position.X, 1e-2f);

            // 3. Stunning Heaven's Door mid-GrabHold aborts cleanly before launch (no throw, no landing AoE)
            var sim3 = new Simulation();
            var rohan3 = SpawnRohan(sim3, 0, Vector2.Zero);
            var enemy3 = sim3.Spawn(1, new Vector2(200f, 0f), 2000f, 320f, Loadouts.Ikki);
            var stunner3 = sim3.Spawn(1, new Vector2(120f, 80f), 2000f, 320f, Loadouts.Bruno);
            var w3 = RohanW.Of(rohan3);
            Assert.IsTrue(sim3.Apply(rohan3, Order.CastUnitVector(AbilityIndexOf(rohan3, w3), enemy3.Id, new Vector2(700f, 0f), 0f)));
            StepSeconds(sim3, w3.CastTime + 0.04f);
            Assert.IsNotNull(RohanThrowCarryModifier.Of(enemy3));
            var stand3 = RohanStandController.Of(rohan3).GetActiveStand(sim3);
            Assert.IsNotNull(stand3);
            sim3.ApplyModifier<StunModifier>(stand3, stunner3, 0.8f);
            StepSeconds(sim3, 0.65f);
            Assert.IsNull(RohanThrowCarryModifier.Of(enemy3), "Stunning Stand during GrabHold must abort throw");
            Assert.AreEqual(200f, enemy3.Position.X, 1e-2f, "Aborted throw must not launch target");
            Assert.AreEqual(2000f, enemy3.Health, 1e-3f, "Aborted throw must not trigger landing AoE");

            // 4. Dispelling enemy stun during GrabHold aborts cleanly
            var sim4 = new Simulation();
            var rohan4 = SpawnRohan(sim4, 0, Vector2.Zero);
            var enemy4 = sim4.Spawn(1, new Vector2(200f, 0f), 2000f, 320f, Loadouts.Ikki);
            var w4 = RohanW.Of(rohan4);
            Assert.IsTrue(sim4.Apply(rohan4, Order.CastUnitVector(AbilityIndexOf(rohan4, w4), enemy4.Id, new Vector2(700f, 0f), 0f)));
            StepSeconds(sim4, w4.CastTime + 0.04f);
            Assert.IsNotNull(RohanThrowCarryModifier.Of(enemy4));
            sim4.Dispel(enemy4, strong: false, buffs: false, debuffs: true);
            StepSeconds(sim4, 0.65f);
            Assert.IsNull(RohanThrowCarryModifier.Of(enemy4), "Dispelling enemy during GrabHold must cancel throw");
            Assert.AreEqual(200f, enemy4.Position.X, 1e-2f);
            Assert.AreEqual(2000f, enemy4.Health, 1e-3f);
        }

        [Test]
        public void ScruffThrowW_SnapshotRoundTrip_MidFlightAndSlow()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 320f, Loadouts.Ikki);
            var w = RohanW.Of(rohan);
            Assert.IsTrue(sim.Apply(rohan, Order.CastUnitVector(AbilityIndexOf(rohan, w), enemy.Id, new Vector2(650f, 0f), 0f)));

            // Step into mid-flight
            StepSeconds(sim, w.CastTime + w.GrabHoldDuration + 0.12f);
            var srcCarry = RohanThrowCarryModifier.Of(enemy);
            Assert.IsNotNull(srcCarry);
            Assert.AreEqual(RohanThrowCarryModifier.ThrowPhase.Flight, srcCarry.Phase);

            byte[] flightBytes;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                flightBytes = ms.ToArray();
            }
            var dstFlight = new Simulation();
            using (var ms = new MemoryStream(flightBytes))
            using (var br = new BinaryReader(ms))
                dstFlight.ReadState(br);

            var dstEnemy = dstFlight.GetUnit(enemy.Id);
            var dstCarry = RohanThrowCarryModifier.Of(dstEnemy);
            Assert.IsNotNull(dstCarry, "RohanThrowCarryModifier must survive snapshot round-trip");
            Assert.AreEqual(srcCarry.Phase, dstCarry.Phase);
            Assert.AreEqual(srcCarry.EndPos.X, dstCarry.EndPos.X, 1e-3f);
            Assert.AreEqual(sim.UnitHeight(enemy), dstFlight.UnitHeight(dstEnemy), 1e-3f);

            // Land and snapshot the slow debuff
            StepSeconds(sim, 0.45f);
            var srcSlow = RohanThrowSlowModifier.Of(enemy);
            Assert.IsNotNull(srcSlow);
            byte[] slowBytes;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                slowBytes = ms.ToArray();
            }
            var dstSlowSim = new Simulation();
            using (var ms = new MemoryStream(slowBytes))
            using (var br = new BinaryReader(ms))
                dstSlowSim.ReadState(br);
            var dstSlow = RohanThrowSlowModifier.Of(dstSlowSim.GetUnit(enemy.Id));
            Assert.IsNotNull(dstSlow, "RohanThrowSlowModifier must survive snapshot round-trip");
            Assert.AreEqual(50f, dstSlow.SlowPercent, 1e-3f);
            Assert.AreEqual(srcSlow.Remaining, dstSlow.Remaining, 1e-4f);
        }

        [Test]
        public void CommandBookD_HandExhaustion_RefillsOnlyAfterAllThreeCommandsUsed()
        {
            var sim = new Simulation { Wtf = true };
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(850f, 0f), 2500f, 320f, Loadouts.Ikki);

            var d = RohanStandController.Of(rohan);
            int dIdx = AbilityIndexOf(rohan, d);
            sim.Step();

            Assert.IsTrue(d.TryGetCommandBookState(sim, rohan, out var s0));
            Assert.AreEqual(3, s0.RemainingCommands);
            Assert.AreNotEqual(s0.Cond0, s0.Cond1);
            Assert.AreNotEqual(s0.Cond1, s0.Cond2);
            Assert.AreNotEqual(s0.Eff0, s0.Eff1);
            Assert.IsFalse(RohanBookData.PowerChoiceEnabled);

            // Casting D without a prepared command is rejected.
            Assert.IsFalse(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));

            // A stale power choice must not affect the two-word command.
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 2));
            Assert.IsFalse(d.ShouldOpenCommandBookOnPress(sim, rohan));
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));
            StepSeconds(sim, d.CastTime + 0.04f);

            Assert.IsTrue(d.TryGetCommandBookState(sim, rohan, out var s1));
            Assert.AreEqual(2, s1.RemainingCommands, "First cast must consume 1 word of each type without refilling");
            Assert.IsTrue(s1.IsCondUsed(0) && s1.IsEffUsed(0) && s1.IsPowUsed(0));
            Assert.IsFalse(sim.PrepareCommandBook(rohan, 0, 1, 1), "Used words cannot be reused before hand exhaustion");
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan), "Inscribed rule must hang on enemy");

            // The same old power index can be sent again without blocking slot II.
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 1, 1, 2));
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));
            StepSeconds(sim, d.CastTime + 0.04f);

            Assert.IsTrue(d.TryGetCommandBookState(sim, rohan, out var s2));
            Assert.AreEqual(1, s2.RemainingCommands, "Second cast must leave 1 unused set without refilling");
            Assert.AreEqual(s0.Cond1, (byte)RohanWrittenRuleModifier.Of(enemy, rohan).Condition, "New rule must replace previous rule");

            // The third command is assembled from the remaining words without another preparation order.
            Assert.IsTrue(s2.Slot2.IsReady && s2.Slot2.IsAuto);
            Assert.AreEqual(2, s2.ActiveSlot);
            Assert.AreEqual(2, s2.PreparedCondSlot);
            Assert.AreEqual(2, s2.PreparedEffSlot);
            Assert.AreEqual(2, s2.PreparedPowSlot);
            Assert.IsFalse(sim.PrepareCommandBook(rohan, 2, 2, 2));
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));
            StepSeconds(sim, d.CastTime + 0.04f);

            Assert.IsTrue(d.TryGetCommandBookState(sim, rohan, out var s3));
            Assert.AreEqual(3, s3.RemainingCommands, "Spending all 3 sets must automatically deal a fresh hand");
            Assert.AreEqual(0, s3.UsedCondMask);
            Assert.AreEqual(0, s3.UsedEffMask);
            Assert.AreEqual(0, s3.UsedPowMask);
        }

        [Test]
        public void CommandBookD_LethalPageRipCreditsRohanOnce()
        {
            var sim = new Simulation();
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 2500f, 320f, Loadouts.Ikki);
            var d = RohanStandController.Of(rohan);
            d.SetBookHandForTest(
                RohanBookCondition.FleeFromRohan, RohanBookCondition.UseCounter, RohanBookCondition.UsePig,
                RohanBookEffect.Cooldowns, RohanBookEffect.Inventory, RohanBookEffect.Doubles,
                RohanBookPower.Masterpiece, RohanBookPower.Ink, RohanBookPower.Draft);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(AbilityIndexOf(rohan, d), enemy.Id, enemy.Position)));
            StepSeconds(sim, d.CastTime + RohanBookData.ArmGraceSeconds + 0.05f);
            enemy.Health = 50f;
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            enemy.Position = Vector2.UnitX * 801f;
            sim.Step();
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            Assert.IsNull(enemy.FindModifier<RohanCommandDebuffModifier>());
            Assert.IsFalse(enemy.IsAlive);
            Assert.AreEqual(1, enemy.Deaths);
            Assert.AreEqual(1, rohan.Kills);
            int deaths = 0;
            foreach (var ev in sim.Events)
                if (ev.Kind == SimEventKind.HeroKilled && ev.UnitId == enemy.Id)
                {
                    Assert.AreEqual(rohan.Id, ev.SecondaryId);
                    deaths++;
                }
            Assert.AreEqual(1, deaths);
        }

        [Test]
        public void CommandBookD_SnapshotRoundTrip_PreservesHandActiveRuleAndDebuff()
        {
            var sim = new Simulation { Wtf = true };
            var rohan = SpawnRohan(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(700f, 0f), 2500f, 320f, Loadouts.Ikki);
            var d = RohanStandController.Of(rohan);
            int dIdx = AbilityIndexOf(rohan, d);
            d.SetBookHandForTest(
                RohanBookCondition.WatchRohan, RohanBookCondition.FleeFromRohan, RohanBookCondition.UsePig,
                RohanBookEffect.Doubles, RohanBookEffect.Circles, RohanBookEffect.Sounds,
                RohanBookPower.Ink, RohanBookPower.Draft, RohanBookPower.Masterpiece);

            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            StepSeconds(sim, d.CastTime + RohanBookData.ArmGraceSeconds + 0.8f);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 1, 1, 1));

            byte[] snap1;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                snap1 = ms.ToArray();
            }
            var dst1 = new Simulation();
            using (var ms = new MemoryStream(snap1))
            using (var br = new BinaryReader(ms))
                dst1.ReadState(br);

            var dstRohan = dst1.GetUnit(rohan.Id);
            var dstEnemy = dst1.GetUnit(enemy.Id);
            var dstD = RohanStandController.Of(dstRohan);
            Assert.IsTrue(dstD.TryGetCommandBookState(dst1, dstRohan, out var dstState));
            Assert.AreEqual(2, dstState.RemainingCommands);
            Assert.IsTrue(dstState.HasPrepared);
            Assert.AreEqual(1, dstState.PreparedCondSlot);
            Assert.AreEqual(enemy.Id, dstState.ActiveTargetUnitId);
            var dstRule = RohanWrittenRuleModifier.Of(dstEnemy, dstRohan);
            Assert.IsNotNull(dstRule, "RohanWrittenRuleModifier must survive snapshot round-trip");
            Assert.AreEqual(RohanBookCondition.WatchRohan, dstRule.Condition);
            Assert.AreEqual(RohanBookEffect.Doubles, dstRule.Effect);
            Assert.AreEqual(RohanBookPower.Ink, dstRule.Power);

            // The restored authority must continue the partially elapsed gaze timer.
            StepSeconds(dst1, 0.8f);
            StepSeconds(sim, 0.8f);
            Assert.IsNotNull(Perception.Find(dstEnemy, PerceptionEffect.Doubles));
            Assert.AreEqual(enemy.Health, dstEnemy.Health, 0.01f);
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan));
            var srcDebuff = enemy.FindModifier<RohanCommandDebuffModifier>();
            Assert.IsNotNull(srcDebuff);
            Assert.AreEqual(PerceptionEffect.Doubles, srcDebuff.Effect);
            Assert.AreEqual(RohanBookData.FixedDuration, srcDebuff.TotalDuration);

            byte[] snap2;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                snap2 = ms.ToArray();
            }
            var dst2 = new Simulation();
            using (var ms = new MemoryStream(snap2))
            using (var br = new BinaryReader(ms))
                dst2.ReadState(br);

            var dstDebuff = dst2.GetUnit(enemy.Id).FindModifier<RohanCommandDebuffModifier>();
            Assert.IsNotNull(dstDebuff);
            Assert.AreEqual(srcDebuff.Effect, dstDebuff.Effect);
            Assert.AreEqual(srcDebuff.Seed, dstDebuff.Seed);
            Assert.AreEqual(srcDebuff.TotalDuration, dstDebuff.TotalDuration);
            Assert.AreEqual(srcDebuff.Remaining, dstDebuff.Remaining, 1e-4f);
        }

        [Test]
        public void CommandBookD_RoundStartRule_DoesNotTriggerUntilEnemySeenOnce_AndResetsNextRound()
        {
            const int w = 96, h = 32;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            Array.Fill(flags, MapNavGrid.NavWalkable);
            Array.Fill(zones, MapNavGrid.ZoneArena);
            var nav = MapNavGrid.Create(w, h, cell, -3072f, -1024f, w, h, cell, flags, zones, heights);

            var sim = new Simulation { Nav = nav };
            var rohan = SpawnRohan(sim, 0, new Vector2(-2400f, 0f));
            var enemy = sim.Spawn(1, new Vector2(2400f, 0f), 2500f, 320f, Loadouts.Ikki);
            var enemyAlly = sim.Spawn(1, new Vector2(2400f, 120f), 2500f, 320f, Loadouts.Vespa);
            sim.StartMatch(new Vector2(-2400f, 0f), new Vector2(2400f, 0f), startRoundImmediately: true, buyTime: 0f);
            enemy.Position = new Vector2(2400f, 0f);
            enemyAlly.Position = new Vector2(2400f, 120f);
            rohan.Position = new Vector2(-2400f, 0f);
            sim.Step();

            Assert.IsFalse(sim.IsVisibleTo(enemy, rohan), "Enemy at opposite spawn must start in fog of war");

            var d = RohanStandController.Of(rohan);
            int dIdx = AbilityIndexOf(rohan, d);
            d.SetBookHandForTest(
                RohanBookCondition.ApproachAlly, RohanBookCondition.UsePig, RohanBookCondition.UseCounter,
                RohanBookEffect.Cursors, RohanBookEffect.Sounds, RohanBookEffect.Cooldowns,
                RohanBookPower.Ink, RohanBookPower.Ink, RohanBookPower.Ink);

            // Global top-bar inscription through fog during round start: ApproachAlly must NOT fire while unseen.
            Assert.IsTrue(d.IsGlobalTopBarCastActive(sim, rohan));
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));
            StepSeconds(sim, d.CastTime + RohanBookData.ArmGraceSeconds + 0.5f);

            var approachRule = RohanWrittenRuleModifier.Of(enemy, rohan);
            Assert.IsNotNull(approachRule, "ApproachAlly must remain dormant while enemy has never been seen");
            Assert.IsFalse(approachRule.SeenByCaster);
            Assert.IsNull(enemy.FindModifier<RohanCommandDebuffModifier>());

            // Snapshot round-trip must preserve SeenByCaster == false.
            byte[] snap;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                snap = ms.ToArray();
            }
            var copy = new Simulation { Nav = nav };
            using (var ms = new MemoryStream(snap))
            using (var br = new BinaryReader(ms))
                copy.ReadState(br);
            var copyRule = RohanWrittenRuleModifier.Of(copy.GetUnit(enemy.Id), copy.GetUnit(rohan.Id));
            Assert.IsNotNull(copyRule);
            Assert.IsFalse(copyRule.SeenByCaster, "Unseen state must survive snapshot round-trip");

            // Event-driven UsePig must ALSO stay blocked in fog before the enemy has been seen.
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.PigBrickPoint));
            int pigSlot = enemy.FindItemSlot(ItemId.PigBrickPoint);
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.FatePig));
            int fatePigSlot = enemy.FindItemSlot(ItemId.FatePig);
            d.ClearTargetCooldowns();
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 1, 1, 1));
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));
            StepSeconds(sim, d.CastTime + RohanBookData.ArmGraceSeconds + 0.1f);
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(pigSlot, enemy.Position + Vector2.UnitX * 200f)));
            sim.Step();
            Assert.IsNotNull(RohanWrittenRuleModifier.Of(enemy, rohan), "UsePig must not trigger before enemy enters Rohan's vision");
            Assert.IsNull(enemy.FindModifier<RohanCommandDebuffModifier>());

            // Once the enemy enters Rohan's vision at least once, the rule arms and triggers (even if they retreat into fog later).
            enemy.Position = new Vector2(-1400f, 0f);
            Assert.IsTrue(sim.IsVisibleTo(enemy, rohan), "Enemy within 1000 u on open nav must be visible to Rohan");
            sim.Step();
            var seenPigRule = RohanWrittenRuleModifier.Of(enemy, rohan);
            Assert.IsNotNull(seenPigRule);
            Assert.IsTrue(seenPigRule.SeenByCaster, "Seeing enemy once must unlock SeenByCaster");

            // Enemy walks back into fog and uses another Pig -> triggers now that they were seen once this round.
            enemy.Position = new Vector2(2400f, 0f);
            Assert.IsFalse(sim.IsVisibleTo(enemy, rohan));
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(fatePigSlot, enemy.Position + Vector2.UnitX * 200f)));
            sim.Step();
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan), "UsePig must trigger after enemy appeared in vision once");
            Assert.IsNotNull(enemy.FindModifier<RohanCommandDebuffModifier>());

            // Resetting the round clears seen-enemy memory so the next round starts gated again.
            sim.StartRound();
            enemy.Position = new Vector2(2400f, 0f);
            enemyAlly.Position = new Vector2(2400f, 120f);
            rohan.Position = new Vector2(-2400f, 0f);
            sim.Step();

            d.SetBookHandForTest(
                RohanBookCondition.ApproachAlly, RohanBookCondition.UsePig, RohanBookCondition.UseCounter,
                RohanBookEffect.Cursors, RohanBookEffect.Sounds, RohanBookEffect.Cooldowns,
                RohanBookPower.Ink, RohanBookPower.Ink, RohanBookPower.Ink);
            Assert.IsTrue(sim.PrepareCommandBook(rohan, 0, 0, 0));
            Assert.IsTrue(sim.Apply(rohan, Order.CastOn(dIdx, enemy.Id, enemy.Position)));
            StepSeconds(sim, d.CastTime + RohanBookData.ArmGraceSeconds + 0.5f);
            var nextRoundRule = RohanWrittenRuleModifier.Of(enemy, rohan);
            Assert.IsNotNull(nextRoundRule, "Next round must reset seen-enemy memory");
            Assert.IsFalse(nextRoundRule.SeenByCaster);

            // Bringing both enemies into vision unlocks and triggers ApproachAlly immediately.
            enemy.Position = new Vector2(-1400f, 0f);
            enemyAlly.Position = new Vector2(-1400f, 120f);
            sim.Step();
            Assert.IsNull(RohanWrittenRuleModifier.Of(enemy, rohan), "ApproachAlly must trigger once seen while near ally");
            Assert.IsNotNull(enemy.FindModifier<RohanCommandDebuffModifier>());
        }
    }
}

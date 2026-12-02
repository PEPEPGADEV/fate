using System;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class VespaTalentTests
    {
        Simulation sim;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds) { for (int i = Ticks(seconds); i > 0; i--) sim.Step(); }
        void RunCeil(double seconds)
        {
            int ticks = (int)Math.Ceiling(seconds * Simulation.TickRate - 1e-4);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        Unit SpawnVespa(int team = 0, float x = 0f, float y = 0f)
        {
            var kv = HeroData.Hero(Loadouts.VespaHero);
            return sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Vespa);
        }

        Unit SpawnIkki(int team = 1, float x = 0f, float y = 0f, float mr = 0f)
        {
            var kv = HeroData.Hero(Loadouts.IkkiHero);
            var u = sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.Ikki);
            u.MagicResistance = mr;
            if (IkkiD.Of(u) is IkkiD ikkiD) ikkiD.CooldownRemaining = 999f;
            return u;
        }

        void Unlock(Unit hero, int nodeIndex)
        {
            Assert.IsTrue(TalentCatalog.TryGetNode(hero.Loadout, nodeIndex, out var node));
            Assert.IsTrue(sim.AddTalentCurrency(hero, node.Tier, node.Cost));
            Assert.IsTrue(sim.UnlockTalent(hero, nodeIndex));
        }

        static byte[] Snapshot(Simulation s)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) s.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation s, byte[] bytes)
        {
            using var ms = new MemoryStream(bytes);
            using var r = new BinaryReader(ms);
            s.ReadState(r);
        }

        [Test]
        public void Waspsting_AmplifiesIncomingDamagePerStack_AndStacksIndependentStatDebuffsOnBurst()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnIkki(1, 250f, 0f, mr: 0f);
            float baseStr = enemy.Strength;
            float baseAgi = enemy.Agility;
            float baseInt = enemy.Intelligence;
            Unlock(v, VespaTalents.Waspsting);

            // 5 stacks of Tremor - Reverb -> +10% incoming damage taken.
            VespaD.ApplyTremor(sim, v, enemy, 5);
            Assert.AreEqual(1.10f, enemy.IncomingDamageMultiplier, 1e-4f);
            float dealt = sim.ApplyDamage(v, enemy, 100f);
            Assert.AreEqual(110f, dealt, 1e-2f);

            // Burst 5 stacks -> -10 STR/AGI/INT for 9s.
            VespaD.TriggerTremorBurst(sim, v, enemy);
            Assert.AreEqual(1.0f, enemy.IncomingDamageMultiplier, 1e-4f);
            Assert.AreEqual(baseStr - 10f, enemy.Strength, 1e-3f);
            Assert.AreEqual(baseAgi - 10f, enemy.Agility, 1e-3f);
            Assert.AreEqual(baseInt - 10f, enemy.Intelligence, 1e-3f);

            // Wait 4s, then burst 3 more stacks -> independent second debuff (-6 more = -16 total!).
            Run(4.0);
            VespaD.ApplyTremor(sim, v, enemy, 3);
            VespaD.TriggerTremorBurst(sim, v, enemy);
            Assert.AreEqual(baseStr - 16f, enemy.Strength, 1e-3f);
            Assert.AreEqual(baseAgi - 16f, enemy.Agility, 1e-3f);
            Assert.AreEqual(baseInt - 16f, enemy.Intelligence, 1e-3f);
            Assert.AreEqual(2, enemy.Modifiers.OfType<TremorReverbDebuffModifier>().Count());

            // Snapshot round-trip preserves both independent Reverb debuff instances.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.AreEqual(2, mirror.GetUnit(enemy.Id).Modifiers.OfType<TremorReverbDebuffModifier>().Count());
            Assert.AreEqual(baseAgi - 16f, mirror.GetUnit(enemy.Id).Agility, 1e-3f);

            // After 5.1s more (total 9.1s since burst #1, 5.1s since burst #2): burst #1 expires, burst #2 (-6) remains!
            Run(5.1);
            Assert.AreEqual(1, enemy.Modifiers.OfType<TremorReverbDebuffModifier>().Count());
            Assert.AreEqual(baseStr - 6f, enemy.Strength, 1e-3f);
            Assert.AreEqual(baseAgi - 6f, enemy.Agility, 1e-3f);
            Assert.AreEqual(baseInt - 6f, enemy.Intelligence, 1e-3f);

            // After 4.0s more: burst #2 expires, stats fully restored.
            Run(4.0);
            Assert.AreEqual(0, enemy.Modifiers.OfType<TremorReverbDebuffModifier>().Count());
            Assert.AreEqual(baseStr, enemy.Strength, 1e-3f);
            Assert.AreEqual(baseAgi, enemy.Agility, 1e-3f);
            Assert.AreEqual(baseInt, enemy.Intelligence, 1e-3f);

            // Heavy stacking clamps stats cleanly at 0 (never negative).
            for (int k = 0; k < 6; k++)
            {
                VespaD.ApplyTremor(sim, v, enemy, 10);
                VespaD.TriggerTremorBurst(sim, v, enemy);
            }
            Assert.AreEqual(0f, enemy.Strength, 1e-4f);
            Assert.AreEqual(0f, enemy.Agility, 1e-4f);
            Assert.AreEqual(0f, enemy.Intelligence, 1e-4f);
        }

        [Test]
        public void BeestingAndWaspsting_CoexistOnSameWing_AndBothTriggerOnApplyAndBurst()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnIkki(1, 250f, 0f, mr: 0f);
            float baseAgi = enemy.Agility;

            Unlock(v, VespaTalents.Beesting);
            Unlock(v, VespaTalents.Waspsting);

            VespaD.ApplyTremor(sim, v, enemy, 4);
            Assert.AreEqual(4, TremorModifier.Of(enemy)?.Stacks);
            Assert.AreEqual(4, VespaBleedModifier.Of(enemy)?.Stacks);
            Assert.AreEqual(9.0f, VespaBleedModifier.Of(enemy).Remaining, 0.05f);
            Assert.AreEqual(1.08f, enemy.IncomingDamageMultiplier, 1e-4f);

            VespaD.TriggerTremorBurst(sim, v, enemy);
            Assert.AreEqual(6, VespaBleedModifier.Of(enemy)?.Stacks, "Beesting bonus bleed = +2");
            Assert.AreEqual(baseAgi - 8f, enemy.Agility, 1e-3f, "Waspsting stat drop = -8");
        }

        [Test]
        public void MaximizeSpeed_ReducesFCooldownOncePerDamagingSkill_IgnoresMultiTargetBlockedAndBleed()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var e1 = SpawnIkki(1, 200f, 0f, mr: 0f);
            var e2 = SpawnIkki(1, 300f, 0f, mr: 0f);
            var f = VespaF.Of(v);
            Unlock(v, VespaTalents.MaximizeSpeed);
            Unlock(v, VespaTalents.Beesting);

            // Put F on 15s cooldown directly.
            f.CooldownRemaining = 15f;

            // 1. E hitting TWO enemies simultaneously reduces F cooldown by ONLY 1s (not 2s!).
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, new Vector2(300f, 0f))));
            RunCeil(0.11);
            Assert.AreEqual(15f - 0.11f - 1f, f.CooldownRemaining, 0.15f, "E hitting 2 targets reduces F CD by 1s total");

            // 2. Q1 dash piercing TWO enemies reduces F cooldown by ONLY 1s (not 2s!).
            f.CooldownRemaining = 15f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(800f, 0f))));
            RunCeil(0.45);
            Assert.AreEqual(15f - 0.45f - 1f, f.CooldownRemaining, 0.15f, "Q1 dash hitting 2 targets reduces F CD by 1s total");

            // 3. Q2 recast piercing TWO enemies reduces F cooldown by 1s.
            f.CooldownRemaining = 15f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, Vector2.Zero)));
            RunCeil(0.35);
            Assert.AreEqual(15f - 0.35f - 1f, f.CooldownRemaining, 0.15f, "Q2 recast hitting 2 targets reduces F CD by 1s total");

            // 4. Bleed proc damage must NOT reduce F cooldown!
            f.CooldownRemaining = 15f;
            Assert.IsNotNull(VespaBleedModifier.Of(e1));
            float hpBeforeBleed = e1.Health;
            Assert.IsTrue(sim.Apply(e1, Order.Cast(0, Vector2.Zero)));
            Assert.Less(e1.Health, hpBeforeBleed, "Bleed proc dealt damage");
            Assert.AreEqual(15f, f.CooldownRemaining, 1e-4f, "Bleed status damage must NEVER reduce F cooldown");

            // 5. Blocked skill (0 damage dealt) must NOT reduce F cooldown!
            Run(0.7);
            sim.ApplyDefense(e1, e1, 5, 5f, 360f, ParryKind.None);
            e2.Position = new Vector2(5000f, 0f);
            f.CooldownRemaining = 15f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, e1.Position)));
            RunCeil(0.11);
            Assert.AreEqual(15f - 0.11f, f.CooldownRemaining, 0.08f, "Blocked E (0 damage) must NOT reduce F cooldown");

            // 6. R2 hitting impaled victim AND line enemy reduces F cooldown by ONLY 1s total!
            sim.RemoveDefense(e1, null);
            e1.modifiers.RemoveAll(m => m is DefenseModifier);
            e1.Position = new Vector2(900f, 0f);
            e2.Position = new Vector2(450f, 0f);
            e1.Health = e1.MaxHealth;
            e2.Health = e2.MaxHealth;
            v.Position = Vector2.Zero;
            f.CooldownRemaining = 15f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, e1.Position)));
            RunCeil(0.31);
            for (int t = 0; t < 25 && VespaT.Of(v).State == VespaHarpoonState.FlyingOut; t++) sim.Step();
            Assert.AreEqual(VespaHarpoonState.Impaled, VespaT.Of(v).State);
            Assert.Less(f.CooldownRemaining, 14f, "R1 hit reduced F CD by 1s");

            // Now trigger R2 while e2 sits between impaled e1 and Vespa -> both hit, F CD reduces by ONLY 1s!
            f.CooldownRemaining = 15f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, Vector2.Zero)));
            Run(0.3);
            Assert.AreEqual(VespaHarpoonState.InHand, VespaT.Of(v).State);
            Assert.Less(e2.Health, e2.MaxHealth, "e2 was hit by return line");
            Assert.AreEqual(15f - 0.3f - 1f, f.CooldownRemaining, 0.12f, "R2 rip + return line must reduce F CD by only 1s total");
        }

        [Test]
        public void MangMastery_And_ShinMastery_ModifyMangAgilityAndShinBonuses()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnIkki(1, 250f, 0f, mr: 0f);
            float baseAgi = v.Agility;
            float baseSpd = v.MoveSpeed;

            // Activate Shin without talents: +10% DR, +50 MS, 0 Mang AGI.
            sim.ApplyDamage(v, enemy, 1000f);
            Assert.AreEqual(0.10f, v.IncomingDamageReduction, 1e-4f);
            Assert.AreEqual(baseSpd + 50f, v.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(baseAgi, v.Agility, 1e-3f);

            // Unlock Shin mastery live -> immediately +20% DR, +80 MS.
            Unlock(v, VespaTalents.ShinMastery);
            Assert.AreEqual(0.20f, v.IncomingDamageReduction, 1e-4f);
            Assert.AreEqual(baseSpd + 80f, v.CurrentMoveSpeed, 1e-3f);

            // Unlock Mang mastery live -> immediately +10 AGI at 1 Mang.
            Unlock(v, VespaTalents.MangMastery);
            Assert.AreEqual(baseAgi + 10f, v.Agility, 1e-3f);

            // Drain Shin to 0 -> Dual Mang (2 stacks): +20 AGI, Shin DR/MS gone.
            sim.ApplyDamage(enemy, v, 1300f); // 20% DR -> 1040 taken -> empties 1000 Shin
            Assert.AreEqual(VespaShinPhase.DualMang, VespaD.Of(v).ShinPhase);
            Assert.AreEqual(baseAgi + 20f, v.Agility, 1e-3f);
            Assert.AreEqual(0f, v.IncomingDamageReduction, 1e-4f);
            Assert.AreEqual(baseSpd, v.CurrentMoveSpeed, 1e-3f);
        }

        [Test]
        public void HigherSpeedMovement_RaisesWChargesFromThreeToFour_AndClampsOnReset()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var w = VespaW.Of(v);
            Assert.AreEqual(3, w.MaxCharges);
            Assert.AreEqual((3, 3), w.SlotCounter(v));

            Unlock(v, VespaTalents.HigherSpeedMovement);
            Assert.AreEqual(4, w.EffectiveMaxCharges(v));
            Assert.AreEqual((4, 4), w.SlotCounter(v));

            // Cast W once -> 3/4 with restore timer running!
            Assert.IsTrue(sim.Apply(v, Order.Cast(2, new Vector2(200f, 0f))));
            Assert.AreEqual((3, 4), w.SlotCounter(v));
            Assert.Greater(w.ChargeCooldown.remaining, 3.5f);

            // Snapshot round-trip preserves 4-charge state cleanly.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.AreEqual((3, 4), VespaW.Of(mirror.GetUnit(0)).SlotCounter(mirror.GetUnit(0)));

            // Restore back to 4/4 after 4s, then ResetTalents clamps back to 3/3.
            Run(4.1);
            Assert.AreEqual((4, 4), w.SlotCounter(v));
            Assert.IsTrue(sim.ResetTalents(v, refundCurrency: true));
            Assert.AreEqual((3, 3), w.SlotCounter(v));
        }

        [Test]
        public void HarpoonOfReverberation_And_Relic_EnhanceRAndR2TremorAndBurstDamage()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnIkki(1, 600f, 0f, mr: 0f);
            var t = VespaT.Of(v);
            Unlock(v, VespaTalents.HarpoonOfReverberation);
            Unlock(v, VespaTalents.Relic);

            // R throw hit on clean enemy: base 1 + 2 = 3 Tremor before burst -> 0.6s stun!
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, enemy.Position)));
            RunCeil(0.31);
            for (int tick = 0; tick < 20 && t.State == VespaHarpoonState.FlyingOut; tick++) sim.Step();
            Assert.AreEqual(VespaHarpoonState.Impaled, t.State);
            Assert.IsNull(TremorModifier.Of(enemy));
            Assert.AreEqual(0.6f, enemy.MaxStunRemaining, 0.05f, "R throw applies 1+2=3 Tremor -> 0.6s stun");

            // Wait stun out, stack 4 Tremor on impaled enemy, then cast R2:
            // R2 applies +3 Tremor (1+2) -> 7 bursted stacks -> 1.4s stun AND bonus Relic damage = 0.3 * 70 * 7 = 147!
            Run(0.7);
            enemy.Health = enemy.MaxHealth;
            VespaD.ApplyTremor(sim, v, enemy, 4);
            float expectedR2 = v.Agility * (t.ReturnDamageMultiplier + 7f * VespaTalents.RelicAgiPerTremor);
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, Vector2.Zero)));
            Assert.AreEqual(enemy.MaxHealth - expectedR2, enemy.Health, 1e-2f, "R2 must include 0.3 * AGI * 7 Relic bonus damage");
            Assert.AreEqual(1.4f, enemy.MaxStunRemaining, 0.05f, "R2 burst detonated 4+3=7 stacks -> 1.4s stun");
        }

        [Test]
        public void ProtectionOfHeart_Grants20PercentAllDamageBarrierOnShinActivation_AndOnlyRechargesAfterFullDrain()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnIkki(1, 250f, 0f, mr: 0f);
            var d = VespaD.Of(v);
            Unlock(v, VespaTalents.ProtectionOfHeart);

            // Fill Shin to 1000 -> Shin activates with 20% MaxHealth = 400 all-damage barrier!
            sim.ApplyDamage(v, enemy, 1000f);
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase);
            Assert.AreEqual(400f, v.Barrier, 1e-2f);
            Assert.AreEqual(400f, v.MaxBarrier, 1e-2f);

            // Take 300 damage (10% Shin DR -> 270 post-DR) -> fully absorbed by barrier (130 left), HP untouched, Shin still drains 270!
            float hpBefore = v.Health;
            float taken1 = sim.ApplyDamage(enemy, v, 300f);
            Assert.AreEqual(270f, taken1, 1e-2f);
            Assert.AreEqual(hpBefore, v.Health, 1e-2f, "Barrier must absorb all damage before HP");
            Assert.AreEqual(130f, v.Barrier, 1e-2f);
            Assert.AreEqual(730f, d.ShinCharge, 1e-2f, "Damage absorbed by barrier still drains Shin bar");

            // Snapshot round-trip preserves partial barrier cleanly.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.AreEqual(130f, mirror.GetUnit(0).Barrier, 1e-2f);

            // Barrier does NOT refill while Shin stays active (even over time or if talents are reset & re-unlocked).
            Run(3.0);
            Assert.AreEqual(130f, v.Barrier, 1e-2f);
            Assert.IsTrue(sim.ResetTalents(v, refundCurrency: true));
            Assert.AreEqual(0f, v.Barrier, 1e-2f);
            Assert.IsTrue(sim.UnlockTalent(v, VespaTalents.ProtectionOfHeart));
            Assert.AreEqual(0f, v.Barrier, 1e-2f, "Re-unlocking during the same Shin cycle must NOT refill barrier");

            // Fully drain Shin bar -> DualMang -> wait 8s out of combat -> Shin activates fresh with new 400 barrier!
            sim.ApplyDamage(enemy, v, 900f); // 810 post-DR -> empties remaining 730 Shin
            Assert.AreEqual(VespaShinPhase.DualMang, d.ShinPhase);
            Assert.AreEqual(0f, v.Barrier, 1e-2f);

            Run(8.1);
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase);
            Assert.AreEqual(400f, v.Barrier, 1e-2f, "Fresh Shin activation after full drain grants a new 20% barrier");

            // Overflow hit (500 raw -> 450 post-DR): absorbs 400, deals 50 to HP.
            float hpBeforeOverflow = v.Health;
            sim.ApplyDamage(enemy, v, 500f);
            Assert.AreEqual(0f, v.Barrier, 1e-2f);
            Assert.AreEqual(hpBeforeOverflow - 50f, v.Health, 1e-2f);
        }

        [Test]
        public void PerfectAttunement_ImpaledHarpoonRevealsEnemyThroughFogAndInvisibility()
        {
            // Grid with solid sight-blocking wall between Vespa (x=192) and enemy (x=768).
            const int w = 16, h = 8;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int i = 0; i < flags.Length; i++) { flags[i] = MapNavGrid.NavWalkable; zones[i] = MapNavGrid.ZoneArena; }
            for (int r = 0; r < h; r++) flags[r * w + 7] = MapNavGrid.NavSightBlocked;
            sim = new Simulation(isAuthority: true, nav: MapNavGrid.Create(w, h, 64f, 0f, 0f, w, h, 64f, flags, zones, heights));

            var v = SpawnVespa(0, 192f, 256f);
            var enemy = SpawnIkki(1, 350f, 256f, mr: 0f);
            var t = VespaT.Of(v);

            // Impale enemy while visible, then move enemy behind wall & turn invisible.
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, enemy.Position)));
            RunCeil(0.31);
            for (int tick = 0; tick < 20 && t.State == VespaHarpoonState.FlyingOut; tick++) sim.Step();
            Assert.AreEqual(VespaHarpoonState.Impaled, t.State);

            enemy.Position = new Vector2(768f, 256f);
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 5f);

            // Without Perfect attunement: hidden behind wall and invisible.
            Assert.IsFalse(sim.IsVisibleToTeam(enemy, v.Team));
            Assert.IsFalse(sim.HasTrueSight(enemy, v.Team));

            // With Perfect attunement: revealed through BOTH fog/wall AND invisibility!
            Unlock(v, VespaTalents.PerfectAttunement);
            Assert.IsTrue(sim.HasTeamTargetReveal(enemy, v.Team));
            Assert.IsTrue(sim.HasTrueSight(enemy, v.Team));
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, v.Team));

            // Once harpoon expires/returns, visibility drops again.
            Run(5.1);
            Assert.IsFalse(sim.HasTeamTargetReveal(enemy, v.Team));
            Assert.IsFalse(sim.IsVisibleToTeam(enemy, v.Team));
        }

        [Test]
        public void Instinct_ShinActivationCleansesNormalAndSameTickStun_ButNotStrongComboHold()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnIkki(1, 250f, 0f, mr: 0f);
            Unlock(v, VespaTalents.Instinct);

            // Case 1: Already stunned when damage fills Shin to 1000 -> stun immediately cleansed!
            sim.ApplyDamage(enemy, v, 900f);
            sim.ApplyModifier<StunModifier>(v, enemy, 2.0f);
            Assert.IsTrue(v.IsStunned);
            sim.ApplyDamage(enemy, v, 150f);
            Assert.AreEqual(VespaShinPhase.ShinActive, VespaD.Of(v).ShinPhase);
            Assert.IsFalse(v.IsStunned, "Instinct must cleanse existing normal stun on Shin activation");

            // Case 2: Same-tick damage + stun (like Pig Brick / Ikki Q) that activates Shin -> stun blocked!
            sim.RestoreTrainingUnits();
            sim.ApplyDamage(enemy, v, 950f);
            sim.ApplyDamage(enemy, v, 100f); // activates Shin on current tick
            Assert.AreEqual(VespaShinPhase.ShinActive, VespaD.Of(v).ShinPhase);
            sim.ApplyModifier<StunModifier>(v, enemy, 1.5f); // same-tick stun from the triggering attack
            Assert.IsFalse(v.IsStunned, "Instinct must also prevent the triggering hit's same-tick stun");

            // Next tick: normal stuns work again.
            sim.Step();
            sim.ApplyModifier<StunModifier>(v, enemy, 0.5f);
            Assert.IsTrue(v.IsStunned, "Normal stuns after activation tick still stun Vespa");

            // Case 3: Strong unpurgable combo hold (VespaComboHoldModifier) is NOT cleansed by Instinct!
            sim.RestoreTrainingUnits();
            sim.ApplyDamage(enemy, v, 900f);
            v.modifiers.Add(new VespaComboHoldModifier { Parent = v, Caster = enemy, SourceUnitId = enemy.Id, Remaining = 3f });
            Assert.IsTrue(v.IsStunned);
            sim.ApplyDamage(enemy, v, 150f);
            Assert.AreEqual(VespaShinPhase.ShinActive, VespaD.Of(v).ShinPhase);
            Assert.IsTrue(v.IsStunned, "Instinct must NOT break strong unpurgable combo stuns");
        }

        [Test]
        public void CautiousMovement_TalentUnlocksSlotT_InstantStance_180Deg_3sTimeout_AndRecast600Backstep()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var guard = VespaGuard.Of(v);
            Assert.IsNotNull(guard);
            Assert.IsNotNull(guard.Recast);
            Assert.AreEqual(0f, guard.CastTime, 1e-4f);
            Assert.AreEqual(20f, guard.Cooldown, 1e-4f);
            Assert.AreEqual(3f, guard.StanceDuration, 1e-4f);
            Assert.AreEqual(3, guard.DefenseLevel);
            Assert.AreEqual(180f, guard.DefenseAngle, 1e-4f);
            Assert.AreEqual(600f, guard.BackstepDistance, 1e-4f);

            int tIndex = Loadouts.Slots(Loadouts.Vespa)[6];
            Assert.AreEqual(10, tIndex);
            Assert.AreSame(guard, v.Abilities[tIndex]);

            // Locked & hidden before learning CautiousMovement.
            Assert.IsFalse(sim.IsSlotVisible(v, tIndex), "Slot T must be hidden until CautiousMovement talent is learned");
            Assert.IsFalse(sim.Apply(v, Order.Cast(tIndex, new Vector2(300f, 0f))));

            // Unlock talent -> slot T becomes visible and castable immediately (castpoint 0, CD 20).
            Unlock(v, VespaTalents.CautiousMovement);
            Assert.IsTrue(sim.IsSlotVisible(v, tIndex));
            Assert.IsTrue(sim.Apply(v, Order.Cast(tIndex, new Vector2(300f, 0f))));
            Assert.IsNull(v.Casting, "Castpoint must be 0 (instant activation)");
            Assert.IsTrue(guard.StanceActive);
            Assert.AreEqual(20f, guard.CooldownRemaining, 0.05f);
            Assert.AreSame(guard.Recast, sim.ActiveForm(v, tIndex));
            Assert.Greater(v.Facing.X, 0.99f);

            var def = v.Modifiers.OfType<DefenseModifier>().FirstOrDefault(m => !m.Persistent);
            Assert.IsNotNull(def);
            Assert.AreEqual(3, def.Level);
            Assert.AreEqual(180f, def.Angle, 1e-4f);
            Assert.AreEqual(ParryKind.ReflectProjectiles, def.Parry);

            // Accidental Move order does not cancel stance.
            Assert.IsFalse(sim.Apply(v, Order.Move(new Vector2(500f, 0f))));
            Assert.IsTrue(guard.StanceActive);

            // Recast T cancels stance and leaps backward 600 units over terrain with a jump arc while keeping forward facing.
            Assert.IsTrue(sim.Apply(v, Order.Cast(tIndex, new Vector2(300f, 0f))));
            Assert.IsFalse(guard.StanceActive);
            Assert.IsNull(v.Modifiers.OfType<DefenseModifier>().FirstOrDefault(m => !m.Persistent));
            Assert.IsNotNull(v.Dash, "Recast T must start backstep dash");
            Assert.AreEqual(DashTerrainMode.PassThroughAndSettle, v.Dash.Params.TerrainMode, "Backstep must jump over terrain");
            Run(0.12);
            Assert.Greater(sim.UnitHeight(v), 50f, "Backstep should lift Vespa into a visible jump arc");
            Run(0.4);
            Assert.IsNull(v.Dash);
            Assert.AreEqual(0f, sim.UnitHeight(v), 1e-3f);
            Assert.AreEqual(-600f, v.Position.X, 5f, "Backstep should travel 600 units backward");
            Assert.AreEqual(0f, v.Position.Y, 5f);
            Assert.Greater(v.Facing.X, 0.99f, "Backstep should keep facing forward");

            // Waiting full 3 seconds ends stance without any backstep.
            sim.Wtf = true;
            var standPos = v.Position;
            Assert.IsTrue(sim.Apply(v, Order.Cast(tIndex, standPos + new Vector2(300f, 0f))));
            Assert.IsTrue(guard.StanceActive);
            Run(3.1);
            Assert.IsFalse(guard.StanceActive, "Stance must expire after 3s");
            Assert.IsNull(v.Dash, "Natural 3s expiry must NOT backstep");
            Assert.Less(Vector2.Distance(standPos, v.Position), 1f);
        }

        [Test]
        public void CautiousMovement_ReflectsProjectiles_BlocksAttacks_180Arc_AndNoBackstepOnPierceOrStun()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnVespa(1, 400f, 0f);
            var guard = VespaGuard.Of(v);
            int tIndex = Loadouts.Slots(Loadouts.Vespa)[6];
            Unlock(v, VespaTalents.CautiousMovement);

            // Enter guard facing +X toward enemy.
            Assert.IsTrue(sim.Apply(v, Order.Cast(tIndex, enemy.Position)));
            Assert.IsTrue(guard.StanceActive);

            // 1. Frontal LVL 2 projectile (enemy Vespa R harpoon) is REFLECTED back toward enemy (not just destroyed).
            float enemyHpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(6, v.Position)));
            Run(0.5);
            Assert.IsTrue(guard.StanceActive, "Blocking/reflecting LVL <= 3 keeps guard stance active");
            Assert.Less(enemy.Health, enemyHpBefore, "Reflected harpoon projectile must fly back and hit enemy");
            Assert.AreEqual(v.MaxHealth, v.Health, 1e-3f, "Vespa must take 0 damage from reflected projectile");

            // 2. Frontal LVL 3 dash is BLOCKED (stopped, NOT parried/reflected).
            var dasher = sim.Spawn(1, new Vector2(220f, 0f), 2000f, 300f, Loadouts.Proto);
            var ld = (LinearDash)dasher.Abilities[0];
            ld.Damage = 250f;
            var dp = DashParams.Default(80f);
            dp.Level = 3;
            sim.StartDash(dasher, ld, new Vector2(-200f, 0f), 1200f, dp);
            Run(0.35);
            Assert.IsNull(dasher.Dash);
            Assert.AreEqual(DashEnd.Blocked, dasher.LastDashEnd, "Attacks/dashes must be BLOCKED (stopped), not reflected");
            Assert.AreEqual(v.MaxHealth, v.Health, 1e-3f);
            Assert.IsTrue(guard.StanceActive);

            // 3. Attack from BEHIND (outside 180° arc) bypasses shield and damages Vespa.
            var behind = SpawnVespa(1, -120f, 0f);
            float hpBeforeBehind = v.Health;
            Assert.IsTrue(sim.Apply(behind, Order.Cast(3, v.Position))); // Vespa E from behind
            Run(0.15);
            Assert.Less(v.Health, hpBeforeBehind, "Attacks from behind (outside 180°) must NOT be blocked");

            // 4. Stun breaks stance with NO backstep.
            sim.ApplyModifier<StunModifier>(v, behind, 0.5f);
            Assert.IsFalse(guard.StanceActive, "Stun must immediately cancel guard stance");
            Assert.IsNull(v.Dash, "Getting stunned must NOT trigger backstep");
            Assert.IsFalse(sim.Apply(v, Order.Cast(tIndex, enemy.Position)), "Recast T after stun must not backstep");

            // 5. Higher-LVL attack (LVL 4 vs LVL 3 base shield) pierces shield and breaks stance with NO backstep.
            Run(0.6); // stun expires
            sim.Wtf = true;
            Assert.IsTrue(sim.Apply(v, Order.Cast(tIndex, new Vector2(300f, 0f))));
            Assert.IsTrue(guard.StanceActive);
            var pierceRes = sim.ResolveDefense(v, attackLevel: 4, travel: new Vector2(-1f, 0f), attackPosition: new Vector2(100f, 0f), canParry: true, out _);
            Assert.AreEqual(DefenseResult.Pierced, pierceRes);
            Assert.IsFalse(guard.StanceActive, "Being pierced must immediately break guard stance");
            Assert.IsNull(v.Dash, "Being pierced must NOT trigger backstep");
        }

        [Test]
        public void CautiousMovement_BlockedAndReflectedDamageFeedsShinCharge_UpgradesWithShin_NeverDrainsActiveShin()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnVespa(1, 300f, 0f);
            var guard = VespaGuard.Of(v);
            var d = VespaD.Of(v);
            int tIndex = Loadouts.Slots(Loadouts.Vespa)[6];
            Unlock(v, VespaTalents.CautiousMovement);

            Assert.AreEqual(VespaShinPhase.Charging, d.ShinPhase);
            Assert.AreEqual(0f, d.ShinCharge, 1e-4f);

            // Enter guard at 0 Shin -> LVL 3 shield.
            Assert.IsTrue(sim.Apply(v, Order.Cast(tIndex, enemy.Position)));
            Assert.AreEqual(3, v.Modifiers.OfType<DefenseModifier>().First(m => !m.Persistent).Level);

            // 1. Block enemy frontal Vespa E attack -> blocked damage charges Shin!
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(3, v.Position)));
            Run(0.15);
            Assert.AreEqual(v.MaxHealth, v.Health, 1e-3f, "Attack must be blocked");
            float shinAfterAttack = d.ShinCharge;
            Assert.Greater(shinAfterAttack, 0f, "Blocked attack damage must charge Shin");

            // 2. Reflect enemy frontal projectile (Vespa R harpoon) -> reflected projectile damage also charges Shin!
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(6, v.Position)));
            Run(0.45);
            Assert.Greater(d.ShinCharge, shinAfterAttack, "Reflected projectile damage must charge Shin");

            // 3. Fill remaining Shin by blocking a heavy LVL 3 dash -> triggers Shin mid-stance AND upgrades T shield LVL 3 -> LVL 4!
            var heavy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 300f, Loadouts.Proto);
            var ld = (LinearDash)heavy.Abilities[0];
            ld.Damage = 900f;
            var dp = DashParams.Default(80f);
            dp.Level = 3;
            sim.StartDash(heavy, ld, new Vector2(-150f, 0f), 1200f, dp);
            Run(0.25);
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase, "Blocked damage reaching 1000 must activate Shin");
            Assert.AreEqual(1000f, d.ShinCharge, 1e-3f);
            Assert.AreEqual(4, guard.EffectiveDefenseLevel(v), "Shin must upgrade T shield to LVL 4");
            Assert.AreEqual(4, v.Modifiers.OfType<DefenseModifier>().First(m => !m.Persistent).Level, "Active T DefenseModifier must upgrade to LVL 4 immediately when Shin activates");

            // 4. While Shin is active: blocking a LVL 4 attack succeeds AND must NOT drain ShinCharge!
            var lvl4 = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 300f, Loadouts.Proto);
            var ld4 = (LinearDash)lvl4.Abilities[0];
            ld4.Damage = 400f;
            var dp4 = DashParams.Default(80f);
            dp4.Level = 4;
            sim.StartDash(lvl4, ld4, new Vector2(-150f, 0f), 1200f, dp4);
            Run(0.25);
            Assert.AreEqual(DashEnd.Blocked, lvl4.LastDashEnd, "Shin-upgraded T shield must block LVL 4 attacks");
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase);
            Assert.AreEqual(1000f, d.ShinCharge, 1e-3f, "Blocked damage must NOT drain active Shin");

            // 5. Snapshot round-trip preserves active VespaGuard stance and ParryKind.ReflectProjectiles cleanly.
            byte[] snap;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                sim.WriteState(bw);
                snap = ms.ToArray();
            }
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream(snap))
            using (var br = new BinaryReader(ms))
                mirror.ReadState(br);
            var mVespa = mirror.GetUnit(v.Id);
            var mGuard = VespaGuard.Of(mVespa);
            Assert.IsTrue(mGuard.StanceActive);
            Assert.AreEqual(guard.StanceRemaining, mGuard.StanceRemaining, 1e-4f);
            Assert.AreEqual(ParryKind.ReflectProjectiles, mVespa.Modifiers.OfType<DefenseModifier>().First(m => !m.Persistent).Parry);
        }
    }
}

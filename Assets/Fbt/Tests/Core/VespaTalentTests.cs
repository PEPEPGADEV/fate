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
            Assert.Greater(w.ChargeCooldown.remaining, 7.0f);

            // Snapshot round-trip preserves 4-charge state cleanly.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.AreEqual((3, 4), VespaW.Of(mirror.GetUnit(0)).SlotCounter(mirror.GetUnit(0)));

            // Restore back to 4/4 after 7.5s, then ResetTalents clamps back to 3/3.
            Run(7.6);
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
            // R2 applies +3 Tremor (1+2) -> 7 bursted stacks -> 1.4s stun AND bonus Relic damage = 0.2 * 70 * 7 = 98!
            Run(0.7);
            enemy.Health = enemy.MaxHealth;
            VespaD.ApplyTremor(sim, v, enemy, 4);
            float expectedR2 = v.Agility * (t.ReturnDamageMultiplier + 7f * VespaTalents.RelicAgiPerTremor);
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, Vector2.Zero)));
            Assert.AreEqual(enemy.MaxHealth - expectedR2, enemy.Health, 1e-2f, "R2 must include 0.2 * AGI * 7 Relic bonus damage");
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
        public void Hwando_ShinActivationCleansesNormalAndSameTickStun_ButNotStrongComboHold()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnIkki(1, 250f, 0f, mr: 0f);
            Unlock(v, VespaTalents.Hwando);

            // Case 1: Already stunned when damage fills Shin to 1000 -> stun immediately cleansed!
            sim.ApplyDamage(enemy, v, 900f);
            sim.ApplyModifier<StunModifier>(v, enemy, 2.0f);
            Assert.IsTrue(v.IsStunned);
            sim.ApplyDamage(enemy, v, 150f);
            Assert.AreEqual(VespaShinPhase.ShinActive, VespaD.Of(v).ShinPhase);
            Assert.IsFalse(v.IsStunned, "Hwando must cleanse existing normal stun on Shin activation");

            // Case 2: Same-tick damage + stun (like Pig Brick / Ikki Q) that activates Shin -> stun blocked!
            sim.RestoreTrainingUnits();
            sim.ApplyDamage(enemy, v, 950f);
            sim.ApplyDamage(enemy, v, 100f); // activates Shin on current tick
            Assert.AreEqual(VespaShinPhase.ShinActive, VespaD.Of(v).ShinPhase);
            sim.ApplyModifier<StunModifier>(v, enemy, 1.5f); // same-tick stun from the triggering attack
            Assert.IsFalse(v.IsStunned, "Hwando must also prevent the triggering hit's same-tick stun");

            // Next tick: normal stuns work again.
            sim.Step();
            sim.ApplyModifier<StunModifier>(v, enemy, 0.5f);
            Assert.IsTrue(v.IsStunned, "Normal stuns after activation tick still stun Vespa");

            // Case 3: Strong unpurgable combo hold (VespaComboHoldModifier) is NOT cleansed by Hwando!
            sim.RestoreTrainingUnits();
            sim.ApplyDamage(enemy, v, 900f);
            v.modifiers.Add(new VespaComboHoldModifier { Parent = v, Caster = enemy, SourceUnitId = enemy.Id, Remaining = 3f });
            Assert.IsTrue(v.IsStunned);
            sim.ApplyDamage(enemy, v, 150f);
            Assert.AreEqual(VespaShinPhase.ShinActive, VespaD.Of(v).ShinPhase);
            Assert.IsTrue(v.IsStunned, "Hwando must NOT break strong unpurgable combo stuns");
        }

        [Test]
        public void CautiousMovement_TalentUnlocksSlotT_InstantStance_180Deg_3sTimeout_AndRecast600Backstep()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var guard = VespaGuard.Of(v);
            Assert.IsNotNull(guard);
            Assert.IsNotNull(guard.Recast);
            Assert.AreEqual(0f, guard.CastTime, 1e-4f);
            Assert.AreEqual(24f, guard.Cooldown, 1e-4f);
            Assert.AreEqual(3f, guard.StanceDuration, 1e-4f);
            Assert.AreEqual(1, guard.DefenseLevel);
            Assert.AreEqual(180f, guard.DefenseAngle, 1e-4f);
            Assert.AreEqual(600f, guard.BackstepDistance, 1e-4f);

            int tIndex = Loadouts.Slots(Loadouts.Vespa)[6];
            Assert.AreEqual(10, tIndex);
            Assert.AreSame(guard, v.Abilities[tIndex]);

            // Locked & hidden before learning CautiousMovement.
            Assert.IsFalse(sim.IsSlotVisible(v, tIndex), "Slot T must be hidden until CautiousMovement talent is learned");
            Assert.IsFalse(sim.Apply(v, Order.Cast(tIndex, new Vector2(300f, 0f))));

            // Unlock talent -> slot T becomes visible and castable immediately (castpoint 0, CD 24).
            Unlock(v, VespaTalents.CautiousMovement);
            Assert.IsTrue(sim.IsSlotVisible(v, tIndex));
            Assert.IsTrue(sim.Apply(v, Order.Cast(tIndex, new Vector2(300f, 0f))));
            Assert.IsNull(v.Casting, "Castpoint must be 0 (instant activation)");
            Assert.IsTrue(guard.StanceActive);
            Assert.AreEqual(24f, guard.CooldownRemaining, 0.05f);
            Assert.AreSame(guard.Recast, sim.ActiveForm(v, tIndex));
            Assert.Greater(v.Facing.X, 0.99f);

            var def = v.Modifiers.OfType<DefenseModifier>().FirstOrDefault(m => !m.Persistent);
            Assert.IsNotNull(def);
            Assert.AreEqual(1, def.Level);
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

            // 1. Frontal LVL 1 projectile (enemy Vespa R harpoon) is REFLECTED back toward enemy (not just destroyed).
            float enemyHpBefore = enemy.Health;
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(6, v.Position)));
            Run(0.5);
            Assert.IsTrue(guard.StanceActive, "Blocking/reflecting LVL <= 1 keeps guard stance active");
            Assert.Less(enemy.Health, enemyHpBefore, "Reflected harpoon projectile must fly back and hit enemy");
            Assert.AreEqual(v.MaxHealth, v.Health, 1e-3f, "Vespa must take 0 damage from reflected projectile");

            // 2. Frontal LVL 1 dash is BLOCKED (stopped, NOT parried/reflected).
            var dasher = sim.Spawn(1, new Vector2(220f, 0f), 2000f, 300f, Loadouts.Proto);
            var ld = (LinearDash)dasher.Abilities[0];
            ld.Damage = 250f;
            var dp = DashParams.Default(80f);
            dp.Level = 1;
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

            // 5. Higher-LVL attack (LVL 2 vs LVL 1 base shield) pierces shield and breaks stance with NO backstep.
            Run(0.6); // stun expires
            sim.Wtf = true;
            Assert.IsTrue(sim.Apply(v, Order.Cast(tIndex, new Vector2(300f, 0f))));
            Assert.IsTrue(guard.StanceActive);
            var pierceRes = sim.ResolveDefense(v, attackLevel: 2, travel: new Vector2(-1f, 0f), attackPosition: new Vector2(100f, 0f), canParry: true, out _);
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

            // Enter guard at 0 Shin -> LVL 1 shield.
            Assert.IsTrue(sim.Apply(v, Order.Cast(tIndex, enemy.Position)));
            Assert.AreEqual(1, v.Modifiers.OfType<DefenseModifier>().First(m => !m.Persistent).Level);

            // 1. Block enemy frontal Vespa E attack (LVL 0) -> blocked damage charges Shin!
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(3, v.Position)));
            Run(0.15);
            Assert.AreEqual(v.MaxHealth, v.Health, 1e-3f, "Attack must be blocked");
            float shinAfterAttack = d.ShinCharge;
            Assert.Greater(shinAfterAttack, 0f, "Blocked attack damage must charge Shin");

            // 2. Reflect enemy frontal projectile (Vespa R harpoon, LVL 1) -> reflected projectile damage also charges Shin!
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(6, v.Position)));
            Run(0.45);
            Assert.Greater(d.ShinCharge, shinAfterAttack, "Reflected projectile damage must charge Shin");

            // 3. Fill remaining Shin by blocking a heavy LVL 1 dash -> triggers Shin mid-stance AND (with Hwando) upgrades T shield LVL 1 -> LVL 2!
            Unlock(v, VespaTalents.Hwando);
            var heavy = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 300f, Loadouts.Proto);
            var ld = (LinearDash)heavy.Abilities[0];
            ld.Damage = 900f;
            var dp = DashParams.Default(80f);
            dp.Level = 1;
            sim.StartDash(heavy, ld, new Vector2(-150f, 0f), 1200f, dp);
            Run(0.25);
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase, "Blocked damage reaching 1000 must activate Shin");
            Assert.AreEqual(1000f, d.ShinCharge, 1e-3f);
            Assert.AreEqual(2, guard.EffectiveDefenseLevel(v), "Shin must upgrade T shield to LVL 2");
            Assert.AreEqual(2, v.Modifiers.OfType<DefenseModifier>().First(m => !m.Persistent).Level, "Active T DefenseModifier must upgrade to LVL 2 immediately when Shin activates");

            // 4. While Shin is active: blocking a LVL 2 attack succeeds AND must NOT drain ShinCharge!
            var lvl2 = sim.Spawn(1, new Vector2(180f, 0f), 2000f, 300f, Loadouts.Proto);
            var ld2 = (LinearDash)lvl2.Abilities[0];
            ld2.Damage = 400f;
            var dp2 = DashParams.Default(80f);
            dp2.Level = 2;
            sim.StartDash(lvl2, ld2, new Vector2(-150f, 0f), 1200f, dp2);
            Run(0.25);
            Assert.AreEqual(DashEnd.Blocked, lvl2.LastDashEnd, "Shin-upgraded T shield must block LVL 2 attacks");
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

        [Test]
        public void GungnirMastery_RPiercesAndPlantsInGround_R2ReturnsWithBurstAndTalents_AndCooldownReducesToMin6s()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var e1 = SpawnIkki(1, 400f, 0f, mr: 0f);
            var e2 = SpawnIkki(1, 900f, 0f, mr: 0f);
            var e3 = SpawnIkki(1, 1200f, 300f, mr: 0f);
            var t = VespaT.Of(v);
            var f = VespaF.Of(v);

            Unlock(v, VespaTalents.GungnirMastery);
            Unlock(v, VespaTalents.HarpoonOfReverberation);
            Unlock(v, VespaTalents.Relic);
            Unlock(v, VespaTalents.MaximizeSpeed);

            Assert.AreEqual(16f, t.EffectiveCooldown(v), 1e-4f);
            f.CooldownRemaining = 15f;

            // 1. Throw R along +X -> pierces e1 and e2 (both burst with 1+2=3 Tremor -> 0.6s stun),
            //    reduces R CD from 16s by 2s (2 throw hits) and F CD by ONLY 1s, then plants in ground at x=1500.
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, new Vector2(1500f, 0f))));
            RunCeil(0.31);
            Assert.AreEqual(VespaHarpoonState.FlyingOut, t.State);
            float cdAtLaunch = t.CooldownRemaining;
            Assert.AreEqual(16f, cdAtLaunch, 0.1f);

            for (int tick = 0; tick < 35 && t.State == VespaHarpoonState.FlyingOut; tick++) sim.Step();
            Assert.AreEqual(VespaHarpoonState.Planted, t.State, "Gungnir R must plant in ground instead of impaling enemy");
            Assert.AreEqual(-1, t.ImpaledTargetId);
            Assert.AreEqual(1500f, t.PlantedPosition.X, 10f);
            Assert.AreEqual(0f, t.PlantedPosition.Y, 10f);
            Assert.AreSame(t.ReturnAbility, sim.ActiveForm(v, 6), "Slot R swaps to R2 while planted");
            Assert.AreSame(t.DashAbility, sim.ActiveForm(v, 5), "Slot D swaps to VespaTDash while planted");
            Assert.IsTrue(e1.IsStunned, "e1 bursted on R throw");
            Assert.Greater(e1.MaxStunRemaining, 0.25f, "e1 received 0.6s stun at x=400 (~0.32s remaining after spear plants at x=1500)");
            Assert.IsTrue(e2.IsStunned, "e2 bursted on R throw");
            Assert.Greater(e2.MaxStunRemaining, 0.35f, "e2 received 0.6s stun at x=900 (~0.45s remaining after spear plants at x=1500)");
            Assert.AreEqual(2f, t.GungnirCooldownReduced, 1e-4f, "2 targets pierced on throw -> 2s R CD reduction");
            Assert.AreEqual(15f - 1f, f.CooldownRemaining + 0.7f, 0.2f, "MaximizeSpeed reduces F CD only once per R throw");

            // Snapshot round-trip while Planted preserves PlantedPosition, GungnirCooldownReduced, and D active slot.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            var mv = mirror.GetUnit(v.Id);
            var mt = VespaT.Of(mv);
            Assert.AreEqual(VespaHarpoonState.Planted, mt.State);
            Assert.AreEqual(t.PlantedPosition.X, mt.PlantedPosition.X, 1e-3f);
            Assert.AreEqual(2f, mt.GungnirCooldownReduced, 1e-4f);
            Assert.AreSame(mt.DashAbility, mirror.ActiveForm(mv, 5));

            // 2. Move e3 onto the return line, stack 2 Tremor on e1, wait out stun, then cast R2:
            //    All 3 enemies on the return line take Return damage + Relic bonus + HarpoonOfReverberation + Tremor Burst!
            //    And 3 more hits (5 total hits) must cap R CD reduction at 4s (minimum 6s total cooldown).
            Run(0.7);
            e1.Health = e1.MaxHealth;
            e2.Health = e2.MaxHealth;
            e3.Health = e3.MaxHealth;
            e3.Position = new Vector2(1200f, 0f);
            VespaD.ApplyTremor(sim, v, e1, 2); // +3 (1+2 Reverb) = 5 bursted stacks -> 1.0s stun + 5 * 0.3 AGI Relic bonus!

            float cdBeforeR2 = t.CooldownRemaining;
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, Vector2.Zero)));
            Assert.AreEqual(VespaHarpoonState.ReturningWithDamage, t.State);
            Run(0.32);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State);

            float expectedE1 = v.Agility * (t.ReturnDamageMultiplier + 5f * VespaTalents.RelicAgiPerTremor);
            float expectedE2 = v.Agility * (t.ReturnDamageMultiplier + 3f * VespaTalents.RelicAgiPerTremor);
            Assert.AreEqual(e1.MaxHealth - expectedE1, e1.Health, 1e-2f, "e1 must receive Return + Relic(5) damage");
            Assert.AreEqual(e2.MaxHealth - expectedE2, e2.Health, 1e-2f, "e2 must receive Return + Relic(3) damage");
            Assert.AreEqual(e3.MaxHealth - expectedE2, e3.Health, 1e-2f, "e3 must receive Return + Relic(3) damage");
            Assert.AreEqual(0.85f, e1.MaxStunRemaining, 0.08f, "e1 bursted on R2 return for 1.0s (~0.85s left after 0.18s return travel)");
            Assert.IsTrue(e2.IsStunned, "e2 bursted on R2 return");
            Assert.IsTrue(e3.IsStunned, "e3 bursted on R2 return");
            Assert.AreEqual(4f, t.GungnirCooldownReduced, 1e-4f, "Total R CD reduction capped at 4s (min 12s total CD)");
            Assert.AreEqual(cdBeforeR2 - 2f - 0.32f, t.CooldownRemaining, 0.12f, "Only 2s more reduced (2 + 2 = 4s cap)");
        }

        [Test]
        public void GungnirMastery_DDashSlicesPathWithRTalentsAndBurst_AndPlantedExpiresHarmlessly()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var e1 = SpawnIkki(1, 450f, 300f, mr: 0f);
            var e2 = SpawnIkki(1, 950f, 300f, mr: 0f);
            var t = VespaT.Of(v);
            var d = VespaD.Of(v);

            Unlock(v, VespaTalents.GungnirMastery);
            Unlock(v, VespaTalents.HarpoonOfReverberation);
            Unlock(v, VespaTalents.Relic);

            // Throw R empty along +X so it plants cleanly at (1500, 0) with 0 throw hits.
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, new Vector2(1500f, 0f))));
            RunCeil(0.31);
            for (int tick = 0; tick < 35 && t.State == VespaHarpoonState.FlyingOut; tick++) sim.Step();
            Assert.AreEqual(VespaHarpoonState.Planted, t.State);
            Assert.AreEqual(0f, t.GungnirCooldownReduced, 1e-4f);
            Assert.AreSame(t.DashAbility, sim.ActiveForm(v, 5));

            // Move both enemies onto the dash corridor and stack 3 Tremor on e1.
            e1.Position = new Vector2(450f, 0f);
            e2.Position = new Vector2(950f, 0f);
            VespaD.ApplyTremor(sim, v, e1, 3); // +3 (1+2) = 6 bursted stacks -> 1.2s stun + 6 * 0.3 AGI Relic bonus!

            // Cast D (ability index 5) -> dashes to planted harpoon at (1500, 0)!
            Assert.IsTrue(sim.Apply(v, Order.Cast(5, Vector2.Zero)));
            Assert.AreEqual(VespaHarpoonState.DashingTo, t.State);
            Assert.IsNotNull(v.Dash);
            Assert.AreEqual(DashTerrainMode.PassThroughAndSettle, v.Dash.Params.TerrainMode);
            Assert.AreSame(d, sim.ActiveForm(v, 5), "Slot D reverts to passive while dashing to prevent double-cast");
            Assert.AreSame(t, sim.ActiveForm(v, 6), "Slot R reverts while dashing to prevent double-cast");

            // Mid-dash snapshot round-trip preserves DashingTo and PlantedPosition.
            sim.Step();
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.AreEqual(VespaHarpoonState.DashingTo, VespaT.Of(mirror.GetUnit(v.Id)).State);

            Run(0.35);
            Assert.IsNull(v.Dash);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State, "Arriving at planted spear reclaims it");
            Assert.AreEqual(1500f, v.Position.X, 15f);

            float expectedE1 = v.Agility * (t.ReturnDamageMultiplier + 6f * VespaTalents.RelicAgiPerTremor);
            float expectedE2 = v.Agility * (t.ReturnDamageMultiplier + 3f * VespaTalents.RelicAgiPerTremor);
            Assert.AreEqual(e1.MaxHealth - expectedE1, e1.Health, 1e-2f, "D-dash applies Return + Relic(6) + Reverb");
            Assert.AreEqual(e2.MaxHealth - expectedE2, e2.Health, 1e-2f, "D-dash applies Return + Relic(3) + Reverb");
            Assert.IsTrue(e1.IsStunned, "D-dash triggers Tremor Burst on e1");
            Assert.IsTrue(e2.IsStunned, "D-dash triggers Tremor Burst on e2");
            Assert.AreEqual(2f, t.GungnirCooldownReduced, 1e-4f, "D-dash hits reduce R CD by 1s per target");

            // Planted harpoon expiring after 5s returns harmlessly without damaging enemies.
            t.CooldownRemaining = 0f;
            v.Position = Vector2.Zero;
            e1.Position = new Vector2(500f, 300f);
            e2.Position = new Vector2(900f, 300f);
            e1.Health = e1.MaxHealth;
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, new Vector2(1500f, 0f))));
            RunCeil(0.31);
            for (int tick = 0; tick < 35 && t.State == VespaHarpoonState.FlyingOut; tick++) sim.Step();
            Assert.AreEqual(VespaHarpoonState.Planted, t.State);
            e1.Position = new Vector2(500f, 0f);
            Run(5.35);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State);
            Assert.AreEqual(e1.MaxHealth, e1.Health, 1e-3f, "Expired planted harpoon must return harmlessly");
        }

        [Test]
        public void GungnirMastery_QHasNoRecastAndImpalesFirstTarget_AndE2ImpalesFirstTarget()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var q = (VespaQ)v.Abilities[0];
            var t = VespaT.Of(v);

            Unlock(v, VespaTalents.GungnirMastery);

            // 1. Q with Gungnir mastery does NOT open Q2 recast and leaves harpoon impaled in FIRST target hit!
            var qFirst = SpawnIkki(1, 250f, 0f, mr: 0f);
            var qSecond = SpawnIkki(1, 550f, 0f, mr: 0f);
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(800f, 0f))));
            RunCeil(0.45);
            Assert.IsFalse(q.RecastOpen, "Gungnir mastery removes Q2 recast");
            Assert.AreSame(q, sim.ActiveForm(v, 0), "Slot Q stays on VespaQ (no Q2)");
            Assert.AreEqual(VespaHarpoonState.Impaled, t.State, "Gungnir Q must impale first hit target");
            Assert.AreEqual(qFirst.Id, t.ImpaledTargetId, "Harpoon must stick in FIRST target hit by Q, not second");
            Assert.AreSame(t.ReturnAbility, sim.ActiveForm(v, 6), "Slot R swaps to R2 for Q-impaled target");
            Assert.AreSame(t.DashAbility, sim.ActiveForm(v, 5), "Slot D swaps to D-dash for Q-impaled target");

            // Dash back to Q-impaled target via D -> overshoots 200 units behind qFirst (coming from +X -> lands at qFirst.X - 200)!
            qFirst.Health = qFirst.MaxHealth;
            Assert.IsTrue(sim.Apply(v, Order.Cast(5, Vector2.Zero)));
            Run(0.30);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State);
            Assert.Less(qFirst.Health, qFirst.MaxHealth, "D-dash to Q-impaled target deals damage");
            Assert.IsTrue(qFirst.IsStunned, "D-dash to Q-impaled target triggers Tremor Burst");
            Assert.AreEqual(qFirst.Position.X - 200f, v.Position.X, 15f, "D-dash to impaled target overshoots 200u past them");
            Assert.AreEqual(200f, Vector2.Distance(v.Position, qFirst.Position), 15f);

            // Move Q targets away and test E2 impaling FIRST target even while R is on cooldown.
            qFirst.Position = new Vector2(-2000f, 0f);
            qSecond.Position = new Vector2(-2000f, 200f);
            v.Position = Vector2.Zero;
            t.CooldownRemaining = 8f;
            for (int s = 0; s < 3; s++)
            {
                if (s > 0)
                {
                    Assert.IsTrue(sim.Apply(v, Order.Cast(2, v.Position + new Vector2(5f, 0f))));
                    RunCeil(0.52);
                }
                Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(50f, 0f))));
                RunCeil(0.11);
            }
            RunCeil(0.10);
            Assert.AreSame(v.Abilities[4], sim.ActiveForm(v, 3));

            var first = SpawnIkki(1, v.Position.X + 220f, 0f, mr: 0f);
            var second = SpawnIkki(1, v.Position.X + 460f, 0f, mr: 0f);
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(600f, 0f))));
            RunCeil(0.75);

            Assert.AreEqual(VespaHarpoonState.Impaled, t.State, "E2 must leave harpoon impaled in first hit enemy");
            Assert.AreEqual(first.Id, t.ImpaledTargetId, "Harpoon must stick in FIRST target hit, not second");
            Assert.AreSame(t.ReturnAbility, sim.ActiveForm(v, 6), "Slot R swaps to R2 even while R is on CD");
            Assert.AreSame(t.DashAbility, sim.ActiveForm(v, 5), "Slot D swaps to D-dash for E2-impaled target");

            // Move first target away and dash to it via D -> passes through and lands 200u behind!
            Run(1.2); // wait out E2 burst stun
            first.Position = new Vector2(v.Position.X + 700f, 0f);
            first.Health = first.MaxHealth;
            Assert.IsTrue(sim.Apply(v, Order.Cast(5, Vector2.Zero)));
            Run(0.30);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State);
            Assert.Less(first.Health, first.MaxHealth, "D-dash to E2-impaled target deals damage");
            Assert.IsTrue(first.IsStunned, "D-dash to E2-impaled target triggers Tremor Burst");
            Assert.AreEqual(first.Position.X + 200f, v.Position.X, 15f, "D-dash to E2-impaled target overshoots 200u behind");
            Assert.AreEqual(200f, Vector2.Distance(v.Position, first.Position), 15f);

            // Also verify R2 rip works on an E2-impaled target.
            v.Position = Vector2.Zero;
            sim.Wtf = true;
            for (int s = 0; s < 3; s++)
            {
                Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(50f, 0f))));
                RunCeil(0.15);
            }
            sim.Wtf = false;
            first.Position = new Vector2(v.Position.X + 220f, 0f);
            first.Health = first.MaxHealth;
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(600f, 0f))));
            RunCeil(0.75);
            Assert.AreEqual(VespaHarpoonState.Impaled, t.State);
            Assert.AreEqual(first.Id, t.ImpaledTargetId);

            Run(1.2);
            first.Health = first.MaxHealth;
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, Vector2.Zero)));
            Assert.Less(first.Health, first.MaxHealth, "R2 rip on E2-impaled target deals damage");
            Assert.IsTrue(first.IsStunned, "R2 rip on E2-impaled target triggers Tremor Burst");
            Assert.AreEqual(0.2f, first.MaxStunRemaining, 0.05f, "1 Tremor stack -> 0.2s burst stun");
            Run(0.25);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State);
        }

        [Test]
        public void GungnirMastery_UnitTargetedRTracksEnemy_AndDCanChaseFlyingSpear()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var target = SpawnIkki(1, 900f, 0f, mr: 0f);
            var t = VespaT.Of(v);

            Assert.IsFalse(t.AllowsOptionalUnitTarget(v));
            Unlock(v, VespaTalents.GungnirMastery);
            Assert.IsTrue(t.AllowsOptionalUnitTarget(v));

            // 1. Cast R targeting a UNIT -> spear homes onto moving enemy and impales them!
            Assert.IsTrue(sim.Apply(v, Order.CastOn(6, target.Id, target.Position)));
            RunCeil(0.31);
            Assert.AreEqual(VespaHarpoonState.FlyingOut, t.State);
            Assert.AreSame(t.DashAbility, sim.ActiveForm(v, 5), "Slot D offers VespaTDash while spear is still flying");
            // Sidestep target sharply during flight: tracking projectile must follow and hit!
            target.Position = new Vector2(900f, 500f);
            for (int tick = 0; tick < 40 && t.State == VespaHarpoonState.FlyingOut; tick++) sim.Step();
            Assert.AreEqual(VespaHarpoonState.Impaled, t.State, "Unit-targeted Gungnir R must impale the tracked unit");
            Assert.AreEqual(target.Id, t.ImpaledTargetId);
            Assert.AreEqual(target.MaxHealth - v.Agility * t.ThrowDamageMultiplier, target.Health, 1e-2f);
            Assert.IsTrue(target.IsStunned);

            // 2. Throw linear R, then IMMEDIATELY press D while spear is still flying!
            //    Vespa chases the flying spear, both throw AND D-dash hit the enemy in line, and Vespa arrives at x=1500.
            t.ClearHarpoon(sim);
            t.CooldownRemaining = 0f;
            v.Position = Vector2.Zero;
            Run(0.5); // let stun clear
            target.Position = new Vector2(700f, 0f);
            target.Health = target.MaxHealth;

            Assert.IsTrue(sim.Apply(v, Order.Cast(6, new Vector2(1500f, 0f))));
            RunCeil(0.31);
            Assert.AreEqual(VespaHarpoonState.FlyingOut, t.State);
            Assert.GreaterOrEqual(t.ActiveProjectileId, 0);

            // Press D on tick 1 of flight!
            sim.Step();
            Assert.IsTrue(sim.Apply(v, Order.Cast(5, Vector2.Zero)), "Must be able to cast D on still-flying harpoon");
            Assert.AreEqual(VespaHarpoonState.DashingTo, t.State);
            Assert.GreaterOrEqual(t.ActiveProjectileId, 0, "Flying spear must continue flying while Vespa chases it");
            Assert.IsNotNull(v.Dash);

            // Snapshot round-trip mid-chase preserves DashingTo + ActiveProjectileId.
            sim.Step();
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.AreEqual(VespaHarpoonState.DashingTo, VespaT.Of(mirror.GetUnit(v.Id)).State);
            Assert.AreEqual(t.ActiveProjectileId, VespaT.Of(mirror.GetUnit(v.Id)).ActiveProjectileId);

            Run(0.55);
            Assert.IsNull(v.Dash);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State, "Vespa catches spear after flying all the way behind it");
            Assert.AreEqual(1500f, v.Position.X, 20f, "Vespa must fly all the way to the spear landing point, not stop early");
            float expectedBoth = v.Agility * (t.ThrowDamageMultiplier + t.ReturnDamageMultiplier);
            Assert.AreEqual(target.MaxHealth - expectedBoth, target.Health, 1e-2f, "Both flying spear AND chasing Vespa D-dash hit target");
            Assert.AreEqual(2f, t.GungnirCooldownReduced, 1e-4f, "Throw hit + D-dash hit both reduce R CD (-2s)");

            // 3. Unit-targeted R + immediate D chase mid-flight!
            t.CooldownRemaining = 0f;
            v.Position = Vector2.Zero;
            Run(0.5);
            target.Position = new Vector2(1000f, 0f);
            target.Health = target.MaxHealth;

            Assert.IsTrue(sim.Apply(v, Order.CastOn(6, target.Id, target.Position)));
            RunCeil(0.31);
            sim.Step();
            Assert.IsTrue(sim.Apply(v, Order.Cast(5, Vector2.Zero)), "D chases tracking spear too");
            target.Position = new Vector2(1000f, 350f);
            Run(0.50);
            Assert.AreEqual(VespaHarpoonState.InHand, t.State);
            Assert.AreEqual(target.MaxHealth - expectedBoth, target.Health, 1e-2f, "Tracking spear + chasing D-dash both hit moving target");
            Assert.AreEqual(200f, Vector2.Distance(v.Position, target.Position), 20f, "D-dash chasing unit-targeted R overshoots 200u past target");
            Assert.Greater(v.Position.X, target.Position.X, "Vespa exited behind the tracked target");
        }

        [Test]
        public void PassiveBreak_DisablesMangShinBarrierLifestealStunGuardChargingBleedAndTremorFlavors_AndRestoresOnExpiry()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnIkki(1, 300f, 0f, mr: 0f);
            var enemyPreTremor = SpawnIkki(1, 450f, 0f, mr: 0f);
            var d = VespaD.Of(v);
            var w = VespaW.Of(v);
            var e = VespaE.Of(v);
            var e2 = (VespaEStinger)v.Abilities[4];
            var r = VespaT.Of(v);
            var guard = VespaGuard.Of(v);
            var hd = VespaHwandoD.Of(v);

            Unlock(v, VespaTalents.Hwando);
            Unlock(v, VespaTalents.MangMastery);
            Unlock(v, VespaTalents.ShinMastery);
            Unlock(v, VespaTalents.ProtectionOfHeart);
            Unlock(v, VespaTalents.Beesting);
            Unlock(v, VespaTalents.Waspsting);
            Unlock(v, VespaTalents.CautiousMovement);
            Unlock(v, VespaTalents.Instinct);

            float baseAgi = v.Agility;
            float baseSpd = v.MoveSpeed;

            // Place Tremor (with Hemorrhage+Reverb) on enemyPreTremor BEFORE Break, then clear Bleed so we can verify burst does not add bonus Bleed/Reverb while Broken.
            VespaD.ApplyTremor(sim, v, enemyPreTremor, 4);
            enemyPreTremor.modifiers.RemoveAll(m => m is VespaBleedModifier);
            Assert.AreEqual(4, TremorModifier.Of(enemyPreTremor)?.Stacks);

            // Activate Shin (1000 charge -> ShinActive + 1 Mang + 400 barrier + 20% DR + 80 MS + +10 AGI + +1 shield LVL).
            sim.ApplyDamage(v, enemy, 1000f);
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase);
            Assert.AreEqual(baseAgi + 10f, v.Agility, 1e-3f);
            Assert.AreEqual(1, v.Abilities[0].EffectiveCombatLevel(v));
            Assert.AreEqual(2, e.EffectiveCombatLevel(v));
            Assert.AreEqual(0.20f, v.IncomingDamageReduction, 1e-4f);
            Assert.AreEqual(baseSpd + 80f, v.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(400f, v.Barrier, 1e-2f);
            Assert.AreEqual(400f, v.MaxBarrier, 1e-2f);
            Assert.AreEqual(2, w.EffectiveDefenseLevel(v));
            Assert.AreEqual(2, e2.EffectiveDefenseLevel(v));
            Assert.AreEqual(2, guard.EffectiveDefenseLevel(v));
            Assert.AreEqual(3, hd.EffectiveDefenseLevel(v));
            Assert.AreEqual(2, r.EffectiveCastDefenseLevel(v));

            // Apply Kiritsugu Origin Bullet (Break) for 2.0s on the SAME tick as Shin activation!
            sim.ApplyModifier<KiritsuguBulletModifier>(v, enemy, 2.0f);
            Assert.IsTrue(v.ArePassivesDisabled);

            // 1. Mang LVL + AGI disabled.
            Assert.AreEqual(baseAgi, v.Agility, 1e-3f, "Break disables Mang Agility bonus");
            Assert.AreEqual(0, v.CombatLevelBonus, "Break disables Mang CombatLevelBonus");
            Assert.AreEqual(0, v.Abilities[0].EffectiveCombatLevel(v));
            Assert.AreEqual(1, e.EffectiveCombatLevel(v));
            Assert.AreEqual(1, e2.EffectiveCombatLevel(v));

            // 2. Shin DR / MS / barrier / shield LVL bonus disabled.
            Assert.AreEqual(0f, v.IncomingDamageReduction, 1e-4f, "Break disables Shin DR");
            Assert.AreEqual(0f, ShinModifier.Of(v).MoveSpeedBonus, 1e-4f, "Break disables Shin MS bonus");
            Assert.AreEqual(0f, v.Barrier, 1e-4f, "Break disables Shin barrier amount");
            Assert.AreEqual(0f, v.MaxBarrier, 1e-4f, "Break disables Shin max barrier");
            Assert.AreEqual(1, w.EffectiveDefenseLevel(v));
            Assert.AreEqual(1, e2.EffectiveDefenseLevel(v));
            Assert.AreEqual(1, guard.EffectiveDefenseLevel(v));
            Assert.AreEqual(2, hd.EffectiveDefenseLevel(v));
            Assert.AreEqual(1, r.EffectiveCastDefenseLevel(v));

            // 3. Same-tick Hwando stun guard disabled while Broken.
            Assert.IsFalse(VespaD.ShouldBlockSameTickStun(sim, v), "Break disables Hwando same-tick stun guard");
            sim.ApplyModifier<StunModifier>(v, enemy, 0.2f);
            Assert.IsTrue(v.IsStunned, "Stun must land on same tick when passives are Broken");

            // 4. Incoming damage bypasses barrier and Shin DR (full 200 damage to HP), leaving stored barrier & ShinCharge intact.
            float hpBeforeHit = v.Health;
            float takenBroken = sim.ApplyDamage(enemy, v, 200f);
            Assert.AreEqual(200f, takenBroken, 1e-2f, "No Shin DR during Break");
            Assert.AreEqual(hpBeforeHit - 200f, v.Health, 1e-2f, "Shin barrier must NOT absorb damage during Break");
            Assert.AreEqual(400f, ShinModifier.Of(v).Barrier, 1e-2f, "Stored Shin barrier remains intact while Break pauses it");
            Assert.AreEqual(1000f, d.ShinCharge, 1e-2f, "Shin bar does not drain while Broken");

            // 5. Hwando Shin lifesteal blocked during Break.
            float hpBeforeDeal = v.Health;
            sim.ApplyDamage(v, enemy, 300f);
            Assert.AreEqual(hpBeforeDeal, v.Health, 1e-2f, "Break blocks Hwando Shin lifesteal");
            Assert.AreEqual(1000f, d.ShinCharge, 1e-2f);

            // 6. Bleed & Tremor application blocked during Break.
            VespaD.ApplyTremor(sim, v, enemy, 3);
            VespaD.ApplyBleed(sim, v, enemy, 3);
            Assert.IsNull(TremorModifier.Of(enemy), "Break blocks Tremor application");
            Assert.IsNull(VespaBleedModifier.Of(enemy), "Break blocks Bleed application");

            // 7. Passive Tremor Burst flavor procs (Beesting bonus Bleed & Waspsting Reverb stat debuff) blocked during Break.
            float preBurstAgi = enemyPreTremor.Agility;
            VespaD.TriggerTremorBurst(sim, v, enemyPreTremor);
            Assert.IsNull(VespaBleedModifier.Of(enemyPreTremor), "Break blocks Beesting bonus Bleed on Tremor Burst");
            Assert.AreEqual(0, enemyPreTremor.Modifiers.OfType<TremorReverbDebuffModifier>().Count(), "Break blocks Waspsting Reverb debuff on Tremor Burst");
            Assert.AreEqual(preBurstAgi, enemyPreTremor.Agility, 1e-3f);

            // 8. When Break expires, Mang, Shin, Barrier, MS, DR, and shield LVL bonus restore cleanly!
            Run(2.1);
            Assert.IsFalse(v.ArePassivesDisabled);
            Assert.AreEqual(baseAgi + 10f, v.Agility, 1e-3f);
            Assert.AreEqual(1, v.Abilities[0].EffectiveCombatLevel(v));
            Assert.AreEqual(0.20f, v.IncomingDamageReduction, 1e-4f);
            Assert.AreEqual(baseSpd + 80f, v.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(400f, v.Barrier, 1e-2f);
            Assert.AreEqual(2, w.EffectiveDefenseLevel(v));
            Assert.AreEqual(3, hd.EffectiveDefenseLevel(v));

            // 9. Break blocks DualMang OOC Shin recovery while active, then allows it after Break expires.
            sim.Heal(v, 3000f);
            sim.ApplyDamage(enemy, v, 1500f); // 1200 post-DR -> drains 400 barrier + 1000 Shin -> DualMang
            Assert.AreEqual(VespaShinPhase.DualMang, d.ShinPhase);
            Run(7.8);
            Assert.AreEqual(VespaShinPhase.DualMang, d.ShinPhase);
            sim.ApplyModifier<KiritsuguBulletModifier>(v, enemy, 1.0f);
            Run(0.5); // past 8.0s OOC while still Broken
            Assert.AreEqual(VespaShinPhase.DualMang, d.ShinPhase, "Break must prevent DualMang OOC EnterShinActive");
            Run(0.6); // Break expires
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase, "DualMang OOC restores Shin once Break expires");

            // 10. Break blocks Shin charging (dealt, taken, and blocked damage) during Charging phase.
            sim.RestoreTrainingUnits();
            Assert.AreEqual(VespaShinPhase.Charging, d.ShinPhase);
            Assert.AreEqual(0f, d.ShinCharge, 1e-4f);
            sim.ApplyModifier<KiritsuguBulletModifier>(v, enemy, 2.0f);
            sim.ApplyDamage(v, enemy, 400f);
            sim.ApplyDamage(enemy, v, 400f);
            d.AddShinChargeFromBlockedDamage(sim, v, 400f);
            Assert.AreEqual(0f, d.ShinCharge, 1e-4f, "Break must block all Shin charging sources");
        }

        [Test]
        public void MaximizeSpeed_ParriedQ_Q2_AndE2Dashes_DoNotReduceFCooldown()
        {
            // 1. Parried Q1 dash hitting an enemy behind Vespa must NOT reduce F cooldown.
            var v = SpawnVespa(0, 0f, 0f);
            var defender = SpawnIkki(1, 220f, 0f, mr: 0f);
            var behindEnemy = SpawnIkki(1, -200f, 0f, mr: 0f);
            var f = VespaF.Of(v);
            Unlock(v, VespaTalents.MaximizeSpeed);

            sim.ApplyDefense(defender, defender, level: 2, duration: 5f, angle: 360f, ParryKind.Reflect);
            f.CooldownRemaining = 15f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(800f, 0f))));
            Run(0.5);
            Assert.Less(behindEnemy.Health, behindEnemy.MaxHealth, "Parried Q1 dash must reflect back and damage behindEnemy");
            Assert.AreEqual(15f - 0.5f, f.CooldownRemaining, 0.08f, "Parried Q1 dash must NOT reduce F cooldown");

            // 2. Parried Q2 recast dash hitting an enemy must NOT reduce F cooldown.
            sim = new Simulation();
            v = SpawnVespa(0, 0f, 0f);
            f = VespaF.Of(v);
            Unlock(v, VespaTalents.MaximizeSpeed);
            // Cast Q1 along -X in open space so Q2 dashes +X from (-800, 0) to (0, 0).
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(-800f, 0f))));
            Run(0.45);
            Assert.IsTrue(((VespaQ)v.Abilities[0]).RecastOpen);
            var q2Def = SpawnIkki(1, v.Position.X + 220f, 0f, mr: 0f);
            var q2Behind = SpawnIkki(1, v.Position.X - 200f, 0f, mr: 0f);
            sim.ApplyDefense(q2Def, q2Def, level: 2, duration: 5f, angle: 360f, ParryKind.Reflect);
            f.CooldownRemaining = 15f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, Vector2.Zero)));
            Run(0.4);
            Assert.Less(q2Behind.Health, q2Behind.MaxHealth, "Parried Q2 dash must reflect back and damage q2Behind");
            Assert.AreEqual(15f - 0.4f, f.CooldownRemaining, 0.08f, "Parried Q2 dash must NOT reduce F cooldown");

            // 3. Parried E2 (Yellow Apic Stinger) dash hitting an enemy must NOT reduce F cooldown.
            sim = new Simulation();
            v = SpawnVespa(0, 0f, 0f);
            f = VespaF.Of(v);
            Unlock(v, VespaTalents.MaximizeSpeed);
            sim.Wtf = true;
            for (int s = 0; s < 3; s++)
            {
                Assert.IsTrue(sim.Apply(v, Order.Cast(3, v.Position + new Vector2(50f, 0f))));
                RunCeil(0.15);
            }
            sim.Wtf = false;
            v.Knockback = null;
            v.Position = Vector2.Zero;
            Assert.AreSame(v.Abilities[4], sim.ActiveForm(v, 3));

            var e2Def = SpawnIkki(1, 220f, 0f, mr: 0f);
            var e2Behind = SpawnIkki(1, -200f, 0f, mr: 0f);
            sim.ApplyDefense(e2Def, e2Def, level: 2, duration: 5f, angle: 360f, ParryKind.Reflect);
            f.CooldownRemaining = 15f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, new Vector2(600f, 0f))));
            Run(0.8);
            Assert.Less(e2Behind.Health, e2Behind.MaxHealth, "Parried E2 dash must reflect back and damage e2Behind");
            Assert.AreEqual(15f - 0.8f, f.CooldownRemaining, 0.08f, "Parried E2 dash must NOT reduce F cooldown");
        }
    }
}

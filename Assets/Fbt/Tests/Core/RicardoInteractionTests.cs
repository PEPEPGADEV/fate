using System;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed partial class RicardoTests
    {
        [Test]
        public void WhiteTalents_ApplyStatBarrierAndDamageBonuses_WithoutCooldownOrMagicResistCuts()
        {
            // 1. Flat stat, bleed, mark/decay duration, CrushingImpact constants, and IronGuard barrier (no MR / ally-radius / F CD cuts).
            {
                var (sim, ric, enemy) = Pair(200f, 5000f);
                var farAlly = SpawnIkki(sim, new Vector2(680f, 0f), team: 0, hp: 2000f);
                var d = RicardoD.Of(ric);
                var f = RicardoF.Of(ric);

                Unlock(sim, ric, TalentTier.White, RicardoTalents.ThickSkin);
                Unlock(sim, ric, TalentTier.White, RicardoTalents.HeavyKnuckles);
                Unlock(sim, ric, TalentTier.White, RicardoTalents.StreetStride);
                Unlock(sim, ric, TalentTier.White, RicardoTalents.JaggedStrikes);
                Unlock(sim, ric, TalentTier.White, RicardoTalents.IronGuard);
                Unlock(sim, ric, TalentTier.White, RicardoTalents.LongGrudge);
                Unlock(sim, ric, TalentTier.White, RicardoTalents.CrushingImpact);

                Assert.AreEqual(2300f, ric.MaxHealth, 0.1f, "ThickSkin grants +200 Max HP only.");
                Assert.AreEqual(0.25f, ric.MagicResistance, 0.001f, "ThickSkin must not boost Magic Resistance.");
                Assert.AreEqual(82f, ric.Strength, 0.1f, "HeavyKnuckles grants +10 STR.");
                Assert.AreEqual(350f, ric.CurrentMoveSpeed, 0.1f, "StreetStride grants +30 Move Speed.");
                Assert.AreEqual(600f, d.RangeHintFor(ric), 0.1f, "StreetStride must not expand ally radius.");
                sim.ApplyDamage(enemy, farAlly, 400f, isDirect: true);
                Assert.AreEqual(0, d.Stacks, "Ally at 680 u remains outside 600 u D radius.");

                d.ApplyBleed(sim, ric, enemy, baseStacks: 2);
                Assert.AreEqual(3, VespaBleedModifier.Of(enemy).Stacks, "JaggedStrikes adds +1 Bleed stack.");
                Assert.AreEqual(18f, d.EffectiveMarkDuration(ric), 0.01f);
                Assert.AreEqual(13f, d.EffectiveMaxStackDecayDuration(ric), 0.01f);
                Assert.AreEqual(35f, RicardoTalents.CrushingImpactWallDamagePct, 0.01f);
                Assert.AreEqual(0.25f, RicardoTalents.CrushingImpactWallStunBonus, 0.001f);

                Assert.AreEqual(30f, f.EffectiveCooldown(ric), 0.01f, "IronGuard must not cut F cooldown.");
                ric.Health = ric.MaxHealth;
                Assert.IsTrue(sim.Apply(ric, Order.Cast(4, Vector2.Zero)));
                Run(sim, 0.10);
                Assert.IsNull(RicardoBarrierModifier.Of(ric), "F barrier must not be granted before counter procs.");
                Assert.AreEqual(0f, sim.ApplyDamage(enemy, ric, 100f, isDirect: true), 0.01f);
                Assert.AreEqual(220f, RicardoBarrierModifier.Of(ric).CurrentAmount, 0.5f, "IronGuard min barrier on proc: 140 + 80.");
                Run(sim, 0.80);
                ric.modifiers.RemoveAll(m => m is RicardoBarrierModifier);
                f.CooldownRemaining = 0f;
                ric.Health = ric.MaxHealth - 1000f;
                Assert.IsTrue(sim.Apply(ric, Order.Cast(4, Vector2.Zero)));
                Run(sim, 0.10);
                Assert.IsNull(RicardoBarrierModifier.Of(ric), "F barrier must not be granted before counter procs.");
                Assert.AreEqual(0f, sim.ApplyDamage(enemy, ric, 100f, isDirect: true), 0.01f);
                Assert.AreEqual(260f, RicardoBarrierModifier.Of(ric).CurrentAmount, 0.5f, "IronGuard barrier on proc: 26% of 1000 missing HP.");
            }

            // 2. RelentlessBrawler adds +0.15 * STR to every Q punch/kick and W strike, leaving Q/W cooldowns unchanged.
            {
                var (sim, ric, enemy) = Pair(90f, 5000f);
                Unlock(sim, ric, TalentTier.White, RicardoTalents.RelentlessBrawler);
                var q = RicardoQ.Of(ric);
                var w = RicardoW.Of(ric);
                Assert.AreEqual(10.5f, q.EffectiveCooldown(ric), 0.01f, "RelentlessBrawler must not cut Q cooldown.");
                Assert.AreEqual(14.0f, w.EffectiveCooldown(ric), 0.01f, "RelentlessBrawler must not cut W cooldown.");

                Assert.IsTrue(sim.Apply(ric, Order.Cast(0, enemy.Position)));
                Run(sim, 0.34);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(0, enemy.Position)));
                Run(sim, 0.34);
                float expectedQ = (q.PunchDamageMultiplier + q.KickDamageMultiplier + 2f * RicardoTalents.RelentlessBrawlerStrMult)
                    * 72f * (1f - enemy.MagicResistance);
                Assert.AreEqual(5000f - expectedQ, enemy.Health, 1.0f);
                Assert.Greater(q.CooldownRemaining, 9.8f);

                enemy.Health = 5000f;
                ric.Position = Vector2.Zero;
                enemy.Position = new Vector2(260f, 0f);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(1, new Vector2(600f, 0f))));
                Run(sim, 1.50);
                float expectedW = ((w.Hit12DamageMultiplier + RicardoTalents.RelentlessBrawlerStrMult) * 2f
                    + (w.Hit3DamageMultiplier + RicardoTalents.RelentlessBrawlerStrMult)) * 72f * (1f - enemy.MagicResistance);
                Assert.AreEqual(5000f - expectedW, enemy.Health, 1.0f);
                Assert.Greater(w.CooldownRemaining, 12.2f);
            }
        }

        [Test]
        public void ComboG_RelicLocked_UnbreakableHold_RecastThrowIntoEnemy_AndAutoThrowOnExpiry()
        {
            // 1. Relic-locked 1x/round, unbreakable 2 s Holding, recast G throws victim into enemy2 -> SkyLeap -> crater slam.
            {
                var sim = new Simulation();
                sim.StartMatch(new Vector2(-1000f, 0f), new Vector2(1000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
                var ric = SpawnRic(sim, Vector2.Zero);
                var victim = SpawnIkki(sim, new Vector2(200f, 0f), hp: 6000f);
                var enemy2 = SpawnIkki(sim, new Vector2(200f, 360f), hp: 6000f);
                var g = RicardoCombo.Of(ric);

                Assert.IsTrue(g.IsLocked(sim, ric));
                Assert.IsFalse(sim.Apply(ric, Order.Cast(7, victim.Position)));
                Assert.IsTrue(sim.GiveHeroRelic(ric));
                Assert.IsFalse(g.IsLocked(sim, ric));

                Assert.IsTrue(sim.Apply(ric, Order.Cast(7, victim.Position)));
                Run(sim, 0.25);
                Assert.AreEqual(10, RicardoD.Of(ric).Stacks, "G first cast grants max Vengeance stacks for OST + empowered state.");
                Assert.IsTrue(RicardoD.Of(ric).IsFullStacks);
                Assert.AreEqual(RicardoComboStage.Holding, g.Stage);
                Assert.AreEqual(victim.Id, g.VictimId);
                Assert.Greater(sim.UnitHeight(victim), 20f, "Held victim is lifted in Ricardo's outstretched grip.");
                Assert.IsTrue(ric.IsComboProtected);

                sim.ApplyModifier<StunModifier>(ric, enemy2, 1.0f, isDirect: true);
                sim.Dispel(victim, strong: true, buffs: true, debuffs: true);
                Assert.AreEqual(RicardoComboStage.Holding, g.Stage);
                Assert.IsNotNull(RicardoGrabHoldModifier.Of(victim, ric));

                Assert.IsTrue(sim.Apply(ric, Order.Aim(enemy2.Position)));
                sim.Step();
                Assert.IsTrue(sim.Apply(ric, Order.Cast(7, enemy2.Position)));
                Assert.AreEqual(RicardoComboStage.ThrowFollow, g.Stage);

                bool sawThrowHit = false, sawCharging = false, sawSkyLeap = false;
                float enemy2Stun = 0f, peakRicH = 0f;
                for (int i = 0; i < TestTime.Ticks(3.60); i++)
                {
                    sim.Step();
                    peakRicH = Math.Max(peakRicH, sim.UnitHeight(ric));
                    if (g.Stage == RicardoComboStage.Charging) sawCharging = true;
                    if (g.Stage == RicardoComboStage.SkyLeap) sawSkyLeap = true;
                    if (!sawThrowHit && g.ThrowHitEnemyDone) { sawThrowHit = true; enemy2Stun = MaxStunRemaining(enemy2); }
                }

                Assert.IsTrue(sawThrowHit);
                Assert.GreaterOrEqual(enemy2Stun, g.ThrowHitStun - 0.10f);
                Assert.IsTrue(sawCharging, "G charges energy on the ground after throw before leaping.");
                Assert.IsTrue(sawSkyLeap);
                Assert.Greater(peakRicH, 400f);
                Assert.AreEqual(RicardoComboStage.None, g.Stage);
                float expectedPrimary = ric.Strength * (g.LandingPrimaryDamageMultiplier + g.MarkedBonusDamageMultiplier) * (1f - victim.MagicResistance);
                Assert.LessOrEqual(victim.Health, 6000f - expectedPrimary + 1.5f);
                Assert.Less(enemy2.Health, 5500f);
                Assert.IsTrue(g.UsedThisRound);
                Assert.IsTrue(g.IsExhausted(sim, ric));
                Assert.IsFalse(sim.Apply(ric, Order.Cast(7, victim.Position)));
            }

            // 2. Auto-throws forward if 2 s Holding expires without recast.
            {
                var sim = new Simulation();
                var ric = SpawnRic(sim, Vector2.Zero);
                var victim = SpawnIkki(sim, new Vector2(200f, 0f), hp: 6000f);
                var g = RicardoCombo.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.Cast(7, victim.Position)));
                Run(sim, 0.25);
                Assert.AreEqual(RicardoComboStage.Holding, g.Stage);
                Assert.AreEqual(10, RicardoD.Of(ric).Stacks);

                float preThrowX = victim.Position.X;
                Run(sim, 2.05);
                Assert.AreNotEqual(RicardoComboStage.Holding, g.Stage);
                Assert.AreNotEqual(RicardoComboStage.None, g.Stage);

                bool sawCharging = false, pinnedAfterLanding = false;
                for (int i = 0; i < TestTime.Ticks(3.60); i++)
                {
                    sim.Step();
                    if (g.Stage == RicardoComboStage.Charging) sawCharging = true;
                    if (g.Stage == RicardoComboStage.SkyLeap && g.VictimStopped && victim.IsStunned)
                        pinnedAfterLanding = true;
                }
                Assert.IsTrue(sawCharging, "Auto-throw enters ground Charging before SkyLeap.");
                Assert.IsTrue(pinnedAfterLanding, "Unobstructed thrown victim should be pinned on landing until dive impact.");
                Assert.AreEqual(RicardoComboStage.None, g.Stage);
                Assert.Greater(victim.Position.X - preThrowX, 900f);
                Assert.Less(victim.Health, 5650f);
            }
        }

        [TestCase(Loadouts.Len, false, 1f)]
        [TestCase(Loadouts.Ilyasviel, true, 3f)]
        public void ComboG_BlocksMovementAndSealWUntilImpact_ThenLeavesDispellableStun(
            string masterLoadout, bool empowered, float victimSpeed)
        {
            var (sim, ric, victim) = Pair();
            var otherAttacker = SpawnIkki(sim, new Vector2(400f, -300f), team: ric.Team);
            var master = sim.SpawnMaster(victim, masterLoadout);
            master.MasterEmpowered = empowered;
            int mana = master.MasterMana;
            var seal = SealShortTeleport.Of(master);
            victim.BaseTimeScale = victimSpeed;
            var g = RicardoCombo.Of(ric);
            Assert.IsTrue(sim.Apply(ric, Order.Cast(7, victim.Position)));
            for (int i = 0; i < TestTime.Ticks(0.5) && g.Stage != RicardoComboStage.Holding; i++)
                sim.Step();
            Assert.AreEqual(RicardoComboStage.Holding, g.Stage);

            bool flew = false, landed = false, charged = false, jumped = false, dived = false;
            for (int i = 0; i < TestTime.Ticks(4.0) && g.Stage != RicardoComboStage.Recovery; i++)
            {
                Assert.AreEqual(victimSpeed, victim.TimeScale, 0.001f);
                Assert.IsTrue(ric.IsComboProtected);
                Assert.IsNull(sim.ApplyModifier<StunModifier>(ric, victim, 1f));
                Assert.IsFalse(ric.IsStunned);
                Assert.IsTrue(victim.IsStunned);
                Assert.IsTrue(victim.IsTeleportLocked);
                var escape = victim.Position + Vector2.UnitY * 400f;
                Assert.IsFalse(sim.Apply(victim, Order.Move(escape)));
                Assert.IsFalse(sim.Apply(victim, Order.Cast(1, escape).WithMaster()));
                Assert.IsNull(victim.MoveTarget);
                if (g.Stage == RicardoComboStage.Holding)
                {
                    Assert.IsTrue(sim.Apply(ric, Order.Cast(7, ric.Position + Vector2.UnitX * 1500f)));
                    Assert.AreEqual(RicardoComboStage.ThrowFollow, g.Stage);
                    continue;
                }
                if (victim.Knockback is KnockbackState flight)
                {
                    flew = true;
                    Assert.AreEqual(ric.Id, flight.ClockOwnerId);
                    sim.ApplyKnockback(victim, otherAttacker, Vector2.UnitY, 500f, 0.25f);
                    Assert.AreSame(flight, victim.Knockback, "A second knockback must not replace the G throw.");
                }
                landed |= g.VictimStopped && victim.IsAnchored;
                charged |= g.Stage == RicardoComboStage.Charging;
                jumped |= g.Stage == RicardoComboStage.SkyLeap;
                dived |= g.Stage == RicardoComboStage.Dive;
                sim.Step();
            }

            Assert.IsTrue(flew && landed && charged && jumped && dived);
            Assert.AreEqual(RicardoComboStage.Recovery, g.Stage);
            Assert.IsFalse(ric.IsComboProtected);
            Assert.AreEqual(mana, master.MasterMana);
            Assert.AreEqual(0, seal.TeleportEvent);
            Assert.AreEqual(0f, seal.CooldownRemaining);
            Assert.IsNull(RicardoGrabHoldModifier.Of(victim, ric));
            Assert.IsFalse(victim.IsTeleportLocked);
            Assert.GreaterOrEqual(MaxStunRemaining(victim), g.LandingPrimaryStun - Simulation.TickDt * victimSpeed - 0.001f);
            var destination = victim.Position + Vector2.UnitY * 400f;
            Assert.IsTrue(sim.Apply(victim, Order.Cast(1, destination).WithMaster()));
            Assert.AreEqual(1, seal.TeleportEvent);
            Assert.AreEqual(mana - seal.ManaCost(master), master.MasterMana);
            Assert.Less(Vector2.Distance(destination, victim.Position), 0.1f);
            Assert.IsFalse(victim.IsStunned);
            Assert.IsTrue(sim.Apply(victim, Order.Move(Vector2.Zero)));
        }

        [TestCase(false, 160f)]
        [TestCase(true, 134f)]
        public void Ilyasviel_BoostsBothVengeancePools_AndCappedLvl2DoesNotBoostComboG(bool upgraded, float hit)
        {
            var (sim, ric, enemy) = Pair();
            var ally = SpawnIkki(sim, new Vector2(0f, 300f), team: 0);
            var ilya = sim.SpawnMaster(ric, Loadouts.Ilyasviel);
            ilya.MasterUpgraded = upgraded;
            Assert.IsTrue(sim.Apply(ric, Order.Cast(4, Vector2.Zero).WithMaster()));
            Run(sim, IlyasvielBlessing.Of(ilya).CastTime + 0.05);

            var d = RicardoD.Of(ric);
            sim.ApplyDamage(enemy, ric, hit, isDirect: true);
            Assert.AreEqual(1, d.Stacks);
            sim.ApplyDamage(enemy, ally, hit, isDirect: true);
            Assert.AreEqual(2, d.Stacks);

            // Upgraded Ilyasviel caps LVL boost at LVL 2: LVL 1 skills become LVL 2, while LVL 4 Combo G stays LVL 4.
            Assert.AreEqual(upgraded ? 2 : 1, RicardoQ.Of(ric).EffectiveCombatLevel(ric));
            Assert.AreEqual(4, RicardoCombo.Of(ric).EffectiveCombatLevel(ric));
            sim.ApplyDefense(enemy, enemy, 4, 2f, 360f, ParryKind.None);
            Assert.IsTrue(sim.Apply(ric, Order.Cast(7, enemy.Position)));
            Run(sim, 0.30);
            Assert.AreEqual(RicardoComboStage.None, RicardoCombo.Of(ric).Stage);
            Assert.IsNull(RicardoGrabHoldModifier.Of(enemy, ric));
        }

        [TestCase(Loadouts.Len, MasterState.LenLastStand)]
        [TestCase(Loadouts.Ilyasviel, MasterState.Downed)]
        public void ComboG_ReleasesMasterWhoFallsDuringGrab(string loadout, MasterState fallenState)
        {
            var (sim, ric, hero) = Pair(1800f);
            var master = sim.SpawnMaster(hero, loadout);
            Assert.IsTrue(MasterCore.Activate(sim, master, 10f, new Vector2(200f, 0f)));
            Assert.IsTrue(sim.Apply(ric, Order.Cast(7, master.Position)));
            Run(sim, 0.25);
            var g = RicardoCombo.Of(ric);
            Assert.AreEqual(RicardoComboStage.Holding, g.Stage);
            Assert.AreEqual(master.Id, g.VictimId);

            sim.ApplyDamage(ric, master, master.MaxHealth * 2f, isDirect: true);
            Assert.AreEqual(fallenState, master.MasterState);
            var fallPosition = master.Position;
            sim.Step();
            Assert.AreEqual(RicardoComboStage.None, g.Stage);
            Assert.IsNull(RicardoGrabHoldModifier.Of(master, ric));
            Assert.IsFalse(ric.IsComboProtected);
            Assert.AreEqual(fallPosition, master.Position);
            if (fallenState == MasterState.LenLastStand)
                Assert.IsTrue(sim.Apply(hero, Order.Cast(3, Vector2.Zero).WithMaster()));
        }

        [Test]
        public void Len_CancelsQWithoutCooldown_ButCannotCancelG()
        {
            var (sim, ric, enemy) = Pair();
            sim.SpawnMaster(ric, Loadouts.Len);
            Assert.IsTrue(sim.Apply(ric, Order.Cast(0, enemy.Position)));
            Assert.AreSame(RicardoQ.Of(ric), ric.Casting);
            Assert.IsTrue(sim.Apply(ric, Order.Move(Vector2.UnitY * 400f)));
            Assert.IsNull(ric.Casting);
            Assert.AreEqual(0f, RicardoQ.Of(ric).CooldownRemaining);

            Assert.IsTrue(sim.Apply(ric, Order.Cast(7, enemy.Position)));
            sim.Apply(ric, Order.Stop());
            Assert.AreSame(RicardoCombo.Of(ric), ric.Casting);
            Run(sim, 0.30);
            Assert.AreEqual(RicardoComboStage.Holding, RicardoCombo.Of(ric).Stage);
        }

        [Test]
        public void RedTalent_TheFamily_TeamGate_PassiveRedirectAndAlliesStr_AndActiveGuardIntercept()
        {
            var sim = new Simulation();
            var ric = SpawnRic(sim, Vector2.Zero);
            var enemy = SpawnIkki(sim, new Vector2(450f, 0f));
            var d = RicardoD.Of(ric);

            Assert.IsTrue(sim.AddTalentCurrency(ric, TalentTier.Red, 1));
            Assert.IsFalse(TalentCatalog.CanUnlock(sim, ric, RicardoTalents.TheFamily));
            Assert.IsFalse(sim.UnlockTalent(ric, RicardoTalents.TheFamily));

            var ally = SpawnIkki(sim, new Vector2(300f, 0f), team: 0, hp: 2000f);
            Assert.IsTrue(TalentCatalog.CanUnlock(sim, ric, RicardoTalents.TheFamily));
            Assert.IsTrue(sim.UnlockTalent(ric, RicardoTalents.TheFamily));
            Assert.AreSame(RicardoDFamily.Of(ric), sim.ActiveForm(ric, 3));

            // 1. The Family expands D aura radius to 1000 u (+20 STR when all allies are inside 1000 u).
            Assert.AreEqual(RicardoTalents.TheFamilyAuraRadius, d.EffectiveAllyRadius(ric), 0.01f);
            Assert.AreEqual(RicardoTalents.TheFamilyAuraRadius, d.RangeHintFor(ric), 0.01f);
            sim.Step();
            Assert.IsTrue(d.AllAlliesInRange);
            Assert.AreEqual(72f + RicardoTalents.TheFamilyAllAlliesStrBonus, ric.Strength, 0.01f);
            ally.Position = new Vector2(900f, 0f);
            sim.Step();
            Assert.IsTrue(d.AllAlliesInRange, "Ally at 900 u must stay inside 1000 u The Family aura.");
            Assert.AreEqual(72f + RicardoTalents.TheFamilyAllAlliesStrBonus, ric.Strength, 0.01f);
            ally.Position = new Vector2(1100f, 0f);
            sim.Step();
            Assert.IsFalse(d.AllAlliesInRange, "Ally at 1100 u must be outside 1000 u The Family aura.");
            Assert.AreEqual(72f, ric.Strength, 0.01f);

            // 2. Passive 10% ally damage redirect & 2x ally stacks work at 900 u (inside 1000 u aura).
            ally.Position = new Vector2(900f, 0f);
            sim.Step();
            float ricHp0 = ric.Health, allyHp0 = ally.Health;
            sim.ApplyDamage(enemy, ally, 200f, isDirect: true);
            Assert.AreEqual(180f, allyHp0 - ally.Health, 0.5f);
            Assert.AreEqual(20f, ricHp0 - ric.Health, 0.5f);
            Assert.AreEqual(2, d.Stacks);

            // 3. Active D ("БРАТАААН!", 1.0 s guard) intercepts hit within 1.0 s: ally takes 0, Ricardo teleports in, pushes ally back, takes damage.
            ric.Position = Vector2.Zero;
            ally.Position = new Vector2(700f, 0f);
            enemy.Position = new Vector2(820f, 0f);
            Assert.IsTrue(sim.Apply(ric, Order.CastOn(3, ally.Id, ally.Position)));
            Run(sim, 0.10);
            var guard = RicardoFamilyGuardModifier.Of(ally, ric);
            Assert.IsNotNull(guard);
            Assert.AreEqual(1.0f, guard.TotalDuration, 0.01f);
            Assert.LessOrEqual(guard.Remaining, 1.0f);

            float allyHp1 = ally.Health, ricHp1 = ric.Health;
            Assert.AreEqual(0f, sim.ApplyDamage(enemy, ally, 300f, isDirect: true), 0.01f);
            Assert.AreEqual(allyHp1, ally.Health, 0.01f);
            Assert.AreEqual(300f, ricHp1 - ric.Health, 0.5f);
            Assert.Less(Vector2.Distance(ric.Position, new Vector2(700f, 0f)), 120f);
            Run(sim, 0.40);
            Assert.Less(ally.Position.X, 300f, "Ally is pushed far toward Ricardo's old position.");

            // 4. At 10 stacks, Family intercept triggers free F counter (T slam) ONLY if received damage >= 75.
            RicardoDFamily.Of(ric).CooldownRemaining = 0f;
            d.GrantStacks(sim, ric, 10);
            ric.Position = Vector2.Zero;
            ally.Position = new Vector2(700f, 0f);
            enemy.Position = new Vector2(820f, 0f);
            Assert.IsTrue(sim.Apply(ric, Order.CastOn(3, ally.Id, ally.Position)));
            Run(sim, 0.10);
            Assert.AreEqual(0f, sim.ApplyDamage(enemy, ally, 74f, isDirect: true), 0.01f);
            Assert.IsFalse(RicardoT.Of(ric).CounterSlamActive, "Family intercept of < 75 damage must still protect ally without proccing free counter.");
            Assert.IsFalse(RicardoF.Of(ric).Active);
            Run(sim, 0.40);

            RicardoDFamily.Of(ric).CooldownRemaining = 0f;
            ric.Position = Vector2.Zero;
            ally.Position = new Vector2(700f, 0f);
            enemy.Position = new Vector2(820f, 0f);
            Assert.IsTrue(sim.Apply(ric, Order.CastOn(3, ally.Id, ally.Position)));
            Run(sim, 0.10);
            float enemyHp0 = enemy.Health;
            Assert.AreEqual(0f, sim.ApplyDamage(enemy, ally, 75f, isDirect: true), 0.01f);
            Assert.IsTrue(RicardoT.Of(ric).CounterSlamActive, "Family intercept of >= 75 damage at 10 stacks must proc free counter T.");
            Run(sim, 0.40);
            Assert.Less(enemy.Health, enemyHp0 - 200f);
            Assert.AreEqual(0f, RicardoT.Of(ric).CooldownRemaining, 0.01f);

            // 5. Guard expires cleanly after 1.1 s without taking a hit.
            RicardoDFamily.Of(ric).CooldownRemaining = 0f;
            Run(sim, 0.50);
            Assert.IsTrue(sim.Apply(ric, Order.CastOn(3, ally.Id, ally.Position)));
            Run(sim, 0.10);
            Assert.IsNotNull(RicardoFamilyGuardModifier.Of(ally, ric));
            Run(sim, 1.10);
            Assert.IsNull(RicardoFamilyGuardModifier.Of(ally, ric), "1.0 s Family guard must expire after 1.1 s.");

            // 6. Same-tick enemy follow-up knockback & stun must NOT overwrite Ricardo's ally push.
            RicardoDFamily.Of(ric).CooldownRemaining = 0f;
            d.ClearStacksFromSelfViolation();
            ric.Position = Vector2.Zero;
            ally.Position = new Vector2(700f, 0f);
            enemy.Position = new Vector2(820f, 0f);
            Assert.IsTrue(sim.Apply(ric, Order.CastOn(3, ally.Id, ally.Position)));
            Run(sim, 0.10);
            Assert.AreEqual(0f, sim.ApplyDamage(enemy, ally, 200f, isDirect: true), 0.01f);
            sim.ApplyModifier<StunModifier>(ally, enemy, 1.0f, isDirect: true);
            sim.ApplyKnockback(ally, enemy, new Vector2(1f, 0f), 80f, 0.15f, isDirect: true);
            Assert.IsFalse(ally.IsStunned, "Same-tick enemy stun after Family intercept must be blocked.");
            Run(sim, 0.40);
            Assert.Less(ally.Position.X, 300f, "Same-tick enemy knockback must not overwrite Family ally push.");

            // 7. When Ricardo's old position is behind a solid wall, Family push chooses an unobstructed escape direction.
            Assert.IsTrue(TryFindSolidWallPair(fuyukiNav, out var wallStart, out var wallAcross, out _));
            var navSim = new Simulation(isAuthority: true, nav: fuyukiNav);
            var navRic = SpawnRic(navSim, wallStart);
            var navAlly = SpawnIkki(navSim, wallAcross, team: 0, hp: 2000f);
            var navEnemy = SpawnIkki(navSim, fuyukiNav.NearestFree(wallAcross + new Vector2(120f, 0f), MapNavGrid.ZoneArena), team: 1, hp: 3000f);
            Unlock(navSim, navRic, TalentTier.Red, RicardoTalents.TheFamily);
            Assert.IsTrue(navSim.Apply(navRic, Order.CastOn(3, navAlly.Id, navAlly.Position)));
            Run(navSim, 0.10);
            Vector2 allyBefore = navAlly.Position;
            Assert.AreEqual(0f, navSim.ApplyDamage(navEnemy, navAlly, 200f, isDirect: true), 0.01f);
            Run(navSim, 0.45);
            Assert.Greater(Vector2.Distance(allyBefore, navAlly.Position), 260f,
                "Wall-blocked oldPos must fan to an open direction instead of leaving the ally next to Ricardo.");
        }

        [Test]
        public void RedTalent_TheMiddle_TattooOverloadAndCrash_ThreeStackMarks_AndNextRoundNemesis()
        {
            var sim = new Simulation();
            var ric = SpawnRic(sim, new Vector2(-400f, 0f));
            var enemyLow = SpawnIkki(sim, new Vector2(400f, 0f));
            var enemyHigh = SpawnIkki(sim, new Vector2(400f, 120f));
            sim.StartMatch(new Vector2(-400f, 0f), new Vector2(400f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
            ric.modifiers.RemoveAll(m => m is RoundStartHasteModifier);

            Unlock(sim, ric, TalentTier.Red, RicardoTalents.TheMiddle);
            var d = RicardoD.Of(ric);
            var q = RicardoQ.Of(ric);
            Assert.AreSame(RicardoDMiddle.Of(ric), sim.ActiveForm(ric, 3));

            // Overload raises magic resistance only for its active duration.
            float baseMr = ric.MagicResistance;
            Assert.AreEqual(0.25f, baseMr, 0.001f);
            Assert.AreEqual(0.15f, HeroData.Value(RicardoDMiddle.Name, "magic_resist_bonus"), 0.001f);
            Assert.IsTrue(sim.Apply(ric, Order.Cast(3, Vector2.Zero)));
            Run(sim, 0.10);
            Assert.AreEqual(10, d.Stacks);
            Assert.IsNotNull(RicardoTattooOverloadModifier.Of(ric));
            Assert.AreEqual(0.40f, ric.MagicResistance, 0.001f);

            q.CooldownRemaining = 6.0f;
            Run(sim, 2.0);
            Assert.AreEqual(2.0f, q.CooldownRemaining, 0.12f);

            Run(sim, 6.2);
            Assert.IsNull(RicardoTattooOverloadModifier.Of(ric));
            Assert.IsNotNull(RicardoTattooCrashModifier.Of(ric));
            Assert.AreEqual(72f + 20f + RicardoTalents.TheMiddleCrashAllStats, ric.Strength, 0.01f);
            Assert.AreEqual(42f + RicardoTalents.TheMiddleCrashAllStats, ric.Agility, 0.01f);
            Assert.AreEqual(30f + RicardoTalents.TheMiddleCrashAllStats, ric.Intelligence, 0.01f);
            Assert.AreEqual(25.0f, RicardoTalents.TheMiddleCrashDuration, 0.001f);
            Assert.AreEqual(-20f, RicardoTalents.TheMiddleCrashAllStats, 0.001f);
            Assert.AreEqual(baseMr + RicardoTalents.TheMiddleCrashMr, ric.MagicResistance, 0.001f);
            Assert.AreEqual(320f + RicardoTalents.TheMiddleCrashMs, ric.CurrentMoveSpeed, 0.5f);
            Run(sim, RicardoTalents.TheMiddleCrashDuration);
            Assert.IsNull(RicardoTattooCrashModifier.Of(ric));
            Assert.AreEqual(baseMr, ric.MagicResistance, 0.001f);

            // 2. Marks stack to 3 under The Middle.
            for (int i = 0; i < 4; i++) d.ApplyVendettaMark(sim, ric, enemyLow, 1);
            var lowMark = RicardoVendettaModifier.Of(enemyLow, ric);
            Assert.AreEqual(3, lowMark.MaxStacks);
            Assert.AreEqual(3, lowMark.Stacks);

            // 3. Top damage dealer from previous round starts next round with 3 permanent marks until consumed.
            sim.ApplyDamage(enemyLow, ric, 250f, isDirect: true);
            sim.ApplyDamage(enemyHigh, ric, 600f, isDirect: true);
            sim.EndRound(1);
            sim.StartRound();

            Assert.IsNull(RicardoVendettaModifier.Of(enemyLow, ric));
            var nemesis = RicardoVendettaModifier.Of(enemyHigh, ric);
            Assert.IsNotNull(nemesis);
            Assert.AreEqual(3, nemesis.Stacks);
            Assert.IsTrue(nemesis.PermanentUntilConsumed && nemesis.InfiniteDuration);

            Run(sim, 27.0);
            Assert.AreSame(nemesis, RicardoVendettaModifier.Of(enemyHigh, ric));
            Assert.AreEqual(3, nemesis.Stacks);
            Assert.IsTrue(d.TryConsumeEmpowered(sim, ric, enemyHigh, out bool hadMark) && hadMark);
            Assert.AreEqual(2, nemesis.Stacks);
            Assert.IsTrue(d.TryConsumeEmpowered(sim, ric, enemyHigh, out _));
            Assert.IsTrue(d.TryConsumeEmpowered(sim, ric, enemyHigh, out _));
            Assert.IsNull(RicardoVendettaModifier.Of(enemyHigh, ric));
        }

        [Test]
        public void YellowTalent_Vengeance_StunProcWithIcd_AndMarkedDamageAndDoubleBleed()
        {
            // 1. Enemy stun grants +2 stacks + Mark on attacker with 6 s ICD.
            {
                var sim = new Simulation();
                var ric = SpawnRic(sim, Vector2.Zero);
                var enemy = SpawnIkki(sim, new Vector2(200f, 0f), hp: 4000f);
                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.Vengeance);
                var d = RicardoD.Of(ric);

                sim.ApplyModifier<StunModifier>(ric, enemy, 0.30f, isDirect: true);
                Assert.AreEqual(2, d.Stacks);
                Assert.IsNotNull(RicardoVendettaModifier.Of(enemy, ric));

                Run(sim, 1.0);
                sim.ApplyModifier<StunModifier>(ric, enemy, 0.30f, isDirect: true);
                Assert.AreEqual(2, d.Stacks, "6 s ICD blocks repeat Vengeance trigger.");

                Run(sim, 5.3);
                sim.ApplyModifier<StunModifier>(ric, enemy, 0.30f, isDirect: true);
                Assert.AreEqual(4, d.Stacks);
            }

            // 2. Base Mark grants +10% skill damage; Vengeance adds +20% (total +30%) and 2x bleed stacks.
            (float dmg, int bleed) HitWithTAtFullStacks(bool applyMark, bool hasVengeance)
            {
                var sim = new Simulation();
                var ric = SpawnRic(sim, Vector2.Zero);
                var enemy = SpawnIkki(sim, new Vector2(200f, 0f));
                if (hasVengeance) Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.Vengeance);
                var d = RicardoD.Of(ric);
                d.GrantStacks(sim, ric, 10);
                if (applyMark) d.ApplyVendettaMark(sim, ric, enemy);
                Assert.IsTrue(sim.Apply(ric, Order.Cast(6, Vector2.Zero)));
                Run(sim, 0.85);
                return (5000f - enemy.Health, VespaBleedModifier.Of(enemy).Stacks);
            }

            var (unmarkedDmg, _) = HitWithTAtFullStacks(applyMark: false, hasVengeance: false);
            var (baseMarkedDmg, baseBleed) = HitWithTAtFullStacks(applyMark: true, hasVengeance: false);
            var (vengMarkedDmg, vengBleed) = HitWithTAtFullStacks(applyMark: true, hasVengeance: true);
            Assert.AreEqual(unmarkedDmg * 1.10f, baseMarkedDmg, 1.5f, "Mark of Vengeance must grant +10% base skill damage.");
            Assert.AreEqual(unmarkedDmg * 1.30f, vengMarkedDmg, 1.5f, "Vengeance must stack +20% on top of base +10% (+30% total).");
            Assert.AreEqual(baseBleed * 2, vengBleed);
        }

        static void ActivateStrictRule(Simulation sim, Unit ric, int ruleId)
        {
            Assert.IsTrue(sim.SelectRoundRule(ric, ruleId, activationSeconds: RicardoTalents.StrictRuleMinActivationSeconds));
            Run(sim, RicardoTalents.StrictRuleMinActivationSeconds + 0.1);
            Assert.IsTrue(GetRuleState(sim, ric).IsActive);
        }

        [Test]
        public void YellowTalent_StrictRules_AllFiveRules_EnemyAllySelfPenalties_AndOncePerRoundCap()
        {
            static (Simulation sim, Unit ric, Unit ally, Unit enemy, Unit enemy2) SetupStrictMatch(int ruleId)
            {
                var sim = new Simulation();
                sim.StartMatch(new Vector2(-2000f, 0f), new Vector2(2000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
                var ric = SpawnRic(sim, Vector2.Zero);
                var ally = SpawnIkki(sim, new Vector2(-200f, 0f), team: 0, hp: 2000f);
                var enemy = SpawnRic(sim, new Vector2(300f, 0f), team: 1);
                var enemy2 = SpawnRic(sim, new Vector2(500f, 0f), team: 1);
                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.StrictRules);
                ActivateStrictRule(sim, ric, ruleId);
                return (sim, ric, ally, enemy, enemy2);
            }

            // 1. RuleNoMaster (enemy in fog on Fuyuki nav): non-removable Mark + fog reveal + -15 stats/-15% MR + 0.5 s enemy stun + multi-violator (-2 s each).
            {
                var origin = FindOpenArenaOrigin(fuyukiNav);
                var sim = new Simulation(isAuthority: true, nav: fuyukiNav);
                sim.StartMatch(origin, origin + new Vector2(400f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
                var ric = SpawnRic(sim, origin);
                var enemy = SpawnRic(sim, fuyukiNav.NearestFree(origin + new Vector2(3600f, 0f), MapNavGrid.ZoneArena), team: 1);
                var enemy2 = SpawnRic(sim, fuyukiNav.NearestFree(origin + new Vector2(3800f, 0f), MapNavGrid.ZoneArena), team: 1);
                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.StrictRules);
                ActivateStrictRule(sim, ric, RicardoTalents.RuleNoMaster);
                Assert.IsFalse(sim.IsVisibleToTeam(enemy, ric.Team));
                sim.SpawnMaster(enemy, Loadouts.Rin);
                sim.SpawnMaster(enemy2, Loadouts.Rin);

                float remBefore = GetRuleState(sim, ric).ActiveRemaining;
                float bStr = enemy.Strength, bAgi = enemy.Agility, bInt = enemy.Intelligence, bMr = enemy.MagicResistance;
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(3, Vector2.Zero).WithMaster()));

                var pen = RicardoStrictRulePenaltyModifier.Of(enemy);
                Assert.IsNotNull(pen);
                Assert.IsTrue(pen.HasStrictMark && pen.RevealsToEnemies);
                Assert.IsFalse(pen.CanDispel(true, true, true));
                Assert.IsTrue(sim.IsVisibleToTeam(enemy, ric.Team));
                Assert.AreEqual(bStr - 15f, enemy.Strength, 0.01f);
                Assert.AreEqual(bAgi - 15f, enemy.Agility, 0.01f);
                Assert.AreEqual(bInt - 15f, enemy.Intelligence, 0.01f);
                Assert.AreEqual(bMr - 0.15f, enemy.MagicResistance, 0.001f);
                Assert.IsTrue(enemy.IsStunned, "Enemy violator must be instantly stunned for 0.5 s.");
                Assert.AreEqual(RicardoTalents.StrictRuleEnemyStunDuration, MaxStunRemaining(enemy), 0.05f);

                var stateAfter1 = GetRuleState(sim, ric);
                Assert.IsTrue(stateAfter1.IsActive, "Rule must remain active after first violation.");
                Assert.AreEqual(remBefore - RicardoTalents.StrictRuleViolationDurationPenalty, stateAfter1.ActiveRemaining, 0.05f);

                // Repeat offense by the same hero does not re-trigger or shave another 2 s.
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(2, Vector2.Zero).WithMaster()));
                Assert.AreEqual(stateAfter1.ActiveRemaining, GetRuleState(sim, ric).ActiveRemaining, 0.05f);

                sim.Dispel(enemy, strong: true, buffs: true, debuffs: true);
                Assert.IsTrue(RicardoD.Of(ric).TryConsumeEmpowered(sim, ric, enemy, out bool hadMark, forceConsumeMark: true) && hadMark);
                Assert.IsTrue(RicardoD.Of(ric).HasMark(ric, enemy), "StrictRules enemy mark is non-removable.");

                // Second distinct violator also gets punished and shaves another 2 s.
                Assert.IsTrue(sim.Apply(enemy2, Order.Cast(3, Vector2.Zero).WithMaster()));
                Assert.IsNotNull(RicardoStrictRulePenaltyModifier.Of(enemy2));
                Assert.IsTrue(enemy2.IsStunned);
                Assert.AreEqual(stateAfter1.ActiveRemaining - RicardoTalents.StrictRuleViolationDurationPenalty, GetRuleState(sim, ric).ActiveRemaining, 0.05f);
                Assert.IsFalse(sim.SelectRoundRule(ric, RicardoTalents.RuleNoBeer, 25));
            }

            // 2. RuleNoCombo: G combo cast violates rule.
            {
                var (sim, _, _, enemy, _) = SetupStrictMatch(RicardoTalents.RuleNoCombo);
                Assert.IsTrue(sim.GiveHeroRelic(enemy));
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(7, Vector2.Zero)));
                Assert.IsNotNull(RicardoStrictRulePenaltyModifier.Of(enemy));
            }

            // 3. RuleNoBeer: CraftBeer (ally: no Mark, no stun!) + TeterivBeer (enemy: 0.5 s stun) + self-violation (0 stacks + 3 s stun + debuff).
            {
                var (sim, ric, ally, _, _) = SetupStrictMatch(RicardoTalents.RuleNoBeer);
                RicardoD.Of(ric).GrantStacks(sim, ric, 5);
                Assert.IsTrue(sim.TryAddItem(ally, ItemId.CraftBeer) && sim.Apply(ally, Order.UseItem(0)));
                var pen = RicardoStrictRulePenaltyModifier.Of(ally);
                Assert.IsNotNull(pen);
                Assert.IsFalse(pen.HasStrictMark);
                Assert.IsFalse(ally.IsStunned, "Ally violator must NOT be stunned.");
                Assert.IsFalse(RicardoD.Of(ric).HasMark(ric, ally));
                Assert.AreEqual(5, RicardoD.Of(ric).Stacks);
            }
            {
                var (sim, _, _, enemy, _) = SetupStrictMatch(RicardoTalents.RuleNoBeer);
                Assert.IsTrue(sim.TryAddItem(enemy, ItemId.TeterivBeer) && sim.Apply(enemy, Order.UseItem(0)));
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(enemy).HasStrictMark);
                Assert.IsTrue(enemy.IsStunned);
                Assert.AreEqual(RicardoTalents.StrictRuleEnemyStunDuration, MaxStunRemaining(enemy), 0.05f);
            }
            {
                var (sim, ric, _, _, _) = SetupStrictMatch(RicardoTalents.RuleNoBeer);
                RicardoD.Of(ric).GrantStacks(sim, ric, 7);
                Assert.IsTrue(sim.TryAddItem(ric, ItemId.CraftBeer) && sim.Apply(ric, Order.UseItem(0)));
                Assert.AreEqual(0, RicardoD.Of(ric).Stacks);
                Assert.IsTrue(ric.IsStunned);
                Assert.AreEqual(RicardoTalents.StrictRuleSelfStunDuration, MaxStunRemaining(ric), 0.10f);
                Assert.IsNotNull(RicardoStrictRulePenaltyModifier.Of(ric));
            }

            // 4. RuleNoSlacking: 1.5 s still excluding stun; simultaneous violators both get penalized and tracked.
            {
                var (sim, ric, ally, enemy, enemy2) = SetupStrictMatch(RicardoTalents.RuleNoSlacking);
                sim.Apply(ric, Order.Move(new Vector2(0f, 10000f)));
                sim.Apply(ally, Order.Move(new Vector2(-200f, 10000f)));
                sim.Apply(enemy2, Order.Move(new Vector2(500f, 10000f)));

                sim.ApplyModifier<StunModifier>(enemy, ric, 2.0f, isDirect: true);
                Run(sim, 1.8);
                Assert.IsNull(RicardoStrictRulePenaltyModifier.Of(enemy), "Stunned time must not count toward standing still.");
                Run(sim, 1.3); // stun ends at 2.0 s -> ~1.1 s unstunned still (< 1.5 s)
                Assert.IsNull(RicardoStrictRulePenaltyModifier.Of(enemy));
                Run(sim, 0.5);
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(enemy)?.HasStrictMark == true);

                // Stop enemy2 and ally simultaneously: both must be penalized after 1.5 s and all 3 appear in RoundRuleViolatorIds.
                sim.Apply(enemy2, Order.Stop());
                sim.Apply(ally, Order.Stop());
                Run(sim, 1.6);
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(enemy2)?.HasStrictMark == true);
                Assert.IsNotNull(RicardoStrictRulePenaltyModifier.Of(ally));
                var violators = ((IRoundRuleAbility)RicardoD.Of(ric)).RoundRuleViolatorIds;
                Assert.AreEqual(3, violators.Count);
                CollectionAssert.Contains(violators, enemy.Id);
                CollectionAssert.Contains(violators, enemy2.Id);
                CollectionAssert.Contains(violators, ally.Id);

                // Violator list stays preserved after the active rule expires so the post-expiry banner shows everyone.
                Run(sim, RicardoTalents.StrictRuleActiveDuration + 0.2);
                Assert.IsTrue(GetRuleState(sim, ric).Expired);
                Assert.AreEqual(3, ((IRoundRuleAbility)RicardoD.Of(ric)).RoundRuleViolatorIds.Count);
            }

            // 5. RuleHaram: PigBrick, PigBrickPoint, and FatePig.
            foreach (var pigItem in new[] { ItemId.PigBrick, ItemId.PigBrickPoint, ItemId.FatePig })
            {
                var (sim, ric, _, enemy, _) = SetupStrictMatch(RicardoTalents.RuleHaram);
                enemy.Facing = enemy.FacingGoal = new Vector2(-1f, 0f);
                Assert.IsTrue(sim.TryAddItem(enemy, pigItem));
                var order = pigItem == ItemId.PigBrick ? Order.UseItem(0, ric.Position, ric.Id) : Order.UseItem(0, ric.Position);
                Assert.IsTrue(sim.Apply(enemy, order));
                Run(sim, 0.25);
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(enemy).HasStrictMark, $"RuleHaram failed on {pigItem}.");
            }

            // 6. RuleDontTouchDad: > 1250 cumulative damage to Ricardo tracked per attacker individually; violation shortens rule by 2 s.
            {
                var (sim, ric, _, enemy, enemy2) = SetupStrictMatch(RicardoTalents.RuleDontTouchDad);
                ric.MaxHealth = ric.Health = 8000f;
                float rem0 = GetRuleState(sim, ric).ActiveRemaining;

                sim.ApplyDamage(enemy, ric, 1250f, isDirect: true);
                sim.ApplyDamage(enemy2, ric, 900f, isDirect: true);
                Assert.IsNull(RicardoStrictRulePenaltyModifier.Of(enemy), "Exactly 1250 damage must not violate 'more than 1250'.");
                Assert.IsNull(RicardoStrictRulePenaltyModifier.Of(enemy2));

                sim.ApplyDamage(enemy, ric, 10f, isDirect: true);
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(enemy)?.HasStrictMark == true);
                Assert.IsTrue(enemy.IsStunned);
                Assert.AreEqual(RicardoTalents.StrictRuleEnemyStunDuration, MaxStunRemaining(enemy), 0.05f);
                Assert.IsNull(RicardoStrictRulePenaltyModifier.Of(enemy2), "Damage is tracked per hero individually.");
                Assert.AreEqual(rem0 - RicardoTalents.StrictRuleViolationDurationPenalty, GetRuleState(sim, ric).ActiveRemaining, 0.05f);

                sim.ApplyDamage(enemy2, ric, 400f, isDirect: true);
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(enemy2)?.HasStrictMark == true);
                Assert.IsTrue(enemy2.IsStunned);
                Assert.AreEqual(rem0 - 2f * RicardoTalents.StrictRuleViolationDurationPenalty, GetRuleState(sim, ric).ActiveRemaining, 0.05f);
                var violators = ((IRoundRuleAbility)RicardoD.Of(ric)).RoundRuleViolatorIds;
                Assert.AreEqual(2, violators.Count);
                CollectionAssert.Contains(violators, enemy.Id);
                CollectionAssert.Contains(violators, enemy2.Id);
            }

            // 7. RuleEndure: forbids counter abilities AND counter/defensive items (like Rohan), while allowing normal skills, non-counter items, and base Lei Heng D.
            {
                var sim = new Simulation();
                sim.StartMatch(new Vector2(-2000f, 0f), new Vector2(2000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
                var ric = SpawnRic(sim, Vector2.Zero);
                var enemyRic = SpawnRic(sim, new Vector2(300f, 0f), team: 1);
                var enemyLi = sim.Spawn(1, new Vector2(300f, 150f), 3000f, 320f, Loadouts.LiShuwen);
                Unlock(sim, enemyLi, TalentTier.Red, LiShuwenTalents.GrandmasterFlow);
                var enemyLeiBase = sim.Spawn(1, new Vector2(300f, 300f), 3000f, 320f, Loadouts.LeiHeng);
                var enemyLeiCapo = sim.Spawn(1, new Vector2(300f, 450f), 3000f, 320f, Loadouts.LeiHeng);
                Unlock(sim, enemyLeiCapo, TalentTier.Yellow, LeiHengTalents.CapoIIII);
                var enemyBilly = sim.Spawn(1, new Vector2(300f, 600f), 3000f, 320f, Loadouts.Billy);
                Unlock(sim, enemyBilly, TalentTier.Yellow, BillyTalents.Thunderer);
                var enemyMb = sim.Spawn(1, new Vector2(300f, 750f), 3000f, 320f, Loadouts.MetalBat);
                Unlock(sim, enemyMb, TalentTier.Red, MetalBatTalents.UnbrokenSpirit);
                enemyMb.Health = 1000f; // < 50% HP so T Unbroken can be cast
                var enemyCharm = SpawnIkki(sim, new Vector2(300f, -150f), team: 1);
                var enemyGuard = SpawnIkki(sim, new Vector2(300f, -300f), team: 1);
                var enemyClock = SpawnIkki(sim, new Vector2(300f, -450f), team: 1);

                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.StrictRules);
                ActivateStrictRule(sim, ric, RicardoTalents.RuleEndure);

                // Non-counter skill, non-counter item, and base Lei Heng D must NOT trigger RuleEndure.
                Assert.IsTrue(sim.Apply(enemyRic, Order.Cast(0, ric.Position)));
                Assert.IsNull(RicardoStrictRulePenaltyModifier.Of(enemyRic), "Normal skill Q must not violate RuleEndure.");
                Assert.IsTrue(sim.TryAddItem(enemyCharm, ItemId.CraftBeer) && sim.Apply(enemyCharm, Order.UseItem(0)));
                Assert.IsNull(RicardoStrictRulePenaltyModifier.Of(enemyCharm), "Non-counter item must not violate RuleEndure.");
                // Lei Heng D (index 4) without Capo IIII is a plain reload, not a counter.
                LeiHengD.Of(enemyLeiBase).Ammo = 0;
                Assert.IsTrue(sim.Apply(enemyLeiBase, Order.Cast(4, Vector2.Zero)));
                Assert.IsNull(RicardoStrictRulePenaltyModifier.Of(enemyLeiBase), "Lei Heng D without Capo IIII must not violate RuleEndure.");

                Run(sim, 0.35); // finish enemyRic Q cast

                // Counter & defensive items (like Rohan) must trigger RuleEndure.
                Assert.IsTrue(sim.TryAddItem(enemyCharm, ItemId.TohsakaTokiomi) && sim.Apply(enemyCharm, Order.UseItem(0)));
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(enemyCharm)?.HasStrictMark == true, "Reaction charm must violate RuleEndure.");

                Assert.IsTrue(sim.TryAddItem(enemyGuard, ItemId.GuardCharm) && sim.Apply(enemyGuard, Order.UseItem(0)));
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(enemyGuard)?.HasStrictMark == true, "Guard charm must violate RuleEndure.");

                Assert.IsTrue(sim.TryAddItem(enemyClock, ItemId.DanteClock) && sim.Apply(enemyClock, Order.UseItem(0)));
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(enemyClock)?.HasStrictMark == true, "DanteClock must violate RuleEndure.");

                // All 5 counter abilities must trigger RuleEndure (reset activeRemaining via fresh rule so -2 s per violator doesn't expire early).
                var sim2 = new Simulation();
                sim2.StartMatch(new Vector2(-2000f, 0f), new Vector2(2000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
                var ric2 = SpawnRic(sim2, Vector2.Zero);
                var eRic2 = SpawnRic(sim2, new Vector2(300f, 0f), team: 1);
                var eLi2 = sim2.Spawn(1, new Vector2(300f, 150f), 3000f, 320f, Loadouts.LiShuwen);
                Unlock(sim2, eLi2, TalentTier.Red, LiShuwenTalents.GrandmasterFlow);
                var eLei2 = sim2.Spawn(1, new Vector2(300f, 300f), 3000f, 320f, Loadouts.LeiHeng);
                Unlock(sim2, eLei2, TalentTier.Yellow, LeiHengTalents.CapoIIII);
                var eBilly2 = sim2.Spawn(1, new Vector2(300f, 450f), 3000f, 320f, Loadouts.Billy);
                Unlock(sim2, eBilly2, TalentTier.Yellow, BillyTalents.Thunderer);
                var eMb2 = sim2.Spawn(1, new Vector2(300f, 600f), 3000f, 320f, Loadouts.MetalBat);
                Unlock(sim2, eMb2, TalentTier.Red, MetalBatTalents.UnbrokenSpirit);
                eMb2.Health = 1000f;
                Unlock(sim2, ric2, TalentTier.Yellow, RicardoTalents.StrictRules);
                ActivateStrictRule(sim2, ric2, RicardoTalents.RuleEndure);

                Assert.IsTrue(sim2.Apply(eRic2, Order.Cast(4, Vector2.Zero)));
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(eRic2)?.HasStrictMark == true);

                Assert.IsTrue(sim2.Apply(eLi2, Order.Cast(4, Vector2.Zero)));
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(eLi2)?.HasStrictMark == true);

                Assert.IsTrue(sim2.Apply(eLei2, Order.Cast(4, Vector2.Zero)));
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(eLei2)?.HasStrictMark == true);

                Assert.IsTrue(sim2.Apply(eBilly2, Order.Cast(6, ric2.Position)));
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(eBilly2)?.HasStrictMark == true);

                Assert.IsTrue(sim2.Apply(eMb2, Order.Cast(7, Vector2.Zero)));
                Assert.IsTrue(RicardoStrictRulePenaltyModifier.Of(eMb2)?.HasStrictMark == true);
            }
        }

        [Test]
        public void YellowTalent_StrictRules_PickWindowFirstFifteenSeconds_MinTenSecDelay_Expiry_AndDeadOwnerEnforcement()
        {
            // 1. Buy phase + first 15 s of round combat; minimum 10 s activation delay (never instant); expires cleanly.
            {
                var sim = new Simulation();
                sim.StartMatch(new Vector2(-1000f, 0f), new Vector2(1000f, 0f), startRoundImmediately: true, buyTime: 5f, zoneActivationDelay: 120f);
                var ric = SpawnRic(sim, Vector2.Zero);
                SpawnIkki(sim, new Vector2(400f, 0f), team: 1);
                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.StrictRules);

                Run(sim, 2.0);
                var buyState = GetRuleState(sim, ric);
                Assert.IsTrue(buyState.InBuyPhase);
                Assert.IsTrue(buyState.CanPickNow);
                Assert.Less(buyState.PickWindowRemaining, 0f);
                Assert.AreEqual(10, buyState.MinActivationSeconds);
                Assert.IsFalse(sim.SelectRoundRule(ric, RicardoTalents.RuleNoBeer, activationSeconds: 0));
                Assert.IsFalse(sim.SelectRoundRule(ric, RicardoTalents.RuleNoBeer, activationSeconds: 9));

                Run(sim, 3.05); // finish buy phase
                Assert.IsFalse(sim.Rounds.InBuyPhase);

                Run(sim, 4.0);
                var openState = GetRuleState(sim, ric);
                Assert.IsTrue(openState.CanPickNow);
                Assert.AreEqual(11.0f, openState.PickWindowRemaining, 0.25f);
                Assert.AreEqual(15, openState.MinActivationSeconds); // roundElapsed ~4.05 s -> ceil(4.05) + 10 = 15 s
                // At t ~4.05 s, selecting 10 s or 13 s (< floor(4.05) + 10) must be rejected so rules can never trigger in under 10 s.
                Assert.IsFalse(sim.SelectRoundRule(ric, RicardoTalents.RuleNoBeer, activationSeconds: 10));
                Assert.IsFalse(sim.SelectRoundRule(ric, RicardoTalents.RuleNoBeer, activationSeconds: 13));

                Assert.IsTrue(sim.SelectRoundRule(ric, RicardoTalents.RuleNoBeer, activationSeconds: 15));
                Run(sim, 0.2);
                var waitState = GetRuleState(sim, ric);
                Assert.IsFalse(waitState.CanPickNow);
                Assert.IsFalse(waitState.IsActive);
                Assert.IsFalse(waitState.Expired);

                // Must activate at t = 15 s from round start (~10.8 s later), not earlier.
                Run(sim, 10.2);
                Assert.IsFalse(GetRuleState(sim, ric).IsActive, "Should not activate before 15 s of round combat.");
                Run(sim, 0.8);
                var activeState = GetRuleState(sim, ric);
                Assert.IsTrue(activeState.IsActive);
                Assert.IsFalse(activeState.Expired);

                // After 15 s active duration without violation, rule must be marked Expired (so HUD hides banner).
                Run(sim, RicardoTalents.StrictRuleActiveDuration + 0.2);
                var expiredState = GetRuleState(sim, ric);
                Assert.IsFalse(expiredState.IsActive);
                Assert.IsFalse(expiredState.Violated);
                Assert.IsTrue(expiredState.Expired);
            }

            // 2. Pick window stays open past 10 s up to 15 s, closes after 15 s; unlocking mid-round cannot bypass it; next round reopens window.
            {
                var sim = new Simulation();
                sim.StartMatch(new Vector2(-1000f, 0f), new Vector2(1000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
                var ric = SpawnRic(sim, Vector2.Zero);
                SpawnIkki(sim, new Vector2(400f, 0f), team: 1);

                Run(sim, 12.0);
                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.StrictRules);
                var stillOpen = GetRuleState(sim, ric);
                Assert.IsTrue(stillOpen.CanPickNow, "15 s pick window must still be open at t = 12 s.");
                Assert.AreEqual(3.0f, stillOpen.PickWindowRemaining, 0.25f);
                Assert.AreEqual(22, stillOpen.MinActivationSeconds);
                Assert.IsFalse(sim.SelectRoundRule(ric, RicardoTalents.RuleNoBeer, activationSeconds: 12), "Cannot activate immediately at t = 12 s.");

                Run(sim, 3.25); // past 15 s
                var closed = GetRuleState(sim, ric);
                Assert.IsFalse(closed.CanPickNow);
                Assert.AreEqual(0f, closed.PickWindowRemaining, 0.01f);
                Assert.IsFalse(sim.SelectRoundRule(ric, RicardoTalents.RuleNoBeer, activationSeconds: 30));

                sim.EndRound(1);
                sim.StartRound();
                var nextRound = GetRuleState(sim, ric);
                Assert.IsTrue(nextRound.CanPickNow);
                Assert.AreEqual(RicardoTalents.StrictRulePickWindow, nextRound.PickWindowRemaining, 0.15f);
                Assert.IsTrue(sim.SelectRoundRule(ric, RicardoTalents.RuleNoBeer, activationSeconds: 10));
            }

            // 3. Dead Ricardo still enforces an active round rule on cast & item usage (e.g. 2v2 after Ricardo falls).
            {
                var sim = new Simulation();
                sim.StartMatch(new Vector2(-1000f, 0f), new Vector2(1000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
                var ric = SpawnRic(sim, Vector2.Zero);
                var ally = SpawnIkki(sim, new Vector2(-200f, 0f), team: 0);
                var enemy = SpawnIkki(sim, new Vector2(300f, 0f), team: 1);
                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.StrictRules);
                ActivateStrictRule(sim, ric, RicardoTalents.RuleNoBeer);

                sim.ApplyDamage(enemy, ric, 99999f, isDirect: true);
                Assert.IsFalse(ric.IsAlive);
                Assert.IsTrue(ally.IsAlive);

                Assert.IsTrue(sim.TryAddItem(enemy, ItemId.CraftBeer) && sim.Apply(enemy, Order.UseItem(0)));
                var pen = RicardoStrictRulePenaltyModifier.Of(enemy);
                Assert.IsNotNull(pen, "Active StrictRules must still punish item violation after Ricardo dies.");
                Assert.IsTrue(pen.HasStrictMark);
            }
            {
                var sim = new Simulation();
                sim.StartMatch(new Vector2(-1000f, 0f), new Vector2(1000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
                var ric = SpawnRic(sim, Vector2.Zero);
                SpawnIkki(sim, new Vector2(-200f, 0f), team: 0);
                var enemy = SpawnIkki(sim, new Vector2(300f, 0f), team: 1);
                sim.SpawnMaster(enemy, Loadouts.Rin);
                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.StrictRules);
                ActivateStrictRule(sim, ric, RicardoTalents.RuleNoMaster);
                sim.ApplyDamage(enemy, ric, 99999f, isDirect: true);
                Assert.IsFalse(ric.IsAlive);

                Assert.IsTrue(sim.Apply(enemy, Order.Cast(3, Vector2.Zero).WithMaster()));
                Assert.IsNotNull(RicardoStrictRulePenaltyModifier.Of(enemy),
                    "Active StrictRules must still punish Master cast violation after Ricardo dies.");
            }

            // 4. Sandbox mode (!Rounds.Enabled) keeps unrestricted pick window while still requiring >= 10 s activation delay.
            {
                var sim = new Simulation();
                var ric = SpawnRic(sim, Vector2.Zero);
                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.StrictRules);
                Run(sim, 20.0);
                var sandboxState = GetRuleState(sim, ric);
                Assert.IsTrue(sandboxState.CanPickNow);
                Assert.Less(sandboxState.PickWindowRemaining, 0f);
                Assert.AreEqual(10, sandboxState.MinActivationSeconds);
                Assert.IsFalse(sim.SelectRoundRule(ric, RicardoTalents.RuleNoBeer, activationSeconds: 0));
                Assert.IsTrue(sim.SelectRoundRule(ric, RicardoTalents.RuleNoBeer, activationSeconds: 10));
            }
        }

        [Test]
        public void YellowTalent_StrictRules_AttackMoveBlinkOnceUpTo1000_GatedByDistanceAllyAndTeleportLock()
        {
            // 1. Enemy violator grants 1-time A-blink up to 1000 u; blocked past 1000 u, blocked while teleport-locked, consumed on first use; multi-violator picks clicked target.
            {
                var sim = new Simulation();
                sim.StartMatch(new Vector2(-2000f, 0f), new Vector2(2000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
                var ric = SpawnRic(sim, Vector2.Zero);
                var enemy = SpawnIkki(sim, new Vector2(1120f, 0f), team: 1);
                var enemy2 = SpawnIkki(sim, new Vector2(-850f, 0f), team: 1);
                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.StrictRules);
                ActivateStrictRule(sim, ric, RicardoTalents.RuleNoBeer);

                Assert.IsTrue(sim.TryAddItem(enemy, ItemId.CraftBeer) && sim.Apply(enemy, Order.UseItem(0)));
                var pen = RicardoStrictRulePenaltyModifier.Of(enemy);
                Assert.IsNotNull(pen);
                Assert.AreEqual(30f, pen.TotalDuration, 0.01f);
                Assert.Greater(pen.Remaining, 29.5f);
                Assert.IsTrue(pen.BlinkAvailable);
                Assert.IsTrue(((IAttackMoveBlinkAbility)RicardoD.Of(ric)).HasAttackMoveBlinkReady(sim, ric, out float blinkRange));
                Assert.AreEqual(1000f, blinkRange, 0.01f);

                // Past 1000 u: A-move does not blink and keeps charge intact.
                long tpBefore = ric.LastTeleportTick;
                Assert.IsTrue(sim.Apply(ric, Order.AttackMove(enemy.Position)));
                Assert.AreEqual(tpBefore, ric.LastTeleportTick);
                Assert.IsTrue(pen.BlinkAvailable);

                // Within 1000 u while teleport-locked: does not blink.
                ric.Position = new Vector2(180f, 0f); // 940 u away
                ric.MoveTarget = null;
                ric.AttackWardId = -1;
                var seal = sim.ApplyModifier<TestTeleportLockModifier>(ric, enemy, 2.0f, isDirect: true);
                Assert.IsNotNull(seal);
                Assert.IsTrue(sim.Apply(ric, Order.AttackMove(enemy.Position)));
                Assert.AreEqual(tpBefore, ric.LastTeleportTick);
                Assert.IsTrue(pen.BlinkAvailable);
                ric.modifiers.Remove(seal);

                // Second violator also gets independent A-blink charge; clicking near enemy2 blinks to enemy2 without consuming enemy1's charge.
                ric.Position = Vector2.Zero;
                Assert.IsTrue(sim.TryAddItem(enemy2, ItemId.CraftBeer) && sim.Apply(enemy2, Order.UseItem(0)));
                var pen2 = RicardoStrictRulePenaltyModifier.Of(enemy2);
                Assert.IsNotNull(pen2);
                Assert.IsTrue(pen2.BlinkAvailable);
                Assert.IsTrue(sim.Apply(ric, Order.AttackMove(enemy2.Position)));
                Assert.AreEqual(sim.Tick, ric.LastTeleportTick);
                Assert.Less(Vector2.Distance(ric.Position, enemy2.Position), 115f);
                Assert.IsFalse(pen2.BlinkAvailable);
                Assert.IsTrue(pen.BlinkAvailable, "Blinking to enemy2 must preserve enemy1's blink charge.");

                // Clear and within 1000 u of enemy1: A-move blinks right beside enemy1 and starts the 10 s blink cooldown.
                ric.Position = new Vector2(180f, 0f); // 940 u away from enemy (1120, 0)
                Assert.IsTrue(sim.Apply(ric, Order.AttackMove(enemy.Position)));
                Assert.AreEqual(sim.Tick, ric.LastTeleportTick);
                Assert.Less(Vector2.Distance(ric.Position, enemy.Position), 115f);
                Assert.IsFalse(pen.BlinkAvailable);
                Assert.AreEqual(RicardoTalents.StrictRuleBlinkCooldown, pen.BlinkCooldownRemaining, 0.05f);
                Assert.IsFalse(((IAttackMoveBlinkAbility)RicardoD.Of(ric)).HasAttackMoveBlinkReady(sim, ric, out _));

                // While on 10 s cooldown, a second attempt from 500 u away cannot blink.
                ric.Position = new Vector2(620f, 0f);
                long tpUsed = ric.LastTeleportTick;
                Assert.IsTrue(sim.Apply(ric, Order.AttackMove(enemy.Position)));
                Assert.AreEqual(tpUsed, ric.LastTeleportTick);
                Assert.Greater(Vector2.Distance(ric.Position, enemy.Position), 400f);

                // After 10 s cooldown expires (while 30 s debuff is still active), Ricardo can blink to enemy1 again.
                Run(sim, RicardoTalents.StrictRuleBlinkCooldown + 0.1);
                Assert.IsNotNull(RicardoStrictRulePenaltyModifier.Of(enemy), "30 s penalty debuff must still be active after 10 s.");
                Assert.IsTrue(pen.BlinkAvailable);
                Assert.IsTrue(((IAttackMoveBlinkAbility)RicardoD.Of(ric)).HasAttackMoveBlinkReady(sim, ric, out _));
                ric.Position = new Vector2(420f, 0f);
                ric.MoveTarget = null;
                ric.AttackWardId = -1;
                Assert.IsTrue(sim.Apply(ric, Order.AttackMove(enemy.Position)));
                Assert.AreEqual(sim.Tick, ric.LastTeleportTick);
                Assert.Less(Vector2.Distance(ric.Position, enemy.Position), 115f);
                Assert.AreEqual(RicardoTalents.StrictRuleBlinkCooldown, pen.BlinkCooldownRemaining, 0.05f);
            }

            // 2. Ally violation does not grant an A-blink.
            {
                var sim = new Simulation();
                sim.StartMatch(new Vector2(-2000f, 0f), new Vector2(2000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
                var ric = SpawnRic(sim, Vector2.Zero);
                var ally = SpawnIkki(sim, new Vector2(300f, 0f), team: 0);
                SpawnIkki(sim, new Vector2(900f, 0f), team: 1);
                Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.StrictRules);
                ActivateStrictRule(sim, ric, RicardoTalents.RuleNoBeer);

                Assert.IsTrue(sim.TryAddItem(ally, ItemId.CraftBeer) && sim.Apply(ally, Order.UseItem(0)));
                var pen = RicardoStrictRulePenaltyModifier.Of(ally);
                Assert.IsNotNull(pen);
                Assert.IsFalse(pen.BlinkAvailable);
                Assert.IsFalse(((IAttackMoveBlinkAbility)RicardoD.Of(ric)).HasAttackMoveBlinkReady(sim, ric, out _));
            }
        }

        [Test]
        public void R_VictimCanEscapeWithMasterWSeal_AndRicardoLandsAloneDealingGroundAoe()
        {
            var (sim, ric, victim) = Pair(200f, 5000f);
            var bystander = SpawnIkki(sim, new Vector2(460f, 0f), team: 1, hp: 5000f);
            sim.SpawnMaster(victim, Loadouts.Rin);
            var r = RicardoR.Of(ric);

            // Grab victim with R and lift into SkyCarry toward bystander's ground position.
            Assert.IsTrue(sim.Apply(ric, Order.Cast(5, bystander.Position)));
            Run(sim, 0.35);
            Assert.AreEqual(RicardoRStage.SkyCarry, r.Stage);
            Assert.AreEqual(victim.Id, r.VictimId);
            var hold = RicardoGrabHoldModifier.Of(victim, ric);
            Assert.IsNotNull(hold);
            Assert.IsTrue(hold.AllowSupportTeleport);
            Assert.IsTrue(victim.IsStunned);
            Assert.IsFalse(victim.IsAnchored);
            Assert.IsFalse(victim.IsTeleportLocked);

            // Victim uses Master W (SealShortTeleport) to escape far away from landing spot.
            var escapeDest = new Vector2(-450f, 450f);
            Assert.IsTrue(sim.Apply(victim, Order.Cast(1, escapeDest).WithMaster()),
                "Victim must be able to escape Ricardo R using Master W seal.");

            Assert.AreEqual(-1, r.VictimId, "Ricardo drops victim when victim escapes via Master W.");
            Assert.AreEqual(RicardoRStage.SkyCarry, r.Stage, "Ricardo stays in SkyCarry after victim escapes.");
            Assert.IsNull(RicardoGrabHoldModifier.Of(victim, ric));
            Assert.IsNull(ProtectionModifier.Of(victim));
            Assert.IsFalse(victim.IsStunned);
            Assert.Greater(Vector2.Distance(victim.Position, bystander.Position), r.SplashRadius + 200f);
            Assert.IsTrue(sim.Apply(victim, Order.Move(escapeDest + new Vector2(-200f, 0f))));

            // Steer Ricardo onto bystander and finish dive + ground AoE impact alone.
            Assert.IsTrue(sim.Apply(ric, Order.Aim(bystander.Position)));
            float victimHpBeforeImpact = victim.Health;
            float bystanderHpBeforeImpact = bystander.Health;
            float bystanderPeakStun = SamplePeakStun(sim, bystander, r.CarryDuration + r.DiveDuration + 0.25);

            Assert.AreEqual(victimHpBeforeImpact, victim.Health, 0.01f, "Escaped victim outside AoE takes 0 damage.");
            float expectedSplash = ric.Strength * r.SplashDamageMultiplier * (1f - bystander.MagicResistance);
            Assert.AreEqual(expectedSplash, bystanderHpBeforeImpact - bystander.Health, 1.5f,
                "Ricardo landing alone must still deal AoE ground splash damage.");
            Assert.AreEqual(r.SplashStun, bystanderPeakStun, 0.08f,
                "Ricardo landing alone must still apply splash stun on ground AoE.");
            Assert.AreEqual(2, VespaBleedModifier.Of(bystander).Stacks);
        }

        [Test]
        public void R_FlightHasNoInvulnerability_VictimCanBeHit_AndInterruptsOnTargetedOrHigherLvl()
        {
            // 1. Neither Ricardo nor victim is invulnerable in SkyCarry; ally can damage carried victim;
            //    non-targeted LVL 2 is blocked by R's 360° LVL 2 flight defense; defense clears before Recovery.
            {
                var (sim, ric, victim) = Pair(200f, 5000f);
                var ally = SpawnIkki(sim, new Vector2(180f, 160f), team: 0, hp: 3000f);
                var enemy = SpawnIkki(sim, new Vector2(260f, -180f), team: 1, hp: 3000f);
                var r = RicardoR.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.Cast(5, victim.Position)));
                Run(sim, 0.35);
                Assert.AreEqual(RicardoRStage.SkyCarry, r.Stage);
                Assert.IsFalse(ric.IsComboProtected, "Ricardo must NOT be invulnerable during R SkyCarry.");
                Assert.IsFalse(ric.IsProtected, "Ricardo must NOT have ProtectionModifier during R SkyCarry.");
                Assert.IsFalse(victim.IsProtected, "Carried victim must NOT have ProtectionModifier during R SkyCarry.");
                Assert.IsNull(ProtectionModifier.Of(victim));

                DefenseModifier flightDef = null;
                for (int i = 0; i < ric.Modifiers.Count; i++)
                    if (ric.Modifiers[i] is DefenseModifier dm && !dm.Persistent) { flightDef = dm; break; }
                Assert.IsNotNull(flightDef, "Ricardo must hold a breakable flight defense during R SkyCarry.");
                Assert.AreEqual(2, flightDef.Level);
                Assert.AreEqual(360f, flightDef.Angle, 0.01f);
                Assert.IsTrue(flightDef.BypassedByUnitTarget);

                // Ricardo's ally can damage the carried victim mid-air.
                float victimHpBefore = victim.Health;
                float allyDealt = sim.ApplyMagicalDamage(ally, victim, 400f, isDirect: true);
                Assert.Greater(allyDealt, 100f, "Allies must be able to damage Ricardo's grabbed victim in flight.");
                Assert.Less(victim.Health, victimHpBefore);

                // Non-targeted LVL 2 attack is blocked by R's LVL 2 flight defense.
                var blocked = sim.ResolveDefense(ric, 2, new Vector2(0f, 1f), enemy.Position, canParry: false, out _,
                    attacker: enemy, isUnitTargeted: false);
                Assert.AreEqual(DefenseResult.Blocked, blocked, "Non-targeted LVL 2 skill must be blocked during R flight.");
                Assert.AreEqual(RicardoRStage.SkyCarry, r.Stage);

                // Complete Dive -> Recovery: flight defense must be stripped on landing.
                Run(sim, r.CarryDuration + r.DiveDuration);
                Assert.AreEqual(RicardoRStage.Recovery, r.Stage);
                bool hasResidualDef = false;
                for (int i = 0; i < ric.Modifiers.Count; i++)
                    if (ric.Modifiers[i] is DefenseModifier dm && !dm.Persistent) hasResidualDef = true;
                Assert.IsFalse(hasResidualDef, "Flight defense must be removed once Ricardo lands.");
            }

            // 2. Non-targeted LVL 3+ attack pierces flight defense and immediately interrupts R.
            {
                var (sim, ric, victim) = Pair(200f, 5000f);
                var enemy = SpawnIkki(sim, new Vector2(260f, -180f), team: 1, hp: 3000f);
                var r = RicardoR.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.Cast(5, victim.Position)));
                Run(sim, 0.35);
                Assert.AreEqual(RicardoRStage.SkyCarry, r.Stage);

                var pierced = sim.ResolveDefense(ric, 3, new Vector2(0f, 1f), enemy.Position, canParry: false, out _,
                    attacker: enemy, isUnitTargeted: false);
                Assert.AreEqual(DefenseResult.Pierced, pierced, "Non-targeted LVL 3 skill must pierce R flight defense.");
                Assert.AreEqual(RicardoRStage.None, r.Stage, "Piercing R flight defense must immediately interrupt R.");
                Assert.AreEqual(-1, r.VictimId);
                Assert.IsNull(RicardoGrabHoldModifier.Of(victim, ric));
            }

            // 3. Unit-targeted LVL 1 Pig Brick bypasses LVL 2 flight defense, stuns Ricardo, and interrupts R.
            {
                var (sim, ric, victim) = Pair(200f, 5000f);
                var enemy = SpawnIkki(sim, new Vector2(300f, -140f), team: 1, hp: 3000f);
                var r = RicardoR.Of(ric);
                Assert.IsTrue(sim.TryAddItem(enemy, ItemId.PigBrick));

                Assert.IsTrue(sim.Apply(ric, Order.Cast(5, victim.Position)));
                Run(sim, 0.35);
                Assert.AreEqual(RicardoRStage.SkyCarry, r.Stage);

                float victimHpBefore = victim.Health;
                Assert.IsTrue(sim.Apply(enemy, Order.UseItem(0, ric.Position, ric.Id)),
                    "Enemy must be able to unit-target Ricardo in R flight with Pig Brick.");
                Run(sim, 0.45);
                Assert.AreEqual(RicardoRStage.None, r.Stage, "Unit-targeted LVL 1 Pig Brick must interrupt Ricardo R.");
                Assert.IsNull(RicardoGrabHoldModifier.Of(victim, ric));
                Assert.AreEqual(victimHpBefore, victim.Health, 0.01f, "Interrupted R must not deal dive slam damage.");
            }

            // 4. Unit-targeted LVL 3 hit without stun (e.g. Billy R) pierces flight defense and interrupts R.
            {
                var (sim, ric, victim) = Pair(200f, 5000f);
                var billy = sim.Spawn(1, new Vector2(400f, -200f), 3000f, 320f, Loadouts.Billy);
                var r = RicardoR.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.Cast(5, victim.Position)));
                Run(sim, 0.35);
                Assert.AreEqual(RicardoRStage.SkyCarry, r.Stage);

                var def = sim.ResolveDefense(ric, 3, new Vector2(-1f, 0f), billy.Position, canParry: false, out _,
                    isProjectile: true, attacker: billy, isUnitTargeted: true);
                Assert.AreEqual(DefenseResult.Pierced, def, "Unit-targeted LVL 3 attack must pierce LVL 2 flight defense.");
                Assert.AreEqual(RicardoRStage.None, r.Stage, "Unit-targeted LVL 3 pierce must interrupt Ricardo R.");
                Assert.IsNull(RicardoGrabHoldModifier.Of(victim, ric));
            }

            // 5. Unit-targeted LVL 2 stun (e.g. Li Shuwen W/R or Zenitsu T) bypasses defense and interrupts R;
            //    unit-targeted knockback also interrupts R cleanly.
            {
                var (sim, ric, victim) = Pair(200f, 5000f);
                var enemy = SpawnIkki(sim, new Vector2(260f, -140f), team: 1, hp: 3000f);
                var r = RicardoR.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.Cast(5, victim.Position)));
                Run(sim, 0.35);
                Assert.AreEqual(RicardoRStage.SkyCarry, r.Stage);

                var def = sim.ResolveDefense(ric, 2, new Vector2(0f, 1f), enemy.Position, canParry: false, out _,
                    attacker: enemy, isUnitTargeted: true);
                Assert.AreEqual(DefenseResult.NoDefense, def, "Unit-targeted LVL 2 skill must bypass R flight defense.");
                sim.ApplyKnockback(ric, enemy, new Vector2(0f, 1f), 250f, 0.25f, isDirect: true);
                Assert.AreEqual(RicardoRStage.None, r.Stage, "Knockback on Ricardo must interrupt R flight.");
                Assert.IsNull(RicardoGrabHoldModifier.Of(victim, ric));
            }

            // 6. Lethal damage during R flight kills Ricardo and cleanly releases victim without slam damage.
            {
                var (sim, ric, victim) = Pair(200f, 5000f);
                var enemy = SpawnIkki(sim, new Vector2(260f, -140f), team: 1, hp: 3000f);
                var r = RicardoR.Of(ric);

                Assert.IsTrue(sim.Apply(ric, Order.Cast(5, victim.Position)));
                Run(sim, 0.35);
                Assert.AreEqual(RicardoRStage.SkyCarry, r.Stage);

                float victimHpBefore = victim.Health;
                sim.ApplyDamage(enemy, ric, 9999f, isDirect: true);
                Assert.IsFalse(ric.IsAlive);
                Assert.AreEqual(RicardoRStage.None, r.Stage);
                Assert.IsNull(RicardoGrabHoldModifier.Of(victim, ric));
                Run(sim, 0.20);
                Assert.AreEqual(victimHpBefore, victim.Health, 0.01f);
            }
        }

        [TestCase(0)]
        [TestCase(6)]
        [TestCase(10)]
        public void CounterF_HaltsZenitsuDashAtContact_BlocksOwnSkills_AndGuaranteesFollowUpHit(int stacks)
        {
            var sim = new Simulation();
            var ric = SpawnRic(sim, Vector2.Zero);
            var zen = sim.Spawn(1, new Vector2(-320f, 0f), 4000f, 340f, Loadouts.Zenitsu);
            sim.SpawnMaster(zen, Loadouts.Rin);
            if (stacks > 0) RicardoD.Of(ric).GrantStacks(sim, ric, stacks);
            if (stacks == 6) RicardoD.Of(ric).ApplyVendettaMark(sim, ric, zen);

            // Zenitsu starts charging Q (3.0 s full charge) toward +900 (straight through Ricardo at 0);
            // Ricardo pops F Guard (1.5 s) shortly before release so full-charge 3800 u/s Q slams right into Guard.
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(900f, 0f))));
            Run(sim, 2.20);
            Assert.IsTrue(sim.Apply(ric, Order.Cast(4, Vector2.Zero)));
            Run(sim, 0.08);
            Assert.IsTrue(RicardoF.Of(ric).Guarding);

            // Step until Zenitsu finishes full Q charge, dashes into Ricardo, and triggers F counter.
            bool countered = false;
            for (int tick = 0; tick < 180; tick++)
            {
                sim.Step();
                if (!RicardoF.Of(ric).Guarding && (RicardoF.Of(ric).Active || RicardoE.Of(ric).Active || RicardoT.Of(ric).CounterSlamActive))
                {
                    countered = true;
                    break;
                }
            }
            Assert.IsTrue(countered, "Full-charge Zenitsu Q dash must trigger Ricardo F counter.");

            // On the counter tick itself: Zenitsu's dash is halted dead at contact (cannot fly through past Ricardo),
            // locked against movement/own skills, while still allowing Master W escape.
            Assert.IsNull(zen.Dash, "Zenitsu's dash must stop immediately on F counter.");
            Assert.Less(zen.Position.X, 40f, "Zenitsu must be halted in front of Ricardo instead of flying through.");
            var hold = RicardoGrabHoldModifier.Of(zen, ric);
            Assert.IsNotNull(hold);
            Assert.IsTrue(hold.AllowSupportTeleport, "Counter F lock must keep Master W escape allowed.");
            Assert.IsTrue(zen.IsStunned);
            Assert.IsFalse(zen.IsAnchored);
            Assert.IsFalse(zen.IsTeleportLocked);
            Assert.IsFalse(sim.Apply(zen, Order.Cast(0, new Vector2(-800f, 0f))),
                "Countered attacker must not cast own dashes during Ricardo F counter.");

            float hpBeforeFollowUp = zen.Health;
            Run(sim, 0.90);

            Assert.IsNull(RicardoGrabHoldModifier.Of(zen, ric), "Counter lock must release cleanly after impact.");
            if (stacks >= 10)
            {
                var t = RicardoT.Of(ric);
                float expectedT = ric.Strength * (t.DamageMultiplier + t.MarkedBonusDamageMultiplier) * (1f - zen.MagicResistance);
                Assert.AreEqual(expectedT, hpBeforeFollowUp - zen.Health, 1.5f, "10-stack counter T must land full damage on Zenitsu.");
            }
            else if (stacks >= 5)
            {
                var e = RicardoE.Of(ric);
                var f = RicardoF.Of(ric);
                float markScale = 1f + RicardoD.Of(ric).MarkedDamageBonusPct / 100f;
                float expectedE = ric.Strength * (e.Hit1DamageMultiplier + e.Hit2DamageMultiplier) * f.CounterEDamageScale * markScale * (1f - zen.MagicResistance);
                Assert.AreEqual(expectedE, hpBeforeFollowUp - zen.Health, 1.5f, "5-stack marked counter E must land both strikes at 75% counter damage.");
            }
            else
            {
                var f = RicardoF.Of(ric);
                float expectedF = ric.Strength * f.CounterDamageMultiplier * (1f - zen.MagicResistance);
                Assert.AreEqual(expectedF, hpBeforeFollowUp - zen.Health, 1.5f, "0-stack counter F must land full counter punch on Zenitsu.");
            }
        }

        [TestCase(0)]
        [TestCase(6)]
        [TestCase(10)]
        public void CounterF_AllowsMasterW_EscapeAndCleanlyReleasesCounterLock(int stacks)
        {
            var sim = new Simulation();
            var ric = SpawnRic(sim, Vector2.Zero);
            var zen = sim.Spawn(1, new Vector2(-320f, 0f), 4000f, 340f, Loadouts.Zenitsu);
            var bystander = SpawnIkki(sim, new Vector2(220f, 0f), hp: 4000f);
            sim.SpawnMaster(zen, Loadouts.Rin);
            if (stacks > 0) RicardoD.Of(ric).GrantStacks(sim, ric, stacks);
            if (stacks == 6) RicardoD.Of(ric).ApplyVendettaMark(sim, ric, zen);

            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(900f, 0f))));
            Run(sim, 2.20);
            Assert.IsTrue(sim.Apply(ric, Order.Cast(4, Vector2.Zero)));
            Run(sim, 0.08);

            bool countered = false;
            for (int tick = 0; tick < 180; tick++)
            {
                sim.Step();
                if (!RicardoF.Of(ric).Guarding && (RicardoF.Of(ric).Active || RicardoE.Of(ric).Active || RicardoT.Of(ric).CounterSlamActive))
                {
                    countered = true;
                    break;
                }
            }
            Assert.IsTrue(countered);

            // Victim spends Master W (SealShortTeleport) to escape outside counter reach.
            var escapeDest = new Vector2(-700f, 500f);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, escapeDest).WithMaster()),
                $"Master W must be allowed to escape Ricardo F counter at {stacks} stacks.");
            Assert.IsNull(RicardoGrabHoldModifier.Of(zen, ric), "Master W escape must release counter lock immediately.");
            Assert.IsFalse(zen.IsStunned, "Escaped attacker must not remain stunned after Master W.");
            Assert.Greater(Vector2.Distance(zen.Position, ric.Position), 480f);
            Assert.IsTrue(sim.Apply(zen, Order.Move(zen.Position + new Vector2(-200f, 0f))));

            float zenHpAfterEscape = zen.Health;
            float bystanderHpBefore = bystander.Health;
            Run(sim, 0.90);

            Assert.AreEqual(zenHpAfterEscape, zen.Health, 0.01f, "Escaped attacker outside AoE must avoid counter follow-up damage.");
            if (stacks >= 10)
            {
                Assert.Less(bystander.Health, bystanderHpBefore - 150f,
                    "10-stack counter T must still slam the ground in place and hit bystanders.");
            }
        }

        [Test]
        public void YellowTalent_StrictRules_DeadRicardoCanQueueAndChangeNextRoundRule_PromotedOnNextRoundStart()
        {
            var sim = new Simulation();
            sim.StartMatch(new Vector2(-1000f, 0f), new Vector2(1000f, 0f), startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 120f);
            var ric = SpawnRic(sim, Vector2.Zero);
            var ally = SpawnIkki(sim, new Vector2(-200f, 0f), team: 0);
            var enemy = SpawnIkki(sim, new Vector2(300f, 0f), team: 1);

            Assert.AreEqual(14.0f, RicardoE.Of(ric).Cooldown, 0.01f);
            Assert.AreEqual(25.0f, RicardoR.Of(ric).Cooldown, 0.01f);

            // Dead Ricardo without StrictRules talent still cannot queue a next-round rule.
            sim.ApplyDamage(enemy, ric, 99999f, isDirect: true);
            Assert.IsFalse(ric.IsAlive);
            Assert.IsFalse(sim.SelectRoundRule(ric, RicardoTalents.RuleHaram, activationSeconds: 10));

            // Unlocking StrictRules while dead immediately opens next-round pre-selection.
            Unlock(sim, ric, TalentTier.Yellow, RicardoTalents.StrictRules);
            var deadState = GetRuleState(sim, ric);
            Assert.IsTrue(deadState.CanPickNow);
            Assert.IsTrue(deadState.PickingForNextRound);
            Assert.AreEqual(0, deadState.PendingNextRule);

            // Start a fresh round where Ricardo sets a current-round rule, dies, and pre-selects next round's rule.
            sim.StartRound();
            Assert.IsTrue(ric.IsAlive);
            ActivateStrictRule(sim, ric, RicardoTalents.RuleNoBeer);

            sim.ApplyDamage(enemy, ric, 99999f, isDirect: true);
            Assert.IsFalse(ric.IsAlive);
            Assert.IsTrue(ally.IsAlive);

            // Dead Ricardo still cannot queue < 10 s activation delay for next round.
            Assert.IsFalse(sim.SelectRoundRule(ric, RicardoTalents.RuleHaram, activationSeconds: 0));
            Assert.IsFalse(sim.SelectRoundRule(ric, RicardoTalents.RuleHaram, activationSeconds: 9));

            // Queue rule for next round, then change it — current round's active RuleNoBeer stays untouched.
            Assert.IsTrue(sim.SelectRoundRule(ric, RicardoTalents.RuleHaram, activationSeconds: 15));
            var queued = GetRuleState(sim, ric);
            Assert.IsTrue(queued.CanPickNow && queued.PickingForNextRound);
            Assert.IsTrue(queued.IsActive && queued.SelectedRule == RicardoTalents.RuleNoBeer);
            Assert.AreEqual(RicardoTalents.RuleHaram, queued.PendingNextRule);
            Assert.AreEqual(15, queued.PendingNextActivationSeconds);

            Assert.IsTrue(sim.SelectRoundRule(ric, RicardoTalents.RuleNoCombo, activationSeconds: 10));
            queued = GetRuleState(sim, ric);
            Assert.AreEqual(RicardoTalents.RuleNoCombo, queued.PendingNextRule);
            Assert.AreEqual(10, queued.PendingNextActivationSeconds);

            // Snapshot round-trips the queued next-round rule cleanly.
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, Snapshot(sim));
            var mRic = mirror.GetUnit(ric.Id);
            var mirrorState = GetRuleState(mirror, mRic);
            Assert.AreEqual(RicardoTalents.RuleNoCombo, mirrorState.PendingNextRule);
            Assert.AreEqual(10, mirrorState.PendingNextActivationSeconds);
            Assert.IsTrue(mirrorState.PickingForNextRound);

            // Starting the next round revives Ricardo and automatically promotes the queued rule (activating after 10 s).
            sim.StartRound();
            Assert.IsTrue(ric.IsAlive);
            var promoted = GetRuleState(sim, ric);
            Assert.IsFalse(promoted.PickingForNextRound);
            Assert.IsFalse(promoted.CanPickNow);
            Assert.AreEqual(RicardoTalents.RuleNoCombo, promoted.SelectedRule);
            Assert.AreEqual(10, promoted.ActivationSeconds);
            Assert.AreEqual(0, promoted.PendingNextRule);
            Run(sim, 9.5);
            Assert.IsFalse(GetRuleState(sim, ric).IsActive, "Promoted rule must wait full 10 s before activating.");
            Run(sim, 0.7);
            Assert.IsTrue(GetRuleState(sim, ric).IsActive, "Promoted next-round rule must activate at its scheduled time.");
        }
    }
}

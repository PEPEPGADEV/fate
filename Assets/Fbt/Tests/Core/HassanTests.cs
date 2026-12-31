using System;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class HassanTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnHassan(Simulation sim, int team, Vector2 pos)
        {
            var kv = HeroData.Hero(Loadouts.HassanHero);
            return sim.Spawn(team, pos, Kv1.Float(kv, "StatusHealth", 1500f), Kv1.Float(kv, "MovementSpeed", 350f), Loadouts.Hassan);
        }

        static Unit SpawnDummy(Simulation sim, int team, Vector2 pos, float hp = 6000f) =>
            sim.Spawn(team, pos, hp, 330f, Loadouts.Proto);

        [Test]
        public void Snapshot_RoundTripsFullHassanStateAndModifiers()
        {
            var sim = new Simulation();
            var hassan = SpawnHassan(sim, 0, Vector2.Zero);
            var enemy = SpawnDummy(sim, 1, new Vector2(360f, 0f), hp: 15000f);

            int qIdx = SimTest.AbilityIndex<HassanQ>(hassan);
            int wIdx = SimTest.AbilityIndex<HassanW>(hassan);
            int eIdx = SimTest.AbilityIndex<HassanE>(hassan);
            int fIdx = SimTest.AbilityIndex<HassanF>(hassan);
            int rIdx = SimTest.AbilityIndex<HassanR>(hassan);
            int tIdx = SimTest.AbilityIndex<HassanT>(hassan);
            int gIdx = SimTest.AbilityIndex<HassanCombo>(hassan);

            // Q dirk in flight + poison stacks on target
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, HassanQ.Of(hassan).CastTime + Simulation.TickDt * 2f);
            var mQ = SimTest.RoundTrip(sim);
            Assert.AreEqual(HassanQ.Of(hassan).SlotCounter(hassan).current, HassanQ.Of(mQ.GetUnit(hassan.Id)).SlotCounter(mQ.GetUnit(hassan.Id)).current);
            SimTest.StepSeconds(sim, 0.35f);
            Assert.IsNotNull(HassanPoisonModifier.Of(enemy));
            Assert.GreaterOrEqual(HassanPoisonModifier.Of(enemy).Stacks, 1);
            var mPoison = SimTest.RoundTrip(sim);
            Assert.AreEqual(
                HassanPoisonModifier.Of(enemy).PoisonedHp,
                HassanPoisonModifier.Of(mPoison.GetUnit(enemy.Id)).PoisonedHp,
                1e-3f);
            Assert.AreEqual(
                HassanPoisonModifier.Of(enemy).Stacks,
                HassanPoisonModifier.Of(mPoison.GetUnit(enemy.Id)).Stacks);

            // D drop cloak + D2 hide in cloak + invisible clone round-trip
            int dIdx = SimTest.AbilityIndex<HassanD>(hassan);
            var hd = HassanD.Of(hassan);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, new Vector2(300f, 0f))));
            sim.Step();
            Assert.IsTrue(hd.CloakDropped);
            Assert.IsTrue(hd.RecastOpen);
            var mD1 = SimTest.RoundTrip(sim);
            Assert.IsTrue(HassanD.Of(mD1.GetUnit(hassan.Id)).CloakDropped);
            Assert.IsTrue(HassanD.Of(mD1.GetUnit(hassan.Id)).RecastOpen);

            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, hassan.Position)));
            sim.Step();
            Assert.IsTrue(hd.HidingInCloak);
            Assert.IsNotNull(HassanCloakHideModifier.Of(hassan));
            Assert.GreaterOrEqual(hd.CloneUnitId, 0);
            var mD2 = SimTest.RoundTrip(sim);
            Assert.IsTrue(HassanD.Of(mD2.GetUnit(hassan.Id)).HidingInCloak);
            Assert.IsNotNull(HassanCloakHideModifier.Of(mD2.GetUnit(hassan.Id)));
            Assert.AreEqual(hd.CloneUnitId, HassanD.Of(mD2.GetUnit(hassan.Id)).CloneUnitId);
            hd.CancelActive(sim, hassan);

            // W leap charges + wall perch recast state round-trip
            var hw = HassanW.Of(hassan);
            hassan.Position = Vector2.Zero;
            enemy.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(wIdx, new Vector2(500f, 0f))));
            SimTest.StepSeconds(sim, hw.CastTime + 0.35f);
            Assert.AreEqual(hw.MaxCharges - 1, hw.CurrentCharges);
            hw.EnterWallPerchAndOpenRebound(sim, hassan, -Vector2.UnitX);
            Assert.IsTrue(hw.RecastOpen);
            Assert.IsNotNull(HassanWallPerchModifier.Of(hassan));
            var mW = SimTest.RoundTrip(sim);
            var mHw = HassanW.Of(mW.GetUnit(hassan.Id));
            Assert.AreEqual(hw.CurrentCharges, mHw.CurrentCharges);
            Assert.IsTrue(mHw.RecastOpen);
            Assert.AreEqual(-1f, mHw.WallNormal.X, 1e-3f);
            Assert.IsNotNull(HassanWallPerchModifier.Of(mW.GetUnit(hassan.Id)));
            hw.CancelActive(sim, hassan);

            // E Cursed Transplant stance -> RecastLockout -> E2 Jagged Seam finisher + backhop round-trip
            var he = HassanE.Of(hassan);
            hd.CancelActive(sim, hassan);
            hassan.Position = new Vector2(200f, 0f);
            enemy.Position = new Vector2(310f, 0f);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(eIdx, enemy.Position)));
            sim.Step();
            Assert.IsTrue(he.IsTransplantActive);
            Assert.Greater(he.RecastLockoutRemaining, 0f);
            var mE1 = SimTest.RoundTrip(sim);
            Assert.IsTrue(HassanE.Of(mE1.GetUnit(hassan.Id)).IsTransplantActive);
            Assert.AreEqual(he.RecastLockoutRemaining, HassanE.Of(mE1.GetUnit(hassan.Id)).RecastLockoutRemaining, 1e-3f);

            SimTest.StepSeconds(sim, he.RecastLockout + Simulation.TickDt * 2f);
            Assert.IsTrue(he.CanRecast(hassan));
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, he.Recast.CastTime + Simulation.TickDt);
            Assert.IsFalse(he.IsTransplantActive);
            Assert.IsTrue(he.IsBackhopping);
            var mE2 = SimTest.RoundTrip(sim);
            Assert.IsTrue(HassanE.Of(mE2.GetUnit(hassan.Id)).IsBackhopping);
            SimTest.StepSeconds(sim, he.BackhopDuration + 0.1f);
            Assert.IsFalse(he.IsBackhopping);
            hd.CancelActive(sim, hassan);

            // T Sand Vortex Field active cloud & enemy debuff snapshot round-trip
            hassan.Position = Vector2.Zero;
            enemy.Position = new Vector2(320f, 0f);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(tIdx, enemy.Position)));
            SimTest.StepSeconds(sim, HassanT.Of(hassan).CastTime + Simulation.TickDt);
            Assert.IsTrue(HassanT.Of(hassan).CloudActive);
            Assert.IsNotNull(HassanSandCloudDebuffModifier.Of(enemy));
            var mT = SimTest.RoundTrip(sim);
            var mTHt = HassanT.Of(mT.GetUnit(hassan.Id));
            Assert.IsTrue(mTHt.CloudActive);
            Assert.AreEqual(HassanT.Of(hassan).CloudRadius, mTHt.CloudRadius, 1e-2f);
            Assert.IsNotNull(HassanSandCloudDebuffModifier.Of(mT.GetUnit(enemy.Id)));
            HassanT.Of(hassan).CancelActive(sim, hassan);
            SimTest.StepSeconds(sim, 0.1f);

            // R Zabaniya steerable cast -> drops fully functional D cloak on form shift -> arm projectile in flight -> heart molded (0 dmg) -> 1 s arming -> unlimited-range recast -> curse debuff
            var hr = HassanR.Of(hassan);
            hd.CancelActive(sim, hassan);
            hd.CooldownRemaining = 0f;
            sim.Heal(enemy, enemy.MaxHealth * 3f); // clear earlier poison DoT via healing so 0-damage touch assertion is exact
            hassan.Position = Vector2.Zero;
            enemy.Position = new Vector2(360f, 0f);
            float hpBeforeTouch = enemy.Health;
            Assert.IsFalse(hd.CloakDropped);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, new Vector2(0f, 400f))));
            sim.Step();
            // Steer cast direction toward enemy during windup!
            Assert.IsTrue(sim.Apply(hassan, Order.Aim(enemy.Position)));
            SimTest.StepSeconds(sim, hr.CastTime + Simulation.TickDt * 2f);
            Assert.IsTrue(hd.CloakDropped, "Transitioning to cloakless Shaytan form during Zabaniya must drop a fully functional D cloak on the ground.");
            Assert.IsTrue(hd.RecastOpen, "Form-dropped cloak must open D2 hide-in-cloak recast just like D.");
            Assert.AreEqual(0f, hd.CooldownRemaining, 1e-4f, "Form-dropped cloak must not put D itself on cooldown.");
            Assert.AreEqual(0f, hassan.MagicResistance, 1e-4f, "Dropping cloak via R must apply the uncloaked 0% MR rule.");
            Assert.GreaterOrEqual(hr.ActiveProjectileId, 0, "Zabaniya must launch a stretching arm projectile.");
            var mRProj = SimTest.RoundTrip(sim);
            Assert.AreEqual(hr.ActiveProjectileId, HassanR.Of(mRProj.GetUnit(hassan.Id)).ActiveProjectileId);

            // Step until arm projectile touches enemy -> 0 damage on touch, heart molded, 1.0 s arming delay active
            SimTest.StepSeconds(sim, 0.25f);
            Assert.AreEqual(enemy.Id, hr.MarkedTargetId);
            Assert.AreEqual(hpBeforeTouch, enemy.Health, 1e-3f, "Initial Zabaniya arm touch must deal zero damage.");
            Assert.IsTrue(hr.IsArmingHeart, "Recast must be arming during the initial 1.0 s delay.");
            Assert.IsNotNull(HassanZabaniyaLinkModifier.Of(enemy));
            Assert.IsFalse(sim.Apply(hassan, Order.Cast(rIdx, hassan.Position)), "Recast must be blocked before 1.0 s arming finishes.");
            var mRArm = SimTest.RoundTrip(sim);
            Assert.AreEqual(enemy.Id, HassanR.Of(mRArm.GetUnit(hassan.Id)).MarkedTargetId);
            Assert.IsNotNull(HassanZabaniyaLinkModifier.Of(mRArm.GetUnit(enemy.Id)));

            // Wait out 1.0 s arming -> recast unlocks at unlimited range -> 0.42 s cinematic crush windup -> detonation
            SimTest.StepSeconds(sim, hr.ArmDelay + 0.05f);
            Assert.IsTrue(hr.IsRecastReady);
            enemy.SnapPosition(new Vector2(6000f, 0f), sim.Tick); // far across map!
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, hassan.Position)), "Zabaniya recast must have unlimited range.");
            sim.Step();
            Assert.IsTrue(hr.Detonating, "Recast must enter cinematic crush buildup before exploding.");
            var mDet = SimTest.RoundTrip(sim);
            Assert.IsTrue(HassanR.Of(mDet.GetUnit(hassan.Id)).Detonating);
            SimTest.StepSeconds(sim, hr.CrushWindup + 0.05f);
            Assert.IsFalse(hr.Detonating);
            Assert.AreEqual(-1, hr.MarkedTargetId);
            Assert.Less(enemy.Health, hpBeforeTouch - enemy.MaxHealth * (hr.CrushMaxHpPct * 0.01f), "Zabaniya heart crush must deal Pure + % Max HP damage.");
            var curse = HassanZabaniyaCurseModifier.Of(enemy);
            Assert.IsNotNull(curse, "Zabaniya heart crush must apply strong post-detonation debuff.");
            var mCurse = SimTest.RoundTrip(sim);
            Assert.IsNotNull(HassanZabaniyaCurseModifier.Of(mCurse.GetUnit(enemy.Id)));
            enemy.modifiers.Remove(curse);

            // G Delusional Illusion Phase 1 Stalking -> touch -> Phase 2 Possessing -> Phase 3 Finale round-trips
            Assert.IsTrue(sim.GiveHeroRelic(hassan));
            var hg = HassanCombo.Of(hassan);
            hassan.SnapPosition(Vector2.Zero, sim.Tick);
            enemy.SnapPosition(new Vector2(360f, 0f), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(gIdx, hassan.Position)));
            sim.Step();
            Assert.AreEqual(HassanComboStage.Stalking, hg.Stage);
            Assert.IsNotNull(HassanDelusionStalkModifier.Of(hassan));
            var mG1 = SimTest.RoundTrip(sim);
            Assert.AreEqual(HassanComboStage.Stalking, HassanCombo.Of(mG1.GetUnit(hassan.Id)).Stage);
            Assert.IsNotNull(HassanDelusionStalkModifier.Of(mG1.GetUnit(hassan.Id)));

            // Touch enemy to enter Phase 2 Possession
            hassan.SnapPosition(enemy.Position + new Vector2(-40f, 0f), sim.Tick);
            sim.Step();
            Assert.AreEqual(HassanComboStage.Possessing, hg.Stage);
            Assert.AreEqual(enemy.Id, hg.TargetUnitId);
            Assert.IsNotNull(HassanDelusionPossessionModifier.Of(enemy));
            var mG2 = SimTest.RoundTrip(sim);
            Assert.AreEqual(HassanComboStage.Possessing, HassanCombo.Of(mG2.GetUnit(hassan.Id)).Stage);
            Assert.AreEqual(enemy.Id, HassanCombo.Of(mG2.GetUnit(hassan.Id)).TargetUnitId);
            Assert.IsNotNull(HassanDelusionPossessionModifier.Of(mG2.GetUnit(enemy.Id)));

            // Step 5 s -> Phase 3 Finale (behind-the-back hold -> heart pierce)
            SimTest.StepSeconds(sim, hg.PossessDuration + Simulation.TickDt * 2f);
            Assert.AreEqual(HassanComboStage.Finale, hg.Stage);
            Assert.IsNotNull(HassanComboHoldModifier.Of(enemy));
            var mG3 = SimTest.RoundTrip(sim);
            Assert.AreEqual(HassanComboStage.Finale, HassanCombo.Of(mG3.GetUnit(hassan.Id)).Stage);
            Assert.IsNotNull(HassanComboHoldModifier.Of(mG3.GetUnit(enemy.Id)));

            SimTest.StepSeconds(sim, hg.FinaleDuration + 0.1f);
            Assert.AreEqual(HassanComboStage.None, hg.Stage);
            Assert.IsNull(HassanComboHoldModifier.Of(enemy));
            _ = fIdx;
        }

        [Test]
        public void PoisonedHp_CleansesOneToOneOnHeal_IsUndispellableByBasicAndStrongDispel_AndNeverLethalChipsOrProcsCharm()
        {
            var sim = new Simulation();
            var hassan = SpawnHassan(sim, 0, Vector2.Zero);
            var victim = SpawnDummy(sim, 1, new Vector2(300f, 0f), hp: 1000f);

            victim.Health = 600f;
            HassanD.ApplyPoison(sim, hassan, victim, 400f, stacks: 2);
            var pm = HassanPoisonModifier.Of(victim);
            Assert.IsNotNull(pm);
            float applied = pm.PoisonedHp;
            Assert.Greater(applied, 0f);

            // Incoming heal cleanses PoisonedHp 1:1 BEFORE restoring missing health.
            float smallHeal = applied * 0.4f;
            sim.Heal(victim, smallHeal);
            Assert.AreEqual(600f, victim.Health, 1e-3f, "Missing HP must not increase until PoisonedHp is cleansed.");
            Assert.AreEqual(applied - smallHeal, pm.PoisonedHp, 1e-2f);

            // Poison is completely undispellable: neither Basic Dispel nor Strong Dispel removes or reduces PoisonedHp or Stacks.
            float beforeDispel = pm.PoisonedHp;
            int stacksBeforeDispel = pm.Stacks;
            sim.Dispel(victim, strong: false, buffs: false, debuffs: true);
            Assert.IsNotNull(HassanPoisonModifier.Of(victim), "Basic dispel must not remove Hassan poison.");
            Assert.AreEqual(beforeDispel, pm.PoisonedHp, 1e-3f, "Basic dispel must not reduce PoisonedHp.");
            Assert.AreEqual(stacksBeforeDispel, pm.Stacks);

            sim.Dispel(victim, strong: true, buffs: false, debuffs: true);
            Assert.IsNotNull(HassanPoisonModifier.Of(victim), "Strong dispel must not remove Hassan poison.");
            Assert.AreEqual(beforeDispel, pm.PoisonedHp, 1e-3f, "Strong dispel must not wipe PoisonedHp.");
            Assert.AreEqual(stacksBeforeDispel, pm.Stacks);

            // Full heal cleanses remaining PoisonedHp completely.
            sim.Heal(victim, victim.MaxHealth * 2f);
            Assert.IsNull(HassanPoisonModifier.Of(victim), "Healing past remaining PoisonedHp must cleanse the poison.");

            // Non-lethal internal chip never drops victim below 1 HP and never triggers ReactionCharmModifier.
            victim.Health = 5f;
            HassanD.ApplyPoison(sim, hassan, victim, 100f);
            var charm = sim.ApplyModifier<ReactionCharmModifier>(victim, victim, 3f);
            charm.CharmId = ItemId.BlackMarketGuard;
            charm.DamageThreshold = 1f;
            charm.AccumulatedThreshold = 1f;

            SimTest.StepSeconds(sim, 2.5f);
            Assert.IsTrue(victim.IsAlive);
            Assert.GreaterOrEqual(victim.Health, 1f);
            Assert.IsFalse(charm.Triggered, "Poison internal DoT chip must never trigger ReactionCharm.");
        }

        [Test]
        public void PresenceConcealment_StandStealth_CloakDropHideClone_ZeroMr_AndEmpoweredFanQAndLongW()
        {
            // Build a nav grid with open ground, a solid building wall (NavSightBlocked along row 2..3),
            // a street prop (NavDashPassable), and a tree (NavTree) to verify wall-only stealth & camo.
            const int gw = 56, gh = 28;
            const float cell = 64f;
            var wFlags = new byte[gw * gh];
            var wZones = new byte[gw * gh];
            var wHeights = new float[gw * gh];
            for (int r = 1; r < gh - 1; r++)
            for (int c = 1; c < gw - 1; c++)
            {
                wFlags[r * gw + c] = MapNavGrid.NavWalkable;
                wZones[r * gw + c] = MapNavGrid.ZoneArena;
            }
            // Solid building wall along rows 2..3, cols 2..52 (world Y = 128..256; walkable south/north faces at Y = 64..128 and Y = 256..).
            for (int r = 2; r <= 3; r++)
            for (int c = 2; c <= 52; c++)
            {
                wFlags[r * gw + c] = MapNavGrid.NavSightBlocked;
                wZones[r * gw + c] = MapNavGrid.ZoneOutside;
            }
            // Street prop (car/bench: NavDashPassable) at col 12..13, row 16 (world X = 768..896, Y = 1024..1088) — far from walls.
            wFlags[16 * gw + 12] = MapNavGrid.NavDashPassable;
            wFlags[16 * gw + 13] = MapNavGrid.NavDashPassable;
            wZones[16 * gw + 12] = MapNavGrid.ZoneOutside;
            wZones[16 * gw + 13] = MapNavGrid.ZoneOutside;
            // Tree (NavTree) at col 24, row 16 (world X = 1536..1600, Y = 1024..1088) — far from walls.
            wFlags[16 * gw + 24] = MapNavGrid.NavTree;
            wZones[16 * gw + 24] = MapNavGrid.ZoneOutside;

            var nav = MapNavGrid.Create(gw, gh, cell, 0f, 0f, gw, gh, cell, wFlags, wZones, wHeights);
            Vector2 openFieldPos = new Vector2(1200f, 1056f);
            Vector2 nearPropPos = new Vector2(720f, 1056f);
            Vector2 nearTreePos = new Vector2(1490f, 1056f);
            Vector2 nearWallPos = new Vector2(500f, 4f * cell + 48f); // 48 u north of building wall edge (Y=256)

            var sim = new Simulation { Nav = nav };
            var hassan = SpawnHassan(sim, 0, openFieldPos);
            var enemy = SpawnDummy(sim, 1, openFieldPos + new Vector2(140f, 0f), hp: 8000f);

            var hd = HassanD.Of(hassan);
            var hq = HassanQ.Of(hassan);
            var hw = HassanW.Of(hassan);
            int dIdx = SimTest.AbilityIndex<HassanD>(hassan);
            int qIdx = SimTest.AbilityIndex<HassanQ>(hassan);
            int wIdx = SimTest.AbilityIndex<HassanW>(hassan);

            // 0. Open ground, street props (NavDashPassable), and trees (NavTree) must NEVER grant wall camo or passive stealth.
            float baseMr = hassan.MagicResistance;
            Assert.Greater(baseMr, 0f);
            float baseMs = hassan.CurrentMoveSpeed;
            SimTest.StepSeconds(sim, hd.StandStealthDelay + 0.35f);
            Assert.IsFalse(hassan.IsCamouflaged, "Open field must never grant optical wall camouflage.");
            Assert.IsFalse(hassan.IsInvisible, "Standing in open field must never enter passive invisibility.");

            hassan.SnapPosition(nearPropPos, sim.Tick);
            SimTest.StepSeconds(sim, hd.StandStealthDelay + 0.35f);
            Assert.IsFalse(hassan.IsCamouflaged, "Street props (NavDashPassable) must not grant wall camouflage.");
            Assert.IsFalse(hassan.IsInvisible, "Standing beside a street prop must not enter passive invisibility.");

            hassan.SnapPosition(nearTreePos, sim.Tick);
            SimTest.StepSeconds(sim, hd.StandStealthDelay + 0.35f);
            Assert.IsFalse(hassan.IsCamouflaged, "Trees (NavTree) must not grant wall camouflage.");
            Assert.IsFalse(hassan.IsInvisible, "Standing beside a tree must not enter passive invisibility.");

            // 1. Passive optical camouflage beside a solid building wall: walking up to a wall does NOT instantly conceal;
            //    standing still 1.5 s beside a wall enters optical camouflage (not invisibility, skillshots still hit);
            //    walking 1 s drains 1 s, stopping beside a wall recharges back to full; casting Q deducts 0.5 s; stopping in open ground still drains.
            hassan.SnapPosition(nearWallPos, sim.Tick);
            enemy.SnapPosition(nearWallPos + new Vector2(140f, 120f), sim.Tick);
            sim.Step();
            Assert.IsFalse(hassan.IsCamouflaged, "Simply approaching a building wall must NOT grant instant camouflage.");
            Assert.IsFalse(hassan.IsInvisible, "Simply approaching a building wall must NOT grant invisibility.");

            SimTest.StepSeconds(sim, hd.StandStealthDelay + 0.05f);
            Assert.IsTrue(hassan.IsCamouflaged, "Standing still beside a solid wall for StandStealthDelay must grant passive optical camouflage.");
            Assert.IsFalse(hassan.IsInvisible, "Passive stealth is optical camouflage, not full invisibility.");
            Assert.IsTrue(sim.IsCamouflagedFrom(hassan, enemy), "Optical camouflage must hide HP/targeting from enemies without True Sight.");
            Assert.IsFalse(sim.IsDirectOnlyFrom(hassan, enemy), "Hassan optical camouflage must still allow enemy skillshots/AoE to hit.");
            Assert.Greater(hassan.CurrentMoveSpeed, baseMs, "Optical camouflage must grant movement speed bonus.");

            // Walk 2.5 s ALONG the building wall -> camouflage NEVER drains while hugging buildings!
            Assert.IsTrue(sim.Apply(hassan, Order.Move(nearWallPos + new Vector2(2000f, 0f))));
            SimTest.StepSeconds(sim, hd.StealthLingerDuration + 0.5f);
            Assert.IsTrue(hassan.IsCamouflaged, "Walking alongside buildings/walls must never drain optical camouflage.");
            Assert.AreEqual(hd.StealthLingerDuration, hd.PassiveStealthLinger, 0.05f);

            // Step into open field away from buildings for 1 s -> gauge drains to ~1 s; returning to a wall recharges 1:1 back to full (even while walking along it).
            hassan.SnapPosition(openFieldPos, sim.Tick);
            hassan.MoveTarget = null;
            SimTest.StepSeconds(sim, 1.0f);
            Assert.IsTrue(hassan.IsCamouflaged);
            Assert.Less(hd.PassiveStealthLinger, hd.StealthLingerDuration - 0.8f);

            hassan.SnapPosition(nearWallPos, sim.Tick);
            SimTest.StepSeconds(sim, 1.1f);
            Assert.IsTrue(hassan.IsCamouflaged);
            Assert.AreEqual(hd.StealthLingerDuration, hd.PassiveStealthLinger, 0.05f, "Returning beside a wall must recharge passive camouflage gauge 1:1.");

            // Casting Q beside wall deducts StealthCastCost (0.5 s) without instantly breaking camouflage; pausing lets it recharge.
            float beforeQ = hd.PassiveStealthLinger;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemy.Position)));
            sim.Step();
            Assert.IsTrue(hassan.IsCamouflaged, "Casting Q must deduct StealthCastCost without immediately breaking camouflage.");
            Assert.AreEqual(beforeQ - hd.StealthCastCost, hd.PassiveStealthLinger, 0.05f);

            SimTest.StepSeconds(sim, 1.0f);
            Assert.IsTrue(hassan.IsCamouflaged);
            Assert.Greater(hd.PassiveStealthLinger, beforeQ - hd.StealthCastCost + 0.3f, "Waiting beside a wall after Q must recharge camouflage gauge.");

            // Moving out into open ground and stopping there must NOT recharge camouflage — it continues draining until revealed.
            hassan.SnapPosition(openFieldPos, sim.Tick);
            hassan.MoveTarget = null;
            SimTest.StepSeconds(sim, hd.StealthLingerDuration + 0.15f);
            Assert.IsFalse(hassan.IsCamouflaged, "Standing in open ground away from walls must drain passive camouflage until revealed.");

            // 2. Active D1: drops cloak at origin (works anywhere, even in open field), dashes toward cursor, grants 1 s invuln + 6 s optical camouflage, uncloaked form, MR = 0.
            hassan.MoveTarget = null;
            hassan.SnapPosition(openFieldPos, sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, openFieldPos + new Vector2(500f, 0f))));
            sim.Step();
            Assert.IsTrue(hd.CloakDropped);
            Assert.AreEqual(HassanForm.Uncloaked, HassanD.CurrentForm(hassan));
            Assert.AreEqual(0f, hassan.MagicResistance, 1e-4f, "Magic resistance must be 0 while cloak is dropped.");
            Assert.IsTrue(hassan.IsCamouflaged, "D1 must grant immediate optical camouflage.");
            Assert.IsFalse(hassan.IsInvisible, "D1 is optical camouflage, not full invisibility.");
            Assert.IsTrue(hd.RecastOpen);

            SimTest.StepSeconds(sim, hd.DashDuration + 0.05f);
            Assert.Greater(hassan.Position.X, openFieldPos.X + 150f, "D1 must dash toward the cast direction.");
            Vector2 preHidePos = hassan.Position;

            // 3. Active D2 within RecastWindow: teleports back into cloak with True Invisibility and leaves camouflaged 300 HP clone running forward.
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, hassan.Position)));
            sim.Step();
            Assert.IsTrue(hd.HidingInCloak);
            Assert.IsTrue(hassan.IsInvisible);
            Assert.IsTrue(hassan.IgnoresTrueSight, "Hiding in cloak must grant True Invisibility (ignores True Sight).");
            Assert.Less(Vector2.Distance(hassan.Position, hd.CloakPosition), 5f, "D2 must hide Hassan at the cloak position.");
            Assert.GreaterOrEqual(hd.CloneUnitId, 0);

            var clone = sim.GetUnit(hd.CloneUnitId);
            Assert.IsNotNull(clone);
            Assert.IsTrue(clone.IsAlive);
            Assert.IsTrue(clone.IsCamouflaged, "Decoy clone must match D1 optical camouflage.");
            Assert.IsFalse(clone.IgnoresTrueSight, "Decoy clone must be revealable by True Sight.");
            Assert.IsFalse(sim.IsDirectOnlyFrom(clone, enemy), "Decoy clone must take skillshot/AoE damage normally.");
            Assert.AreEqual(hd.CloneHealth, clone.MaxHealth, 1e-2f);
            SimTest.StepSeconds(sim, 0.25f);
            Assert.Greater(clone.Position.X, preHidePos.X + 20f, "Invisible clone must keep moving forward.");

            // Dealing CloneHealth (300) damage destroys the clone.
            using (sim.Acting(enemy, 0))
                sim.ApplyDamage(enemy, clone, hd.CloneHealth + 5f);
            sim.Step();
            Assert.IsFalse(clone.IsAlive, "Clone must vanish after taking CloneHealth damage.");
            Assert.AreEqual(-1, hd.CloneUnitId);

            // 4. Empowered Q from inside the cloak: fires 360° fan of dirks (capped at FanMaxHitsPerTarget hits per enemy) and immediately reclaims cloak.
            enemy.SnapPosition(openFieldPos + new Vector2(95f, 0f), sim.Tick);
            sim.Heal(enemy, enemy.MaxHealth * 3f);
            enemy.Health = enemy.MaxHealth;
            hq.RefillCharges(hassan);
            float enemyHpBeforeFan = enemy.Health;
            Assert.IsTrue(hd.IsCloakEmpowered(hassan));
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, hq.CastTime + Simulation.TickDt);
            Assert.IsFalse(hd.HidingInCloak, "Empowered Q must exit cloak true invisibility.");
            Assert.IsFalse(hd.CloakDropped, "Empowered Q must immediately reclaim the cloak.");
            Assert.IsFalse(hassan.IgnoresTrueSight);
            Assert.AreEqual(HassanForm.Cloaked, HassanD.CurrentForm(hassan));
            Assert.Greater(hassan.MagicResistance, 0f, "Reclaiming cloak must restore Magic Resistance.");

            int dirkCount = 0;
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i].SourceId == hassan.Id)
                    dirkCount++;
            Assert.GreaterOrEqual(dirkCount, hq.FanDirkCount - 6, "Empowered Q must launch a 360° dirk fan.");

            SimTest.StepSeconds(sim, 0.25f);
            var pm = HassanPoisonModifier.Of(enemy);
            Assert.IsNotNull(pm);
            Assert.AreEqual(1, pm.Stacks, "A single multi-dirk volley must apply 1 poison stack without stacking extra slow/DoT from repeat blades.");
            float singleDirkMagDmg = sim.EstimateHitDamage(hassan, enemy, hq.DirectAgiMult * hassan.Agility, magical: true);
            float expectedFanMult = 1f + (hq.FanMaxHitsPerTarget - 1) * (hq.VolleyRepeatDamagePct * 0.01f);
            float fanDmgDealt = enemyHpBeforeFan - enemy.Health;
            Assert.GreaterOrEqual(fanDmgDealt, singleDirkMagDmg * (expectedFanMult - 0.1f), "Nearby enemy must take FanMaxHitsPerTarget direct dirk hits with repeat scaling.");
            Assert.LessOrEqual(fanDmgDealt, singleDirkMagDmg * (expectedFanMult + 0.1f), "Nearby enemy overlapping 4+ fan dirks must be capped strictly at FanMaxHitsPerTarget hits.");

            // 5. Moving out of cloak-hide immediately reclaims cloak; returning to dropped cloak after 1 s empowers W (+500 range) and reclaims cloak on cast.
            hd.CooldownRemaining = 0f;
            hassan.SnapPosition(openFieldPos, sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, openFieldPos + new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, hd.DashDuration + 0.05f);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, hassan.Position)));
            sim.Step();
            Assert.IsTrue(hd.HidingInCloak);

            Assert.IsTrue(sim.Apply(hassan, Order.Move(openFieldPos + new Vector2(300f, 0f))));
            sim.Step();
            Assert.IsFalse(hd.HidingInCloak, "Moving out of cloak-hide must immediately exit true invisibility.");
            Assert.IsFalse(hd.CloakDropped, "Moving out of cloak-hide must immediately reclaim the cloak.");

            // Situation B: drop cloak, do NOT hide, wait > RecastWindow, walk back to cloak -> W gains +500 range & reclaims cloak on cast.
            hd.CooldownRemaining = 0f;
            hassan.MoveTarget = null;
            Vector2 wLaneStart = new Vector2(400f, 650f);
            hassan.SnapPosition(wLaneStart, sim.Tick);
            float normalWDist = hw.EffectiveDistance(hassan);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, wLaneStart + new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, hd.RecastWindow + 0.10f);
            Assert.IsFalse(hd.RecastOpen);
            Assert.IsFalse(hd.IsCloakEmpowered(hassan), "Far from dropped cloak must not empower Q/W.");

            hassan.SnapPosition(hd.CloakPosition + new Vector2(60f, 0f), sim.Tick);
            Assert.IsTrue(hd.IsCloakEmpowered(hassan), "Returning near dropped cloak after 1 s must empower Q/W.");
            Assert.AreEqual(normalWDist + hd.CloakEmpowerWRangeBonus, hw.EffectiveDistance(hassan), 1e-2f);

            hw.RefillCharges(hassan);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(wIdx, wLaneStart + new Vector2(1500f, 0f))));
            SimTest.StepSeconds(sim, hw.CastTime + 0.55f);
            Assert.IsFalse(hd.CloakDropped, "Empowered W near dropped cloak must immediately reclaim the cloak.");
            Assert.Greater(hassan.Position.X, wLaneStart.X + normalWDist + 200f, "Empowered W must leap past normal W range.");

            // 6. Targeting the dropped cloak with W dives into it, fires a FREE 360° Q fan (0 Q charges spent), and immediately reclaims the cloak.
            hd.CooldownRemaining = 0f;
            hassan.MoveTarget = null;
            hassan.SnapPosition(wLaneStart, sim.Tick);
            enemy.SnapPosition(wLaneStart + new Vector2(95f, 0f), sim.Tick);
            sim.Heal(enemy, enemy.MaxHealth * 3f);
            enemy.Health = enemy.MaxHealth;
            hq.RefillCharges(hassan);
            hw.RefillCharges(hassan);

            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, wLaneStart + new Vector2(400f, 0f))));
            SimTest.StepSeconds(sim, hd.DashDuration + 0.05f);
            Assert.IsTrue(hd.CloakDropped);
            Assert.Greater(hassan.Position.X, wLaneStart.X + 150f);

            int qChargesBeforeDive = hq.SlotCounter(hassan).current;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(wIdx, hd.CloakPosition + new Vector2(20f, 0f))));
            SimTest.StepSeconds(sim, hw.CastTime + Simulation.TickDt);
            Assert.IsTrue(hw.IsDivingToCloak);
            var mDive = SimTest.RoundTrip(sim);
            Assert.IsTrue(HassanW.Of(mDive.GetUnit(hassan.Id)).IsDivingToCloak);

            SimTest.StepSeconds(sim, 0.30f);
            Assert.IsFalse(hd.CloakDropped, "W dive onto dropped cloak must immediately reclaim the cloak.");
            Assert.AreEqual(HassanForm.Cloaked, HassanD.CurrentForm(hassan));
            Assert.Greater(hassan.MagicResistance, 0f);
            Assert.AreEqual(qChargesBeforeDive, hq.SlotCounter(hassan).current, "W cloak dive fan must NOT spend a Q charge.");
            var pmDive = HassanPoisonModifier.Of(enemy);
            Assert.IsNotNull(pmDive, "W cloak dive must trigger the empowered Q dirk fan.");
            Assert.GreaterOrEqual(pmDive.Stacks, 2);
            Assert.LessOrEqual(pmDive.Stacks, hq.FanMaxHitsPerTarget + 1); // W leap hit + capped Q fan

            // 7. Cloak expiry (6 s): automatically reclaims cloak and restores MR if untouched.
            hd.CooldownRemaining = 0f;
            hassan.SnapPosition(wLaneStart, sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, wLaneStart + new Vector2(400f, 0f))));
            sim.Step();
            Assert.IsTrue(hd.CloakDropped);
            Assert.AreEqual(0f, hassan.MagicResistance, 1e-4f);
            SimTest.StepSeconds(sim, hd.CloakDuration + 0.1f);
            Assert.IsFalse(hd.CloakDropped, "Dropped cloak must auto-reclaim after CloakDuration.");
            Assert.Greater(hassan.MagicResistance, 0f, "Auto-reclaiming cloak must restore Magic Resistance.");

            // 8. Damage disruption (> 50 non-DoT AoE/direct breaks optical camouflage for StealthDisruptDuration; DoT and <= 50 do not).
            hassan.MoveTarget = null;
            hassan.SnapPosition(nearWallPos, sim.Tick);
            SimTest.StepSeconds(sim, hd.StandStealthDelay + 0.05f);
            Assert.IsTrue(hassan.IsCamouflaged);

            // <= 50 direct damage does NOT break camouflage.
            using (sim.Acting(enemy, 0))
                sim.ApplyStoredDamage(enemy, hassan, hd.StealthDisruptDamage - 1f, isDirect: false);
            Assert.IsTrue(hassan.IsCamouflaged, "Damage <= 50 must not break optical camouflage.");

            // > 50 DoT damage does NOT break camouflage.
            using (sim.BeginDamageScope(0, DamageSourceKind.DamageOverTime))
                sim.ApplyStoredDamage(enemy, hassan, hd.StealthDisruptDamage + 80f, isDirect: false, breaksInvisibility: false);
            Assert.IsTrue(hassan.IsCamouflaged, "DoT damage > 50 must not break optical camouflage.");

            // > 50 non-DoT AoE/skillshot damage (isDirect: false) hits and breaks passive optical camouflage for StealthDisruptDuration.
            using (sim.Acting(enemy, 0))
                sim.ApplyStoredDamage(enemy, hassan, hd.StealthDisruptDamage + 20f, isDirect: false);
            Assert.IsFalse(hassan.IsCamouflaged, "Non-DoT damage > 50 must break optical camouflage.");
            Assert.Greater(hd.StealthDisruptedRemaining, 0f);
            var mDisrupt = SimTest.RoundTrip(sim);
            Assert.AreEqual(hd.StealthDisruptedRemaining, HassanD.Of(mDisrupt.GetUnit(hassan.Id)).StealthDisruptedRemaining, 1e-3f);

            // Active D1 grants 1 s invulnerability (blocks damage & stun) before > 50 non-DoT damage can break its optical camouflage.
            hd.CooldownRemaining = 0f;
            hassan.SnapPosition(openFieldPos, sim.Tick);
            float hpBeforeD = hassan.Health;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, openFieldPos + new Vector2(400f, 0f))));
            sim.Step();
            Assert.IsTrue(hassan.IsCamouflaged);
            Assert.IsTrue(hassan.IsProtected, "D1 must grant invulnerability for InvulnerabilityDuration.");
            Assert.IsNotNull(HassanCloakInvulnModifier.Of(hassan));
            var mInvuln = SimTest.RoundTrip(sim);
            Assert.IsTrue(mInvuln.GetUnit(hassan.Id).IsProtected, "HassanCloakInvulnModifier must round-trip in snapshots.");
            using (sim.Acting(enemy, 0))
            {
                sim.ApplyStoredDamage(enemy, hassan, hd.StealthDisruptDamage + 200f, isDirect: false);
                sim.ApplyModifier<StunModifier>(hassan, enemy, 1.0f);
            }
            Assert.AreEqual(hpBeforeD, hassan.Health, 1e-3f, "D1 invulnerability must block incoming enemy damage.");
            Assert.IsFalse(hassan.IsStunned, "D1 invulnerability must block incoming enemy stuns.");
            Assert.IsTrue(hassan.IsCamouflaged, "Blocked damage during D1 invulnerability must not break camouflage.");

            // After 1 s invulnerability expires, > 50 non-DoT damage hits and breaks active D1 optical camouflage.
            SimTest.StepSeconds(sim, hd.InvulnerabilityDuration + 0.05f);
            Assert.IsFalse(hassan.IsProtected, "D1 invulnerability must expire after InvulnerabilityDuration.");
            using (sim.Acting(enemy, 0))
                sim.ApplyStoredDamage(enemy, hassan, hd.StealthDisruptDamage + 25f, isDirect: false);
            Assert.IsFalse(hassan.IsCamouflaged, "Non-DoT damage > 50 must break active D1 optical camouflage once invulnerability ends.");

            // Wall hysteresis (35 u band) keeps wall proximity latched without flicker when standing/recharging near a solid wall.
            hd.CancelActive(sim, hassan);
            SimTest.StepSeconds(sim, hd.StealthDisruptDuration + 0.1f);
            hassan.SnapPosition(nearWallPos, sim.Tick);
            sim.Step();
            Assert.IsTrue(hd.NearWall);
            hassan.SnapPosition(new Vector2(500f, 4f * cell + hd.WallSearchRadius + 15f), sim.Tick);
            SimTest.StepSeconds(sim, hd.StandStealthDelay + 0.05f);
            Assert.IsTrue(hd.NearWall, "Wall hysteresis must hold wall proximity within 35 u band.");
            Assert.IsTrue(hassan.IsCamouflaged, "Standing within wall hysteresis band must complete passive optical camouflage.");
        }

        [Test]
        public void CursedTransplant_DropsCloak_EmpowersMeleePoisonCarveAndLvl2ShotgunQ_AndFinisherBackhopsAndRefundsQ()
        {
            var sim = new Simulation();
            var hassan = SpawnHassan(sim, 0, Vector2.Zero);
            var enemy = SpawnDummy(sim, 1, new Vector2(620f, 0f), hp: 8000f);

            var hd = HassanD.Of(hassan);
            var hq = HassanQ.Of(hassan);
            var he = HassanE.Of(hassan);
            int qIdx = SimTest.AbilityIndex<HassanQ>(hassan);
            int eIdx = SimTest.AbilityIndex<HassanE>(hassan);

            // 1. Q multi-charge + inter-throw CD + poison stacking + charge restoration.
            int startCharges = hq.SlotCounter(hassan).current;
            Assert.GreaterOrEqual(startCharges, 2);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, hq.CastTime + Simulation.TickDt);
            Assert.AreEqual(startCharges - 1, hq.SlotCounter(hassan).current);
            Assert.IsFalse(hq.IsReadyFor(hassan), "Inter-throw cooldown must prevent immediate back-to-back throw.");

            SimTest.StepSeconds(sim, hq.EffectiveCooldown(hassan) + Simulation.TickDt);
            Assert.IsTrue(hq.IsReadyFor(hassan), "Q must be ready again once inter-throw cooldown finishes.");
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, hq.CastTime + 0.35f);
            var pmAfterTwo = HassanPoisonModifier.Of(enemy);
            Assert.IsNotNull(pmAfterTwo);
            Assert.GreaterOrEqual(pmAfterTwo.Stacks, 2, "Multiple Q dirk hits must accumulate poison stacks.");

            int chargesBeforeRestore = hq.SlotCounter(hassan).current;
            SimTest.StepSeconds(sim, hq.EffectiveChargeRestoreTime(hassan) + Simulation.TickDt * 2f);
            Assert.Greater(hq.SlotCounter(hassan).current, chargesBeforeRestore, "Spent Q charge must restore after ChargeRestoreTime.");

            // 2. E1 Cursed Transplant: cleanses root on self, drops functional D cloak (0% MR, 0 D cooldown),
            //    enters Shaytan form, deals LVL 2 circular unseal damage + poison (piercing LVL 1 shield),
            //    and knocks back normal enemies while respecting stun-guard / combo-protection safety.
            float baseReach = hd.BasicReach(hassan, enemy);
            float baseMs = hassan.CurrentMoveSpeed;
            Assert.Greater(hassan.MagicResistance, 0f);
            Assert.IsFalse(hd.CloakDropped);

            sim.Heal(enemy, enemy.MaxHealth * 3f);
            hassan.SnapPosition(Vector2.Zero, sim.Tick);
            Vector2 enemyStartPos = new Vector2(he.UnsealRadius * 0.55f, 0f);
            enemy.SnapPosition(enemyStartPos, sim.Tick);
            sim.ApplyDefense(enemy, enemy, 1, 2.0f, 360f, ParryKind.None);

            var guardedEnemy = SpawnDummy(sim, 1, new Vector2(0f, he.UnsealRadius * 0.55f), hp: 6000f);
            Vector2 guardedStartPos = guardedEnemy.Position;
            var charm = sim.ApplyModifier<ReactionCharmModifier>(guardedEnemy, guardedEnemy, 3f);
            charm.CharmId = ItemId.BlackMarketGuard;
            charm.Triggered = true;
            charm.TriggerDelayRemaining = 1.5f;
            charm.StunGuardActive = true;

            sim.ApplyModifier<RootModifier>(hassan, enemy, 2.5f);
            Assert.IsTrue(hassan.IsRooted);
            float enemyHpBeforeUnseal = enemy.Health;

            Assert.IsTrue(sim.Apply(hassan, Order.Cast(eIdx, hassan.Position)));
            sim.Step();

            Assert.IsFalse(hassan.IsRooted, "E1 stitched tendons must basic-dispel roots and debuffs from Hassan.");
            Assert.IsTrue(he.IsTransplantActive);
            Assert.AreEqual(HassanForm.Shaytan, HassanD.CurrentForm(hassan));
            Assert.IsTrue(hd.CloakDropped, "E1 must drop a functional D cloak on form shift.");
            Assert.IsTrue(hd.RecastOpen, "Form-dropped cloak must open D2 hide-in-cloak recast.");
            Assert.AreEqual(0f, hd.CooldownRemaining, 1e-4f, "Form-dropped cloak must not put D on cooldown.");
            Assert.AreEqual(0f, hassan.MagicResistance, 1e-4f, "Uncloaked Shaytan transplant must set Magic Resistance to 0.");
            Assert.Less(enemy.Health, enemyHpBeforeUnseal, "LVL 2 unseal sweep must pierce LVL 1 shield and damage enemy.");
            Assert.IsNotNull(HassanPoisonModifier.Of(enemy), "Unseal sweep must apply poison.");

            SimTest.StepSeconds(sim, 0.20f);
            Assert.Greater(enemy.Position.X, enemyStartPos.X + 20f, "Unseal sweep must radially push normal enemies outward.");
            Assert.Less(Vector2.Distance(guardedEnemy.Position, guardedStartPos), 1e-2f, "Unseal push must never displace stun-guarded / combo-protected enemies.");
            guardedEnemy.Health = 0f;
            guardedEnemy.modifiers.Clear();

            // 3. Stance bonuses: faster movement speed, extended claw reach & attack rate, and basic claw hits carving PoisonedHp into pure damage + self-heal.
            Assert.Greater(hassan.CurrentMoveSpeed, baseMs, "Active Cursed Transplant stance must increase movement speed.");
            Assert.Greater(hd.BasicReach(hassan, enemy), baseReach, "Active Cursed Transplant stance must increase basic claw reach.");
            Assert.Greater(hd.BasicAttackRate(hassan), 1.0f, "Active Cursed Transplant stance must increase basic attack rate.");

            // Move away from the dropped cloak so Q/attacks test pure Transplant stance rather than cloak empowerment.
            Vector2 fightOrigin = new Vector2(950f, 0f);
            hassan.SnapPosition(fightOrigin, sim.Tick);
            enemy.SnapPosition(fightOrigin + new Vector2(he.TransplantAttackRange * 0.75f, 0f), sim.Tick);
            Assert.IsFalse(hd.IsCloakEmpowered(hassan));

            sim.Heal(enemy, enemy.MaxHealth * 3f);
            HassanD.ApplyPoison(sim, hassan, enemy, 800f);
            float woundedHp = hassan.MaxHealth * 0.50f;
            hassan.Health = woundedHp;
            float enemyHpBeforeClaw = enemy.Health;

            Assert.IsTrue(sim.Apply(hassan, Order.AttackUnit(enemy.Id, enemy.Position)));
            SimTest.StepSeconds(sim, 0.30f);
            hassan.AttackWardId = -1;
            hassan.AttackSwingRemaining = 0f;
            hassan.MoveTarget = null;

            Assert.Greater(hassan.Health, woundedHp + 10f, "Shaytan claw basic attack must carve PoisonedHp and heal wounded Hassan.");
            Assert.Less(enemy.Health, enemyHpBeforeClaw - hassan.Agility - 10f, "Shaytan claw basic attack must deal carved pure damage on top of basic attack damage.");

            // 4. Shotgun Q in Transplant stance: fires ShotgunDirkCount LVL 2 dirks (VariantTransplantShotgun) capped at ShotgunMaxHitsPerTarget hits per target,
            //    with diminished repeat-blade poison (still strictly stronger than single Q) and 1 poison stack per volley.
            hq.RefillCharges(hassan);
            sim.Heal(enemy, enemy.MaxHealth * 3f);
            hassan.SnapPosition(fightOrigin, sim.Tick);
            enemy.SnapPosition(fightOrigin + new Vector2(180f, 0f), sim.Tick);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true); // face Hassan directly so flank bonus is 0 for exact poison comparison
            float hpBeforeShotgun = enemy.Health;

            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, hq.CastTime + Simulation.TickDt);

            int shotgunProjectiles = 0;
            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                var p = sim.Projectiles[i];
                if (p.SourceId == hassan.Id)
                {
                    shotgunProjectiles++;
                    Assert.AreEqual(HassanQ.VariantTransplantShotgun, p.Variant, "Transplant Q must fire VariantTransplantShotgun dirks.");
                    Assert.GreaterOrEqual(p.Params.Level, 2, "Transplant Q shotgun dirks must be LVL 2.");
                }
            }
            Assert.AreEqual(he.ShotgunDirkCount, shotgunProjectiles, "Transplant Q must fire ShotgunDirkCount dirks in a spread.");

            SimTest.StepSeconds(sim, 0.18f);
            var shotgunPm = HassanPoisonModifier.Of(enemy);
            Assert.IsNotNull(shotgunPm);
            Assert.AreEqual(1, shotgunPm.Stacks, "Point-blank Transplant Q shotgun must apply 1 poison stack per volley.");
            float singleShotgunDirkDmg = sim.EstimateHitDamage(hassan, enemy, hq.DirectAgiMult * hassan.Agility, magical: true);
            float expectedShotgunDmg = singleShotgunDirkDmg * (1f + (he.ShotgunMaxHitsPerTarget - 1) * (hq.VolleyRepeatDamagePct * 0.01f));
            float shotgunDmg = hpBeforeShotgun - enemy.Health;
            Assert.AreEqual(expectedShotgunDmg, shotgunDmg, 2f, "Point-blank Transplant Q shotgun must cap hits per target at ShotgunMaxHitsPerTarget with diminished repeat damage.");
            float singleQPoison = hq.PoisonAgiMult * hassan.Agility;
            float expectedShotgunPoison = singleQPoison * (1f + (he.ShotgunMaxHitsPerTarget - 1) * (hq.VolleyRepeatPoisonPct * 0.01f));
            Assert.AreEqual(expectedShotgunPoison, shotgunPm.EffectivePoisonedHp, 2f, "Shotgun repeat blades must apply diminished VolleyRepeatPoisonPct poison.");
            Assert.Greater(shotgunPm.EffectivePoisonedHp, singleQPoison, "Multi-hit shotgun must remain strictly stronger than a single Q dirk.");
            Assert.Less(shotgunPm.EffectivePoisonedHp, singleQPoison * he.ShotgunMaxHitsPerTarget - 5f, "Multi-hit shotgun must apply substantially less poison than full un-diminished hits.");

            // 5. E2 Finisher («Рваный шов»): cleaves enemy, carves PoisonedHp, heals Hassan, refunds 1 Q charge, closes stance, and backhops along -dir while keeping forward facing.
            Assert.IsTrue(he.CanRecast(hassan));
            HassanD.ApplyPoison(sim, hassan, enemy, 900f);
            float poisonBeforeFinisher = HassanPoisonModifier.Of(enemy).EffectivePoisonedHp;
            float enemyHpBeforeFinisher = enemy.Health;
            float hassanHpBeforeFinisher = hassan.MaxHealth * 0.45f;
            hassan.Health = hassanHpBeforeFinisher;
            int qChargesBeforeFinisher = hq.SlotCounter(hassan).current;
            Assert.Less(qChargesBeforeFinisher, hq.SlotCounter(hassan).max);

            hassan.SnapPosition(fightOrigin, sim.Tick);
            enemy.SnapPosition(fightOrigin + new Vector2(he.FinisherRange * 0.55f, 0f), sim.Tick);

            Assert.IsTrue(sim.Apply(hassan, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, he.Recast.CastTime + Simulation.TickDt);

            Assert.IsFalse(he.IsTransplantActive, "E2 finisher must close the Transplant stance.");
            Assert.IsTrue(he.IsBackhopping, "E2 finisher must launch a backward disengage hop.");
            Assert.AreEqual(HassanForm.Shaytan, HassanD.CurrentForm(hassan), "Shaytan form must persist until the backhop stitch finishes.");
            Assert.Less(enemy.Health, enemyHpBeforeFinisher, "E2 finisher must deal cleave + carved pure damage.");
            Assert.Less(HassanPoisonModifier.Of(enemy)?.EffectivePoisonedHp ?? 0f, poisonBeforeFinisher, "E2 finisher must carve accumulated PoisonedHp.");
            Assert.Greater(hassan.Health, hassanHpBeforeFinisher, "E2 finisher must heal Hassan from base stitch heal + carved poison.");
            Assert.AreEqual(qChargesBeforeFinisher + 1, hq.SlotCounter(hassan).current, "E2 finisher hitting an enemy hero must refund 1 Q charge.");

            SimTest.StepSeconds(sim, he.BackhopDuration + 0.06f);
            Assert.IsFalse(he.IsBackhopping, "Backhop state must clear once the disengage hop finishes.");
            Assert.Less(hassan.Position.X, fightOrigin.X - he.BackhopDistance * 0.5f, "E2 finisher must backhop away from the target along -dir.");
            Assert.Greater(hassan.Facing.X, 0.9f, "E2 backhop must preserve forward facing toward the slashed target.");
        }

        [Test]
        public void KnifeTrapF_SurfaceRules_SpacingAndCap_RevealToInvis_AnyDamageBreak_TriggerQAndSnapshot()
        {
            // 48x28 grid (64 u cells) with:
            // - Open walkable floor in the middle
            // - A building along the north (cols 4..42, rows 20..22 -> NavSightBlocked >= 2x2)
            // - A 1-cell thin wall strip along the south (cols 4..42, row 4 -> NavSightBlocked)
            // - A tree (NavTree cell + static MapPropKind.Tree at col 12, row 12)
            // - A small dash-passable street prop (col 24, row 12 -> NavDashPassable, must be rejected)
            const int gw = 48, gh = 28;
            const float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int r = 1; r < gh - 1; r++)
            for (int c = 1; c < gw - 1; c++)
            {
                flags[r * gw + c] = MapNavGrid.NavWalkable;
                zones[r * gw + c] = MapNavGrid.ZoneArena;
            }
            // Building (rows 20..22, cols 4..42)
            for (int r = 20; r <= 22; r++)
            for (int c = 4; c <= 42; c++)
            {
                flags[r * gw + c] = MapNavGrid.NavSightBlocked;
                zones[r * gw + c] = MapNavGrid.ZoneOutside;
            }
            // Solid wall strip (row 4, cols 4..42)
            for (int c = 4; c <= 42; c++)
            {
                flags[4 * gw + c] = MapNavGrid.NavSightBlocked;
                zones[4 * gw + c] = MapNavGrid.ZoneOutside;
            }
            // Tree cell (col 12, row 12)
            flags[12 * gw + 12] = MapNavGrid.NavTree;
            zones[12 * gw + 12] = MapNavGrid.ZoneArena;
            // Small street prop (col 24, row 12)
            flags[12 * gw + 24] = MapNavGrid.NavDashPassable;
            zones[12 * gw + 24] = MapNavGrid.ZoneArena;

            var nav = MapNavGrid.Create(gw, gh, cell, 0f, 0f, gw, gh, cell, flags, zones, heights);
            Vector2 treeCenter = nav.CellCenter(12, 12);
            nav.SetProps(new[]
            {
                new MapPropDef(0, MapPropKind.Tree, treeCenter, 0f, 0f, 32f, 32f, 32f, 220f),
            });

            var sim = new Simulation { Nav = nav };
            var hassan = SpawnHassan(sim, 0, nav.CellCenter(12, 16));
            var enemy = SpawnDummy(sim, 1, nav.CellCenter(35, 12), hp: 8000f);

            var hf = HassanF.Of(hassan);
            var hq = HassanQ.Of(hassan);
            int fIdx = SimTest.AbilityIndex<HassanF>(hassan);

            // 1. Open floor & small street prop are rejected; distant surfaces beyond CastRange are rejected.
            Assert.IsFalse(hf.TryResolveTrapPlacement(sim, hassan, nav.CellCenter(18, 12), out _, out var floorFail));
            Assert.AreEqual(HassanTrapPlacementFailure.NoSurface, floorFail);
            Assert.IsFalse(sim.Apply(hassan, Order.Cast(fIdx, nav.CellCenter(18, 12))), "Must not place knife trap on open floor.");

            hassan.SnapPosition(nav.CellCenter(24, 15), sim.Tick);
            Assert.IsFalse(sim.Apply(hassan, Order.Cast(fIdx, nav.CellCenter(24, 12))), "Small street prop must not accept knife traps.");

            hassan.SnapPosition(nav.CellCenter(12, 16), sim.Tick);
            Assert.IsFalse(hf.TryResolveTrapPlacement(sim, hassan, nav.CellCenter(38, 21), out _, out var farFail));
            Assert.AreEqual(HassanTrapPlacementFailure.OutOfRange, farFail);

            // Helper to locate newest alive trap unit.
            Unit FindNewestTrap()
            {
                Unit latest = null;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u.IsAlive && u.Loadout == Loadouts.KnifeTrap && u.OwnerUnitId == hassan.Id)
                        latest = u;
                }
                return latest;
            }
            int CountAliveTraps()
            {
                int cnt = 0;
                for (int i = 0; i < sim.Units.Count; i++)
                    if (sim.Units[i].IsAlive && sim.Units[i].Loadout == Loadouts.KnifeTrap && sim.Units[i].OwnerUnitId == hassan.Id)
                        cnt++;
                return cnt;
            }

            // 2. Plant on a tree -> succeeds, visible for 5 s, then normal invisibility revealed by True Sight.
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(fIdx, treeCenter)), "Must allow planting on a tree.");
            SimTest.StepSeconds(sim, hf.CastTime + Simulation.TickDt * 2f);
            Unit treeTrap = FindNewestTrap();
            Assert.IsNotNull(treeTrap);
            var treeTrapAb = HassanKnifeTrapAbility.Of(treeTrap);
            Assert.AreEqual(HassanTrapSurfaceKind.Tree, treeTrapAb.SurfaceKind);
            Assert.IsFalse(treeTrap.IsInvisible, "Freshly planted trap must be visible immediately.");

            // Enemy standing nearby sees the trap during the initial 5 s window.
            enemy.SnapPosition(treeTrap.Position + new Vector2(0f, 180f), sim.Tick);
            Assert.IsTrue(sim.IsVisibleTo(treeTrap, enemy), "Enemy must see freshly planted trap during the first 5 s.");

            // Trying to plant another trap right next to the tree trap fails (MinTrapSpacing).
            SimTest.StepSeconds(sim, hf.Cooldown + 0.05f);
            Assert.IsFalse(hf.TryResolveTrapPlacement(sim, hassan, treeCenter + new Vector2(20f, 0f), out _, out var closeFail));
            Assert.AreEqual(HassanTrapPlacementFailure.TooCloseToTrap, closeFail);

            // Wait past VisibleDuration (5 s) -> enters normal invisibility (hidden from enemy, visible to Hassan/allies).
            SimTest.StepSeconds(sim, hf.VisibleDuration);
            Assert.IsTrue(treeTrapAb.IsStealthed);
            Assert.IsTrue(treeTrap.IsInvisible, "Trap must enter normal invisibility after 5 s.");
            Assert.IsFalse(sim.IsVisibleTo(treeTrap, enemy), "Invisible trap must be hidden from enemies without True Sight.");
            Assert.IsTrue(sim.IsVisibleTo(treeTrap, hassan), "Hassan must always see his own invisible trap.");

            // Sentry Ward True Sight reveals the stealthed trap.
            var sentry = sim.Spawn(enemy.Team, enemy.Position, 2f, 0f, Loadouts.WardSentry);
            sentry.Kind = UnitKind.Ward;
            sentry.modifiers.Add(new WardModifier { Parent = sentry, Caster = enemy, Remaining = 30f, TotalDuration = 30f, TrueSightRadius = ItemCatalog.WardSentryTrueSightRange });
            Assert.IsTrue(sim.IsVisibleTo(treeTrap, enemy), "Normal invisibility must be revealed by True Sight.");
            sentry.Health = 0f;
            sentry.modifiers.Clear();

            // 3. Snapshot round-trip preserves HassanF and HassanKnifeTrapAbility state identically.
            var mirrored = SimTest.RoundTrip(sim);
            Assert.AreEqual(hf.ActiveTrapCount, HassanF.Of(mirrored.GetUnit(hassan.Id)).ActiveTrapCount);
            var mTrap = HassanKnifeTrapAbility.Of(mirrored.GetUnit(treeTrap.Id));
            Assert.IsTrue(mTrap.Armed);
            Assert.IsTrue(mTrap.IsStealthed);
            Assert.AreEqual(treeTrapAb.SurfaceKind, mTrap.SurfaceKind);
            Assert.AreEqual(treeTrapAb.SurfacePosition.X, mTrap.SurfacePosition.X, 1e-2f);

            // 4. Unpoisoned enemy within 500 u does NOT trigger; poisoned enemy within 500 u DOES trigger Q dirk and destroys trap!
            Assert.IsNull(HassanPoisonModifier.Of(enemy));
            SimTest.StepSeconds(sim, 0.2f);
            Assert.IsTrue(treeTrap.IsAlive, "Unpoisoned enemy must not trigger knife trap.");

            // Move enemy outside trigger range, poison them, verify still no trigger until entering TriggerRadius.
            enemy.SnapPosition(treeTrap.Position + new Vector2(hf.TriggerRadius + 200f, 0f), sim.Tick);
            HassanD.ApplyPoison(sim, hassan, enemy, 250f, stacks: 1);
            SimTest.StepSeconds(sim, 0.15f);
            Assert.IsTrue(treeTrap.IsAlive, "Poisoned enemy outside TriggerRadius must not trigger trap.");

            int qChargesBefore = hq.SlotCounter(hassan).current;
            int stacksBefore = HassanPoisonModifier.Of(enemy).Stacks;
            float hpBefore = enemy.Health;
            enemy.SnapPosition(treeTrap.Position + new Vector2(0f, 240f), sim.Tick);
            sim.Step();
            Assert.IsFalse(treeTrap.IsAlive, "Trap must disappear immediately upon firing.");
            Assert.AreEqual(qChargesBefore, hq.SlotCounter(hassan).current, "Trap Q dirk must not spend Hassan's Q charges.");
            Assert.AreEqual(1, hf.SlotsOnCooldown, "Triggered trap must put its own slot on personal 15 s cooldown.");
            Assert.AreEqual(hf.MaxTraps - 1, hf.AvailableSlots);

            // Snapshot round-trips personal slot cooldowns cleanly.
            var mSlotCd = SimTest.RoundTrip(sim);
            var mHfSlot = HassanF.Of(mSlotCd.GetUnit(hassan.Id));
            Assert.AreEqual(1, mHfSlot.SlotsOnCooldown);
            Assert.AreEqual(hf.MinSlotCooldownRemaining, mHfSlot.MinSlotCooldownRemaining, 1e-2f);

            // Step until the launched Q dirk strikes the poisoned enemy.
            SimTest.StepSeconds(sim, 0.35f);
            Assert.Less(enemy.Health, hpBefore, "Fired Q dirk from trap must damage the poisoned enemy.");
            Assert.Greater(HassanPoisonModifier.Of(enemy).Stacks, stacksBefore, "Fired Q dirk from trap must add Q poison stack.");

            // Wait for the triggered slot's 15 s personal cooldown to recover.
            SimTest.StepSeconds(sim, hf.SlotCooldown);
            Assert.AreEqual(0, hf.SlotsOnCooldown, "Triggered trap slot must recover after SlotCooldown (15 s).");
            Assert.AreEqual(hf.MaxTraps, hf.AvailableSlots);

            // 5. Plant on a building and verify ANY damage breaks a trap in 1 hit AND starts a 15 s slot cooldown.
            enemy.SnapPosition(nav.CellCenter(40, 12), sim.Tick);
            hassan.SnapPosition(nav.CellCenter(8, 18), sim.Tick);
            SimTest.StepSeconds(sim, hf.Cooldown + 0.05f);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(fIdx, nav.CellCenter(8, 21))), "Must allow planting on a building.");
            SimTest.StepSeconds(sim, hf.CastTime + Simulation.TickDt * 2f);
            Unit bldgTrap = FindNewestTrap();
            Assert.IsNotNull(bldgTrap);
            Assert.AreEqual(HassanTrapSurfaceKind.Building, HassanKnifeTrapAbility.Of(bldgTrap).SurfaceKind);

            // Any positive damage (even 0.25) breaks the trap and puts its slot on 15 s personal cooldown.
            using (sim.Acting(enemy, 0))
                sim.ApplyDamage(enemy, bldgTrap, 0.25f, isDirect: false);
            sim.Step();
            Assert.IsFalse(bldgTrap.IsAlive, "Any damage must destroy the knife trap.");
            Assert.AreEqual(1, hf.SlotsOnCooldown, "Destroyed trap must put its slot on 15 s personal cooldown.");

            // Recover all slots for the 5-cap + relocation + full-exhaustion checks.
            SimTest.StepSeconds(sim, hf.SlotCooldown + 0.05f);
            Assert.AreEqual(hf.MaxTraps, hf.AvailableSlots);

            // 6. Cap of 5 simultaneous traps: planting a 6th relocates the oldest untriggered trap WITHOUT incurring 15 s slot CD.
            var spots = new[]
            {
                (nav.CellCenter(6, 18), nav.CellCenter(6, 21)),
                (nav.CellCenter(14, 18), nav.CellCenter(14, 21)),
                (nav.CellCenter(22, 18), nav.CellCenter(22, 21)),
                (nav.CellCenter(30, 18), nav.CellCenter(30, 21)),
                (nav.CellCenter(6, 6), nav.CellCenter(6, 4)),
                (nav.CellCenter(14, 6), nav.CellCenter(14, 4)),
            };
            Vector2 firstOfSixPos = default;
            for (int i = 0; i < spots.Length; i++)
            {
                SimTest.StepSeconds(sim, hf.Cooldown + 0.1f);
                hassan.SnapPosition(spots[i].Item1, sim.Tick);
                Assert.IsTrue(sim.Apply(hassan, Order.Cast(fIdx, spots[i].Item2)), $"Failed to plant trap #{i + 1}");
                SimTest.StepSeconds(sim, hf.CastTime + Simulation.TickDt * 2f);
                if (i == 0) firstOfSixPos = FindNewestTrap().Position;
            }
            Assert.AreEqual(hf.MaxTraps, CountAliveTraps(), "Active trap count must never exceed MaxTraps (5).");
            Assert.AreEqual(0, hf.SlotsOnCooldown, "Relocating an untriggered trap must NOT incur a 15 s slot cooldown.");
            Assert.AreEqual(hf.MaxTraps, hf.SlotCounter(hassan).current);
            bool anyAtOldestSpot = false;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.IsAlive && u.Loadout == Loadouts.KnifeTrap && Vector2.Distance(u.Position, firstOfSixPos) < 64f)
                    anyAtOldestSpot = true;
            }
            Assert.IsFalse(anyAtOldestSpot, "Planting a 6th trap must relocate the oldest trap's position.");

            // 7. Destroying all 5 active traps locks F (0 available slots) until the personal 15 s cooldowns recover.
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (u.IsAlive && u.Loadout == Loadouts.KnifeTrap && u.OwnerUnitId == hassan.Id)
                {
                    using (sim.Acting(enemy, 0))
                        sim.ApplyDamage(enemy, u, 5f, isDirect: false);
                }
            }
            sim.Step();
            Assert.AreEqual(0, CountAliveTraps());
            Assert.AreEqual(0, hf.AvailableSlots);
            Assert.IsFalse(hf.IsReadyFor(hassan), "F must be locked when all 5 trap slots are on personal 15 s cooldown.");
            hf.GetDisplayedCooldown(sim, hassan, out float dispRem, out float dispTotal);
            Assert.Greater(dispRem, 10f);
            Assert.AreEqual(hf.EffectiveSlotCooldown(hassan), dispTotal, 1e-2f);

            SimTest.StepSeconds(sim, hf.SlotCooldown + 0.05f);
            Assert.AreEqual(hf.MaxTraps, hf.AvailableSlots);
            Assert.IsTrue(hf.IsReadyFor(hassan), "F must unlock once personal 15 s cooldowns finish.");
        }

        [Test]
        public void SandVortexField_RespectsInterruptChecklist_WhileZabaniyaAndAlamutDetonatePoisonThroughLateShields()
        {
            var sim = new Simulation();
            var hassan = SpawnHassan(sim, 0, Vector2.Zero);
            var okadaEnemy = sim.Spawn(1, new Vector2(340f, 0f), 8000f, 340f, Loadouts.Okada);

            int tIdx = SimTest.AbilityIndex<HassanT>(hassan);
            int rIdx = SimTest.AbilityIndex<HassanR>(hassan);
            int gIdx = SimTest.AbilityIndex<HassanCombo>(hassan);

            // 1. Interrupt safety: HassanT Sand Vortex must NEVER cancel, root, stun, or move a combo-protected / stun-guarded target.
            var charm = sim.ApplyModifier<ReactionCharmModifier>(okadaEnemy, okadaEnemy, 3f);
            charm.CharmId = ItemId.BlackMarketGuard;
            charm.Triggered = true;
            charm.TriggerDelayRemaining = 1.5f;
            charm.StunGuardActive = true;

            Vector2 enemyPosBefore = okadaEnemy.Position;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(tIdx, okadaEnemy.Position)));
            SimTest.StepSeconds(sim, HassanT.Of(hassan).CastTime + Simulation.TickDt * 2f);
            Assert.AreEqual(enemyPosBefore.X, okadaEnemy.Position.X, 1e-2f, "HassanT must not displace a target.");
            Assert.IsNull(okadaEnemy.FindModifier<RootModifier>());
            Assert.IsNull(okadaEnemy.FindModifier<StunModifier>());
            HassanT.Of(hassan).CancelActive(sim, hassan);
            okadaEnemy.modifiers.Remove(charm);

            // 2. Zabaniya: arm projectile touch deals 0 damage & 0 slow; steering does NOT curve projectile in flight;
            //    after 1.0 s arming, unlimited-range recast detonates Pure + % Max HP + 100% PoisonedHp through late shields
            //    and inflicts HassanZabaniyaCurseModifier (Strong Dispel only).
            var hr = HassanR.Of(hassan);
            hassan.Position = Vector2.Zero;
            okadaEnemy.Position = new Vector2(460f, 0f);
            HassanD.ApplyPoison(sim, hassan, okadaEnemy, 900f);
            float poisonedBefore = HassanPoisonModifier.Of(okadaEnemy).EffectivePoisonedHp;
            Assert.Greater(poisonedBefore, 0f);
            float msBeforeTouch = okadaEnemy.CurrentMoveSpeed;
            float hpBeforeTouch = okadaEnemy.Health;

            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, okadaEnemy.Position)));
            SimTest.StepSeconds(sim, hr.CastTime + Simulation.TickDt * 2f);
            Assert.GreaterOrEqual(hr.ActiveProjectileId, 0);
            // Attempting Order.Aim during flight must NOT curve the launched arm projectile away from enemy.
            sim.Apply(hassan, Order.Aim(new Vector2(0f, 900f)));
            // Step tick-by-tick until the arm projectile touches okadaEnemy so we verify 0 damage on the exact hit tick!
            float hpPrevTick = okadaEnemy.Health;
            for (int t = 0; t < 30 && hr.MarkedTargetId < 0; t++)
            {
                hpPrevTick = okadaEnemy.Health;
                sim.Step();
            }

            Assert.AreEqual(okadaEnemy.Id, hr.MarkedTargetId);
            Assert.AreEqual(hpPrevTick, okadaEnemy.Health, 1e-3f, "Arm touch alone must deal zero damage.");
            Assert.AreEqual(msBeforeTouch, okadaEnemy.CurrentMoveSpeed, 1e-2f, "Arm touch alone must not slow the target.");
            Assert.IsFalse(hr.IsRecastReady, "Recast must stay locked for 1.0 s after touch.");

            // Target moves far away and raises a full LVL 5 frontal shield AFTER touch -> internal crush still detonates Pure damage.
            okadaEnemy.SnapPosition(new Vector2(4500f, 0f), sim.Tick);
            Simulation.Face(okadaEnemy, Vector2.Normalize(hassan.Position - okadaEnemy.Position), instant: true);
            sim.ApplyDefense(okadaEnemy, okadaEnemy, 5, 3.0f, 360f, ParryKind.Deflect);

            SimTest.StepSeconds(sim, hr.ArmDelay + 0.05f);
            Assert.IsTrue(hr.IsRecastReady);
            float hpBeforeCrush = okadaEnemy.Health;
            Vector2 posBeforeCrush = hassan.Position;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, hassan.Position)));
            Assert.AreSame(hr.Recast, hassan.Casting, "R2 must cast for CrushWindup so Hassan cannot walk while crushing the heart.");
            sim.Apply(hassan, Order.Move(hassan.Position + new Vector2(0f, 400f)));
            SimTest.StepSeconds(sim, hr.CrushWindup * 0.5f);
            Assert.AreEqual(posBeforeCrush.Y, hassan.Position.Y, 1e-3f, "Hassan must remain stationary during the R2 crush windup.");
            SimTest.StepSeconds(sim, hr.CrushWindup * 0.5f + 0.05f);

            Assert.IsNull(HassanPoisonModifier.Of(okadaEnemy), "Zabaniya crush must consume PoisonedHp.");
            float expectedMinPure = hr.CrushAgiMult * hassan.Agility + okadaEnemy.MaxHealth * (hr.CrushMaxHpPct * 0.01f) + poisonedBefore;
            Assert.LessOrEqual(okadaEnemy.Health, hpBeforeCrush - expectedMinPure + 1f, "Zabaniya crush must bypass late shields and deal Pure + % Max HP + Poison damage.");

            var curse = HassanZabaniyaCurseModifier.Of(okadaEnemy);
            Assert.IsNotNull(curse, "Surviving target must receive strong cardiac collapse debuff.");
            Assert.Less(okadaEnemy.CurrentMoveSpeed, msBeforeTouch, "Zabaniya curse must heavily slow target.");
            // Basic dispel must NOT remove HassanZabaniyaCurseModifier; Strong Dispel removes it.
            sim.Dispel(okadaEnemy, strong: false, buffs: false, debuffs: true);
            Assert.IsNotNull(HassanZabaniyaCurseModifier.Of(okadaEnemy), "Basic dispel must not remove Zabaniya curse.");
            sim.Dispel(okadaEnemy, strong: true, buffs: false, debuffs: true);
            Assert.IsNull(HassanZabaniyaCurseModifier.Of(okadaEnemy), "Strong dispel must remove Zabaniya curse.");

            // 2b. Stunning Hassan mid-R2 crush cast must interrupt the crush AND permanently lose the held heart.
            SimTest.StepSeconds(sim, 0.40f);
            hr.CooldownRemaining = 0f;
            hassan.Position = Vector2.Zero;
            okadaEnemy.SnapPosition(new Vector2(420f, 0f), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, okadaEnemy.Position)));
            SimTest.StepSeconds(sim, hr.CastTime + 0.35f);
            Assert.AreEqual(okadaEnemy.Id, hr.MarkedTargetId);
            SimTest.StepSeconds(sim, hr.ArmDelay + 0.05f);
            Assert.IsTrue(hr.IsRecastReady);

            float hpBeforeStunnedCrush = okadaEnemy.Health;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, hassan.Position)));
            Assert.AreSame(hr.Recast, hassan.Casting);
            SimTest.StepSeconds(sim, 0.40f);
            sim.ApplyModifier<StunModifier>(hassan, okadaEnemy, 0.60f, isDirect: true);
            sim.Step();

            Assert.IsNull(hassan.Casting, "Stun must cancel R2 heart-crush cast.");
            Assert.AreEqual(-1, hr.MarkedTargetId, "Stun interrupting R2 must permanently lose the held heart.");
            Assert.IsFalse(hr.Detonating);
            Assert.IsFalse(hr.IsRecastReady);
            Assert.IsNull(HassanZabaniyaLinkModifier.Of(okadaEnemy), "Target heart mark must be cleared when R2 is interrupted by stun.");
            SimTest.StepSeconds(sim, hr.CrushWindup + 0.10f);
            Assert.AreEqual(hpBeforeStunnedCrush, okadaEnemy.Health, 0.01f, "Interrupted R2 crush must deal zero damage.");

            // 3. Delusional Illusion G Combo: True-Sight-immune Phase 1 (+300 MS above default cap) -> touch -> Phase 2 -> Phase 3 heart pierce + poison detonation.
            Assert.IsTrue(sim.GiveHeroRelic(hassan));
            var hg = HassanCombo.Of(hassan);
            hassan.SnapPosition(Vector2.Zero, sim.Tick);
            okadaEnemy.SnapPosition(new Vector2(360f, 0f), sim.Tick);
            HassanD.ApplyPoison(sim, hassan, okadaEnemy, 600f);
            float hpBeforeG = okadaEnemy.Health;
            float baseMsBeforeG = hassan.CurrentMoveSpeed;

            Assert.IsTrue(sim.Apply(hassan, Order.Cast(gIdx, hassan.Position)));
            sim.Step();
            var stalk = HassanDelusionStalkModifier.Of(hassan);
            Assert.IsNotNull(stalk);
            Assert.IsTrue(stalk.IgnoresTrueSight);
            Assert.IsTrue(stalk.GrantsUncancelableInvisibility);
            Assert.Greater(hassan.CurrentMoveSpeed, Unit.DefaultMoveSpeedCap, "Phase 1 +300 MS must exceed the default 550 speed cap.");
            Assert.GreaterOrEqual(hassan.CurrentMoveSpeed, baseMsBeforeG + hg.StalkMoveSpeedBonus - 1f);

            // Touch okadaEnemy -> Phase 2 -> Phase 3 pierce
            hassan.SnapPosition(okadaEnemy.Position + new Vector2(-40f, 0f), sim.Tick);
            SimTest.StepSeconds(sim, Simulation.TickDt * 2f);
            Assert.AreEqual(HassanComboStage.Possessing, hg.Stage);

            SimTest.StepSeconds(sim, hg.PossessDuration + hg.FinaleDuration + 0.1f);
            Assert.AreEqual(HassanComboStage.None, hg.Stage);
            Assert.Less(okadaEnemy.Health, hpBeforeG - 600f, "Delusional Illusion Phase 3 heart pierce must detonate poison and deal Pure damage.");
        }

        [Test]
        public void FlyingWithTheWind_ChargesBetweenCooldown_VaultsSmallProps_AlwaysStopsOnBuildings_AndFiresWallQFan()
        {
            // Build a 40x24 grid (64 u cells, origin 0,0) with:
            // - A small non-building street obstacle (cols 10..11, rows 4..7 -> NavDashPassable, not a building)
            // - A thin 2x4 building (cols 10..11, rows 10..13 -> NavSightBlocked >=2x2 => MapNavGrid building; W MUST stop even when right next to it)
            // - A thick 10-cell solid building (cols 18..27, rows 14..22 -> MapNavGrid building; triggers wall perch + Q fan + vector W2 rebound)
            const int gw = 40, gh = 24;
            const float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int r = 1; r < gh - 1; r++)
            for (int c = 1; c < gw - 1; c++)
            {
                flags[r * gw + c] = MapNavGrid.NavWalkable;
                zones[r * gw + c] = MapNavGrid.ZoneArena;
            }
            void PlaceProp(int c0, int c1, int r0, int r1)
            {
                for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                {
                    flags[r * gw + c] = MapNavGrid.NavDashPassable;
                    zones[r * gw + c] = MapNavGrid.ZoneArena;
                }
            }
            void PlaceBuilding(int c0, int c1, int r0, int r1)
            {
                for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                {
                    flags[r * gw + c] = MapNavGrid.NavSightBlocked;
                    zones[r * gw + c] = MapNavGrid.ZoneOutside;
                }
            }
            PlaceProp(10, 11, 4, 7);       // small non-building prop (128 u)
            PlaceBuilding(10, 11, 10, 13); // thin building (128 u, >= 2x2 NavSightBlocked => building)
            PlaceBuilding(18, 27, 14, 22); // thick building (640 u)

            var sim = new Simulation
            {
                Nav = MapNavGrid.Create(gw, gh, cell, 0f, 0f, gw, gh, cell, flags, zones, heights),
            };
            Assert.Less(sim.Nav.GetBuildingIdAtCell(10, 5), 0, "Small street prop must not be classified as a building.");
            Assert.GreaterOrEqual(sim.Nav.GetBuildingIdAtCell(10, 11), 0, "2x4 sight-blocked rect must be classified as a building.");

            var hassan = SpawnHassan(sim, 0, new Vector2(5.5f * cell, 5.5f * cell));
            var hw = HassanW.Of(hassan);
            var hq = HassanQ.Of(hassan);
            int wIdx = SimTest.AbilityIndex<HassanW>(hassan);
            int qIdx = SimTest.AbilityIndex<HassanQ>(hassan);

            // 1. Charge pool & between-charge cooldown invariant
            Assert.GreaterOrEqual(hw.MaxCharges, 2);
            Assert.AreEqual(hw.MaxCharges, hw.CurrentCharges);

            // Jump across small non-building prop (cols 10..11, rows 4..7) -> vaults cleanly, NO wall cling.
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(wIdx, new Vector2(14.5f * cell, 5.5f * cell))));
            SimTest.StepSeconds(sim, hw.CastTime + 0.45f);
            Assert.Greater(hassan.Position.X, 12.2f * cell, "Hassan W must leap cleanly over small non-building props.");
            Assert.IsFalse(hw.RecastOpen, "Vaulting a small prop must not falsely cling to a wall.");
            Assert.AreEqual(hw.MaxCharges - 1, hw.CurrentCharges);

            // Immediately casting charge #2 is blocked by the between-charge cooldown.
            Assert.IsFalse(hw.IsReadyFor(hassan), "Between-charge cooldown must gate immediate back-to-back W casts.");
            SimTest.StepSeconds(sim, hw.BetweenChargeCooldown);
            Assert.IsTrue(hw.IsReadyFor(hassan), "Second charge must unlock once between-charge cooldown finishes.");

            // 2. Standing right next to a thin building (col 9.2, row 11.5) and leaping toward it -> MUST ALWAYS stop on the building, never jump through.
            hassan.SnapPosition(new Vector2(9.2f * cell, 11.5f * cell), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(wIdx, new Vector2(16.0f * cell, 11.5f * cell))));
            SimTest.StepSeconds(sim, hw.CastTime + 0.35f);
            Assert.Less(hassan.Position.X, 10.0f * cell, "Hassan W must NEVER jump through a building even when standing right next to it.");
            Assert.IsTrue(hw.RecastOpen, "Stopping on a building must open wall perch and vector recast.");
            Assert.IsNotNull(HassanWallPerchModifier.Of(hassan));
            Assert.AreEqual(0, hw.CurrentCharges);
            Assert.IsFalse(hw.IsReadyFor(hassan));

            // Wait full charge restore time -> regains a charge and previous perch expires.
            SimTest.StepSeconds(sim, hw.EffectiveChargeRestoreTime(hassan) + 0.05f);
            Assert.GreaterOrEqual(hw.CurrentCharges, 1);
            Assert.IsTrue(hw.IsReadyFor(hassan));

            // 3. Leaping into the thick building (cols 18..27) -> clings for WallPerchDuration, Q fires WallFanDirkCount forward fan, W2 vector-rebounds off.
            hassan.SnapPosition(new Vector2(13.5f * cell, 18.0f * cell), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(wIdx, new Vector2(22.0f * cell, 18.0f * cell))));
            SimTest.StepSeconds(sim, hw.CastTime + 0.40f);
            Assert.IsTrue(hw.RecastOpen, "Contacting a building wall must open wall recast.");
            Assert.IsNotNull(HassanWallPerchModifier.Of(hassan), "Contacting a building wall must apply wall perch.");
            Assert.LessOrEqual(hw.RecastRemaining, hw.WallPerchDuration + 0.05f);

            // Visible overhead & resource-bar wall timer reports remaining perch duration while perched.
            Assert.IsTrue(hw.TryGetOverheadTimer(hassan, out string timerLabel, out float timerRem, out float timerDur, out _));
            Assert.IsFalse(string.IsNullOrEmpty(timerLabel));
            Assert.Greater(timerRem, 0f);
            Assert.AreEqual(hw.WallPerchDuration, timerDur, 1e-2f);
            Assert.IsTrue(sim.TryGetResourceBar(hassan, out var wallBar));
            Assert.AreEqual(ResourceBarStyle.TimedWindow, wallBar.Style);

            // While perched on a wall, all other hero skills (D/E/F/T/R/G) are disabled, while W2, one Q fan, items, and Master remain allowed.
            int dIdx = SimTest.AbilityIndex<HassanD>(hassan);
            int eIdx = SimTest.AbilityIndex<HassanE>(hassan);
            int fIdx = SimTest.AbilityIndex<HassanF>(hassan);
            int tIdx = SimTest.AbilityIndex<HassanT>(hassan);
            int rIdx = SimTest.AbilityIndex<HassanR>(hassan);
            Assert.IsTrue(hassan.IsAbilityDisabled(dIdx), "D must be disabled while perched on a wall.");
            Assert.IsTrue(hassan.IsAbilityDisabled(eIdx), "E must be disabled while perched on a wall.");
            Assert.IsTrue(hassan.IsAbilityDisabled(fIdx), "F must be disabled while perched on a wall.");
            Assert.IsTrue(hassan.IsAbilityDisabled(tIdx), "T must be disabled while perched on a wall.");
            Assert.IsTrue(hassan.IsAbilityDisabled(rIdx), "R must be disabled while perched on a wall.");
            Assert.IsFalse(hassan.IsAbilityDisabled(wIdx, hw.Recast), "W2 rebound must stay enabled on the wall.");
            Assert.IsFalse(hassan.IsAbilityDisabled(qIdx, hq), "First Q fan must stay enabled on the wall.");
            Assert.IsFalse(sim.Apply(hassan, Order.Cast(eIdx, hassan.Position + new Vector2(-300f, 0f))), "Other hero skills must be rejected while perched on a wall.");

            // Items remain usable while perched on a wall (e.g. placing a ward).
            Assert.IsTrue(sim.TryAddItem(hassan, ItemId.WardObserver));
            int itemSlot = hassan.FindItemSlot(ItemId.WardObserver);
            Assert.GreaterOrEqual(itemSlot, 0);
            Assert.IsTrue(sim.Apply(hassan, Order.UseItem(itemSlot, hassan.Position + new Vector2(-120f, 0f))), "Items must remain usable while perched on a wall.");

            // Casting the FIRST Q while perched on the wall fires a forward fan of WallFanDirkCount dirks, spends 1 Q charge, and locks further Q casts until leaving the wall.
            hq.RefillCharges(hassan);
            int qBeforeWallFan = hq.SlotCounter(hassan).current;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, hassan.Position + new Vector2(-500f, 0f))));
            SimTest.StepSeconds(sim, hq.CastTime + Simulation.TickDt);
            int wallDirkCount = 0;
            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                if (sim.Projectiles[i].SourceId == hassan.Id)
                {
                    wallDirkCount++;
                    Assert.IsFalse(sim.Projectiles[i].Params.StopOnTerrain, "Wall-perch WQ dirks must pass through walls.");
                    Assert.IsTrue(HassanQ.TryDecodeAerialVariant(sim.Projectiles[i].Variant, out bool isWallFan, out float hUnits, out _),
                        "Wall-perch WQ dirks must encode aerial height trajectory variant.");
                    Assert.IsTrue(isWallFan);
                    Assert.Greater(hUnits, 0f);
                }
            }
            Assert.AreEqual(hq.WallFanDirkCount, wallDirkCount, "First Q cast from a wall perch must launch a forward fan of WallFanDirkCount dirks.");
            Assert.AreEqual(qBeforeWallFan - 1, hq.SlotCounter(hassan).current, "Wall Q fan must spend 1 Q charge.");
            Assert.IsTrue(hw.WallQUsed, "WallQUsed must latch after the first Q cast from the wall.");
            Assert.IsTrue(hassan.IsAbilityDisabled(qIdx, hq), "Q must be disabled for the rest of the wall perch after the single empowered cast.");
            var mWallQ = SimTest.RoundTrip(sim);
            Assert.IsTrue(HassanW.Of(mWallQ.GetUnit(hassan.Id)).WallQUsed, "WallQUsed must round-trip in snapshots.");
            SimTest.StepSeconds(sim, hq.EffectiveCooldown(hassan) + Simulation.TickDt);
            Assert.IsFalse(sim.Apply(hassan, Order.Cast(qIdx, hassan.Position + new Vector2(-500f, 0f))), "Second Q cast from the same wall perch must be rejected.");
            Assert.IsNotNull(HassanWallPerchModifier.Of(hassan), "Throwing Q from a wall must keep Hassan perched on the wall.");

            // 3b. Q dirks, WQ wall-perch fan, and R Zabaniya arm all pass straight through solid buildings to hit enemies on the far side.
            var behindWallEnemy = SpawnDummy(sim, 1, new Vector2(13.5f * cell, 11.5f * cell), hp: 6000f);
            float behindHp0 = behindWallEnemy.Health;
            // Clear wall perch and stand on the west side of the thin building (cols 10..11, rows 10..13).
            hw.CancelActive(sim, hassan);
            hassan.SnapPosition(new Vector2(8.0f * cell, 11.5f * cell), sim.Tick);
            hq.RefillCharges(hassan);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, behindWallEnemy.Position)));
            SimTest.StepSeconds(sim, hq.CastTime + 0.35f);
            Assert.Less(behindWallEnemy.Health, behindHp0, "Standard Q dirk must pass through solid buildings and hit enemies behind them.");
            Assert.IsNotNull(HassanPoisonModifier.Of(behindWallEnemy), "Wall-piercing Q dirk must still apply Hassan poison.");

            // WQ wall-perch fan aimed straight through the building Hassan is perched on must pierce it and strike the enemy behind.
            float behindHpBeforeWallFan = behindWallEnemy.Health;
            hw.EnterWallPerchAndOpenRebound(sim, hassan, -Vector2.UnitX);
            hq.RefillCharges(hassan);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, behindWallEnemy.Position)));
            SimTest.StepSeconds(sim, hq.CastTime + 0.35f);
            Assert.Less(behindWallEnemy.Health, behindHpBeforeWallFan, "Wall-perch WQ dirk fan must pass through walls and hit enemies behind them.");
            hw.CancelActive(sim, hassan);

            // R Zabaniya stretching arm must also pass through solid buildings and mold the mirror-heart on the far side.
            var hr = HassanR.Of(hassan);
            hr.CancelActive(sim, hassan);
            hr.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, behindWallEnemy.Position)));
            SimTest.StepSeconds(sim, hr.CastTime + 0.35f);
            Assert.AreEqual(behindWallEnemy.Id, hr.MarkedTargetId, "Zabaniya R arm projectile must pass through solid buildings and mark enemies behind them.");
            hr.CancelActive(sim, hassan);
            HassanD.Of(hassan)?.CancelActive(sim, hassan);
            behindWallEnemy.Health = 0f;
            sim.Step();

            // Re-enter wall perch at the thick building to test vector W2 rebound off the wall.
            hassan.SnapPosition(new Vector2(17.2f * cell, 18.0f * cell), sim.Tick);
            hw.EnterWallPerchAndOpenRebound(sim, hassan, -Vector2.UnitX);

            // Vector recast off the wall toward -Y launches along the chosen vector, clears perch, and slashes a nearby enemy on pass-by with a Q-style poison stack.
            Vector2 perchPos = hassan.Position;
            var bystander = SpawnDummy(sim, 1, perchPos + new Vector2(-85f, -260f), hp: 4000f);
            float bystanderHpBefore = bystander.Health;
            float downAngle = -MathF.PI * 0.5f;
            Assert.IsTrue(sim.Apply(hassan, new Order(OrderKind.Cast, perchPos, wIdx, -1, downAngle, isVector: true)));
            SimTest.StepSeconds(sim, 0.45f);
            Assert.IsFalse(hw.RecastOpen);
            Assert.IsNull(HassanWallPerchModifier.Of(hassan));
            Assert.Less(hassan.Position.Y, perchPos.Y - 300f, "Vector recast must launch Hassan along the chosen vector direction.");
            Assert.Less(bystander.Health, bystanderHpBefore, "Rebounding past an enemy from a wall must slash them with Hassan's dirk.");
            var reboundPoison = HassanPoisonModifier.Of(bystander);
            Assert.IsNotNull(reboundPoison, "Wall rebound pass-by slash must apply poison like Q.");
            Assert.GreaterOrEqual(reboundPoison.Stacks, 1, "Wall rebound pass-by slash must apply a poison stack like Q.");
            Assert.Greater(reboundPoison.EffectivePoisonedHp, 0f);

            // 4. Getting stunned while perched on a wall immediately drops Hassan off the wall (height -> 0, recast closed, timer hidden).
            hw.RefillCharges(hassan);
            hassan.SnapPosition(new Vector2(13.5f * cell, 18.0f * cell), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(wIdx, new Vector2(22.0f * cell, 18.0f * cell))));
            SimTest.StepSeconds(sim, hw.CastTime + 0.40f);
            Assert.IsTrue(hw.RecastOpen);
            Assert.Greater(sim.UnitHeight(hassan), 0f);
            sim.ApplyModifier<StunModifier>(hassan, bystander, 1.0f, isDirect: true);
            sim.Step();
            Assert.IsFalse(hw.RecastOpen, "Stunning Hassan on a wall must close wall recast immediately.");
            Assert.IsNull(HassanWallPerchModifier.Of(hassan), "Stunning Hassan on a wall must drop him off the wall immediately.");
            Assert.AreEqual(0f, sim.UnitHeight(hassan), 1e-3f, "Dropped Hassan must return to ground height.");
            Assert.IsFalse(hw.TryGetOverheadTimer(hassan, out _, out _, out _, out _), "Wall timer must disappear once dropped.");

            // 5. Wall perch and recast expire cleanly after WallPerchDuration without lingering.
            SimTest.StepSeconds(sim, 1.1f);
            hw.RefillCharges(hassan);
            hassan.SnapPosition(new Vector2(13.5f * cell, 18.0f * cell), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(wIdx, new Vector2(22.0f * cell, 18.0f * cell))));
            SimTest.StepSeconds(sim, hw.CastTime + 0.40f);
            Assert.IsTrue(hw.RecastOpen);
            SimTest.StepSeconds(sim, hw.WallPerchDuration + 0.05f);
            Assert.IsFalse(hw.RecastOpen, "Wall recast must close once wall perch expires.");
            Assert.IsNull(HassanWallPerchModifier.Of(hassan), "Wall perch modifier must expire cleanly after WallPerchDuration.");
        }

        [Test]
        public void SandVortexField_GrantsInvisInsteadOfCamo_HidesKnives_ShieldsTrapsFromTrueSight_AndAppliesRunSlowAndVisionPenalty()
        {
            // Grid with a solid building wall so we can plant two HassanF knife traps (one inside cloud, one outside).
            const int gw = 40, gh = 24;
            const float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int r = 1; r < gh - 1; r++)
                for (int c = 1; c < gw - 1; c++)
                {
                    flags[r * gw + c] = MapNavGrid.NavWalkable;
                    zones[r * gw + c] = MapNavGrid.ZoneArena;
                }
            for (int r = 4; r <= 18; r++)
                for (int c = 18; c <= 21; c++)
                {
                    flags[r * gw + c] = MapNavGrid.NavSightBlocked;
                    zones[r * gw + c] = MapNavGrid.ZoneOutside;
                }

            var sim = new Simulation
            {
                Nav = MapNavGrid.Create(gw, gh, cell, 0f, 0f, gw, gh, cell, flags, zones, heights),
            };

            Vector2 cloudSpot = new Vector2(15.5f * cell, 10.0f * cell);
            var hassan = SpawnHassan(sim, 0, cloudSpot);
            var enemy = sim.Spawn(1, cloudSpot + new Vector2(-220f, 0f), 4000f, 340f, Loadouts.Okada);

            int tIdx = SimTest.AbilityIndex<HassanT>(hassan);
            int dIdx = SimTest.AbilityIndex<HassanD>(hassan);
            int qIdx = SimTest.AbilityIndex<HassanQ>(hassan);
            int fIdx = SimTest.AbilityIndex<HassanF>(hassan);
            var ht = HassanT.Of(hassan);
            var hq = HassanQ.Of(hassan);
            var hf = HassanF.Of(hassan);

            float baseMs = enemy.CurrentMoveSpeed;
            float baseTurn = enemy.CurrentTurnRate;
            float baseVision = sim.GetUnitVision(enemy).MaxRadius;

            // Place Trap A near the building wall inside the future cloud.
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(fIdx, sim.Nav.CellCenter(18, 10))));
            SimTest.StepSeconds(sim, hf.CastTime + Simulation.TickDt * 2f);
            Unit trapInside = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].IsAlive && sim.Units[i].Loadout == Loadouts.KnifeTrap) trapInside = sim.Units[i];
            Assert.IsNotNull(trapInside, "Inside trap must spawn on the building wall.");

            // Place enemy Sentry Ward right next to the trap so enemy has True Sight over the entire area.
            var sentry = sim.Spawn(1, trapInside.Position + new Vector2(-40f, 0f), 100f, 0f, Loadouts.WardSentry);
            sentry.Kind = UnitKind.Ward;
            sentry.modifiers.Add(new WardModifier { Parent = sentry, Caster = enemy, Remaining = 60f, TotalDuration = 60f, TrueSightRadius = 900f });

            // Before casting T: trap is still in its 5 s reveal window (visible) and Hassan is visible without D/wall camo.
            Assert.IsFalse(hassan.IsInvisible);
            Assert.IsFalse(hassan.IsCamouflaged);
            Assert.IsTrue(sim.IsVisibleTo(trapInside, enemy), "Freshly planted trap outside cloud is visible.");

            // 1. Cast T Sand Vortex Field centered on cloudSpot.
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(tIdx, cloudSpot)));
            SimTest.StepSeconds(sim, ht.CastTime + Simulation.TickDt * 2f);
            Assert.IsTrue(ht.CloudActive);

            // 2. Unconditional invisibility instead of camouflage while inside the cloud (even without D or walls).
            Assert.IsTrue(hassan.IsInvisible, "Hassan must receive normal invisibility while standing inside his sand cloud.");
            Assert.IsFalse(hassan.IsCamouflaged, "Hassan must NOT be camouflaged while inside his sand cloud.");
            // Normal invisibility IS counterable by enemy True Sight (sentry ward reveals Hassan).
            Assert.IsTrue(sim.IsVisibleTo(hassan, enemy), "Hassan's cloud invisibility is normal invisibility, counterable by True Sight.");
            // Remove sentry temporarily to confirm invisibility hides Hassan from enemy without True Sight.
            sentry.Health = 0f;
            sim.Step();
            Assert.IsFalse(sim.IsVisibleTo(hassan, enemy), "Enemy without True Sight must not see Hassan inside his sand cloud.");

            // Activating D camouflage while inside the cloud still yields invisibility INSTEAD of camouflage,
            // and walking outside the cloud seamlessly falls back to D camouflage.
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, cloudSpot + new Vector2(-120f, 0f))));
            SimTest.StepSeconds(sim, 0.30f);
            Assert.IsTrue(ht.IsPointInCloud(hassan.Position));
            Assert.IsTrue(hassan.IsInvisible, "Invisibility must replace active D camouflage inside the cloud.");
            Assert.IsFalse(hassan.IsCamouflaged, "Active D camouflage must be suppressed inside the cloud.");

            Vector2 outsidePos = cloudSpot + new Vector2(-ht.CloudRadius - 180f, 0f);
            hassan.SnapPosition(outsidePos, sim.Tick);
            sim.Step();
            Assert.IsFalse(hassan.IsInvisible, "Leaving the cloud must end cloud invisibility.");
            Assert.IsTrue(hassan.IsCamouflaged, "Leaving the cloud while D is still active must resume D camouflage.");
            hassan.SnapPosition(cloudSpot, sim.Tick);
            sim.Step();

            // 3. Re-add enemy Sentry Ward: traps inside the cloud MUST stay invisible even under True Sight!
            var sentry2 = sim.Spawn(1, trapInside.Position + new Vector2(-40f, 0f), 100f, 0f, Loadouts.WardSentry);
            sentry2.Kind = UnitKind.Ward;
            sentry2.modifiers.Add(new WardModifier { Parent = sentry2, Caster = enemy, Remaining = 60f, TotalDuration = 60f, TrueSightRadius = 900f });
            Assert.IsTrue(trapInside.IsInvisible, "Trap inside sand cloud must be invisible immediately.");
            Assert.IsTrue(trapInside.IgnoresTrueSight, "Trap inside sand cloud must ignore True Sight.");
            Assert.IsFalse(sim.IsVisibleTo(trapInside, enemy), "Trap inside sand cloud must be hidden from enemies even under True Sight.");

            // 4. Hassan's Q knives are hidden from enemies while inside the cloud and revealed once they exit.
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, cloudSpot + new Vector2(-1200f, 0f))));
            SimTest.StepSeconds(sim, hq.CastTime + Simulation.TickDt);
            Projectile dirk = null;
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i].SourceId == hassan.Id) { dirk = sim.Projectiles[i]; break; }
            Assert.IsNotNull(dirk);
            Assert.IsTrue(hq.IsProjectileHiddenFromEnemies(sim, hassan, dirk, dirk.Position), "Dirk inside sand cloud must be invisible to enemies.");
            Vector2 farOutside = cloudSpot + new Vector2(-ht.CloudRadius - 200f, 0f);
            Assert.IsFalse(hq.IsProjectileHiddenFromEnemies(sim, hassan, dirk, farOutside), "Dirk outside sand cloud must be visible to enemies.");

            // 5. Enemy inside cloud suffers -20% run speed ONLY (no turn/dash/time slow) and -300 vision radius.
            Assert.IsNotNull(HassanSandCloudDebuffModifier.Of(enemy));
            Assert.AreEqual(baseMs * (1f - ht.SlowPct * 0.01f), enemy.CurrentMoveSpeed, 0.5f, "Enemy inside cloud must be slowed by 20% move speed.");
            Assert.AreEqual(baseTurn, enemy.CurrentTurnRate, 1e-3f, "Sand cloud slow must affect run speed only, not turn rate.");
            Assert.AreEqual(1f, enemy.DashSpeedMultiplier, 1e-3f, "Sand cloud slow must not reduce dash speed.");
            Assert.AreEqual(1f, enemy.TimeScale, 1e-3f, "Sand cloud slow must not apply time slow.");
            Assert.AreEqual(baseVision - ht.VisionReduction, sim.GetUnitVision(enemy).MaxRadius, 0.5f, "Enemy inside cloud must lose 300 vision radius.");

            // Moving enemy outside the cloud immediately restores speed and vision.
            enemy.SnapPosition(farOutside, sim.Tick);
            sim.Step();
            Assert.IsNull(HassanSandCloudDebuffModifier.Of(enemy), "Leaving the cloud must clear the debuff immediately.");
            Assert.AreEqual(baseMs, enemy.CurrentMoveSpeed, 0.5f);
            Assert.AreEqual(baseVision, sim.GetUnitVision(enemy).MaxRadius, 0.5f);

            // 6. When the cloud expires, trap loses True-Sight immunity and becomes visible under the Sentry Ward.
            SimTest.StepSeconds(sim, ht.CloudRemaining + 0.1f);
            Assert.IsFalse(ht.CloudActive);
            Assert.IsFalse(trapInside.IgnoresTrueSight, "Trap must lose True-Sight immunity once the sand cloud ends.");
            Assert.IsTrue(sim.IsVisibleTo(trapInside, enemy), "Sentry Ward must reveal the trap once the sand cloud ends.");

            // 7. Talent: DesertTempest expands radius and duration.
            hassan.SetTalentCurrency(TalentTier.White, 2);
            float baseRad = ht.EffectiveCloudRadius(hassan);
            float baseDur = ht.EffectiveCloudDuration(hassan);
            Assert.IsTrue(sim.UnlockTalent(hassan, HassanTalents.DesertTempest));
            Assert.AreEqual(baseRad + HassanTalents.DesertTempestRadiusBonus, ht.EffectiveCloudRadius(hassan), 1e-2f);
            Assert.AreEqual(baseDur + HassanTalents.DesertTempestDurationBonus, ht.EffectiveCloudDuration(hassan), 1e-2f);
        }

        [Test]
        public void DelusionalIllusion_PossessionControlsVictim_AllowsOnlyShopPigs_HitsOnlyVictimAllies_AndRunsLocalIllusionSandbox()
        {
            var sim = new Simulation();
            var hassan = SpawnHassan(sim, 0, Vector2.Zero);
            var hassanAlly = sim.Spawn(0, new Vector2(400f, 220f), 4000f, 340f, Loadouts.Okada);
            var victim = sim.Spawn(1, new Vector2(400f, 0f), 4000f, 340f, Loadouts.Okada);
            var victimAlly = sim.Spawn(1, new Vector2(680f, 0f), 4000f, 340f, Loadouts.Okada);

            // Give victim Relic (so victim's G would otherwise be castable) + 4 items:
            // PigBrick (allowed), PigBrickPoint (allowed), FatePig (blocked), BlinkDagger (blocked).
            Assert.IsTrue(sim.GiveHeroRelic(hassan));
            Assert.IsTrue(sim.GiveHeroRelic(victim));
            Assert.IsTrue(sim.TryAddItem(victim, ItemId.PigBrick, preferMain: true));
            Assert.IsTrue(sim.TryAddItem(victim, ItemId.PigBrickPoint, preferMain: true));
            Assert.IsTrue(sim.TryAddItem(victim, ItemId.FatePig, preferMain: true));
            Assert.IsTrue(sim.TryAddItem(victim, ItemId.BlinkDagger, preferMain: true));

            // Place enemy Sentry Ward right next to Hassan to prove Phase 1 ignores True Sight.
            var sentry = sim.Spawn(1, new Vector2(60f, 0f), 100f, 0f, Loadouts.WardSentry);
            sentry.Kind = UnitKind.Ward;
            sentry.modifiers.Add(new WardModifier { Parent = sentry, Caster = victim, Remaining = 60f, TotalDuration = 60f, TrueSightRadius = 1200f });

            int gIdx = SimTest.AbilityIndex<HassanCombo>(hassan);
            var hg = HassanCombo.Of(hassan);

            // Phase 1: True Invisibility immune to Sentry True Sight + +300 MS above 550 cap.
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(gIdx, hassan.Position)));
            sim.Step();
            Assert.AreEqual(HassanComboStage.Stalking, hg.Stage);
            Assert.IsFalse(sim.IsVisibleTo(hassan, victim), "Phase 1 True Invisibility must ignore enemy Sentry True Sight.");
            Assert.Greater(hassan.CurrentMoveSpeed, Unit.DefaultMoveSpeedCap);

            // Setup victim's ClientPrediction mirroring the authoritative world before touch.
            var victimClient = new ClientPrediction();
            victimClient.SyncLocalHost(sim, victim.Id);
            Assert.IsFalse(victimClient.IsDelusionIllusionActive);

            // Touch victim -> Phase 2 Possession starts.
            hassan.SnapPosition(victim.Position + new Vector2(-36f, 0f), sim.Tick);
            sim.Step();
            Assert.AreEqual(HassanComboStage.Possessing, hg.Stage);
            Assert.AreEqual(victim.Id, hg.TargetUnitId);
            Assert.IsTrue(hassan.IsHiddenFromMap, "Hassan must vanish from the map while possessing the victim.");
            Assert.AreEqual(hassan.Id, victim.PossessedByHeroId);
            Assert.AreEqual(victim.Id, sim.GetPossessedUnit(hassan)?.Id);

            // Victim's ClientPrediction forks local delusion illusion automatically!
            victimClient.SyncLocalHost(sim, victim.Id);
            Assert.IsTrue(victimClient.IsDelusionIllusionActive, "Victim client must enter local delusion illusion on Phase 2.");
            Assert.AreEqual(0f, victimClient.DelusionCollapseProgress, 1e-4f, "Collapse decay must stay 0 before the final 1.5 s lead window.");
            var illVictim = victimClient.OwnUnit;
            Assert.IsNotNull(illVictim);
            Assert.AreEqual(-1, illVictim.PossessedByHeroId, "Inside the illusion sandbox, victim must see zero possession state.");

            // Victim's own orders on the REAL server do NOTHING, while inside the illusion sandbox they move & cast freely!
            Vector2 realVictimStart = victim.Position;
            Assert.IsFalse(sim.Apply(victim, Order.Move(new Vector2(-900f, -900f))), "Victim's real server orders must be ignored during Phase 2.");
            victimClient.StepDelusionIllusionTick(Order.Move(new Vector2(400f, -600f)));
            for (int i = 0; i < 20; i++)
                victimClient.StepDelusionIllusionTick(Order.None);
            Assert.Less(illVictim.Position.Y, realVictimStart.Y - 40f, "Victim must move seamlessly inside their local delusion illusion.");
            Assert.AreEqual(realVictimStart.Y, victim.Position.Y, 1e-2f, "Victim's hallucinated moves must never move their real server body.");

            // Hassan's orders control the victim's REAL unit:
            // 1) Victim's G combo is blocked.
            int victimGIdx = SimTest.AbilityIndex<OkadaCombo>(victim);
            Assert.IsFalse(sim.Apply(hassan, Order.Cast(victimGIdx, victimAlly.Position)), "Possessed victim's G combo must be blocked.");

            int FindItemSlot(Unit u, ItemId id)
            {
                for (int s = 0; s < ItemCatalog.MainSlotCount; s++)
                    if (u.Inventory[s].Id == id) return s;
                return -1;
            }
            int pigSlot = FindItemSlot(victim, ItemId.PigBrick);
            int pigPointSlot = FindItemSlot(victim, ItemId.PigBrickPoint);
            int fatePigSlot = FindItemSlot(victim, ItemId.FatePig);
            int blinkSlot = FindItemSlot(victim, ItemId.BlinkDagger);
            Assert.GreaterOrEqual(pigSlot, 0);
            Assert.GreaterOrEqual(pigPointSlot, 0);
            Assert.GreaterOrEqual(fatePigSlot, 0);
            Assert.GreaterOrEqual(blinkSlot, 0);

            // 2) Non-pig items (FatePig, BlinkDagger) are blocked.
            Assert.IsTrue(sim.IsItemLockedInDuel(victim, victim.Inventory[fatePigSlot]), "FatePig must be locked during possession.");
            Assert.IsTrue(sim.IsItemLockedInDuel(victim, victim.Inventory[blinkSlot]), "BlinkDagger must be locked during possession.");
            Assert.IsFalse(sim.Apply(hassan, Order.UseItem(fatePigSlot, victimAlly.Position)), "FatePig must not fire during possession.");
            Assert.IsFalse(sim.Apply(hassan, Order.UseItem(blinkSlot, victim.Position + new Vector2(200f, 0f))), "BlinkDagger must not fire during possession.");

            // 3) Shop PigBrick IS allowed, hits victim's ally (Team 1), and CANNOT target Hassan's ally (Team 0)!
            Assert.IsFalse(sim.IsItemLockedInDuel(victim, victim.Inventory[pigSlot]), "Shop PigBrick must remain usable.");
            Assert.IsFalse(sim.IsItemLockedInDuel(victim, victim.Inventory[pigPointSlot]), "Shop PigBrickPoint must remain usable.");
            Assert.IsFalse(sim.Apply(hassan, Order.UseItem(pigSlot, hassanAlly.Position, hassanAlly.Id)), "Possessed victim must NOT target Hassan's ally with PigBrick.");

            float allyHpBefore = victimAlly.Health;
            float hassanAllyHpBefore = hassanAlly.Health;
            Assert.IsTrue(sim.Apply(hassan, Order.UseItem(pigSlot, victimAlly.Position, victimAlly.Id)), "Hassan must be able to throw victim's PigBrick at victim's ally.");
            SimTest.StepSeconds(sim, 0.45f);
            Assert.Less(victimAlly.Health, allyHpBefore, "Possessed victim's PigBrick must damage victim's own ally.");
            Assert.AreEqual(hassanAllyHpBefore, hassanAlly.Health, 1e-2f, "Hassan's ally must remain completely unharmed.");

            // 4) Victim's own skills hit victim's ally (Team 1) and NEVER hit Hassan's ally (Team 0).
            victim.SnapPosition(new Vector2(400f, 0f), sim.Tick);
            hassanAlly.SnapPosition(new Vector2(400f, 160f), sim.Tick);
            victimAlly.SnapPosition(new Vector2(560f, 0f), sim.Tick);
            int victimQIdx = SimTest.AbilityIndex<OkadaQ>(victim);
            float allyHpBeforeSkill = victimAlly.Health;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(victimQIdx, victimAlly.Position)));
            SimTest.StepSeconds(sim, 0.45f);
            Assert.Less(victimAlly.Health, allyHpBeforeSkill, "Possessed victim's skills must damage victim's own ally.");

            // Aiming victim's skill straight at Hassan's ally deals ZERO damage.
            hassanAlly.SnapPosition(victim.Position + new Vector2(0f, 140f), sim.Tick);
            float hassanAllyHpBeforeSkill = hassanAlly.Health;
            victim.Abilities[victimQIdx].CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(victimQIdx, hassanAlly.Position)));
            SimTest.StepSeconds(sim, 0.45f);
            Assert.AreEqual(hassanAllyHpBeforeSkill, hassanAlly.Health, 1e-2f, "Possessed victim's skills must NEVER damage Hassan's allies.");

            // 5) Incoming hostility: possessed victim fights on Hassan's side — Hassan's team CANNOT hit them,
            //    while victim's own teammates (Hassan's enemies) CAN hit them in self-defense!
            Assert.IsTrue(sim.CanHitEnemy(victimAlly, victim, isDirect: true), "Victim's allies (Hassan's enemies) MUST be able to hit the possessed victim.");
            Assert.IsFalse(sim.CanHitEnemy(hassanAlly, victim, isDirect: true), "Hassan's allies must NOT be able to hit the possessed victim.");
            Assert.IsTrue(sim.AreAllies(victimAlly, victim), "Possessed victim must still count as an ally for their own teammates' HP bar.");

            // Verify actual incoming skill hits: Hassan's ally deals ZERO damage to possessed victim, while victim's ally damages them.
            int hassanAllyQIdx = SimTest.AbilityIndex<OkadaQ>(hassanAlly);
            int victimAllyQIdx = SimTest.AbilityIndex<OkadaQ>(victimAlly);
            hassanAlly.SnapPosition(victim.Position + new Vector2(0f, 140f), sim.Tick);
            victimAlly.SnapPosition(victim.Position + new Vector2(140f, 0f), sim.Tick);
            float victimHpBeforeHassanAlly = victim.Health;
            Assert.IsTrue(sim.Apply(hassanAlly, Order.Cast(hassanAllyQIdx, victim.Position)));
            SimTest.StepSeconds(sim, 0.35f);
            Assert.AreEqual(victimHpBeforeHassanAlly, victim.Health, 1e-2f, "Hassan's ally skills must deal ZERO damage to the possessed victim.");

            float victimHpBeforeVictimAlly = victim.Health;
            Assert.IsTrue(sim.Apply(victimAlly, Order.Cast(victimAllyQIdx, victim.Position)));
            SimTest.StepSeconds(sim, 0.35f);
            Assert.Less(victim.Health, victimHpBeforeVictimAlly, "Victim's ally skills MUST be able to damage the possessed victim in self-defense.");

            // Step into the final collapse window and verify smooth decay progression before Phase 3 shatter.
            float stepToMidDecay = Math.Max(0f, hg.StageRemaining - HassanDelusionPossessionModifier.DecayLeadSeconds * 0.5f);
            SimTest.StepSeconds(sim, stepToMidDecay);
            victimClient.SyncLocalHost(sim, victim.Id);
            Assert.IsTrue(victimClient.IsDelusionIllusionActive);
            Assert.That(victimClient.DelusionCollapseProgress, Is.InRange(0.42f, 0.58f),
                "Collapse decay must reach ~0.50 halfway through the collapse lead window before Phase 3.");

            // Step to end of Phase 2 -> Phase 3 Finale shatters victim's illusion and emerges behind victim's back!
            float victimHpBeforePhase3 = victim.Health;
            SimTest.StepSeconds(sim, hg.StageRemaining + Simulation.TickDt * 2f);
            Assert.AreEqual(HassanComboStage.Finale, hg.Stage);
            Assert.AreEqual(-1, victim.PossessedByHeroId);
            Assert.IsFalse(hassan.IsHiddenFromMap, "Hassan must materialize on the map in Phase 3.");
            Assert.IsFalse(hassan.IsComboProtected, "Hassan must NOT be invulnerable during the Phase 3 Finale cinematic.");
            Assert.IsTrue(sim.CanHitEnemy(victimAlly, hassan, isDirect: true), "Enemies must be able to damage Hassan during the Phase 3 Finale cinematic.");
            Assert.AreEqual(HassanForm.Shaytan, HassanD.CurrentForm(hassan), "Hassan must emerge in unwrapped Shaytan form for Phase 3.");
            Assert.IsNotNull(HassanComboHoldModifier.Of(victim));

            // Victim's ClientPrediction immediately shatters out of illusion back to real authoritative world!
            victimClient.SyncLocalHost(sim, victim.Id);
            Assert.IsFalse(victimClient.IsDelusionIllusionActive, "Phase 3 must immediately shatter the victim's local delusion illusion.");
            Assert.AreEqual(0f, victimClient.DelusionCollapseProgress, 1e-4f);

            // Verify Hassan emerged directly behind victim's facing vector.
            Vector2 hassanToVictim = Vector2.Normalize(victim.Position - hassan.Position);
            Assert.Greater(Vector2.Dot(hassanToVictim, hg.FinaleVictimFacing), 0.90f, "Hassan must emerge behind the victim's back.");

            // Step past PierceTime -> heart pierced for Pure damage -> Finale ends cleanly.
            SimTest.StepSeconds(sim, hg.PierceTime + 0.05f);
            Assert.IsTrue(hg.PierceDealt);
            float expectedMinPure = hg.PierceAgiMult * hassan.Agility * 0.95f;
            Assert.LessOrEqual(victim.Health, victimHpBeforePhase3 - expectedMinPure, "Phase 3 heart pierce must deal Pure damage.");

            SimTest.StepSeconds(sim, hg.FinaleDuration);
            Assert.AreEqual(HassanComboStage.None, hg.Stage);
            Assert.IsNull(HassanComboHoldModifier.Of(victim));
        }

        [Test]
        public void DelusionalIllusion_NeverGrabsComboProtectedTargets_AndCleansUpIfVictimDiesDuringPhase2()
        {
            var sim = new Simulation();
            var hassan = SpawnHassan(sim, 0, Vector2.Zero);
            var victimAlly = sim.Spawn(1, new Vector2(200f, 0f), 4000f, 340f, Loadouts.Okada);
            var protectedVictim = SpawnDummy(sim, 1, new Vector2(40f, 0f), hp: 4000f);

            Assert.IsTrue(sim.GiveHeroRelic(hassan));
            sim.ApplyModifier<ProtectionModifier>(protectedVictim, protectedVictim, 2.0f, isDirect: true);

            int gIdx = SimTest.AbilityIndex<HassanCombo>(hassan);
            var hg = HassanCombo.Of(hassan);

            Assert.IsTrue(sim.Apply(hassan, Order.Cast(gIdx, hassan.Position)));
            sim.Step();
            Assert.AreEqual(HassanComboStage.Stalking, hg.Stage, "Touch must NOT trigger Phase 2 against an invulnerable/protected enemy.");

            // Once protection expires, touching immediately starts Phase 2.
            SimTest.StepSeconds(sim, 2.05f);
            Assert.AreEqual(HassanComboStage.Possessing, hg.Stage);
            Assert.AreEqual(protectedVictim.Id, hg.TargetUnitId);

            // If a teammate kills the possessed victim mid-Phase 2 in self-defense, combo exits cleanly without deadlocking Hassan hidden.
            sim.ApplyDamage(victimAlly, protectedVictim, protectedVictim.MaxHealth * 2f, bypassInvulnerability: true, isDirect: true);
            sim.Step();
            Assert.IsFalse(protectedVictim.IsAlive);
            Assert.AreEqual(HassanComboStage.None, hg.Stage);
            Assert.IsFalse(hassan.IsHiddenFromMap, "Hassan must emerge cleanly when a possessed victim dies mid-Phase 2.");
        }

        [Test]
        public void HassanTalents_StackingPoisonSlow_AmbushWebTraps_PhantomCloakDecoy_AndRedCapstones_RoundTripCleanly()
        {
            const int gw = 32, gh = 20;
            const float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int r = 1; r < gh - 1; r++)
                for (int c = 1; c < gw - 1; c++)
                {
                    flags[r * gw + c] = MapNavGrid.NavWalkable;
                    zones[r * gw + c] = MapNavGrid.ZoneArena;
                }
            for (int r = 4; r <= 7; r++)
                for (int c = 12; c <= 16; c++)
                {
                    flags[r * gw + c] = MapNavGrid.NavSightBlocked;
                    zones[r * gw + c] = MapNavGrid.ZoneOutside;
                }

            var sim = new Simulation
            {
                Nav = MapNavGrid.Create(gw, gh, cell, 0f, 0f, gw, gh, cell, flags, zones, heights),
            };

            var hassan = SpawnHassan(sim, 0, navPos(10, 10));
            var enemyA = SpawnDummy(sim, 1, navPos(14, 10), hp: 10000f);
            var enemyB = SpawnDummy(sim, 1, navPos(16, 10), hp: 10000f);
            static Vector2 navPos(int c, int r) => new Vector2((c + 0.5f) * cell, (r + 0.5f) * cell);

            hassan.SetTalentCurrency(TalentTier.White, 8);
            hassan.SetTalentCurrency(TalentTier.Yellow, 4);
            hassan.SetTalentCurrency(TalentTier.Red, 2);

            var hd = HassanD.Of(hassan);
            var hq = HassanQ.Of(hassan);
            var hw = HassanW.Of(hassan);
            var he = HassanE.Of(hassan);
            var hf = HassanF.Of(hassan);
            var ht = HassanT.Of(hassan);
            var hr = HassanR.Of(hassan);
            int dIdx = SimTest.AbilityIndex<HassanD>(hassan);
            int qIdx = SimTest.AbilityIndex<HassanQ>(hassan);
            int eIdx = SimTest.AbilityIndex<HassanE>(hassan);
            int fIdx = SimTest.AbilityIndex<HassanF>(hassan);
            int rIdx = SimTest.AbilityIndex<HassanR>(hassan);

            // 1. Red 12 ShitCoatedKnives ("Я ОБМАЗАЛ НОЖИ ГОВНОМ"): heavy stacking slow, 50% heal-cleanse resistance, 2x DoT, +2 Q charges, 0 camo drain on Q, and Q ricochet.
            int qBaseMax = hq.MaxChargesFor(hassan);
            float baseEnemyMs = enemyA.CurrentMoveSpeed;
            enemyA.Health = 4000f;
            HassanD.ApplyPoison(sim, hassan, enemyA, 400f, stacks: 1);
            float baseDps = HassanPoisonModifier.Of(enemyA).EffectiveTickDps;
            Assert.AreEqual(baseEnemyMs, enemyA.CurrentMoveSpeed, 0.5f, "Without ShitCoatedKnives, poison stacks must not slow movement.");

            Assert.IsTrue(sim.UnlockTalent(hassan, HassanTalents.ShitCoatedKnives));
            Assert.AreEqual(qBaseMax + HassanTalents.ShitKnivesExtraQCharges, hq.MaxChargesFor(hassan));
            Assert.AreEqual(hq.MaxChargesFor(hassan), hq.SlotCounter(hassan).current, "Unlocking ShitCoatedKnives must immediately grant bonus Q charges.");
            Assert.AreEqual(baseDps * HassanTalents.ShitKnivesTickDpsMult, HassanPoisonModifier.Of(enemyA).EffectiveTickDps, 1e-2f);

            float msOneStack = enemyA.CurrentMoveSpeed;
            Assert.Less(msOneStack, baseEnemyMs, "ShitCoatedKnives must immediately slow poisoned targets.");
            HassanD.ApplyPoison(sim, hassan, enemyA, 100f, stacks: 3);
            Assert.Less(enemyA.CurrentMoveSpeed, msOneStack, "Additional poison stacks must increase movement slow.");
            HassanD.ApplyPoison(sim, hassan, enemyA, 100f, stacks: HassanTalents.ShitKnivesMaxSlowStacks + 6);
            float expectedCapMs = baseEnemyMs * (1f - HassanTalents.ShitKnivesMaxSlowPct * 0.01f);
            Assert.AreEqual(expectedCapMs, enemyA.CurrentMoveSpeed, 0.5f, "Poison slow must cap strictly at ShitKnivesMaxSlowPct.");

            // Septic wound: incoming heals cleanse poison at 50% efficiency (200 heal cleanses only 100 poison and restores 0 missing HP).
            float poisonBeforeHeal = HassanPoisonModifier.Of(enemyA).PoisonedHp;
            float hpBeforeHeal = enemyA.Health;
            sim.Heal(enemyA, 200f);
            Assert.AreEqual(hpBeforeHeal, enemyA.Health, 1e-2f, "Heal smaller than 2x septic poison must be fully consumed fighting poison.");
            Assert.AreEqual(poisonBeforeHeal - 200f * HassanTalents.ShitKnivesHealCleanseEfficiency, HassanPoisonModifier.Of(enemyA).PoisonedHp, 1e-2f);

            sim.Heal(enemyA, enemyA.MaxHealth * 4f);
            Assert.AreEqual(baseEnemyMs, enemyA.CurrentMoveSpeed, 0.5f, "Clearing poison must restore full movement speed.");
            enemyA.Health = enemyA.MaxHealth;

            // Stealth Q throw costs 0 camo gauge and ricochets to nearby enemyB.
            hassan.SnapPosition(navPos(14, 9), sim.Tick);
            hd.EnterStealth(sim, hassan);
            float lingerBeforeQ = hd.PassiveStealthLinger;
            enemyA.SnapPosition(hassan.Position + new Vector2(260f, 0f), sim.Tick);
            enemyB.SnapPosition(enemyA.Position + new Vector2(0f, 220f), sim.Tick);
            float enemyBHpBeforeRic = enemyB.Health;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemyA.Position)));
            sim.Step();
            Assert.AreEqual(lingerBeforeQ, hd.PassiveStealthLinger, 1e-3f, "ShitCoatedKnives Q casts must not drain passive camouflage gauge.");
            SimTest.StepSeconds(sim, hq.CastTime + 0.45f);
            Assert.Less(enemyB.Health, enemyBHpBeforeRic, "ShitCoatedKnives Q dirk must ricochet to a nearby secondary enemy.");

            // 2. White DesertTempest + Yellow AmbushWeb + Yellow WallShadow: +1 trap slot, stealthed trap triggers on unpoisoned enemy with 3-dirk volley & root, and 2 wall Q fans per W perch.
            int baseMaxTraps = hf.EffectiveMaxTraps(hassan);
            Assert.IsTrue(sim.UnlockTalent(hassan, HassanTalents.DesertTempest));
            Assert.AreEqual(baseMaxTraps + HassanTalents.DesertTempestExtraTraps, hf.EffectiveMaxTraps(hassan));
            Assert.IsTrue(sim.UnlockTalent(hassan, HassanTalents.AmbushWeb));
            Assert.IsTrue(sim.UnlockTalent(hassan, HassanTalents.WallShadow));

            sim.Heal(enemyA, enemyA.MaxHealth * 4f);
            enemyA.SnapPosition(navPos(26, 12), sim.Tick);
            enemyB.SnapPosition(navPos(28, 12), sim.Tick);
            hassan.SnapPosition(navPos(14, 9), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(fIdx, sim.Nav.CellCenter(14, 7))));
            SimTest.StepSeconds(sim, hf.CastTime + Simulation.TickDt * 2f);

            // Before trap stealths, unpoisoned enemy does NOT trigger it.
            enemyA.SnapPosition(navPos(14, 10), sim.Tick);
            sim.Step();
            Assert.AreEqual(1, hf.ActiveTrapCount, "Visible fresh trap must not trigger on an unpoisoned enemy.");

            // Move enemy out, let trap stealth, then walk unpoisoned enemy into range -> 3-dirk burst + root!
            enemyA.SnapPosition(navPos(26, 12), sim.Tick);
            SimTest.StepSeconds(sim, hf.EffectiveVisibleDuration(hassan) + 0.1f);
            enemyA.SnapPosition(navPos(14, 10), sim.Tick);
            sim.Step();
            Assert.AreEqual(0, hf.ActiveTrapCount, "Stealthed AmbushWeb trap must trigger on an unpoisoned enemy.");
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsTrue(enemyA.IsRooted, "AmbushWeb trap dirk hit must root the enemy.");
            Assert.IsNotNull(HassanPoisonModifier.Of(enemyA));
            var mRootIcd = SimTest.RoundTrip(sim);
            Assert.IsFalse(HassanF.Of(mRootIcd.GetUnit(hassan.Id)).TryConsumeTrapRootCooldown(enemyA.Id), "Per-target trap root ICD must round-trip in snapshots.");
            SimTest.StepSeconds(sim, HassanTalents.AmbushWebRootDuration + 0.1f);
            Assert.IsFalse(enemyA.IsRooted);

            hw.EnterWallPerchAndOpenRebound(sim, hassan, -Vector2.UnitX);
            hq.RefillCharges(hassan);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemyA.Position)));
            SimTest.StepSeconds(sim, hq.CastTime + hq.EffectiveCooldown(hassan) + Simulation.TickDt * 2f);
            Assert.IsFalse(hw.IsWallQExhausted(hassan), "WallShadow must allow a second wall-fan Q on the same wall perch.");
            var mWall2 = SimTest.RoundTrip(sim);
            Assert.AreEqual(1, HassanW.Of(mWall2.GetUnit(hassan.Id)).WallQThrowsUsed);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemyA.Position)));
            SimTest.StepSeconds(sim, hq.CastTime + Simulation.TickDt * 2f);
            Assert.IsTrue(hw.IsWallQExhausted(hassan), "Second wall-fan Q must exhaust the WallShadow wall quota.");
            hw.CancelActive(sim, hassan);

            // 3. Yellow PhantomCloak: uncloaked keeps base Magic Resistance; enemy killing D2 decoy triggers poison burst without revealing hidden Hassan.
            Assert.IsTrue(sim.UnlockTalent(hassan, HassanTalents.PhantomCloak));
            float baseMr = hassan.MagicResistance;
            Assert.Greater(baseMr, 0f);
            hassan.SnapPosition(navPos(8, 12), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, navPos(12, 12))));
            SimTest.StepSeconds(sim, hd.RecastWindow + 0.3f);
            Assert.IsTrue(hd.CloakDropped);
            Assert.AreEqual(baseMr, hassan.MagicResistance, 1e-4f, "PhantomCloak must preserve Hassan's Magic Resistance while uncloaked.");
            Assert.IsTrue(hd.RecastOpen, "PhantomCloak must extend the D2 hide-in-cloak recast window.");

            Assert.IsTrue(sim.Apply(hassan, Order.Cast(dIdx, hassan.Position)));
            sim.Step();
            Assert.IsTrue(hd.HidingInCloak);
            var decoy = sim.GetUnit(hd.CloneUnitId);
            Assert.IsNotNull(decoy);
            Assert.Greater(decoy.MaxHealth, hd.CloneHealth, "PhantomCloak must increase decoy clone health.");

            enemyB.SnapPosition(decoy.Position + new Vector2(80f, 0f), sim.Tick);
            sim.Heal(enemyB, enemyB.MaxHealth * 3f);
            float enemyBHpBefore = enemyB.Health;
            using (sim.Acting(enemyB, 0))
                sim.ApplyDamage(enemyB, decoy, decoy.MaxHealth + 50f);
            sim.Step();
            Assert.IsTrue(hd.HidingInCloak, "Decoy poison burst must never reveal Hassan while hidden inside his cloak.");
            Assert.Less(enemyB.Health, enemyBHpBefore, "Enemy destroying PhantomCloak decoy must take AoE needle burst damage.");
            Assert.GreaterOrEqual(HassanPoisonModifier.Of(enemyB)?.Stacks ?? 0, HassanTalents.PhantomCloakBurstPoisonStacks);
            hd.CancelActive(sim, hassan);

            // 4. Reset talents -> unlock Red 13 VesselOfShaytan: preserves cloaked form & passive stealth when idle,
            //    E / E2 LVL 3, E stance DR, Cursed Blood retaliating poison against close-range attackers only, extended claw reach,
            //    R CD refund on E2 hero hit, LVL 3 faster R, and faster DR crush.
            Assert.IsTrue(sim.ResetTalents(hassan));
            hassan.SetTalentCurrency(TalentTier.Red, 1);
            Assert.IsTrue(sim.UnlockTalent(hassan, HassanTalents.VesselOfShaytan));
            Assert.AreEqual(HassanForm.Cloaked, HassanD.CurrentForm(hassan), "VesselOfShaytan must keep Hassan cloaked out of combat so passive stealth remains intact.");
            Assert.AreEqual(HassanTalents.VesselTransplantCombatLevel, he.EffectiveCombatLevel(hassan));
            Assert.AreEqual(HassanTalents.VesselTransplantCombatLevel, he.Recast.EffectiveCombatLevel(hassan));
            Assert.AreEqual(HassanTalents.VesselZabaniyaCombatLevel, hr.EffectiveArmCombatLevel(hassan));
            Assert.Less(hr.EffectiveCrushWindup(hassan), hr.CrushWindup);

            hr.CooldownRemaining = 20f;
            hassan.SnapPosition(navPos(10, 12), sim.Tick);
            enemyA.SnapPosition(hassan.Position + new Vector2(180f, 0f), sim.Tick);
            enemyB.SnapPosition(hassan.Position + new Vector2(650f, 0f), sim.Tick);
            sim.Heal(enemyA, enemyA.MaxHealth * 3f);
            sim.Heal(enemyB, enemyB.MaxHealth * 3f);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(eIdx, enemyA.Position)));
            sim.Step();
            Assert.AreEqual(HassanTalents.VesselTransplantAttackRange, hd.BasicReach(hassan, enemyA), 1e-2f);
            Assert.Less(hassan.IncomingDamageMultiplier, 1f, "VesselOfShaytan must grant damage reduction during E stance.");

            // Cursed Blood: distant enemy dealing damage does NOT trigger it, while close-range attacker gets poisoned + ICD serialized.
            sim.ApplyDamage(enemyB, hassan, 80f, isDirect: true);
            Assert.IsNull(HassanPoisonModifier.Of(enemyB), "Cursed Blood must NOT trigger on far ranged attackers.");

            int stacksBeforeBlood = HassanPoisonModifier.Of(enemyA)?.Stacks ?? 0;
            sim.ApplyDamage(enemyA, hassan, 80f, isDirect: true);
            Assert.AreEqual(stacksBeforeBlood + 1, HassanPoisonModifier.Of(enemyA)?.Stacks ?? 0, "Cursed Blood must poison close-range attackers hitting Hassan in E stance.");
            Assert.Greater(he.CursedBloodCooldownRemaining, 0.30f);
            var mBlood = SimTest.RoundTrip(sim);
            Assert.AreEqual(he.CursedBloodCooldownRemaining, HassanE.Of(mBlood.GetUnit(hassan.Id)).CursedBloodCooldownRemaining, 1e-3f);

            // Second immediate hit inside ICD must not double-stack Cursed Blood.
            sim.ApplyDamage(enemyA, hassan, 80f, isDirect: true);
            Assert.AreEqual(stacksBeforeBlood + 1, HassanPoisonModifier.Of(enemyA)?.Stacks ?? 0, "Cursed Blood ICD must prevent back-to-back multi-hit spam.");

            SimTest.StepSeconds(sim, he.RecastLockout + Simulation.TickDt * 2f);
            float rCdBeforeFinisher = hr.CooldownRemaining;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(eIdx, enemyA.Position)));
            SimTest.StepSeconds(sim, he.Recast.CastTime + Simulation.TickDt * 2f);
            Assert.Less(hr.CooldownRemaining, rCdBeforeFinisher - HassanTalents.VesselFinisherZabaniyaCdRefund + 0.2f,
                "VesselOfShaytan E2 finisher hitting an enemy hero must refund Zabaniya (R) cooldown.");
            SimTest.StepSeconds(sim, he.BackhopDuration + 0.1f);

            hr.CooldownRemaining = 0f;
            enemyA.SnapPosition(hassan.Position + new Vector2(340f, 0f), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, enemyA.Position)));
            SimTest.StepSeconds(sim, hr.CastTime + 0.35f);
            Assert.AreEqual(enemyA.Id, hr.MarkedTargetId);
            SimTest.StepSeconds(sim, hr.EffectiveArmDelay(hassan) + 0.05f);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, hassan.Position)));
            sim.Step();
            Assert.IsTrue(hr.Detonating);
            Assert.Less(hassan.IncomingDamageMultiplier, 1f, "VesselOfShaytan must grant damage reduction while squeezing the heart.");
            SimTest.StepSeconds(sim, hr.EffectiveCrushWindup(hassan) + 0.05f);
            Assert.IsFalse(hr.Detonating);
        }

        [Test]
        public void AuditInvariants_RExecuteStealthAndStopCancel_ShotgunCloakPriorityAndClash_StalkStunAndTreeTrap()
        {
            int gw = 32, gh = 32;
            float cell = 64f;
            var flags = new byte[gw * gh];
            var zones = new byte[gw * gh];
            var heights = new float[gw * gh];
            for (int r = 1; r < gh - 1; r++)
            for (int c = 1; c < gw - 1; c++)
            {
                flags[r * gw + c] = MapNavGrid.NavWalkable;
                zones[r * gw + c] = MapNavGrid.ZoneArena;
            }
            // Tree at (16, 16), solid wall at col 24 rows 12..20
            flags[16 * gw + 16] = MapNavGrid.NavTree;
            zones[16 * gw + 16] = MapNavGrid.ZoneOutside;
            for (int r = 12; r <= 20; r++)
            {
                flags[r * gw + 24] = MapNavGrid.NavSightBlocked;
                zones[r * gw + 24] = MapNavGrid.ZoneOutside;
            }
            var nav = MapNavGrid.Create(gw, gh, cell, 0f, 0f, gw, gh, cell, flags, zones, heights);
            Vector2 CellPos(int c, int r) => new Vector2((c + 0.5f) * cell, (r + 0.5f) * cell);

            var sim = new Simulation { Nav = nav };
            var hassan = SpawnHassan(sim, 0, CellPos(6, 16));
            var enemy = SpawnDummy(sim, 1, CellPos(9, 16), hp: 2000f);
            var hd = HassanD.Of(hassan);
            var hq = HassanQ.Of(hassan);
            var hw = HassanW.Of(hassan);
            var he = HassanE.Of(hassan);
            var hf = HassanF.Of(hassan);
            var hr = HassanR.Of(hassan);
            var hg = HassanCombo.Of(hassan);
            int qIdx = SimTest.AbilityIndex<HassanQ>(hassan);
            int wIdx = SimTest.AbilityIndex<HassanW>(hassan);
            int eIdx = SimTest.AbilityIndex<HassanE>(hassan);
            int fIdx = SimTest.AbilityIndex<HassanF>(hassan);
            int rIdx = SimTest.AbilityIndex<HassanR>(hassan);
            int gIdx = SimTest.AbilityIndex<HassanCombo>(hassan);

            // 1. E drops cloak at feet -> after RecastWindow, Q while standing on cloak in E stance MUST still fire LVL 2 Transplant shotgun (not LVL 1 cloak fan),
            //    and firing shotgun head-on into an opposing LVL 2 projectile collapses the cone cleanly in an equal-LVL clash.
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, hd.RecastWindow + 0.15f);
            Assert.IsTrue(he.IsTransplantActive);
            Assert.IsTrue(hd.CloakDropped);
            Assert.AreEqual(2, hq.EffectiveCombatLevel(hassan));

            enemy.SnapPosition(hassan.Position + new Vector2(420f, 0f), sim.Tick);
            sim.Heal(enemy, enemy.MaxHealth * 3f);
            float enemyHpBeforeClash = enemy.Health;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, hq.CastTime + Simulation.TickDt);
            Assert.IsTrue(hd.CloakDropped, "Transplant Q must not consume the ground cloak dropped by E.");
            var pp2 = ProjectileParams.Linear(55f, level: 2, destroyOnHit: true);
            pp2.CollideWithAttacks = true;
            sim.LaunchProjectile(enemy, enemy.Abilities[0], -Vector2.UnitX, 2600f, 600f, 0.5f, pp2, origin: enemy.Position);
            SimTest.StepSeconds(sim, 0.35f);
            Assert.AreEqual(enemyHpBeforeClash, enemy.Health, 1e-2f, "Directional shotgun cone tying an opposing LVL 2 projectile must not sneak sibling blades past the clash.");

            // 2. E2 finisher escape backhop is LVL 0 (does not destroy enemy LVL 1 projectiles).
            enemy.SnapPosition(hassan.Position + new Vector2(180f, 0f), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(eIdx, enemy.Position)));
            SimTest.StepSeconds(sim, he.Recast.CastTime + Simulation.TickDt);
            Assert.IsTrue(he.IsBackhopping && hassan.Dash != null);
            Assert.AreEqual(0, hassan.Dash.Params.Level, "E2 disengage backhop must be LVL 0 so it never clashes as an attack.");
            SimTest.StepSeconds(sim, he.BackhopDuration + 0.1f);
            hd.CancelActive(sim, hassan);

            // 3. With Len Master order-cancel (HasLenOrderCancel), stopping R2 cancels crush AND shatters the heart (no free infinite global fake-out);
            //    invulnerable target blocks R2 poison wipe & heal; R2 execute grants camouflage even during Shaytan CrushPoseRemaining!
            sim.SpawnMaster(hassan, Loadouts.Len);
            hr.CooldownRemaining = 0f;
            enemy.SnapPosition(hassan.Position + new Vector2(300f, 0f), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, enemy.Position)));
            SimTest.StepSeconds(sim, hr.CastTime + 0.30f);
            Assert.AreEqual(enemy.Id, hr.MarkedTargetId);
            SimTest.StepSeconds(sim, hr.EffectiveArmDelay(hassan) + 0.05f);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, hassan.Position)));
            sim.Step();
            Assert.IsTrue(hr.Detonating);
            Assert.IsTrue(sim.Apply(hassan, Order.Stop()));
            sim.Step();
            Assert.IsFalse(hr.Detonating);
            Assert.IsFalse(hr.HasHeldHeart, "Voluntarily stopping R2 must shatter the held heart to prevent infinite global fake-outs.");

            // Invulnerability blocks R2 devour heal & preserves poison
            hr.CooldownRemaining = 0f;
            hassan.Health = hassan.MaxHealth * 0.4f;
            float woundedHp = hassan.Health;
            HassanD.ApplyPoison(sim, hassan, enemy, 250f, stacks: 2);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, enemy.Position)));
            SimTest.StepSeconds(sim, hr.CastTime + 0.30f);
            SimTest.StepSeconds(sim, hr.EffectiveArmDelay(hassan) + 0.05f);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, hassan.Position)));
            sim.ApplyModifier<ProtectionModifier>(enemy, enemy, hr.EffectiveCrushWindup(hassan) + 0.12f, isDirect: true, bypassInvulnerability: true);
            SimTest.StepSeconds(sim, hr.EffectiveCrushWindup(hassan) + 0.05f);
            Assert.AreEqual(woundedHp, hassan.Health, 1e-2f, "R2 blocked by invulnerability must not heal Hassan.");
            Assert.IsNotNull(HassanPoisonModifier.Of(enemy), "R2 blocked by invulnerability must not wipe enemy poison.");
            SimTest.StepSeconds(sim, 0.20f);

            // R2 execute grants +1 W charge and optical camouflage immediately even while CrushPoseRemaining keeps Shaytan form active
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(wIdx, hassan.Position + new Vector2(160f, 0f))));
            SimTest.StepSeconds(sim, hw.CastTime + 0.25f);
            Assert.AreEqual(hw.MaxCharges - 1, hw.CurrentCharges);
            hr.CooldownRemaining = 0f;
            enemy.SnapPosition(hassan.Position + new Vector2(300f, 0f), sim.Tick);
            enemy.Health = 80f;
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, enemy.Position)));
            SimTest.StepSeconds(sim, hr.CastTime + 0.30f);
            SimTest.StepSeconds(sim, hr.EffectiveArmDelay(hassan) + 0.05f);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(rIdx, hassan.Position)));
            SimTest.StepSeconds(sim, hr.EffectiveCrushWindup(hassan) + Simulation.TickDt * 2f);
            Assert.IsFalse(enemy.IsAlive);
            Assert.AreEqual(hw.MaxCharges, hw.CurrentCharges);
            Assert.Greater(hr.CrushPoseRemaining, 0.1f);
            Assert.IsTrue(hassan.IsCamouflaged, "R2 execute must put Hassan into optical camouflage despite post-crush Shaytan pose.");

            // 4. Tree-mounted F trap fires past its own NavTree cell (not self-occluded by NavTree),
            //    and stunned stalking G Hassan cannot reverse-possess an enemy touching him.
            var foe2 = SpawnDummy(sim, 1, CellPos(18, 16), hp: 2000f);
            HassanD.ApplyPoison(sim, hassan, foe2, 200f, stacks: 1);
            hassan.SnapPosition(CellPos(14, 16), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(fIdx, CellPos(16, 16))));
            SimTest.StepSeconds(sim, hf.CastTime + 0.45f);
            Assert.AreEqual(0, hf.ActiveTrapCount, "Tree-mounted trap must fire at a poisoned enemy across its own NavTree cell.");

            Assert.IsTrue(sim.GiveHeroRelic(hassan));
            hd.CancelActive(sim, hassan);
            hassan.SnapPosition(CellPos(6, 16), sim.Tick);
            foe2.SnapPosition(CellPos(12, 16), sim.Tick);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(gIdx, hassan.Position)));
            sim.Step();
            Assert.AreEqual(HassanComboStage.Stalking, hg.Stage);
            sim.ApplyModifier<StunModifier>(hassan, foe2, 1.5f, isDirect: true, bypassInvulnerability: true);
            foe2.SnapPosition(hassan.Position + new Vector2(20f, 0f), sim.Tick);
            SimTest.StepSeconds(sim, 0.25f);
            Assert.AreEqual(HassanComboStage.Stalking, hg.Stage, "Stunned Hassan must never trigger Phase 2 possession on touch.");
            Assert.Less(foe2.PossessedByHeroId, 0);

            // 5. 1v1 G Delusional Illusion: deals elevated SoloPierceAgiMult (> PierceAgiMult), suspends Capture Zone progress,
            //    and extends Overtime across Phase 2 (Possessing) and Phase 3 (Finale).
            var sim1v1 = new Simulation();
            var h1v1 = SpawnHassan(sim1v1, 0, new Vector2(-1200f, 0f));
            var v1v1 = SpawnDummy(sim1v1, 1, new Vector2(1200f, 0f), hp: 4000f);
            sim1v1.StartMatch(new Vector2(-2000f, 0f), new Vector2(2000f, 0f), captureZoneCenter: Vector2.Zero,
                startRoundImmediately: true, buyTime: 0f, zoneActivationDelay: 0f);
            Assert.IsTrue(sim1v1.GiveHeroRelic(h1v1));
            var hg1v1 = HassanCombo.Of(h1v1);
            int gIdx1v1 = SimTest.AbilityIndex<HassanCombo>(h1v1);
            Assert.Greater(hg1v1.SoloPierceAgiMult, hg1v1.PierceAgiMult);

            // Place victim right inside the active capture zone with 0.25 s left on the round clock!
            v1v1.SnapPosition(Vector2.Zero, sim1v1.Tick);
            h1v1.SnapPosition(new Vector2(-36f, 0f), sim1v1.Tick);
            sim1v1.Rounds.Remaining = 0.25f;
            float hpBeforeSoloG = v1v1.Health;

            Assert.IsTrue(sim1v1.Apply(h1v1, Order.Cast(gIdx1v1, h1v1.Position)));
            sim1v1.Step();
            Assert.AreEqual(HassanComboStage.Possessing, hg1v1.Stage);
            Assert.IsTrue(sim1v1.Rounds.ZoneCaptureSuspended, "Capture zone must suspend during 1v1 Delusional Illusion possession.");
            Assert.AreEqual(0f, sim1v1.Rounds.ZoneProgress0, 1e-4f);
            Assert.AreEqual(0f, sim1v1.Rounds.ZoneProgress1, 1e-4f);

            // Step past round clock expiry into Overtime and through Phase 2 -> Phase 3 heart pierce:
            // zone progress stays 0, overtime activates & stays held without timing out the round!
            SimTest.StepSeconds(sim1v1, hg1v1.PossessDuration + 0.10f);
            Assert.AreEqual(HassanComboStage.Finale, hg1v1.Stage);
            Assert.IsTrue(sim1v1.Rounds.Active, "Overtime must be extended rather than timing out mid-combo.");
            Assert.IsTrue(sim1v1.Rounds.OvertimeActive, "Expiring round timer during suspended zone must enter and hold Overtime.");
            Assert.IsTrue(sim1v1.Rounds.ZoneCaptureSuspended, "Capture zone must stay suspended through 1v1 Phase 3 Finale.");
            Assert.AreEqual(0f, sim1v1.Rounds.ZoneProgress0, 1e-4f);
            Assert.AreEqual(0f, sim1v1.Rounds.ZoneProgress1, 1e-4f);
            Assert.AreEqual(RoundState.OvertimeGraceDuration, sim1v1.Rounds.OvertimeGraceRemaining, 0.1f);

            SimTest.StepSeconds(sim1v1, hg1v1.PierceTime + 0.05f);
            Assert.IsTrue(hg1v1.PierceDealt);
            float expectedSoloPure = hg1v1.SoloPierceAgiMult * h1v1.Agility * 0.95f;
            Assert.LessOrEqual(v1v1.Health, hpBeforeSoloG - expectedSoloPure, "1v1 Phase 3 heart pierce must deal elevated SoloPierceAgiMult Pure damage.");

            SimTest.StepSeconds(sim1v1, hg1v1.FinaleDuration);
            Assert.AreEqual(HassanComboStage.None, hg1v1.Stage);
            sim1v1.Step();
            Assert.IsFalse(sim1v1.Rounds.ZoneCaptureSuspended, "Capture zone must resume once 1v1 Delusional Illusion finishes.");

            // 6. Combat levels of Hassan Q variants: base Q is LVL 0 (blocked by LVL 1 shield), W-Q wall fan & F trap dirks are LVL 1.
            hg.CancelActive(sim, hassan);
            hd.CancelActive(sim, hassan);
            he.CancelActive(sim, hassan);
            hw.CancelActive(sim, hassan);
            hassan.modifiers.Clear();
            hq.RefillCharges(hassan);
            foe2.SnapPosition(CellPos(2, 2), sim.Tick);
            hassan.SnapPosition(CellPos(6, 16), sim.Tick);
            enemy.SnapPosition(CellPos(12, 16), sim.Tick);
            Assert.AreEqual(0, hq.BaseCombatLevel);
            Assert.IsTrue(hq.HasCombatLevel);
            Assert.AreEqual(0, hq.EffectiveCombatLevel(hassan));

            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, hq.CastTime + Simulation.TickDt);
            Projectile baseQProj = null;
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i].SourceId == hassan.Id) { baseQProj = sim.Projectiles[i]; break; }
            Assert.IsNotNull(baseQProj);
            Assert.AreEqual(0, baseQProj.Params.Level, "Base Q dirk must be LVL 0.");
            Assert.IsTrue(baseQProj.Params.CollideWithAttacks, "Base LVL 0 Q dirk must still collide with attacks/shields.");

            // LVL 1 shield blocks base LVL 0 Q dirk cleanly.
            sim.ApplyDefense(enemy, enemy, 1, 1.5f, 360f, ParryKind.None);
            float hpBeforeBlockedBaseQ = enemy.Health;
            SimTest.StepSeconds(sim, 0.30f);
            Assert.AreEqual(hpBeforeBlockedBaseQ, enemy.Health, 1e-3f, "LVL 1 shield must block base LVL 0 Q dirk.");

            // W-Q wall fan is LVL 1.
            hq.RefillCharges(hassan);
            hw.EnterWallPerchAndOpenRebound(sim, hassan, -Vector2.UnitX);
            Assert.AreEqual(1, hq.EffectiveCombatLevel(hassan), "Wall-perched W-Q must report LVL 1.");
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemy.Position)));
            SimTest.StepSeconds(sim, hq.CastTime + Simulation.TickDt);
            int checkedWallDirks = 0;
            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                if (sim.Projectiles[i].SourceId == hassan.Id && HassanQ.TryDecodeAerialVariant(sim.Projectiles[i].Variant, out bool wf, out _, out _) && wf)
                {
                    Assert.AreEqual(1, sim.Projectiles[i].Params.Level, "W-Q wall fan dirks must be LVL 1.");
                    checkedWallDirks++;
                }
            }
            Assert.Greater(checkedWallDirks, 0);
            hw.CancelActive(sim, hassan);
            SimTest.StepSeconds(sim, 0.6f);

            // F trap dirks (both base and AmbushWeb) are LVL 1.
            hq.FireTrapDirk(sim, hassan, CellPos(12, 16), Vector2.UnitX);
            Projectile trapProj = null;
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i].SourceId == hassan.Id) { trapProj = sim.Projectiles[i]; break; }
            Assert.IsNotNull(trapProj);
            Assert.AreEqual(1, trapProj.Params.Level, "F trap dirks must be LVL 1.");
        }

        [Test]
        public void ThrowingDirkQ_NeverResetsOrShortensBasicAttackTimer_BaseAndUnderTransplantE()
        {
            void AssertQDoesNotAccelerateBasicAttack(bool underTransplantE)
            {
                var sim = new Simulation();
                var hassan = SpawnHassan(sim, 0, Vector2.Zero);
                var enemy = SpawnDummy(sim, 1, new Vector2(120f, 0f), hp: 20000f);

                int qIdx = SimTest.AbilityIndex<HassanQ>(hassan);
                int eIdx = SimTest.AbilityIndex<HassanE>(hassan);
                var hq = HassanQ.Of(hassan);
                var hd = HassanD.Of(hassan);

                if (underTransplantE)
                {
                    // Cast E out of unseal knockback range, then place Hassan and dummy in claw reach away from dropped cloak.
                    enemy.SnapPosition(new Vector2(1020f, 0f), sim.Tick);
                    Assert.IsTrue(sim.Apply(hassan, Order.Cast(eIdx, hassan.Position)));
                    sim.Step();
                    Assert.IsTrue(HassanE.Of(hassan).IsTransplantActive);
                    hassan.SnapPosition(new Vector2(900f, 0f), sim.Tick);
                }

                float rate = hd.BasicAttackRate(hassan);
                float hitPoint = hd.BasicHitAt(0);
                float expectedCd = (Simulation.HeroAttackInterval - hitPoint) / rate;

                Assert.IsTrue(sim.Apply(hassan, Order.AttackUnit(enemy.Id, enemy.Position)));
                long firstStartTick = hassan.LastAttackTick;
                Assert.GreaterOrEqual(firstStartTick, 0);

                // Step until the first basic attack lands and starts WardAttackCooldown.
                int safety = 0;
                while (hassan.WardAttackCooldown <= 0f && safety++ < 60)
                    sim.Step();
                Assert.Greater(hassan.WardAttackCooldown, expectedCd - Simulation.TickDt * 2f,
                    $"First basic attack must start full WardAttackCooldown (underE={underTransplantE}).");

                float cdBeforeQ = hassan.WardAttackCooldown;
                long tickBeforeQ = sim.Tick;

                // Cast Q immediately after the basic attack lands, then spam AttackUnit right after Q finishes.
                Assert.IsTrue(sim.Apply(hassan, Order.Cast(qIdx, enemy.Position)));
                SimTest.StepSeconds(sim, hq.CastTime + Simulation.TickDt);
                float elapsed = (sim.Tick - tickBeforeQ) * Simulation.TickDt;
                Assert.AreEqual(Math.Max(0f, cdBeforeQ - elapsed), hassan.WardAttackCooldown, Simulation.TickDt * 1.5f,
                    $"Casting Q must never reset or shorten WardAttackCooldown (underE={underTransplantE}).");

                Assert.IsTrue(sim.Apply(hassan, Order.AttackUnit(enemy.Id, enemy.Position)));
                Assert.AreEqual(firstStartTick, hassan.LastAttackTick,
                    $"AttackUnit immediately after Q must not start a second swing while WardAttackCooldown remains (underE={underTransplantE}).");

                // Keep stepping until the second basic attack actually starts and confirm full HeroAttackInterval / rate elapsed.
                safety = 0;
                while (hassan.LastAttackTick == firstStartTick && safety++ < 180)
                    sim.Step();
                Assert.Greater(hassan.LastAttackTick, firstStartTick);
                float betweenStarts = (hassan.LastAttackTick - firstStartTick) * Simulation.TickDt;
                Assert.GreaterOrEqual(betweenStarts, Simulation.HeroAttackInterval / rate - Simulation.TickDt * 2f,
                    $"Weaving Q between basic attacks must never accelerate attack interval (underE={underTransplantE}).");
            }

            AssertQDoesNotAccelerateBasicAttack(underTransplantE: false);
            AssertQDoesNotAccelerateBasicAttack(underTransplantE: true);
        }

        [Test]
        public void DelusionalIllusion_GrantsPostComboInvulnerability_AndBlocksGroundObjectsDuringFinaleAndRecovery()
        {
            var sim = new Simulation();
            var hassan = SpawnHassan(sim, 0, Vector2.Zero);
            var victim = SpawnDummy(sim, 1, new Vector2(400f, 0f), hp: 20000f);

            Assert.IsTrue(sim.GiveHeroRelic(hassan));
            Assert.IsTrue(sim.TryAddItem(hassan, ItemId.Strashilka, preferMain: true));
            Assert.IsTrue(sim.TryAddItem(hassan, ItemId.Squash, preferMain: true));

            int FindSlot(Unit u, ItemId id)
            {
                for (int s = 0; s < ItemCatalog.MainSlotCount; s++)
                    if (u.Inventory[s].Id == id) return s;
                return -1;
            }

            // Plant Hassan's Strashilka & Squash at a trap killbox away from the victim first.
            Vector2 trapPos = new Vector2(-120f, 0f);
            Simulation.Face(hassan, new Vector2(-1f, 0f), instant: true);
            int strashSlot = FindSlot(hassan, ItemId.Strashilka);
            int squashSlot = FindSlot(hassan, ItemId.Squash);
            Assert.IsTrue(sim.Apply(hassan, Order.UseItem(strashSlot, trapPos)));
            SimTest.StepSeconds(sim, 0.25f);
            Assert.IsTrue(sim.Apply(hassan, Order.UseItem(squashSlot, trapPos)));
            SimTest.StepSeconds(sim, 0.25f);

            Unit mineUnit = null;
            Unit squashUnit = null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                if (sim.Units[i].Loadout == Loadouts.StrashilkaMine && sim.Units[i].IsAlive) mineUnit = sim.Units[i];
                if (sim.Units[i].Loadout == Loadouts.Squash && sim.Units[i].IsAlive) squashUnit = sim.Units[i];
            }
            Assert.IsNotNull(mineUnit);
            Assert.IsNotNull(squashUnit);
            var mine = StrashilkaMineAbility.Of(mineUnit);
            var squash = SquashAbility.Of(squashUnit);
            Assert.AreEqual(StrashilkaMineStage.Armed, mine.Stage);
            Assert.AreEqual(SquashStage.Armed, squash.Stage);

            // Start Hassan G -> touch victim -> move victim straight onto the Strashilka + Squash killbox during Phase 2.
            int gIdx = SimTest.AbilityIndex<HassanCombo>(hassan);
            var hg = HassanCombo.Of(hassan);
            Assert.IsTrue(sim.Apply(hassan, Order.Cast(gIdx, hassan.Position)));
            sim.Step();
            hassan.SnapPosition(victim.Position + new Vector2(-36f, 0f), sim.Tick);
            sim.Step();
            Assert.AreEqual(HassanComboStage.Possessing, hg.Stage);
            Assert.IsTrue(victim.IgnoresGroundObjectTriggers, "Possessed victim must not activate ground traps during Phase 2.");

            victim.SnapPosition(trapPos, sim.Tick);
            SimTest.StepSeconds(sim, hg.PossessDuration + Simulation.TickDt * 2f);
            Assert.AreEqual(HassanComboStage.Finale, hg.Stage);
            Assert.IsTrue(victim.IgnoresGroundObjectTriggers, "Victim must not activate ground objects during Phase 3 Finale.");

            // Throughout the entire Phase 3 Finale cutscene standing directly on Strashilka & Squash, neither activates.
            SimTest.StepSeconds(sim, hg.FinaleDuration * 0.6f);
            Assert.AreEqual(StrashilkaMineStage.Armed, mine.Stage, "Strashilka must NOT trigger during Hassan G Finale cutscene.");
            Assert.AreEqual(SquashStage.Armed, squash.Stage, "Squash must NOT trigger during Hassan G Finale cutscene.");

            // Finish Phase 3 Finale -> victim gets post-combo invulnerability + ground-object trigger immunity (no post-stun).
            SimTest.StepSeconds(sim, hg.StageRemaining + Simulation.TickDt * 2f);
            Assert.AreEqual(HassanComboStage.None, hg.Stage);
            Assert.IsFalse(victim.IsStunned, "Victim must not be stunned after Hassan G so post-combo invulnerability is actionable.");
            var rec = HassanComboRecoveryModifier.Of(victim);
            Assert.IsNotNull(rec, "Surviving victim must receive HassanComboRecoveryModifier after Finale.");
            Assert.IsTrue(victim.IsProtected, "Victim must be invulnerable immediately after Hassan G Finale.");
            Assert.IsTrue(victim.IgnoresGroundObjectTriggers, "Victim must ignore ground objects during post-combo recovery.");

            // Snapshot round-trip of HassanComboRecoveryModifier.
            var mirror = SimTest.RoundTrip(sim);
            var mVictim = mirror.GetUnit(victim.Id);
            var mRec = HassanComboRecoveryModifier.Of(mVictim);
            Assert.IsNotNull(mRec);
            Assert.AreEqual(rec.InvulnRemaining, mRec.InvulnRemaining, 1e-3f);
            Assert.AreEqual(rec.TrapImmunityRemaining, mRec.TrapImmunityRemaining, 1e-3f);
            Assert.IsTrue(mVictim.IsProtected);
            Assert.IsTrue(mVictim.IgnoresGroundObjectTriggers);

            // During the invulnerability window, incoming enemy damage & stun are blocked.
            float hpDuringInvuln = victim.Health;
            using (sim.Acting(hassan, 0))
            {
                sim.ApplyDamage(hassan, victim, 500f, isDirect: true);
                sim.ApplyModifier<StunModifier>(victim, hassan, 1.0f, isDirect: true);
            }
            Assert.AreEqual(hpDuringInvuln, victim.Health, 1e-3f, "Post-combo invulnerability must block incoming enemy damage.");
            Assert.IsFalse(victim.IsStunned, "Post-combo invulnerability must block incoming enemy stuns.");

            // After PostInvulnDuration expires, victim loses invulnerability but STILL ignores ground objects until PostGroundTrapImmunityDuration ends.
            SimTest.StepSeconds(sim, hg.PostInvulnDuration + 0.15f);
            Assert.IsFalse(victim.IsProtected, "Post-combo invulnerability must end after PostInvulnDuration.");
            Assert.IsTrue(victim.IgnoresGroundObjectTriggers, "Ground-object trigger immunity must persist past invulnerability.");
            Assert.AreEqual(StrashilkaMineStage.Armed, mine.Stage, "Strashilka must NOT trigger while post-combo trap immunity is active.");
            Assert.AreEqual(SquashStage.Armed, squash.Stage, "Squash must NOT trigger while post-combo trap immunity is active.");

            // Step to just before trap immunity expires -> still unarmed; step past expiry -> Strashilka & Squash finally trigger!
            float remainImmunity = rec.TrapImmunityRemaining;
            SimTest.StepSeconds(sim, Math.Max(0f, remainImmunity - 0.15f));
            Assert.IsTrue(victim.IgnoresGroundObjectTriggers);
            Assert.AreEqual(StrashilkaMineStage.Armed, mine.Stage);
            Assert.AreEqual(SquashStage.Armed, squash.Stage);

            SimTest.StepSeconds(sim, 0.45f);
            Assert.IsFalse(victim.IgnoresGroundObjectTriggers, "Ground-object trigger immunity must expire after PostGroundTrapImmunityDuration.");
            Assert.AreEqual(StrashilkaMineStage.Opening, mine.Stage, "Strashilka must trigger normally once post-combo trap immunity expires.");
            Assert.AreNotEqual(SquashStage.Armed, squash.Stage, "Squash must trigger normally once post-combo trap immunity expires.");
        }
    }
}

using System.IO;
using System.Linq;
using System.Numerics;
using Fbt.Core;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class VespaHwandoTests
    {
        Simulation sim;

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        [SetUp]
        public void SetUp() => sim = new Simulation();

        Unit SpawnVespa(int team, float x, float y)
        {
            var u = sim.Spawn(team, new Vector2(x, y), 2500f, 320f, Loadouts.Vespa);
            u.BaseAgility = 70f;
            u.MagicResistance = 0f;
            return u;
        }

        Unit SpawnDummy(int team, float x, float y, float hp = 5000f)
        {
            var u = sim.Spawn(team, new Vector2(x, y), hp, 300f, Loadouts.Proto);
            u.MagicResistance = 0f;
            return u;
        }

        void Unlock(Unit hero, int nodeIndex)
        {
            Assert.IsTrue(TalentCatalog.TryGetNode(hero.Loadout, nodeIndex, out var node));
            sim.AddTalentCurrency(hero, node.Tier, node.Cost);
            Assert.IsTrue(sim.UnlockTalent(hero, nodeIndex));
        }

        void Run(double seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        void RunCeil(double seconds)
        {
            int ticks = (int)System.Math.Ceiling(seconds * Simulation.TickRate);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static byte[] Snapshot(Simulation s)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            s.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation s, byte[] bytes)
        {
            using var ms = new MemoryStream(bytes);
            using var r = new BinaryReader(ms);
            s.ReadState(r);
        }

        [Test]
        public void Instinct_GrantsLvl1ShieldDuringR1Cast_UpgradedToLvl2ByHwandoShin()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnDummy(1, 500f, 0f);
            var r = VespaT.Of(v);

            // Baseline R1 has no cast shield.
            Assert.AreEqual(0, r.EffectiveCastDefenseLevel(v));
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, new Vector2(0f, 500f))));
            Assert.IsNull(v.Modifiers.OfType<DefenseModifier>().FirstOrDefault());
            RunCeil(0.35);
            r.ClearHarpoon(sim);

            // Instinct grants 360-deg LVL 1 shield during R1 castpoint and removes it on execute.
            r.CooldownRemaining = 0f;
            Unlock(v, VespaTalents.Instinct);
            Assert.AreEqual(1, r.EffectiveCastDefenseLevel(v));
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, new Vector2(0f, 500f))));
            var shield = v.Modifiers.OfType<DefenseModifier>().FirstOrDefault();
            Assert.IsNotNull(shield);
            Assert.AreEqual(1, shield.Level);
            Assert.AreEqual(360f, shield.Angle, 1e-4f);
            RunCeil(0.32);
            Assert.IsNull(v.Modifiers.OfType<DefenseModifier>().FirstOrDefault(), "R1 shield clears when cast finishes");
            r.ClearHarpoon(sim);

            // Baseline Shin (without Hwando) does NOT upgrade R1 shield.
            r.CooldownRemaining = 0f;
            sim.ApplyDamage(v, enemy, 1600f);
            Assert.AreEqual(VespaShinPhase.ShinActive, VespaD.Of(v).ShinPhase);
            Assert.AreEqual(1, r.EffectiveCastDefenseLevel(v));

            // Unlocking Hwando immediately upgrades Shin shield bonus -> R1 shield becomes LVL 2!
            Unlock(v, VespaTalents.Hwando);
            Assert.AreEqual(2, r.EffectiveCastDefenseLevel(v));
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, new Vector2(0f, 500f))));
            shield = v.Modifiers.OfType<DefenseModifier>().FirstOrDefault();
            Assert.IsNotNull(shield);
            Assert.AreEqual(2, shield.Level);

            // Stun interrupting R1 cast (on a subsequent tick after Shin activation) removes the shield immediately.
            sim.Step();
            sim.ApplyModifier<StunModifier>(v, enemy, 0.2f);
            sim.Step();
            Assert.IsNull(v.Casting);
            Assert.IsNull(v.Modifiers.OfType<DefenseModifier>().FirstOrDefault());
        }

        [Test]
        public void Hwando_ShinLifesteal20Percent_AndShieldLevelBonusOnlyWithHwando()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnDummy(1, 300f, 0f);
            var d = VespaD.Of(v);
            var w = VespaW.Of(v);
            var e2 = (VespaEStinger)v.Abilities[4];

            // Without Hwando: Shin does not heal and does not boost shield LVL.
            sim.ApplyDamage(enemy, v, 1500f);
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase);
            Assert.AreEqual(1, w.EffectiveDefenseLevel(v));
            Assert.AreEqual(1, e2.EffectiveDefenseLevel(v));
            float hpBefore = v.Health;
            sim.ApplyDamage(v, enemy, 500f);
            Assert.AreEqual(hpBefore, v.Health, 1e-3f, "No Shin lifesteal without Hwando");

            // With Hwando: Shin boosts shields (+1 LVL) and heals 20% of damage dealt while Shin is active!
            Unlock(v, VespaTalents.Hwando);
            Assert.AreEqual(2, w.EffectiveDefenseLevel(v));
            Assert.AreEqual(2, e2.EffectiveDefenseLevel(v));
            sim.ApplyDamage(v, enemy, 500f);
            Assert.AreEqual(hpBefore + 100f, v.Health, 1e-2f, "Hwando Shin heals 20% of dealt damage");

            // After Shin depletes into DualMang, lifesteal stops.
            sim.Heal(v, 2000f);
            sim.ApplyDamage(enemy, v, 1700f);
            Assert.AreEqual(VespaShinPhase.DualMang, d.ShinPhase);
            float hpDual = v.Health;
            sim.ApplyDamage(v, enemy, 500f);
            Assert.AreEqual(hpDual, v.Health, 1e-3f, "No lifesteal outside ShinActive");
        }

        [Test]
        public void Hwando_LethalDamage_KillsVespaNormallyWithoutOneHpSurvival()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnDummy(1, 300f, 0f);
            Unlock(v, VespaTalents.Hwando);

            sim.ApplyDamage(enemy, v, 5000f);
            Assert.IsFalse(v.IsAlive, "Lethal damage must kill Vespa normally even with Hwando unlocked");
            Assert.AreEqual(0f, v.Health, 1e-4f);
            Assert.IsFalse(v.IsProtected);
            Assert.IsNull(ProtectionModifier.Of(v));
        }

        [Test]
        public void Hwando_W_ConsumesAllCharges_SlashesWithStun_FollowsUpTo500_StopsOnBreakaway()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var target = SpawnDummy(1, 400f, 0f);
            var w = VespaW.Of(v);
            Unlock(v, VespaTalents.Hwando);
            Unlock(v, VespaTalents.HigherSpeedMovement); // 4 charges

            Assert.AreEqual(4, w.Charges);
            Assert.IsTrue(sim.Apply(v, Order.Cast(2, new Vector2(300f, 0f))));
            Assert.AreEqual(0, w.Charges, "Hwando W must spend all current charges on cast");

            RunCeil(0.31); // dash completes -> enters 4-hit sword flurry
            Assert.IsTrue(w.FlurryActive);
            Assert.AreEqual(4, w.FlurryRemainingHits);

            // Vespa cannot self-cancel flurry via Move or Stop.
            Assert.IsFalse(sim.Apply(v, Order.Move(new Vector2(-500f, 0f))));
            sim.Apply(v, Order.Stop());
            Assert.IsTrue(w.FlurryActive);

            // Mid-flurry snapshot round-trip preserves flurry state cleanly.
            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(4, VespaW.Of(mirror.GetUnit(v.Id)).FlurryRemainingHits);

            // First slash lands -> deals 2.0*AGI, applies Tremor, stuns target!
            RunCeil(0.08);
            Assert.AreEqual(3, w.FlurryRemainingHits);
            Assert.IsTrue(target.IsStunned, "Each Hwando W slash must stun the target");
            Assert.AreEqual(1, TremorModifier.Of(target)?.Stacks);

            // Target moves 350u away (<= 500u) -> Vespa follows and keeps slashing!
            target.Position = new Vector2(v.Position.X + 350f, 0f);
            RunCeil(0.55);
            Assert.IsFalse(w.FlurryActive, "All 4 slashes should complete");
            float expectedTotal = 4f * v.Agility * w.DamageMultiplier;
            Assert.AreEqual(target.MaxHealth - expectedTotal, target.Health, 1e-2f, "4 charges -> 4 sword slashes");
            Assert.AreEqual(4, TremorModifier.Of(target)?.Stacks);
            Assert.LessOrEqual(Vector2.Distance(v.Position, target.Position), 200f, "Vespa must follow moving target within 500u");

            // Breakaway test: if target jumps > 500u away mid-flurry, flurry stops cleanly.
            sim.RestoreTrainingUnits();
            target.Position = new Vector2(350f, 0f);
            Assert.IsTrue(sim.Apply(v, Order.Cast(2, new Vector2(250f, 0f))));
            RunCeil(0.32);
            Assert.IsTrue(w.FlurryActive);
            target.Position = new Vector2(v.Position.X + 620f, 0f);
            sim.Step();
            Assert.IsFalse(w.FlurryActive, "Target breaking away > 500u must stop W flurry");
        }

        [Test]
        public void Hwando_E_DoesNotResetOnSkills_HitsBothMeleeSlashAndLvl1Wave_AppliesTremor_AndOpensE2Immediately()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var meleeOnlyTarget = SpawnDummy(1, -60f, 345f); // inside 360u / 220-deg melee arc (dist 350u, 100 deg), outside wave corridor (dist > 344u)
            var closeTarget = SpawnDummy(1, 220f, 0f);       // inside BOTH 360u melee arc AND wave -> hit by BOTH!
            var farTarget = SpawnDummy(1, 650f, 0f);         // outside 360u melee arc -> hit by wave only!
            var e = VespaE.Of(v);
            var e2 = (VespaEStinger)v.Abilities[4];
            Unlock(v, VespaTalents.Hwando);

            Assert.AreEqual(1, e.EffectiveCombatLevel(v));
            Assert.AreEqual(0.45f, e.CastTimeFor(v), 1e-4f);
            Assert.AreEqual(14f, e.EffectiveCooldown(v), 1e-4f);
            Assert.AreEqual(3.8f, e.HwandoDamageMultiplier, 1e-4f);
            Assert.AreEqual(320f, e.HwandoWaveRadius, 1e-4f);
            Assert.AreEqual(2850f, e.HwandoWaveSpeed, 1e-4f);

            var meleeOnlyStart = meleeOnlyTarget.Position;
            var closeStart = closeTarget.Position;
            var farStart = farTarget.Position;

            // Cast E -> 0.45s cast -> melee cleave hits meleeOnlyTarget & closeTarget (0.3s stun + slight knockback) AND launches piercing slash wave projectile + opens E2!
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, farTarget.Position)));
            Assert.AreSame(e, v.Casting);
            Run(0.30);
            Assert.AreSame(e, v.Casting, "Hwando E has 0.45s slow castpoint");
            RunCeil(0.16);

            Assert.AreEqual(14f, e.CooldownRemaining, 0.1f);
            Assert.AreEqual(e.HarpoonMaxStacks, e.HarpoonStacks, "Hwando E immediately opens E2 recast");
            Assert.AreSame(e2, sim.ActiveForm(v, 3));
            Assert.AreEqual(1, sim.Projectiles.Count, "Hwando E launches slash wave projectile");
            Assert.AreEqual(1, sim.Projectiles[0].Params.Level);
            Assert.AreEqual(320f, sim.Projectiles[0].Params.Radius, 1e-4f);
            Assert.AreEqual(farTarget.MaxHealth, farTarget.Health, 1e-2f, "Far enemy is outside melee cleave arc");
            Assert.IsFalse(v.IsStunned, "Caster must NOT be stunned by own Hwando E melee cleave");
            Assert.IsTrue(meleeOnlyTarget.IsStunned, "Hwando E melee cleave must stun hit enemies for 0.3s");
            float stunRem = 0f;
            for (int i = 0; i < meleeOnlyTarget.Modifiers.Count; i++)
                if (meleeOnlyTarget.Modifiers[i] is StunModifier sm && sm.Remaining > stunRem) stunRem = sm.Remaining;
            Assert.AreEqual(0.3f, stunRem, 0.04f);
            Assert.IsTrue(closeTarget.IsStunned, "Close enemy must be stunned by Hwando E melee cleave");
            Assert.IsFalse(farTarget.IsStunned, "Far enemy not yet hit");

            // Wave travels through closeTarget and farTarget -> closeTarget takes BOTH melee + wave (5.15*AGI, 4 Tremor),
            // meleeOnlyTarget takes melee only (1.35*AGI, 1 Tremor) + knockback, farTarget takes wave only (3.8*AGI, 3 Tremor) with NO stun and NO knockback!
            Run(0.35);
            Assert.AreEqual(meleeOnlyTarget.MaxHealth - v.Agility * e.DamageMultiplier, meleeOnlyTarget.Health, 1e-2f,
                "Side-close enemy takes direct Hwando E melee cleave only");
            Assert.AreEqual(1, TremorModifier.Of(meleeOnlyTarget)?.Stacks);
            Assert.Greater(Vector2.Distance(meleeOnlyStart, meleeOnlyTarget.Position), 120f,
                "Hwando E melee cleave must knock hit enemies back slightly");
            Assert.AreEqual(closeTarget.MaxHealth - v.Agility * (e.DamageMultiplier + 3.8f), closeTarget.Health, 1e-2f,
                "Close front enemy must be hit by BOTH melee slash AND separate wave projectile");
            Assert.AreEqual(4, TremorModifier.Of(closeTarget)?.Stacks);
            Assert.Greater(Vector2.Distance(closeStart, closeTarget.Position), 120f,
                "Close enemy must be knocked back by Hwando E melee cleave");
            Assert.AreEqual(farTarget.MaxHealth - v.Agility * 3.8f, farTarget.Health, 1e-2f,
                "Far enemy takes wave projectile damage");
            Assert.AreEqual(3, TremorModifier.Of(farTarget)?.Stacks);
            Assert.IsFalse(farTarget.IsStunned, "Wave projectile itself must NOT stun");
            Assert.Less(Vector2.Distance(farStart, farTarget.Position), 1e-2f, "Wave projectile itself must NOT knock back");

            // Casting Q/W/R must NOT reset Hwando E cooldown!
            float cdBefore = e.CooldownRemaining;
            Assert.Greater(cdBefore, 12f);
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(0f, 300f))));
            RunCeil(0.15);
            Assert.Greater(e.CooldownRemaining, 11f, "Q must NOT reset Hwando E cooldown");
        }

        [Test]
        public void Hwando_E2_IgnoresStunsDuringCastAndDash_AppliesRemainingStunAfterDash_CannotCastWhileStunned()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnDummy(1, 450f, 0f);
            var e = VespaE.Of(v);
            var e2 = (VespaEStinger)v.Abilities[4];
            Unlock(v, VespaTalents.Hwando);

            // Open E2 via Hwando E (aimed away so enemy stays clean).
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, new Vector2(0f, -500f))));
            RunCeil(0.50);
            Assert.AreSame(e2, sim.ActiveForm(v, 3));

            // 1. Cannot press E2 if already stunned before cast starts.
            sim.ApplyModifier<StunModifier>(v, enemy, 0.3f);
            Assert.IsFalse(sim.Apply(v, Order.Cast(3, enemy.Position)), "Cannot start E2 while already stunned");
            RunCeil(0.32);
            Assert.IsFalse(v.IsStunned);

            // 2. Long stun (1.5s) landing 0.1s into E2's 0.5s cast:
            //    - E2 cast continues uninterrupted and launches the E2 dash!
            //    - E2 dash completes and hits enemy!
            //    - Remaining stun (~0.8s) holds Vespa AFTER the dash ends!
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, enemy.Position)));
            Assert.AreSame(e2, v.Casting);
            Run(0.10);
            sim.ApplyModifier<StunModifier>(v, enemy, 1.5f);
            Assert.IsTrue(v.IsStunned, "Stun modifier is NOT cleansed, only ignored during E2");

            RunCeil(0.42);
            Assert.IsNotNull(v.Dash, "E2 dash must launch despite active stun");

            RunCeil(0.25);
            Assert.IsNull(v.Dash, "E2 dash must complete");
            Assert.Less(enemy.Health, enemy.MaxHealth, "E2 dash must still hit the enemy while ignoring stun");
            Assert.IsTrue(v.IsStunned, "Remaining stun longer than cast+dash must still stun Vespa after E2 dash finishes");
            Assert.IsFalse(sim.Apply(v, Order.Move(new Vector2(-200f, 0f))), "Vespa cannot move while remaining stun holds after E2 dash");

            // Once remaining stun expires, Vespa is free again.
            Run(0.95);
            Assert.IsFalse(v.IsStunned);
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(-200f, 0f))));
        }

        [Test]
        public void Hwando_E2_CastStartReactionStunDoesNotAbortCast_AndSnapshotRoundTripsCleanly()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var e2 = (VespaEStinger)v.Abilities[4];
            Unlock(v, VespaTalents.Hwando);

            // Open E2 via Hwando E aimed away, letting the 0.08s forward-step settle cleanly.
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, new Vector2(-500f, 0f))));
            RunCeil(0.56);
            v.Position = Vector2.Zero;
            Assert.AreSame(e2, sim.ActiveForm(v, 3));

            // Ikki prepares IkkiT within reaction radius; BaseAgility=50 keeps damage (300) below 1000 Shin cleanse threshold.
            var ikki = sim.Spawn(1, new Vector2(180f, 0f), 3000f, 320f, Loadouts.Ikki);
            ikki.BaseAgility = 50f;
            ikki.MagicResistance = 0f;
            Simulation.Face(ikki, new Vector2(-1f, 0f), instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, v.Position)));
            Assert.AreEqual(HeavySlashStage.Preparing, IkkiT.Of(ikki).Stage);

            // Starting E2 triggers IkkiT.React -> stuns Vespa inside StartCast, which must NOT cancel IgnoresStunDuringCast E2.
            Assert.IsTrue(sim.Apply(v, Order.Cast(3, ikki.Position)));
            Assert.IsTrue(v.IsStunned, "IkkiT reaction must stun Vespa on cast start");
            Assert.AreSame(e2, v.Casting, "Cast-start reaction stun must NOT abort Hwando E2");
            Assert.IsNotNull(v.Modifiers.OfType<DefenseModifier>().FirstOrDefault(), "E2 cast shield must still apply");

            // Snapshot round-trip preserves Hwando + mid-cast stunned E2 state cleanly.
            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            var mv = mirror.GetUnit(v.Id);
            Assert.IsTrue(VespaTalents.HasHwando(mv));
            Assert.IsInstanceOf<VespaEStinger>(mv.Casting);
            Assert.IsTrue(mv.IsStunned);

            // E2 completes cast and spear-dashes through Ikki, then remaining stun holds Vespa after dash.
            RunCeil(0.52);
            Assert.IsNotNull(v.Dash, "Hwando E2 must launch dash despite cast-start stun");
            RunCeil(0.25);
            Assert.IsNull(v.Dash);
            Assert.Less(ikki.Health, ikki.MaxHealth, "Hwando E2 must hit Ikki after surviving cast-start reaction stun");
            Assert.IsTrue(v.IsStunned, "Remaining IkkiT stun holds Vespa after E2 dash finishes");
        }

        [Test]
        public void Harpoon_DownedOrRecalledMaster_ReturnsToHandImmediatelyInsteadOfBrickingImpale()
        {
            // 1. Downing an Active Master directly with R1 throw returns harpoon to hand instead of impaling a downed Master.
            var v = SpawnVespa(0, 0f, 0f);
            var enemyHero = SpawnDummy(1, 2000f, 0f);
            var master = sim.SpawnMaster(enemyHero, Loadouts.Kiritsugu);
            var r = VespaT.Of(v);
            Assert.IsTrue(MasterCore.Activate(sim, master, 10f, new Vector2(400f, 0f)));
            master.Health = 100f;

            Assert.IsTrue(sim.Apply(v, Order.Cast(6, master.Position)));
            RunCeil(0.45);
            Assert.AreEqual(MasterState.Downed, master.MasterState);
            Assert.IsFalse(master.IsTargetable);
            Assert.AreEqual(VespaHarpoonState.InHand, r.State, "Lethal R1 hit downing an Active Master must return harpoon to hand");
            Assert.AreEqual(-1, r.ImpaledTargetId);

            // 2. Recalling an already-impaled Active Master returns harpoon to hand cleanly.
            sim = new Simulation();
            v = SpawnVespa(0, 0f, 0f);
            enemyHero = SpawnDummy(1, 2000f, 0f);
            master = sim.SpawnMaster(enemyHero, Loadouts.Kiritsugu);
            r = VespaT.Of(v);
            Assert.IsTrue(MasterCore.Activate(sim, master, 10f, new Vector2(400f, 0f)));

            Assert.IsTrue(sim.Apply(v, Order.Cast(6, master.Position)));
            RunCeil(0.45);
            Assert.AreEqual(MasterState.Active, master.MasterState);
            Assert.AreEqual(VespaHarpoonState.Impaled, r.State);
            Assert.AreEqual(master.Id, r.ImpaledTargetId);

            Assert.IsTrue(MasterCore.ReturnToHolding(sim, master));
            sim.Step();
            Assert.AreEqual(MasterState.Parked, master.MasterState);
            Assert.AreEqual(VespaHarpoonState.InHand, r.State, "Recalling an impaled Master must return harpoon to hand");
            Assert.AreEqual(-1, r.ImpaledTargetId);

            // 3. Downing an already-impaled Active Master returns harpoon to hand on next step; Gungnir Q lethal hit also skips impale.
            Assert.IsTrue(MasterCore.Activate(sim, master, 10f, new Vector2(400f, 0f)));
            r.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(6, master.Position)));
            RunCeil(0.45);
            Assert.AreEqual(VespaHarpoonState.Impaled, r.State);
            sim.ApplyDamage(v, master, 2000f);
            Assert.AreEqual(MasterState.Downed, master.MasterState);
            sim.Step();
            Assert.AreEqual(VespaHarpoonState.InHand, r.State, "Downed impaled Master must immediately release harpoon");

            sim = new Simulation();
            v = SpawnVespa(0, 0f, 0f);
            Unlock(v, VespaTalents.GungnirMastery);
            enemyHero = SpawnDummy(1, 2000f, 0f);
            master = sim.SpawnMaster(enemyHero, Loadouts.Kiritsugu);
            Assert.IsTrue(MasterCore.Activate(sim, master, 10f, new Vector2(300f, 0f)));
            master.Health = 50f;
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(600f, 0f))));
            RunCeil(0.40);
            Assert.AreEqual(MasterState.Downed, master.MasterState);
            Assert.AreEqual(VespaHarpoonState.InHand, VespaT.Of(v).State, "Gungnir Q downing a Master must not impale downed Master");
        }

        [Test]
        public void Combo_AnchorsVictimAgainstShortTeleportAndKawarimi_AndProtectsVespaFromTokiomiCharmOnHit()
        {
            // 1. Pinned victim has IsAnchored == true, blocking Kawarimi and SealShortTeleport mid-combo.
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnDummy(1, 500f, 0f, hp: 4000f);
            var enemyMaster = sim.SpawnMaster(enemy, Loadouts.Rin);
            enemy.Gold = 10000;
            Assert.IsTrue(sim.BuyShopItem(enemy, ItemId.Kawarimi));
            var combo = VespaCombo.Of(v);

            Assert.IsTrue(sim.Apply(v, Order.Cast(9, enemy.Position)));
            Run(combo.CastTime - 0.05);
            Assert.IsTrue(sim.UseItem(enemy, 0));

            for (int i = 0; i < TestTime.Ticks(0.30); i++)
            {
                sim.Step();
                if (combo.Stage == VespaComboStage.Pursuit) break;
            }
            Assert.AreEqual(VespaComboStage.Pursuit, combo.Stage);
            Assert.IsNotNull(VespaComboHoldModifier.Of(enemy, v.Id));
            Assert.IsTrue(enemy.IsAnchored, "Combo hold must anchor the pinned victim");
            var pinnedPos = enemy.Position;

            Run(0.10); // past 0.03s ReactionCharm trigger delay
            Assert.Less(Vector2.Distance(enemy.Position, pinnedPos), 1e-3f, "Kawarimi must not teleport anchored victim out of VespaCombo");
            Assert.IsFalse(sim.Apply(enemyMaster, Order.Cast(1, pinnedPos + new Vector2(0f, 400f))),
                "SealShortTeleport must be blocked while hero is anchored in VespaCombo");
            Assert.Less(Vector2.Distance(enemy.Position, pinnedPos), 1e-3f);
            Assert.IsTrue(combo.Active);

            // 2. TohsakaTokiomi reaction charm triggered by VespaCombo harpoon hit must NOT stun Vespa.
            sim = new Simulation();
            v = SpawnVespa(0, 0f, 0f);
            enemy = SpawnDummy(1, 240f, 0f, hp: 4000f);
            enemy.Gold = 10000;
            Assert.IsTrue(sim.BuyShopItem(enemy, ItemId.TohsakaTokiomi));
            combo = VespaCombo.Of(v);

            Assert.IsTrue(sim.Apply(v, Order.Cast(9, enemy.Position)));
            Run(combo.CastTime - 0.05);
            Assert.IsTrue(sim.UseItem(enemy, 0));

            bool tokiomiFired = false;
            for (int i = 0; i < TestTime.Ticks(0.30); i++)
            {
                sim.Step();
                if (sim.Events.Any(ev => ev.UnitId == enemy.Id && ev.Kind == SimEventKind.ItemEffect && ev.AbilityIndex == (int)ItemId.TohsakaTokiomi))
                    tokiomiFired = true;
                Assert.IsFalse(v.IsStunned, "TohsakaTokiomi must never stun combo-protected Vespa");
            }
            Assert.IsTrue(tokiomiFired, "TohsakaTokiomi should trigger from VespaCombo harpoon damage");
            Assert.IsTrue(combo.Active, "VespaCombo must continue uninterrupted after TohsakaTokiomi proc");
        }

        [Test]
        public void Hwando_D_ActiveSpin_25sCd_PushesAndStuns05s_ReflectsLvl2Projectiles_AndRoundTrips()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var nearLeft = SpawnDummy(1, -220f, 0f);
            var nearRight = SpawnDummy(1, 0f, 260f);
            var farEnemy = SpawnDummy(1, 650f, 0f);
            var hd = VespaHwandoD.Of(v);
            Assert.IsNotNull(hd);
            Assert.AreEqual(0.15f, hd.CastTime, 1e-4f);
            Assert.AreEqual(25f, hd.Cooldown, 1e-4f);
            Assert.AreEqual(2, hd.DefenseLevel);
            Assert.AreEqual(0.5f, hd.StunDuration, 1e-4f);

            // Without Hwando: slot D (index 5) stays passive and cannot be cast.
            Assert.AreSame(VespaD.Of(v), sim.ActiveForm(v, 5));
            Assert.IsFalse(sim.Apply(v, Order.Cast(5, Vector2.Zero)));

            // Unlock Hwando: slot D swaps to active VespaHwandoD!
            Unlock(v, VespaTalents.Hwando);
            Assert.AreSame(hd, sim.ActiveForm(v, 5));
            Assert.IsFalse(hd.IsPassive);
            Assert.AreEqual(2, hd.EffectiveDefenseLevel(v));

            // Cast D -> 0.15s short castpoint, then executes spin!
            Assert.IsTrue(sim.Apply(v, Order.Cast(5, Vector2.Zero)));
            Assert.AreSame(hd, v.Casting);
            Run(0.10);
            Assert.AreSame(hd, v.Casting, "Must still be in 0.15s castpoint");
            Assert.IsFalse(nearLeft.IsStunned);

            RunCeil(0.06); // finishes 0.15s castpoint -> Execute fires!
            Assert.IsNull(v.Casting);
            Assert.IsTrue(hd.SpinActive);
            Assert.AreEqual(25f, hd.CooldownRemaining, 0.1f, "Hwando D has 25s cooldown");

            // Active 360-deg LVL 2 projectile-reflecting defense is applied.
            var def = v.Modifiers.OfType<DefenseModifier>().FirstOrDefault(m => !m.Persistent);
            Assert.IsNotNull(def);
            Assert.AreEqual(2, def.Level);
            Assert.AreEqual(360f, def.Angle, 1e-4f);
            Assert.AreEqual(ParryKind.ReflectProjectiles, def.Parry);

            // Nearby enemies are knocked back away from Vespa and stunned for 0.5s; far enemy untouched!
            Assert.IsTrue(nearLeft.IsStunned, "Nearby enemy must be stunned");
            Assert.AreEqual(0.5f, nearLeft.MaxStunRemaining, 0.05f);
            Assert.IsNotNull(nearLeft.Knockback, "Nearby enemy must be knocked back");
            Assert.IsTrue(nearRight.IsStunned);
            Assert.AreEqual(0.5f, nearRight.MaxStunRemaining, 0.05f);
            Assert.IsNotNull(nearRight.Knockback);
            Assert.IsFalse(farEnemy.IsStunned, "Out-of-radius enemy must not be stunned");
            Assert.IsNull(farEnemy.Knockback);

            // Launch a LVL 2 projectile passing within 380u during the spin -> reflected back!
            var shooter = SpawnVespa(1, 500f, 150f);
            var p2 = sim.LaunchProjectile(shooter, null, new Vector2(-1f, 0f), 1800f, 1500f, 1.5f,
                ProjectileParams.Linear(radius: 40f, level: 2), origin: new Vector2(300f, 150f));
            // Launch a LVL 3 projectile passing within 380u -> NOT reflected by LVL 2 defense!
            var p3 = sim.LaunchProjectile(shooter, null, new Vector2(-1f, 0f), 1800f, 1500f, 1.5f,
                ProjectileParams.Linear(radius: 40f, level: 3), origin: new Vector2(300f, -150f));

            // Also buffer a D order on another action / round-trip snapshot mid-spin!
            sim.Step();
            Assert.IsTrue(p2.Parried, "LVL 2 enemy projectile within spin radius must be reflected");
            Assert.AreEqual(v.Team, p2.Team);
            Assert.Greater(p2.Direction.X, 0.9f, "Reflected projectile must fly back along opposite direction");
            Assert.IsFalse(p3.Parried, "LVL 3 projectile must NOT be reflected by base LVL 2 defense");
            Assert.AreEqual(shooter.Team, p3.Team);

            var snap = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, snap);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsTrue(VespaHwandoD.Of(mirror.GetUnit(v.Id)).SpinActive);

            // Let spin and knockbacks finish: nearLeft moved far -X, nearRight moved far +Y, spin defense removed.
            Run(0.35);
            Assert.IsFalse(hd.SpinActive);
            Assert.IsNull(v.Modifiers.OfType<DefenseModifier>().FirstOrDefault(m => !m.Persistent));
            Assert.Less(nearLeft.Position.X, -580f, "nearLeft must be pushed away along -X");
            Assert.Greater(nearRight.Position.Y, 620f, "nearRight must be pushed away along +Y");

            // Buffered Order.Cast(5) on VespaD (passive slot with active Hwando form) round-trips cleanly in snapshots!
            hd.CooldownRemaining = 0f;
            sim.Apply(v, Order.Cast(3, new Vector2(500f, 0f))); // casting Hwando E (0.45s)
            Assert.IsTrue(sim.Apply(v, Order.Cast(5, Vector2.Zero))); // buffered D cast
            var bufSnap = Snapshot(sim);
            var bufMirror = new Simulation(isAuthority: false);
            Restore(bufMirror, bufSnap);
            CollectionAssert.AreEqual(bufSnap, Snapshot(bufMirror));

            // With Hwando Shin active: D defense upgrades LVL 2 -> LVL 3 and reflects LVL 3 projectiles!
            sim.RestoreTrainingUnits();
            sim.ApplyDamage(v, farEnemy, 1600f);
            Assert.AreEqual(VespaShinPhase.ShinActive, VespaD.Of(v).ShinPhase);
            Assert.AreEqual(3, hd.EffectiveDefenseLevel(v));
            Assert.IsTrue(sim.Apply(v, Order.Cast(5, Vector2.Zero)));
            RunCeil(0.16);
            var p3Shin = sim.LaunchProjectile(shooter, null, new Vector2(-1f, 0f), 1800f, 1500f, 1.5f,
                ProjectileParams.Linear(radius: 40f, level: 3), origin: new Vector2(260f, 0f));
            sim.Step();
            Assert.IsTrue(p3Shin.Parried, "Shin-upgraded Hwando D (LVL 3) must reflect LVL 3 projectiles");
        }
    }
}

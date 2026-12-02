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
            sim.ApplyDamage(v, enemy, 1100f);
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
            sim.ApplyDamage(enemy, v, 1000f);
            Assert.AreEqual(VespaShinPhase.ShinActive, d.ShinPhase);
            Assert.AreEqual(1, w.EffectiveDefenseLevel(v));
            Assert.AreEqual(2, e2.EffectiveDefenseLevel(v));
            float hpBefore = v.Health;
            sim.ApplyDamage(v, enemy, 500f);
            Assert.AreEqual(hpBefore, v.Health, 1e-3f, "No Shin lifesteal without Hwando");

            // With Hwando: Shin boosts shields (+1 LVL) and heals 20% of damage dealt while Shin is active!
            Unlock(v, VespaTalents.Hwando);
            Assert.AreEqual(2, w.EffectiveDefenseLevel(v));
            Assert.AreEqual(3, e2.EffectiveDefenseLevel(v));
            sim.ApplyDamage(v, enemy, 500f);
            Assert.AreEqual(hpBefore + 100f, v.Health, 1e-2f, "Hwando Shin heals 20% of dealt damage");

            // After Shin depletes into DualMang, lifesteal stops.
            sim.ApplyDamage(enemy, v, 1500f);
            Assert.AreEqual(VespaShinPhase.DualMang, d.ShinPhase);
            float hpDual = v.Health;
            sim.ApplyDamage(v, enemy, 500f);
            Assert.AreEqual(hpDual, v.Health, 1e-3f, "No lifesteal outside ShinActive");
        }

        [Test]
        public void Hwando_LethalDeathSave_DropsTo1Hp_Grants03sInvulnOncePerRound_AndRoundTrips()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var enemy = SpawnDummy(1, 300f, 0f);
            var d = VespaD.Of(v);
            Unlock(v, VespaTalents.Hwando);

            // Lethal hit drops Vespa to 1 HP and grants 0.3s ProtectionModifier (can still move/act).
            sim.ApplyDamage(enemy, v, 5000f);
            Assert.IsTrue(v.IsAlive);
            Assert.AreEqual(1f, v.Health, 1e-3f);
            Assert.IsTrue(d.DeathSaveUsed);
            Assert.IsTrue(v.IsProtected);
            var prot = ProtectionModifier.Of(v);
            Assert.IsNotNull(prot);
            Assert.AreEqual(0.3f, prot.Remaining, 1e-3f);

            // Follow-up hit during 0.3s invulnerability deals 0 damage and Vespa can act freely.
            Assert.AreEqual(0f, sim.ApplyDamage(enemy, v, 500f), 1e-4f);
            Assert.IsTrue(sim.Apply(v, Order.Move(new Vector2(-200f, 0f))));
            sim.Step();
            Assert.Less(v.Position.X, 0f, "Vespa must act freely during death-save invulnerability");

            // Snapshot round-trip preserves DeathSaveUsed and LastDeathSaveTick.
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror));
            Assert.IsTrue(VespaD.Of(mirror.GetUnit(v.Id)).DeathSaveUsed);
            Assert.AreEqual(d.LastDeathSaveTick, VespaD.Of(mirror.GetUnit(v.Id)).LastDeathSaveTick);

            // After 0.3s expires, a second lethal hit kills Vespa (once per round).
            Run(0.35);
            Assert.IsFalse(v.IsProtected);
            sim.ApplyDamage(enemy, v, 100f);
            Assert.IsFalse(v.IsAlive, "Second lethal hit in the same round must kill Vespa");

            // ResetOncePerRound restores DeathSaveUsed.
            sim.ResetOncePerRound(v);
            Assert.IsFalse(d.DeathSaveUsed);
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
        public void Hwando_E_DoesNotResetOnSkills_HitsBothMeleeSlashAndLvl2Wave_AppliesTremor_AndOpensE2Immediately()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var meleeOnlyTarget = SpawnDummy(1, -60f, 345f); // inside 360u / 220-deg melee arc (dist 350u, 100 deg), outside wave corridor (dist > 344u)
            var closeTarget = SpawnDummy(1, 220f, 0f);       // inside BOTH 360u melee arc AND wave -> hit by BOTH!
            var farTarget = SpawnDummy(1, 650f, 0f);         // outside 360u melee arc -> hit by wave only!
            var e = VespaE.Of(v);
            var e2 = (VespaEStinger)v.Abilities[4];
            Unlock(v, VespaTalents.Hwando);

            Assert.AreEqual(2, e.EffectiveCombatLevel(v));
            Assert.AreEqual(0.45f, e.CastTimeFor(v), 1e-4f);
            Assert.AreEqual(10f, e.EffectiveCooldown(v), 1e-4f);
            Assert.AreEqual(6.0f, e.HwandoDamageMultiplier, 1e-4f);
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

            Assert.AreEqual(10f, e.CooldownRemaining, 0.1f);
            Assert.AreEqual(e.HarpoonMaxStacks, e.HarpoonStacks, "Hwando E immediately opens E2 recast");
            Assert.AreSame(e2, sim.ActiveForm(v, 3));
            Assert.AreEqual(1, sim.Projectiles.Count, "Hwando E launches slash wave projectile");
            Assert.AreEqual(2, sim.Projectiles[0].Params.Level);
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

            // Wave travels through closeTarget and farTarget -> closeTarget takes BOTH melee + wave (8.2*AGI, 4 Tremor),
            // meleeOnlyTarget takes melee only (2.2*AGI, 1 Tremor) + knockback, farTarget takes wave only (6.0*AGI, 3 Tremor) with NO stun and NO knockback!
            Run(0.35);
            Assert.AreEqual(meleeOnlyTarget.MaxHealth - v.Agility * e.DamageMultiplier, meleeOnlyTarget.Health, 1e-2f,
                "Side-close enemy takes direct Hwando E melee cleave only");
            Assert.AreEqual(1, TremorModifier.Of(meleeOnlyTarget)?.Stacks);
            Assert.Greater(Vector2.Distance(meleeOnlyStart, meleeOnlyTarget.Position), 120f,
                "Hwando E melee cleave must knock hit enemies back slightly");
            Assert.AreEqual(closeTarget.MaxHealth - v.Agility * (e.DamageMultiplier + 6.0f), closeTarget.Health, 1e-2f,
                "Close front enemy must be hit by BOTH melee slash AND separate wave projectile");
            Assert.AreEqual(4, TremorModifier.Of(closeTarget)?.Stacks);
            Assert.Greater(Vector2.Distance(closeStart, closeTarget.Position), 120f,
                "Close enemy must be knocked back by Hwando E melee cleave");
            Assert.AreEqual(farTarget.MaxHealth - v.Agility * 6.0f, farTarget.Health, 1e-2f,
                "Far enemy takes wave projectile damage");
            Assert.AreEqual(3, TremorModifier.Of(farTarget)?.Stacks);
            Assert.IsFalse(farTarget.IsStunned, "Wave projectile itself must NOT stun");
            Assert.Less(Vector2.Distance(farStart, farTarget.Position), 1e-2f, "Wave projectile itself must NOT knock back");

            // Casting Q/W/R must NOT reset Hwando E cooldown!
            float cdBefore = e.CooldownRemaining;
            Assert.Greater(cdBefore, 8f);
            Assert.IsTrue(sim.Apply(v, Order.Cast(0, new Vector2(0f, 300f))));
            RunCeil(0.15);
            Assert.Greater(e.CooldownRemaining, 7f, "Q must NOT reset Hwando E cooldown");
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
        public void Hwando_DeathSave_CannotBePiercedOrKilledByDelayedDamageLikeZenitsuMarkOrIkkiT()
        {
            // Case 1: Zenitsu charged dash deals lethal damage -> Vespa procs death-save (1 HP + 0.3s invuln),
            // AND Zenitsu's mark must NOT be placed or detonate 0.6s later to kill her!
            var v = SpawnVespa(0, 300f, 0f);
            v.Health = 50f;
            Unlock(v, VespaTalents.Hwando);

            var zen = sim.Spawn(1, Vector2.Zero, 2000f, 320f, Loadouts.Zenitsu);
            zen.BaseAgility = 120f;
            var zd = ZenitsuD.Of(zen);
            zd.StoredCharge = 3.5f;

            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(600f, 0f))));
            Run(0.50);
            Assert.IsTrue(v.IsAlive, "Vespa must survive Zenitsu lethal dash at 1 HP");
            Assert.AreEqual(1f, v.Health, 1e-3f);
            Assert.IsTrue(VespaD.Of(v).DeathSaveUsed);
            Assert.IsFalse(zd.HasMark(v.Id), "Lethal hit triggering death-save must not attach a delayed Zenitsu mark");
            Run(0.80);
            Assert.IsTrue(v.IsAlive, "No delayed Zenitsu mark may kill Vespa after 0.3s invuln expires");
            Assert.AreEqual(1f, v.Health, 1e-3f);

            // Case 2: Pre-existing Zenitsu mark is cleared when death-save procs (even if mark burst itself triggers death-save!).
            sim = new Simulation();
            v = SpawnVespa(0, 300f, 0f);
            v.Health = 600f;
            Unlock(v, VespaTalents.Hwando);
            zen = sim.Spawn(1, Vector2.Zero, 2000f, 320f, Loadouts.Zenitsu);
            zen.BaseAgility = 80f;
            zd = ZenitsuD.Of(zen);
            zd.StoredCharge = 3.5f;

            // Dash deals non-lethal damage and places Zenitsu mark (detonates 0.6s later).
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(600f, 0f))));
            Run(0.45);
            Assert.IsTrue(zd.HasMark(v.Id), "Non-lethal dash places Zenitsu mark");

            // Another lethal hit triggers death-save before mark bursts -> existing Zenitsu mark must be cleared!
            sim.ApplyDamage(zen, v, 2000f);
            Assert.IsTrue(v.IsAlive);
            Assert.AreEqual(1f, v.Health, 1e-3f);
            Assert.IsFalse(zd.HasMark(v.Id), "Death-save must clear pre-existing delayed Zenitsu mark");
            Run(0.80);
            Assert.IsTrue(v.IsAlive, "Vespa stays alive at 1 HP after cleared mark timer passes");

            // Case 3: Zenitsu mark burst ITSELF triggering death-save must not throw or stun Vespa.
            sim = new Simulation();
            v = SpawnVespa(0, 300f, 0f);
            v.Health = 200f;
            Unlock(v, VespaTalents.Hwando);
            zen = sim.Spawn(1, Vector2.Zero, 2000f, 320f, Loadouts.Zenitsu);
            zen.BaseAgility = 200f;
            zd = ZenitsuD.Of(zen);
            zd.MarkTarget(zen, v, zd.MarkMinCharge);
            zd.FinishDash(sim, zen, DashEnd.Completed);
            Run(0.75);
            Assert.IsTrue(v.IsAlive, "Lethal Zenitsu mark burst must trigger death-save cleanly");
            Assert.AreEqual(1f, v.Health, 1e-3f);
            Assert.IsFalse(v.IsStunned, "Death-save invuln blocks follow-up mark stun");

            // Case 4: Ikki T delayed 2nd hit is cleared on death-save and never schedules on lethal 1st hit.
            sim = new Simulation();
            v = SpawnVespa(0, 120f, 0f);
            v.Health = 50f;
            Unlock(v, VespaTalents.Hwando);
            var ikki = sim.Spawn(1, Vector2.Zero, 2000f, 320f, Loadouts.Ikki);
            ikki.BaseAgility = 100f;
            var ikkiT = IkkiT.Of(ikki);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(10, v.Position)));
            Run(1.95); // 1st hit lands (1.2s cast + 0.5s windup + 0.16s swing) -> lethal -> triggers death-save
            Assert.IsTrue(v.IsAlive);
            Assert.AreEqual(1f, v.Health, 1e-3f);
            Assert.IsFalse(ikkiT.HasTargetMark(ikki, v.Id, out _), "Ikki T must not schedule delayed 2nd hit on death-saved Vespa");
            Run(1.20);
            Assert.IsTrue(v.IsAlive, "No delayed Ikki T 2nd hit may kill Vespa after 0.3s invuln expires");
        }

        [Test]
        public void Hwando_D_ActiveSpin_25sCd_PushesAndStuns05s_ReflectsLvl3Projectiles_AndRoundTrips()
        {
            var v = SpawnVespa(0, 0f, 0f);
            var nearLeft = SpawnDummy(1, -220f, 0f);
            var nearRight = SpawnDummy(1, 0f, 260f);
            var farEnemy = SpawnDummy(1, 650f, 0f);
            var hd = VespaHwandoD.Of(v);
            Assert.IsNotNull(hd);
            Assert.AreEqual(0.15f, hd.CastTime, 1e-4f);
            Assert.AreEqual(25f, hd.Cooldown, 1e-4f);
            Assert.AreEqual(3, hd.DefenseLevel);
            Assert.AreEqual(0.5f, hd.StunDuration, 1e-4f);

            // Without Hwando: slot D (index 5) stays passive and cannot be cast.
            Assert.AreSame(VespaD.Of(v), sim.ActiveForm(v, 5));
            Assert.IsFalse(sim.Apply(v, Order.Cast(5, Vector2.Zero)));

            // Unlock Hwando: slot D swaps to active VespaHwandoD!
            Unlock(v, VespaTalents.Hwando);
            Assert.AreSame(hd, sim.ActiveForm(v, 5));
            Assert.IsFalse(hd.IsPassive);
            Assert.AreEqual(3, hd.EffectiveDefenseLevel(v));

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

            // Active 360-deg LVL 3 projectile-reflecting defense is applied.
            var def = v.Modifiers.OfType<DefenseModifier>().FirstOrDefault(m => !m.Persistent);
            Assert.IsNotNull(def);
            Assert.AreEqual(3, def.Level);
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

            // Launch a LVL 3 projectile passing within 380u during the spin -> reflected back!
            var shooter = SpawnVespa(1, 500f, 150f);
            var p3 = sim.LaunchProjectile(shooter, null, new Vector2(-1f, 0f), 1800f, 1500f, 1.5f,
                ProjectileParams.Linear(radius: 40f, level: 3), origin: new Vector2(300f, 150f));
            // Launch a LVL 4 projectile passing within 380u -> NOT reflected by LVL 3 defense!
            var p4 = sim.LaunchProjectile(shooter, null, new Vector2(-1f, 0f), 1800f, 1500f, 1.5f,
                ProjectileParams.Linear(radius: 40f, level: 4), origin: new Vector2(300f, -150f));

            // Also buffer a D order on another action / round-trip snapshot mid-spin!
            sim.Step();
            Assert.IsTrue(p3.Parried, "LVL 3 enemy projectile within spin radius must be reflected");
            Assert.AreEqual(v.Team, p3.Team);
            Assert.Greater(p3.Direction.X, 0.9f, "Reflected projectile must fly back along opposite direction");
            Assert.IsFalse(p4.Parried, "LVL 4 projectile must NOT be reflected by base LVL 3 defense");
            Assert.AreEqual(shooter.Team, p4.Team);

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

            // With Hwando Shin active: D defense upgrades LVL 3 -> LVL 4 and reflects LVL 4 projectiles!
            sim.RestoreTrainingUnits();
            sim.ApplyDamage(v, farEnemy, 1100f);
            Assert.AreEqual(VespaShinPhase.ShinActive, VespaD.Of(v).ShinPhase);
            Assert.AreEqual(4, hd.EffectiveDefenseLevel(v));
            Assert.IsTrue(sim.Apply(v, Order.Cast(5, Vector2.Zero)));
            RunCeil(0.16);
            var p4Shin = sim.LaunchProjectile(shooter, null, new Vector2(-1f, 0f), 1800f, 1500f, 1.5f,
                ProjectileParams.Linear(radius: 40f, level: 4), origin: new Vector2(260f, 0f));
            sim.Step();
            Assert.IsTrue(p4Shin.Parried, "Shin-upgraded Hwando D (LVL 4) must reflect LVL 4 projectiles");
        }
    }
}

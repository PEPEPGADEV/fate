using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class BillyIntegrationTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static void StepSeconds(Simulation sim, float seconds)
        {
            for (int i = TestTime.Ticks(seconds); i > 0; i--)
                sim.Step();
        }

        static byte[] Snapshot(Simulation sim)
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w);
            return ms.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) sim.ReadState(r);
        }

        static void ArmLiShuwenCounter(Simulation sim, Unit liShuwen, Vector2 facingTarget)
        {
            liShuwen.TalentMask |= (ushort)(1 << LiShuwenTalents.GrandmasterFlow);
            Assert.IsTrue(sim.Apply(liShuwen, Order.Cast(4, facingTarget)), "Li Shuwen must enter F stance.");
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(LiShuwenFStage.Stance, LiShuwenF.Of(liShuwen).Stage, "Li Shuwen F must be in counter stance.");
        }

        [Test]
        public void DanteClock_RewindsBillyBulletsAndHealth_BothAliveAndReviveFromDeath()
        {
            // 1. Alive rewind: saves 5 bullets + 1500 HP, spends bullets + loses HP, rewinds back cleanly (including snapshot round-trip).
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 2000f, 330f, Loadouts.Ikki);
            var bd = BillyD.Of(billy);

            billy.Health = 1500f;
            Assert.IsTrue(bd.TrySpend(sim, billy, 1, requireArmed: false));
            Assert.AreEqual(5, bd.Bullets);

            Assert.IsTrue(sim.TryAddItem(billy, ItemId.DanteClock));
            int clockSlot = billy.FindItemSlot(ItemId.DanteClock);
            Assert.IsTrue(sim.Apply(billy, Order.UseItem(clockSlot)));

            Assert.IsTrue(bd.TrySpend(sim, billy, 4, requireArmed: false));
            Assert.AreEqual(1, bd.Bullets);
            sim.ApplyDamage(enemy, billy, 900f);
            Assert.AreEqual(600f, billy.Health, 1f);

            var mirror = new Simulation(isAuthority: false);
            mirror.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            mirror.Spawn(1, new Vector2(600f, 0f), 2000f, 330f, Loadouts.Ikki);
            Restore(mirror, Snapshot(sim));
            var mirrorClock = DanteClockModifier.Of(mirror.GetUnit(billy.Id));
            Assert.IsNotNull(mirrorClock);
            Assert.AreEqual(5f, mirrorClock.SavedZenitsuCharge, 0.001f);

            StepSeconds(sim, ItemCatalog.DanteClockDuration + 0.1f);
            Assert.AreEqual(1500f, billy.Health, 1f, "Dante's Clock must restore Billy's saved health.");
            Assert.AreEqual(5, bd.Bullets, "Dante's Clock must restore Billy's saved bullet count.");

            // 2. Death during BillyCombo: death exits G cleanly, Dante's Clock revives Billy alive with saved HP & bullets.
            var sim2 = new Simulation();
            var b2 = sim2.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var e2 = sim2.Spawn(1, new Vector2(500f, 0f), 2000f, 330f, Loadouts.Ikki);
            var bd2 = BillyD.Of(b2);
            var g2 = BillyCombo.Of(b2);

            b2.Health = 1400f;
            Assert.IsTrue(bd2.TrySpend(sim2, b2, 2, requireArmed: false));
            Assert.AreEqual(4, bd2.Bullets);
            Assert.IsTrue(sim2.TryAddItem(b2, ItemId.DanteClock));
            Assert.IsTrue(sim2.Apply(b2, Order.UseItem(b2.FindItemSlot(ItemId.DanteClock))));

            Assert.IsTrue(sim2.Apply(b2, Order.Cast(7, e2.Position)));
            StepSeconds(sim2, g2.CastTime + g2.LeapDuration + 0.1f);
            Assert.AreEqual(BillyComboStage.Aiming, g2.Stage);
            Assert.AreEqual(6, bd2.Bullets, "Entering G refills cylinder to 6.");

            sim2.ApplyDamage(e2, b2, 5000f);
            Assert.IsFalse(b2.IsAlive, "Billy must die from lethal burst.");
            Assert.IsFalse(g2.Active, "Death must cleanly exit BillyCombo.");

            StepSeconds(sim2, ItemCatalog.DanteClockDuration + 0.1f);
            Assert.IsTrue(b2.IsAlive, "Dante's Clock must revive Billy.");
            Assert.AreEqual(1400f, b2.Health, 1f);
            Assert.AreEqual(4, bd2.Bullets, "Dante's Clock revive must restore Billy's saved 4 bullets.");
            Assert.IsFalse(g2.Active, "Revived Billy must not re-enter first-person combo.");
        }

        [Test]
        public void ZelretchSword_BaseAndUpgradedRin_RefillsBulletsWithAnim_WithoutDoubleChargingCooldown()
        {
            // 1. Base Rin: refreshes ability cooldowns + refills missing bullets with reload animation.
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var rin = sim.SpawnMaster(billy, Loadouts.Rin);
            Assert.IsNotNull(rin);
            var bd = BillyD.Of(billy);
            var bq = BillyQ.Of(billy);
            var bf = BillyF.Of(billy);

            Assert.IsTrue(bd.TrySpend(sim, billy, 4, requireArmed: false));
            Assert.AreEqual(2, bd.Bullets);
            bq.CooldownRemaining = 4f;
            bf.CooldownRemaining = 10f;
            int reloadBefore = bd.ReloadSeq;

            int swordSlot = billy.FindItemSlot(ItemId.ZelretchSword);
            Assert.GreaterOrEqual(swordSlot, 0, "Master Rin must grant Zelretch Sword to Billy.");
            Assert.IsTrue(sim.Apply(billy, Order.UseItem(swordSlot)));
            Assert.AreEqual(6, bd.Bullets);
            Assert.AreEqual(reloadBefore + 1, bd.ReloadSeq, "Zelretch Sword refilling missing bullets must trigger drum reload animation.");
            Assert.AreEqual(0f, bq.CooldownRemaining, 0.001f);
            Assert.AreEqual(0f, bf.CooldownRemaining, 0.001f);
            Assert.AreEqual(ItemCatalog.ZelretchCooldown, billy.Inventory[swordSlot].CooldownRemaining, 0.1f);

            // 2. Upgraded Rin: resets G round usage + refills 6 missing bullets WITHOUT adding +6 bogus seconds to sword CD.
            var sim2 = new Simulation();
            sim2.Rounds.Enabled = true;
            var b2 = sim2.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var rin2 = sim2.SpawnMaster(b2, Loadouts.Rin);
            rin2.MasterUpgraded = true;
            Assert.IsTrue(sim2.TryAddItem(b2, ItemId.BillyRelic));
            var bd2 = BillyD.Of(b2);
            var bf2 = BillyF.Of(b2);
            var bg2 = BillyCombo.Of(b2);

            Assert.IsTrue(bd2.TrySpend(sim2, b2, 6, requireArmed: false));
            Assert.AreEqual(0, bd2.Bullets);
            bf2.CooldownRemaining = 10f;
            bg2.UsedThisRound = true;
            bg2.CooldownRemaining = 0f;

            int sword2 = b2.FindItemSlot(ItemId.ZelretchSword);
            Assert.IsTrue(sim2.Apply(b2, Order.UseItem(sword2)));
            Assert.AreEqual(6, bd2.Bullets, "Upgraded Rin Zelretch must refill Billy's bullets.");
            Assert.IsFalse(bg2.UsedThisRound, "Upgraded Rin Zelretch must reset Billy G once-per-round usage.");
            Assert.AreEqual(10f, b2.Inventory[sword2].CooldownRemaining, 0.1f,
                "Upgraded Rin Zelretch CD must sum real ability cooldowns (10 s) without adding +6 fake seconds for bullets.");

            // 3. Round reset does NOT falsely animate drum reload.
            int seqBeforeReset = bd2.ReloadSeq;
            bd2.OnRoundReset(sim2, b2);
            Assert.AreEqual(seqBeforeReset, bd2.ReloadSeq, "Round reset must not falsely increment BillyD.ReloadSeq.");
        }

        [Test]
        public void BillyR_EmpoweredSplit_SingleHitTriggersReactionCharmAndNeverLeaksThroughCounter()
        {
            // 1. Reaction Charm threshold: ~224-raw R+D shot with Deadeye (30% pure: 156.8 mag + 67.2 pure) must exceed threshold!
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f, Loadouts.Ikki);
            billy.BaseAgility = 80f;
            billy.TalentMask |= (ushort)(1 << BillyTalents.Deadeye);
            var br = BillyR.Of(billy);

            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.TohsakaTokiomi));
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(enemy.FindItemSlot(ItemId.TohsakaTokiomi))));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)), "Arm Billy D.");
            Assert.IsTrue(sim.Apply(billy, Order.Cast(5, enemy.Position)));
            StepSeconds(sim, br.CastTime + br.CancelGrace + 0.05f);
            // Release early at 1 mark (~238 raw)
            Assert.IsTrue(sim.Apply(billy, Order.Stop()));
            StepSeconds(sim, br.FireDelay + 0.15f);

            var charm = ReactionCharmModifier.Of(enemy);
            Assert.IsTrue(charm == null || charm.Triggered, "Combined >200 raw R+D shot must trigger Reaction Charm.");
            Assert.IsTrue(billy.IsStunned, "TohsakaTokiomi triggered by R+D shot must stun Billy within radius.");

            // 2. Li Shuwen F counter intercepts R+D completely: 0 pure damage leak and no Highnoon slow.
            var sim2 = new Simulation();
            var b2 = sim2.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var li = sim2.Spawn(1, new Vector2(400f, 0f), 2000f, 330f, Loadouts.LiShuwen);
            b2.TalentMask |= (ushort)(1 << BillyTalents.Deadeye);
            var br2 = BillyR.Of(b2);

            Assert.IsTrue(sim2.Apply(b2, Order.Cast(3, Vector2.Zero)), "Arm Billy D.");
            Assert.IsTrue(sim2.Apply(b2, Order.Cast(5, li.Position)));
            StepSeconds(sim2, br2.CastTime + br2.CancelGrace + 0.05f);
            ArmLiShuwenCounter(sim2, li, b2.Position);
            float liHpBefore = li.Health;
            Assert.IsTrue(sim2.Apply(b2, Order.Stop()));
            StepSeconds(sim2, br2.FireDelay + 0.10f);

            Assert.AreEqual(liHpBefore, li.Health, 0.01f, "Li Shuwen F counter must block BOTH magical and pure parts of Billy R+D.");
            Assert.IsNull(BillyHighnoonSlowModifier.Of(li), "Countered Billy R+D shot must not apply Highnoon slow.");
            Assert.GreaterOrEqual(LiShuwenF.Of(li).ProcSeq, 1, "Li Shuwen F must trigger its counter.");
        }

        [Test]
        public void BillyW_E_T_G_DoNotLeakDebuffsThroughLiShuwenCounter()
        {
            // 1. Billy W+D pellets vs Li Shuwen F counter: 0 damage, no slow, no stun.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var li = sim.Spawn(1, new Vector2(420f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)));
                ArmLiShuwenCounter(sim, li, billy.Position);
                float hpBefore = li.Health;
                // Anchor right before Li Shuwen so pellets fly straight into him.
                Assert.IsTrue(sim.Apply(billy, Order.CastVector(1, new Vector2(280f, 0f), 0f)));
                StepSeconds(sim, 0.45f);
                Assert.AreEqual(hpBefore, li.Health, 0.01f, "Countered Billy W pellets must not deal damage.");
                Assert.IsNull(BillyTripleShotSlowModifier.Of(li), "Countered Billy W pellets must not apply slow.");
                Assert.IsFalse(li.IsStunned, "Countered Billy W+D pellets must not stun.");
            }

            // 2. Billy E+D (with EscapeArt blind) vs Li Shuwen F counter: 0 damage, no vision-cap blind.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var li = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                billy.TalentMask |= (ushort)(1 << BillyTalents.EscapeArt);
                Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)));
                ArmLiShuwenCounter(sim, li, billy.Position);
                float hpBefore = li.Health;
                Assert.IsTrue(sim.Apply(billy, Order.Cast(2, li.Position)));
                StepSeconds(sim, 0.35f);
                Assert.AreEqual(hpBefore, li.Health, 0.01f, "Countered Billy E+D fan must not deal damage.");
                Assert.IsNull(BillyEscapeBlindModifier.Of(li), "Countered Billy E+D fan must not apply EscapeArt blind.");
            }

            // 3. Billy T Thunderer vs Li Shuwen F counter: 0 damage, no stun, no mark, no slow.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var li = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                li.TalentMask |= (ushort)(1 << LiShuwenTalents.GrandmasterFlow);
                billy.TalentMask |= (ushort)(1 << BillyTalents.Thunderer);
                var bt = BillyT.Of(billy);
                Assert.IsTrue(sim.Apply(billy, Order.Cast(6, li.Position)));
                StepSeconds(sim, bt.CastTime + 0.5f);
                // Li Shuwen casting F inside Thunderer cone triggers Thunderer AND puts Li Shuwen into counter stance!
                Assert.IsTrue(sim.Apply(li, Order.Cast(4, billy.Position)));
                float hpBefore = li.Health;
                // Step past shot 1 impact (FireDelay 0.20 s + ~0.06 s flight), before shot 2 fires at 0.30 s after counter ends.
                StepSeconds(sim, bt.FireDelay + 0.08f);
                Assert.AreEqual(hpBefore, li.Health, 0.01f, "Countered Billy T shot must not deal damage.");
                Assert.GreaterOrEqual(LiShuwenF.Of(li).ProcSeq, 1, "Li Shuwen F must counter Billy T shot 1.");
                Assert.IsNull(BillyThundererMarkModifier.Of(li), "Countered Billy T shot must not apply Thunderer mark.");
                Assert.IsNull(BillyThundererSlowModifier.Of(li), "Countered Billy T shot must not apply Thunderer slow.");
                Assert.IsFalse(li.IsStunned, "Countered Billy T shot must not stun.");
            }

            // 4. Billy G Six-Shot vs Li Shuwen F counter: 0 damage, no stun.
            {
                var sim = new Simulation();
                var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
                var li = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 330f, Loadouts.LiShuwen);
                var g = BillyCombo.Of(billy);
                Assert.IsTrue(sim.Apply(billy, Order.Cast(7, li.Position)));
                StepSeconds(sim, g.CastTime + g.LeapDuration + 0.1f);
                ArmLiShuwenCounter(sim, li, billy.Position);
                float hpBefore = li.Health;
                float pitch = BillyCombo.HeadshotPitchTo(sim, billy, li);
                Assert.IsTrue(sim.Apply(billy, Order.CastLine(0, li.Position, pitch)));
                StepSeconds(sim, 0.15f);
                Assert.AreEqual(hpBefore, li.Health, 0.01f, "Countered Billy G shot must not deal damage.");
                Assert.IsFalse(li.IsStunned, "Countered Billy G shot must not stun.");
            }
        }

        static DefenseModifier FindDefense(Unit u)
        {
            for (int i = 0; i < u.Modifiers.Count; i++)
                if (u.Modifiers[i] is DefenseModifier d) return d;
            return null;
        }

        [Test]
        public void Billy_ItemsAndMasters_InvisVanishWardsGuardCharmTeterivShiroIlyaWorkCleanly()
        {
            var sim = new Simulation();
            var billy = sim.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var enemy = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 330f, Loadouts.Ikki);
            var bd = BillyD.Of(billy);

            // 1. Blink Dagger invisibility is preserved when toggling Billy D.
            Assert.IsTrue(sim.TryAddItem(billy, ItemId.BlinkDagger));
            Assert.IsTrue(sim.Apply(billy, Order.UseItem(billy.FindItemSlot(ItemId.BlinkDagger), new Vector2(150f, 0f))));
            Assert.IsTrue(billy.IsInvisible, "Blink Dagger must grant invisibility.");
            Assert.IsTrue(sim.Apply(billy, Order.Cast(3, Vector2.Zero)), "Billy D toggle must succeed while invisible.");
            Assert.IsTrue(bd.Armed);
            Assert.IsTrue(billy.IsInvisible, "Toggling Billy D must NOT break Blink Dagger invisibility.");

            // 2. Vanish Step: while banished (IsHiddenByItem), Billy D toggle is blocked.
            Assert.IsTrue(sim.TryAddItem(billy, ItemId.VanishStep));
            Assert.IsTrue(sim.Apply(billy, Order.UseItem(billy.FindItemSlot(ItemId.VanishStep), new Vector2(200f, 0f))));
            StepSeconds(sim, ItemCatalog.VanishStepHideDelay + 0.1f);
            Assert.IsTrue(billy.IsHiddenByItem, "Vanish Step must hide Billy.");
            bool armedBefore = bd.Armed;
            Assert.IsFalse(bd.CanUseInCurrentState(sim, billy), "Billy D must report unusable while banished by Vanish Step.");
            Assert.IsFalse(sim.Apply(billy, Order.Cast(3, Vector2.Zero)), "Billy D toggle must be blocked while banished.");
            Assert.AreEqual(armedBefore, bd.Armed);
            StepSeconds(sim, ItemCatalog.VanishStepHideDuration + 0.1f);
            Assert.IsFalse(billy.IsHiddenByItem);

            // 3. Guard Charm (persistent LVL 2) coexists with White 6 SlipGuard (LVL 1 dash shield).
            billy.TalentMask |= (ushort)(1 << BillyTalents.SlipGuard);
            Assert.IsTrue(sim.TryAddItem(billy, ItemId.GuardCharm));
            Assert.IsTrue(sim.Apply(billy, Order.UseItem(billy.FindItemSlot(ItemId.GuardCharm))));
            Assert.IsNotNull(FindDefense(billy));
            Assert.IsTrue(sim.Apply(billy, Order.Cast(2, enemy.Position)));
            StepSeconds(sim, BillyE.Of(billy).CastTime + 0.5f);
            var remainingDef = FindDefense(billy);
            Assert.IsNotNull(remainingDef, "Finishing Billy E SlipGuard dash must NOT strip persistent Guard Charm.");
            Assert.IsTrue(remainingDef.Persistent);
            Assert.AreEqual(ItemCatalog.GuardCharmLevel, remainingDef.Level);

            // 4. Teteriv Beer heals Billy and breaks on incoming damage.
            billy.Health = 1000f;
            Assert.IsTrue(sim.TryAddItem(billy, ItemId.TeterivBeer));
            Assert.IsTrue(sim.Apply(billy, Order.UseItem(billy.FindItemSlot(ItemId.TeterivBeer))));
            StepSeconds(sim, 1.0f);
            Assert.Greater(billy.Health, 1050f, "Teteriv Beer must heal Billy.");
            sim.ApplyDamage(enemy, billy, 50f);
            Assert.IsNull(TeterivBeerModifier.Of(billy), "Damage must break Billy's Teteriv Beer.");

            // 5. Billy ranged basic attack hits and destroys enemy Observer Ward.
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.WardObserver));
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(enemy.FindItemSlot(ItemId.WardObserver), billy.Position + new Vector2(400f, 0f))));
            StepSeconds(sim, 0.5f);
            Unit ward = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Kind == UnitKind.Ward && sim.Units[i].Team == enemy.Team) { ward = sim.Units[i]; break; }
            Assert.IsNotNull(ward);
            Assert.AreEqual(3f, ward.Health, 0.01f);
            Assert.IsTrue(sim.Apply(billy, Order.AttackUnit(ward.Id, ward.Position)));
            StepSeconds(sim, bd.AttackPoint + 0.35f);
            Assert.AreEqual(2f, ward.Health, 0.01f, "Billy ranged basic attack must deal 1 hit to enemy ward.");

            // 6. Master Shirou can project BillyRelic for Billy, and Ilyasviel Blessing boosts Billy's skill & SlipGuard LVL.
            var sim3 = new Simulation();
            var bShiro = sim3.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            var shiro = sim3.SpawnMaster(bShiro, Loadouts.Shiro);
            var proj = ShiroProjection.Of(shiro);
            Assert.IsNotNull(proj);
            Assert.IsTrue(proj.IsProjectableItem(bShiro, ItemId.BillyRelic), "Master Shirou must be able to project BillyRelic for Billy.");

            var sim4 = new Simulation();
            var bIlya = sim4.Spawn(0, Vector2.Zero, 1900f, 330f, Loadouts.Billy);
            bIlya.TalentMask |= (ushort)(1 << BillyTalents.SlipGuard);
            var ilya = sim4.SpawnMaster(bIlya, Loadouts.Ilyasviel);
            ilya.MasterUpgraded = true;
            var bless = IlyasvielBlessing.Of(ilya);
            Assert.IsNotNull(bless);
            int blessIdx = -1;
            for (int i = 0; i < ilya.Abilities.Count; i++)
                if (ilya.Abilities[i] == bless) { blessIdx = i; break; }
            Assert.GreaterOrEqual(blessIdx, 0);
            Assert.IsTrue(sim4.Apply(bIlya, Order.Cast(blessIdx, Vector2.Zero).WithMaster(true)));
            StepSeconds(sim4, bless.CastTime + 0.05f);
            Assert.AreEqual(2, BillyQ.Of(bIlya).EffectiveCombatLevel(bIlya));
            Assert.AreEqual(2, BillyW.Of(bIlya).EffectiveCombatLevel(bIlya));
            Assert.AreEqual(2, BillyE.Of(bIlya).EffectiveCombatLevel(bIlya));
            Assert.AreEqual(2, BillyE.Of(bIlya).EffectiveDashDefenseLevel(bIlya));
            Assert.AreEqual(3, BillyR.Of(bIlya).EffectiveCombatLevel(bIlya));
            Assert.AreEqual(3, BillyT.Of(bIlya).EffectiveCombatLevel(bIlya));
            Assert.AreEqual(4, BillyCombo.Of(bIlya).EffectiveCombatLevel(bIlya));
        }
    }
}

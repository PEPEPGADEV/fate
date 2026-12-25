using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public class LeiHengTests
    {
        [SetUp]
        public void SetUp() => TestData.EnsureNpcLoaded();

        static Unit SpawnLeiHeng(Simulation sim, int team, Vector2 pos)
        {
            var kv = HeroData.Hero(Loadouts.LeiHengHero);
            return sim.Spawn(team, pos, Kv1.Float(kv, "StatusHealth", 2000f), Kv1.Float(kv, "MovementSpeed", 315f), Loadouts.LeiHeng);
        }

        static byte[] Snapshot(Simulation sim)
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream)) sim.WriteState(w);
            return stream.ToArray();
        }

        static void Restore(Simulation sim, byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes))) sim.ReadState(r);
        }

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = (int)System.MathF.Ceiling(seconds / Simulation.TickDt);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static int IndexOf<T>(Unit unit) where T : Ability
        {
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is T) return i;
            return -1;
        }

        [Test]
        public void Reload_StartsWith6Rounds_20sCooldown_RequiresFullCastTime_AndAbortsWhenInterrupted()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var d = LeiHengD.Of(lh);
            Assert.IsNotNull(d);
            Assert.AreEqual(6, d.Ammo);
            Assert.AreEqual(LeiHengAmmoKind.Tigermark, d.LoadedKind);
            Assert.AreEqual(1.1f, d.CastTime, 1e-4f);
            Assert.AreEqual(20f, d.Cooldown, 1e-4f);

            d.Ammo = 1;
            int dSlot = Loadouts.Slots(Loadouts.LeiHeng)[3]; // D slot
            sim.Apply(lh, Order.Cast(dSlot, Vector2.Zero));
            StepSeconds(sim, 0.55f); // halfway through 1.1s cast
            Assert.AreEqual(1, d.Ammo, "Partial reload cast must not refill ammo early.");

            // Stun interrupts before 1.1s -> aborts without refilling!
            var enemy = SpawnLeiHeng(sim, 1, new Vector2(400f, 0f));
            sim.ApplyModifier<StunModifier>(lh, enemy, 0.5f);
            StepSeconds(sim, 0.6f);
            Assert.AreEqual(1, d.Ammo, "Interrupted reload must abort without partial refill.");

            // Complete full 1.1s reload -> refills 6/6 and starts 20s CD
            d.CooldownRemaining = 0f;
            sim.Apply(lh, Order.Cast(dSlot, Vector2.Zero));
            StepSeconds(sim, 1.2f);
            Assert.AreEqual(6, d.Ammo);
            Assert.AreEqual(LeiHengAmmoKind.Tigermark, d.LoadedKind);
            Assert.Greater(d.CooldownRemaining, 18.5f, "Reload must put D on 20 s cooldown.");
        }

        [Test]
        public void TigermarkRounds_BoostDashSpeedBy30Percent_ApplyBurnDot_AndSpendOnePerHit()
        {
            var sim = new Simulation();
            var lhAmmo = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var lhDry = SpawnLeiHeng(sim, 0, new Vector2(0f, 600f));
            var enemyAmmo = sim.Spawn(1, new Vector2(550f, 0f), 3000f, 300f, Loadouts.Proto);
            var enemyDry = sim.Spawn(1, new Vector2(550f, 600f), 3000f, 300f, Loadouts.Proto);

            var dDry = LeiHengD.Of(lhDry);
            dDry.Ammo = 0;
            dDry.LoadedKind = LeiHengAmmoKind.None;

            sim.Apply(lhAmmo, Order.Cast(0, new Vector2(1200f, 0f)));
            sim.Apply(lhDry, Order.Cast(0, new Vector2(1200f, 600f)));

            // Full 1.0s charge on both -> capture dash speed on first dash tick
            float speedWithAmmo = 0f, speedWithoutAmmo = 0f;
            for (int t = 0; t < 75; t++)
            {
                sim.Step();
                if (lhAmmo.Dash != null && speedWithAmmo <= 0f) speedWithAmmo = lhAmmo.Dash.Speed;
                if (lhDry.Dash != null && speedWithoutAmmo <= 0f) speedWithoutAmmo = lhDry.Dash.Speed;
            }
            Assert.Greater(speedWithAmmo, 0f);
            Assert.Greater(speedWithoutAmmo, 0f);
            Assert.AreEqual(1.30f, speedWithAmmo / speedWithoutAmmo, 0.01f, "Tigermark Round must boost dash speed by +30%.");
            Assert.AreEqual(5, LeiHengD.Of(lhAmmo).Ammo, "Q dash must spend 1 Tigermark Round.");

            StepSeconds(sim, 0.5f);
            var burn = BurnModifier.Of(enemyAmmo);
            Assert.IsNotNull(burn, "Hit with Tigermark Round must apply Burn.");
            Assert.AreEqual(LeiHengD.Of(lhAmmo).BurnDpsPerStack, burn.DpsPerStack, 1e-4f, "Burn DPS per stack must match LeiHengD KV.");
            Assert.IsNull(BurnModifier.Of(enemyDry), "Hit without Tigermark Round must not apply Burn.");
            Assert.AreEqual(1, TremorModifier.Of(enemyAmmo)?.Stacks ?? 0, "Q dash hit must apply 1 Tremor.");
            Assert.AreEqual(1, TremorModifier.Of(enemyDry)?.Stacks ?? 0, "Dry Q dash hit must still apply 1 Tremor.");

            float hpAfterHit = enemyAmmo.Health;
            StepSeconds(sim, 1.1f);
            Assert.Less(enemyAmmo.Health, hpAfterHit - 10f, "Burn must deal periodic DoT damage per stack.");
            Assert.Less(enemyAmmo.Health, enemyDry.Health, "Faster Tigermark dash + Burn must deal strictly more damage.");
        }

        [Test]
        public void Tremor_EverySkillHitApplies1_AndEAndRDetonateBurst()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 8000f, 300f, Loadouts.Proto);

            // Close Q (2 hits) -> 2 Tremor
            sim.Apply(lh, Order.Cast(0, enemy.Position));
            StepSeconds(sim, 0.7f);
            Assert.AreEqual(2, TremorModifier.Of(enemy)?.Stacks ?? 0, "Close Q (2 hits) must apply 2 Tremor.");

            // Close W (3 hits) -> +3 Tremor = 5 Tremor
            enemy.Position = lh.Position + new Vector2(160f, 0f);
            int wSlot = Loadouts.Slots(Loadouts.LeiHeng)[1];
            sim.Apply(lh, Order.Cast(wSlot, enemy.Position));
            StepSeconds(sim, 1.0f);
            Assert.AreEqual(5, TremorModifier.Of(enemy)?.Stacks ?? 0, "Close W (3 hits) must apply 3 Tremor.");

            // Distant Q dash + Q recast -> +2 Tremor = 7 Tremor
            LeiHengQ.Of(lh).CooldownRemaining = 0f;
            lh.Position = Vector2.Zero;
            enemy.Position = new Vector2(520f, 0f);
            sim.Apply(lh, Order.Cast(0, new Vector2(1200f, 0f)));
            StepSeconds(sim, 0.55f);
            sim.Apply(lh, Order.Cast(0, new Vector2(1200f, 0f)));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(6, TremorModifier.Of(enemy)?.Stacks ?? 0, "Q dash hit must add 1 Tremor.");
            lh.Position = enemy.Position - new Vector2(140f, 0f);
            sim.Apply(lh, Order.Cast(0, enemy.Position)); // Q recast
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(7, TremorModifier.Of(enemy)?.Stacks ?? 0, "Q recast hit must add 1 Tremor.");

            // E (3 hits): hits 1-2 add +1 each, hit 3 adds +1 and bursts Tremor into Stun!
            enemy.Position = lh.Position + new Vector2(160f, 0f);
            int eIdx = IndexOf<LeiHengE>(lh);
            sim.Apply(lh, Order.Cast(eIdx, enemy.Position));
            StepSeconds(sim, 1.2f);
            Assert.IsNull(TremorModifier.Of(enemy), "E Hit 3 must detonate Tremor Burst.");
            Assert.IsTrue(enemy.IsStunned, "E Tremor Burst must stun the target.");

            // Clear stun + E knockup, seed 2 Tremor, then R inner slam (+1 Tremor -> burst 3 stacks = 0.45s stun)
            // and check outer blast enemy gets +1 Tremor without bursting
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            enemy.Knockback = null;
            LeiHengD.Of(lh).LoadFullCylinder(lh, LeiHengAmmoKind.Tigermark);
            LeiHengD.Of(lh).AddTremor(sim, lh, enemy, 2);
            var outerEnemy = sim.Spawn(1, new Vector2(lh.Position.X + 800f + 350f, lh.Position.Y), 8000f, 300f, Loadouts.Proto);
            enemy.Position = new Vector2(lh.Position.X + 800f, lh.Position.Y);
            int rIdx = IndexOf<LeiHengR>(lh);
            sim.Apply(lh, Order.Cast(rIdx, enemy.Position));
            StepSeconds(sim, 1.5f);
            Assert.IsNull(TremorModifier.Of(enemy), "R inner slam must detonate Tremor Burst.");
            Assert.IsTrue(enemy.IsStunned, "R Tremor Burst must stun inner slam target.");
            Assert.AreEqual(1, TremorModifier.Of(outerEnemy)?.Stacks ?? 0, "R outer blast must apply 1 Tremor without bursting.");

            // Distant W dash + W recast (2 slashes) -> +3 Tremor total on fresh enemy
            lh.Position = new Vector2(0f, 1500f);
            var enemyW = sim.Spawn(1, new Vector2(520f, 1500f), 8000f, 300f, Loadouts.Proto);
            LeiHengW.Of(lh).CooldownRemaining = 0f;
            sim.Apply(lh, Order.Cast(wSlot, new Vector2(1200f, 1500f)));
            StepSeconds(sim, 0.55f);
            sim.Apply(lh, Order.Cast(wSlot, new Vector2(1200f, 1500f)));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(1, TremorModifier.Of(enemyW)?.Stacks ?? 0, "W dash hit must add 1 Tremor.");
            lh.Position = enemyW.Position - new Vector2(140f, 0f);
            sim.Apply(lh, Order.Cast(wSlot, enemyW.Position)); // W recast (2 slashes)
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(3, TremorModifier.Of(enemyW)?.Stacks ?? 0, "W recast (2 slashes) must add 2 Tremor.");
        }

        [Test]
        public void Chachihu_InnerStrength_ResetsAfter10sOutOfCombat_NotExtendedByItemsOrBurn()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 8000f, 300f, Loadouts.Proto);
            var f = LeiHengF.Of(lh);

            // Earn 2 stacks from own skill damage
            sim.ApplyDamage(lh, enemy, 50f);
            sim.ApplyDamage(lh, enemy, 50f);
            Assert.AreEqual(2, f.EarnedStacks);

            // Advance 6 s -> still active, then apply Burn DoT + use PigBrick, FatePig (also self-damages), and GuardCharm
            StepSeconds(sim, 6.0f);
            Assert.AreEqual(2, f.EarnedStacks);
            LeiHengD.Of(lh).ApplyBurn(sim, lh, enemy, 4);

            Assert.IsTrue(sim.TryAddItem(lh, ItemId.PigBrick));
            Assert.IsTrue(sim.TryAddItem(lh, ItemId.FatePig));
            Assert.IsTrue(sim.TryAddItem(lh, ItemId.GuardCharm));
            sim.UseItem(lh, lh.FindItemSlot(ItemId.GuardCharm));
            sim.UseItem(lh, lh.FindItemSlot(ItemId.PigBrick), enemy.Position, enemy.Id);
            sim.UseItem(lh, lh.FindItemSlot(ItemId.FatePig), lh.Position + new Vector2(60f, 0f));

            // Step 3.5 s (9.5 s total since last real skill hit): PigBrick + FatePig + Burn all hit, must neither grant stacks nor reset timer
            StepSeconds(sim, 3.5f);
            Assert.AreEqual(2, f.EarnedStacks, "Items and Burn DoT must not grant Inner Strength stacks.");
            Assert.Greater(f.OutOfCombatTime, 9.0f, "Items (including self-damaging FatePig) and Burn DoT must not reset out-of-combat timer.");

            // Step another 1.0 s (past 10 s total) -> earned stacks reset to 0!
            StepSeconds(sim, 1.0f);
            Assert.AreEqual(0, f.EarnedStacks, "Earned Inner Strength stacks must reset after 10 s out of combat.");

            // Re-earn 1 stack at full HP, wait 7 s, hit with own skill -> refreshes timer past 10 s total
            lh.Health = lh.MaxHealth;
            sim.ApplyDamage(lh, enemy, 50f);
            Assert.AreEqual(1, f.EarnedStacks);
            StepSeconds(sim, 7.0f);
            sim.ApplyDamage(lh, enemy, 50f);
            StepSeconds(sim, 6.0f);
            Assert.AreEqual(2, f.EarnedStacks, "Own skill hit must refresh the 10 s Inner Strength window.");

            // Taking enemy damage at 6 s refreshes the 10 s window again
            sim.ApplyDamage(enemy, lh, 40f);
            StepSeconds(sim, 8.0f);
            Assert.AreEqual(2, f.EarnedStacks, "Taking enemy damage must refresh the 10 s Inner Strength window.");

            // 2.5 s more (10.5 s since taking damage) -> earned stacks reset to 0
            StepSeconds(sim, 2.5f);
            Assert.AreEqual(0, f.EarnedStacks, "Earned stacks must reset 10 s after last enemy damage.");
        }

        [Test]
        public void Chachihu_InnerStrength_StacksFromNonBurnDamageAndMissingHp_CapsAt15()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(500f, 0f), 8000f, 300f, Loadouts.Proto);
            var f = LeiHengF.Of(lh);
            float baseMs = lh.CurrentMoveSpeed;
            float baseStr = lh.BaseStrength;
            float baseAp = LeiHengD.AttackPower(lh);

            Assert.AreEqual(0, f.CurrentStacks(lh));
            Assert.IsNull(LeiHengInnerStrengthModifier.Of(lh));

            // Non-burn damage grants +1 stack (+7 STR, +10 MS; no OutgoingDamageMultiplier change)
            sim.ApplyDamage(lh, enemy, 50f);
            Assert.AreEqual(1, f.EarnedStacks);
            Assert.AreEqual(1, LeiHengInnerStrengthModifier.Of(lh).Stacks);
            Assert.AreEqual(baseMs + 10f, lh.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(baseStr + 7f, lh.Strength, 1e-3f);
            Assert.AreEqual(baseAp + 3.5f, LeiHengD.AttackPower(lh), 1e-3f);
            Assert.AreEqual(1f, lh.OutgoingDamageMultiplier, 1e-4f);

            // Burn DoT ticks must NOT grant Inner Strength stacks
            LeiHengD.Of(lh).ApplyBurn(sim, lh, enemy, 4);
            StepSeconds(sim, 1.2f);
            Assert.AreEqual(1, f.EarnedStacks, "Burn DoT must not grant Inner Strength stacks.");

            // Missing 40% HP adds +4 stacks (total 5 -> +35 STR, +50 MS)
            lh.Health = lh.MaxHealth * 0.60f;
            sim.Step();
            Assert.AreEqual(5, LeiHengInnerStrengthModifier.Of(lh).Stacks);
            Assert.AreEqual(baseMs + 50f, lh.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(baseStr + 35f, lh.Strength, 1e-3f);

            // Healing back to full removes missing-HP stacks while preserving earned stacks
            lh.Health = lh.MaxHealth;
            sim.Step();
            Assert.AreEqual(1, LeiHengInnerStrengthModifier.Of(lh).Stacks);

            // Total stacks cap strictly at 15 (+105 STR, +150 MS)
            for (int i = 0; i < 20; i++) sim.ApplyDamage(lh, enemy, 20f);
            lh.Health = lh.MaxHealth * 0.20f;
            sim.Step();
            Assert.AreEqual(15, LeiHengInnerStrengthModifier.Of(lh).Stacks);
            Assert.AreEqual(150f, LeiHengInnerStrengthModifier.Of(lh).MoveSpeedBonus, 1e-3f);
            Assert.AreEqual(baseMs + 150f, lh.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(baseStr + 105f, lh.Strength, 1e-3f);
            Assert.AreEqual(1f, lh.OutgoingDamageMultiplier, 1e-4f);

            // Break (KiritsuguBulletModifier) disables Inner Strength's bonus Strength and MoveSpeed cleanly
            sim.ApplyModifier<KiritsuguBulletModifier>(lh, enemy, 2f);
            Assert.AreEqual(baseStr, lh.Strength, 1e-3f, "Break must suppress Inner Strength bonus Strength.");
            Assert.AreEqual(0f, LeiHengInnerStrengthModifier.Of(lh).StrengthBonus, 1e-3f);
            Assert.AreEqual(0f, LeiHengInnerStrengthModifier.Of(lh).MoveSpeedBonus, 1e-3f);
        }

        [Test]
        public void Chachihu_Prey_BaseOncePerRound_Dispellable_NoMaster_GrantsPlus1LevelInClashes()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var targetA = sim.Spawn(1, new Vector2(600f, 0f), 3000f, 300f, Loadouts.Proto);
            var targetB = sim.Spawn(1, new Vector2(600f, 400f), 3000f, 300f, Loadouts.Proto);
            var enemyMaster = sim.SpawnMaster(targetA, Loadouts.Rin);
            Assert.IsTrue(MasterCore.Activate(sim, enemyMaster, 3f, new Vector2(500f, 150f)));
            int fIdx = IndexOf<LeiHengF>(lh);

            // Point-only order rejected; targeting Master rejected without Yellow 4
            Assert.IsFalse(sim.Apply(lh, Order.Cast(fIdx, targetA.Position)));
            Assert.IsFalse(sim.Apply(lh, Order.CastOn(fIdx, enemyMaster.Id, enemyMaster.Position)),
                "Base F must not target enemy Masters without Yellow 4.");

            // Instant unit-targeted cast applies 10 s dispellable Prey and exhausts 1x/round usage
            Assert.IsTrue(sim.Apply(lh, Order.CastOn(fIdx, targetA.Id, targetA.Position)));
            Assert.IsNull(lh.Casting, "F Prey cast must be instant.");
            var preyA = LeiHengPreyModifier.Of(targetA);
            Assert.IsNotNull(preyA);
            Assert.AreEqual(10f, preyA.Remaining, 0.05f);
            Assert.IsTrue(LeiHengF.Of(lh).UsedThisRound, "Base F must be once per round.");
            Assert.IsTrue(LeiHengF.Of(lh).IsExhausted(sim, lh));

            // Second cast in same round rejected even with CD cleared
            LeiHengF.Of(lh).CooldownRemaining = 0f;
            Assert.IsFalse(sim.Apply(lh, Order.CastOn(fIdx, targetB.Id, targetB.Position)),
                "Base F must not be castable twice in one round.");

            // Base Prey IS dispellable
            sim.Dispel(targetA, strong: false, buffs: false, debuffs: true);
            Assert.IsNull(LeiHengPreyModifier.Of(targetA), "Base Prey must be dispellable.");

            // Reset round usage -> reapply on targetB and verify +1 LVL advantage in clashes
            sim.ResetOncePerRound(lh);
            Assert.IsTrue(sim.Apply(lh, Order.CastOn(fIdx, targetB.Id, targetB.Position)));
            Assert.IsNotNull(LeiHengPreyModifier.Of(targetB));

            sim.ApplyDefense(targetB, targetB, level: 1, duration: 3f, angle: 360f, ParryKind.None);
            var defVsPrey = sim.ResolveDefense(targetB, attackLevel: 1, Vector2.UnitX, lh.Position, canParry: false, out _, attacker: lh);
            Assert.AreEqual(DefenseResult.Pierced, defVsPrey, "Prey must raise Lei Heng's attack level by +1 against marked target.");

            sim.ApplyDefense(targetA, targetA, level: 1, duration: 3f, angle: 360f, ParryKind.None);
            var defVsUnmarked = sim.ResolveDefense(targetA, attackLevel: 1, Vector2.UnitX, lh.Position, canParry: false, out _, attacker: lh);
            Assert.AreEqual(DefenseResult.Blocked, defVsUnmarked);

            lh.Position = Vector2.Zero;
            targetB.Position = new Vector2(200f, 0f);
            var dashParams = DashParams.Default(100f);
            dashParams.Level = 1;
            dashParams.Duration = 0.5f;
            sim.StartDash(lh, LeiHengQ.Of(lh), new Vector2(600f, 0f), 1500f, dashParams);
            sim.StartDash(targetB, targetB.Abilities[0], new Vector2(-400f, 0f), 1500f, dashParams);
            StepSeconds(sim, 0.15f);
            Assert.IsNotNull(lh.Dash, "Lei Heng's LVL 1 dash must win clash against Prey's LVL 1 dash.");
            Assert.IsNull(targetB.Dash, "Prey's LVL 1 dash must be cancelled by Lei Heng's +1 LVL advantage.");
        }

        [Test]
        public void Q_And_W_ChargedDash_Min05Max10_FasterDealsMoreDamage_PiercesAll_AndStopsOnAnySkill()
        {
            // 1. Charge bounds (min 0.5s queued release vs full 1.0s) & speed-scaled damage
            var sim1 = new Simulation();
            var lhMin = SpawnLeiHeng(sim1, 0, Vector2.Zero);
            var enemyMin = sim1.Spawn(1, new Vector2(550f, 0f), 4000f, 300f, Loadouts.Proto);
            var enemyMin2 = sim1.Spawn(1, new Vector2(750f, 0f), 4000f, 300f, Loadouts.Proto);

            sim1.Apply(lhMin, Order.Cast(0, new Vector2(1200f, 0f)));
            StepSeconds(sim1, 0.25f);
            sim1.Apply(lhMin, Order.Cast(0, new Vector2(1200f, 0f))); // early press before 0.5s queues release
            StepSeconds(sim1, 0.15f); // 0.40s total -> must still be charging!
            Assert.IsNull(lhMin.Dash, "Q must not release before 0.5 s minimum charge.");
            StepSeconds(sim1, 0.14f); // past 0.50s -> launched!
            Assert.IsNotNull(lhMin.Dash, "Queued Q release must launch right at 0.5 s.");
            float minDashSpeed = lhMin.Dash.Speed;

            // RMB Move must NOT stop Q dash
            sim1.Apply(lhMin, Order.Move(new Vector2(-500f, 0f)));
            Assert.IsNotNull(lhMin.Dash, "Move order must not cancel Q dash.");

            StepSeconds(sim1, 0.5f);
            float dmgMin = 4000f - enemyMin.Health;
            Assert.Greater(dmgMin, 0f);
            Assert.Less(enemyMin2.Health, 4000f, "Q dash must pierce through ALL enemies along its path.");

            // Full 1.0s charge on fresh sim -> faster speed & strictly higher damage
            var sim2 = new Simulation();
            var lhMax = SpawnLeiHeng(sim2, 0, Vector2.Zero);
            var enemyMax = sim2.Spawn(1, new Vector2(550f, 0f), 4000f, 300f, Loadouts.Proto);
            sim2.Apply(lhMax, Order.Cast(0, new Vector2(1200f, 0f)));
            float maxDashSpeed = 0f;
            for (int t = 0; t < 75; t++)
            {
                sim2.Step();
                if (lhMax.Dash != null && maxDashSpeed <= 0f) maxDashSpeed = lhMax.Dash.Speed;
            }
            StepSeconds(sim2, 0.4f);
            float dmgMax = 4000f - enemyMax.Health;
            Assert.Greater(maxDashSpeed, minDashSpeed * 1.5f, "Full 1.0 s charge must produce a much faster dash.");
            Assert.Greater(dmgMax, dmgMin * 1.3f, "Faster dash must deal strictly more damage.");

            // 2. Pressing Q recast mid-dash stops dash at current point and does 1 slash; pressing W recast mid-W-dash stops dash and does 2 slashes!
            var sim3 = new Simulation();
            var lh3 = SpawnLeiHeng(sim3, 0, Vector2.Zero);
            var enemy3 = sim3.Spawn(1, new Vector2(420f, 0f), 5000f, 300f, Loadouts.Proto);
            int wSlot = Loadouts.Slots(Loadouts.LeiHeng)[1]; // W slot (index 2)
            sim3.Apply(lh3, Order.Cast(wSlot, new Vector2(1200f, 0f)));
            StepSeconds(sim3, 0.55f);
            sim3.Apply(lh3, Order.Cast(wSlot, new Vector2(1200f, 0f))); // release W dash
            sim3.Step();
            sim3.Step();
            Assert.IsNotNull(lh3.Dash);
            Vector2 midDashPos = lh3.Position;
            Assert.Less(midDashPos.X, 400f);

            // Press W recast mid-dash (even with WithNoCancel!) -> stops dash right here and starts 2-slash recast!
            Assert.IsTrue(sim3.Apply(lh3, Order.Cast(wSlot, enemy3.Position).WithNoCancel()));
            Assert.IsNull(lh3.Dash, "Pressing recast mid-dash must stop the dash at the current point.");
            Assert.IsInstanceOf<LeiHengWRecast>(lh3.Casting);

            int ammoBeforeRecast = LeiHengD.Of(lh3).Ammo;
            StepSeconds(sim3, 0.55f);
            Assert.AreEqual(ammoBeforeRecast - 2, LeiHengD.Of(lh3).Ammo, "W recast must perform 2 slashes, spending 2 rounds.");
        }

        [Test]
        public void Q_And_W_CloseRangeAltCast_ExecutesMeleeSeriesWithoutDashing()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(180f, 0f), 6000f, 300f, Loadouts.Proto);
            var d = LeiHengD.Of(lh);

            // Q close-range: 2 slashes, no dash, spends 2 rounds
            sim.Apply(lh, Order.Cast(0, enemy.Position));
            Assert.AreEqual(LeiHengSlashCastMode.CloseFlurry, LeiHengQ.Of(lh).ActiveCastMode);
            bool dashedDuringQ = false;
            for (int t = 0; t < 40; t++)
            {
                sim.Step();
                if (lh.Dash != null) dashedDuringQ = true;
            }
            Assert.IsFalse(dashedDuringQ, "Close-range Q must not dash.");
            Assert.AreEqual(4, d.Ammo, "Close-range Q must execute 2 slashes, spending 2 rounds.");
            Assert.IsFalse(LeiHengQ.Of(lh).RecastOpen, "Close-range Q must not open dash recast.");

            // W close-range: 3 slashes, no dash, spends 3 rounds
            enemy.Position = lh.Position + new Vector2(160f, 0f);
            int wSlot = Loadouts.Slots(Loadouts.LeiHeng)[1];
            sim.Apply(lh, Order.Cast(wSlot, enemy.Position));
            Assert.AreEqual(LeiHengSlashCastMode.CloseFlurry, LeiHengW.Of(lh).ActiveCastMode);
            bool dashedDuringW = false;
            for (int t = 0; t < 60; t++)
            {
                sim.Step();
                if (lh.Dash != null) dashedDuringW = true;
            }
            Assert.IsFalse(dashedDuringW, "Close-range W must not dash.");
            Assert.AreEqual(1, d.Ammo, "Close-range W must execute 3 slashes, spending 3 rounds.");
        }

        [Test]
        public void TanglecleaverR_HighCastPoint_RaisedRange_SpendsAllRounds_AndLeapsOverBuildings()
        {
            // Build a 24x24 arena grid (cell=64 -> 1536x1536) with a solid building wall across x=[384..640], y=[192..1344]
            const int w = 24, h = 24;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[(w * 2) * (h * 2)];
            System.Array.Fill(flags, MapNavGrid.NavWalkable);
            System.Array.Fill(zones, MapNavGrid.ZoneArena);
            for (int row = 3; row <= 20; row++)
                for (int col = 6; col <= 10; col++)
                    flags[row * w + col] = MapNavGrid.NavSightBlocked; // solid building footprint!
            var nav = MapNavGrid.Create(w, h, 64f, 0f, 0f, w * 2, h * 2, 32f, flags, zones, heights);

            var sim = new Simulation(isAuthority: true, nav: nav);
            var lh = SpawnLeiHeng(sim, 0, new Vector2(200f, 768f));
            var enemy = sim.Spawn(1, new Vector2(1200f, 768f), 5000f, 300f, Loadouts.Proto);
            var d = LeiHengD.Of(lh);
            var r = LeiHengR.Of(lh);
            d.Ammo = 4;

            Assert.GreaterOrEqual(r.CastTime, 0.99f, "R castpoint must be ~1.0 s.");
            Assert.GreaterOrEqual(r.LeapRange, 1300f, "R leap range must be raised.");

            int rIdx = IndexOf<LeiHengR>(lh);
            sim.Apply(lh, Order.Cast(rIdx, enemy.Position));
            StepSeconds(sim, 0.85f);
            Assert.IsFalse(r.Leaping, "R must still be in its ~1.0 s castpoint at 0.85 s.");

            StepSeconds(sim, 0.25f);
            Assert.IsTrue(r.Leaping, "R must launch after ~1.0 s castpoint.");
            Assert.AreEqual(0, d.Ammo, "R must spend ALL remaining Tigermark Rounds.");
            Assert.AreEqual(4, r.LeapRoundsSpent);

            StepSeconds(sim, 0.6f);
            Assert.IsFalse(r.Leaping);
            Assert.Greater(lh.Position.X, 950f, "R must leap straight through/over the solid building wall.");
            Assert.Less(enemy.Health, 5000f, "R slam must damage enemies on the far side of the building.");
            Assert.AreEqual(4 * r.BurnStacks, BurnModifier.Of(enemy).Stacks, "R Burn stacks must scale with rounds spent.");
        }

        [Test]
        public void TanglecleaverR_AreaHintsAndLandingProjection_ClampRangeSettleNavAndReflectAmmo()
        {
            // 24x24 grid (cell=64 -> 1536x1536) with a solid building wall across x=[384..640], y=[192..1344]
            const int w = 24, h = 24;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[(w * 2) * (h * 2)];
            System.Array.Fill(flags, MapNavGrid.NavWalkable);
            System.Array.Fill(zones, MapNavGrid.ZoneArena);
            for (int row = 3; row <= 20; row++)
                for (int col = 6; col <= 10; col++)
                    flags[row * w + col] = MapNavGrid.NavSightBlocked;
            var nav = MapNavGrid.Create(w, h, 64f, 0f, 0f, w * 2, h * 2, 32f, flags, zones, heights);

            var sim = new Simulation(isAuthority: true, nav: nav);
            var lh = SpawnLeiHeng(sim, 0, new Vector2(200f, 768f));
            var d = LeiHengD.Of(lh);
            var r = LeiHengR.Of(lh);

            d.Ammo = 3;
            Assert.AreEqual(r.BlastOuterRadius, r.OuterAreaHintFor(lh), 1e-3f, "Loaded cylinder must advertise outer blast radius.");
            d.Ammo = 0;
            Assert.AreEqual(0f, r.OuterAreaHintFor(lh), 1e-3f, "Empty cylinder must omit outer blast ring.");

            var tooClose = r.ClampAreaCenter(sim, lh, lh.Position + new Vector2(0f, 40f));
            Assert.AreEqual(r.MinLeapRange, Vector2.Distance(lh.Position, tooClose), 2f, "Aiming below MinLeapRange must clamp outward.");

            var tooFar = r.ClampAreaCenter(sim, lh, lh.Position + new Vector2(0f, 2500f));
            Assert.IsTrue(nav.IsTraversable(tooFar.X, tooFar.Y), "Clamped far aim must settle on traversable nav.");
            Assert.LessOrEqual(Vector2.Distance(lh.Position, tooFar), r.LeapRange + 64f);

            // Aiming straight into the solid building center x=512 must settle onto clear ground matching actual leap landing!
            var intoWallAim = new Vector2(512f, 768f);
            var projected = r.ClampAreaCenter(sim, lh, intoWallAim);
            Assert.IsTrue(nav.IsTraversable(projected.X, projected.Y), "Projected landing into a building must settle onto traversable nav.");

            int rIdx = IndexOf<LeiHengR>(lh);
            sim.Apply(lh, Order.Cast(rIdx, intoWallAim));
            StepSeconds(sim, 1.05f);
            Assert.IsTrue(r.Leaping, "R must launch after castpoint.");
            var activeProjected = r.ComputeActiveLandingPosition(sim, lh);
            Assert.LessOrEqual(Vector2.Distance(projected, activeProjected), 1f, "Active leap landing must match cast preview.");

            StepSeconds(sim, 0.5f);
            Assert.IsFalse(r.Leaping);
            Assert.LessOrEqual(Vector2.Distance(lh.Position, activeProjected), 2f, "Actual settled R landing must match projected indicator center.");
        }

        [Test]
        public void SavageTigerslayerCombo_Ignites1Mang_FloorsAt1HpDuringPasses_AndExecutesOn6thBlitz()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var victim = SpawnLeiHeng(sim, 1, new Vector2(450f, 0f));
            victim.Health = 350f; // Low HP so passes 1..5 would easily kill without 1 HP floor!

            var d = LeiHengD.Of(lh);
            d.Ammo = 0;
            d.LoadedKind = LeiHengAmmoKind.None;

            var combo = LeiHengCombo.Of(lh);
            Assert.AreEqual(350f, combo.Cooldown, 1e-4f);
            int gIdx = IndexOf<LeiHengCombo>(lh);
            sim.Apply(lh, Order.Cast(gIdx, victim.Position));

            // Step into windup -> verify 1 Mang stack, cylinder stays empty until capture (no free ammo on miss/windup)!
            StepSeconds(sim, 0.2f);
            var mang = MangModifier.Of(lh);
            Assert.IsNotNull(mang, "G Combo windup must ignite MangModifier.");
            Assert.AreEqual(1, mang.Stacks, "Lei Heng must only have 1 Mang ring during G Combo.");
            Assert.AreEqual(0, d.Ammo, "G Combo windup must NOT reload ammo before capturing a victim.");

            // Step into heavy FlurryPass -> victim must be held at >= 1 HP and dashes must sweep boldly across victim!
            StepSeconds(sim, 2.4f);
            Assert.IsTrue(victim.IsAlive, "Victim must survive Coins 1..5 at 1 HP floor before Coin 6 blitz.");
            Assert.GreaterOrEqual(victim.Health, 1f);
            Assert.GreaterOrEqual(combo.PassOvershoot, 500f, "Combo passes must cover wide sweeping pass-through distances.");

            // Step tick-by-tick checking far ReIgnite standoff and landing cleanly IN FRONT OF victim on AerialBlitz!
            float reIgniteDist = 0f;
            bool reachedFinisher = false;
            for (int t = 0; t < 600; t++)
            {
                sim.Step();
                if (combo.Stage == LeiHengComboStage.ReIgnite && reIgniteDist <= 0f)
                    reIgniteDist = Vector2.Distance(lh.Position, combo.VictimAnchor);
                if (combo.Stage == LeiHengComboStage.FinisherHold)
                {
                    reachedFinisher = true;
                    float landDist = Vector2.Distance(lh.Position, combo.VictimAnchor);
                    Assert.GreaterOrEqual(landDist, 150f, "6th-coin AerialBlitz must land IN FRONT OF the victim, not on top of them.");
                    Assert.LessOrEqual(landDist, 245f, "6th-coin AerialBlitz must stay within blade cleave reach of the victim.");
                    var toVictim = Vector2.Normalize(combo.VictimAnchor - lh.Position);
                    Assert.Greater(Vector2.Dot(lh.Facing, toVictim), 0.90f, "Lei Heng must face the victim on 6th-coin landing.");
                    Assert.IsTrue(combo.LastFinisherLethal, "Low-HP victim must flag LastFinisherLethal for vertical bisection.");
                    break;
                }
            }
            Assert.GreaterOrEqual(reIgniteDist, 550f, "Pre-jump Coin 5 must dash Lei Heng far away for a sweeping forward jump arc.");
            Assert.IsTrue(reachedFinisher, "G Combo must reach FinisherHold after AerialBlitz.");

            // Finish FinisherHold -> victim dies on Coin 6 detonation, all Savage rounds spent, and Mang cleans up!
            StepSeconds(sim, 1.4f);
            Assert.IsFalse(victim.IsAlive, "Coin 6 Aerial Blitz + Tremor - Scorch must execute the low-HP victim.");
            Assert.IsFalse(combo.Active);
            Assert.AreEqual(0, d.Ammo, "6-coin G combo attacks must completely spend all Savage Tigermark Rounds.");
            Assert.AreEqual(LeiHengAmmoKind.None, d.LoadedKind);
            Assert.IsNull(MangModifier.Of(lh), "Combo Mang ring must clean up once G Combo ends.");
        }

        [Test]
        public void SavageTigerslayerCombo_NonLethalFinisher_KnocksBackSurvivingVictim()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var victim = SpawnLeiHeng(sim, 1, new Vector2(450f, 0f));
            victim.MaxHealth = victim.Health = 8000f;

            var combo = LeiHengCombo.Of(lh);
            Assert.AreEqual(350f, combo.Cooldown, 1e-4f);
            int gIdx = IndexOf<LeiHengCombo>(lh);
            sim.Apply(lh, Order.Cast(gIdx, victim.Position));

            Vector2 anchor = victim.Position;
            bool reachedFinisher = false;
            for (int t = 0; t < 720; t++)
            {
                sim.Step();
                if (combo.Stage == LeiHengComboStage.FinisherHold)
                {
                    reachedFinisher = true;
                    anchor = combo.VictimAnchor;
                    Assert.IsTrue(victim.IsAlive, "High-HP victim must survive Coin 6 finisher.");
                    Assert.IsFalse(combo.LastFinisherLethal, "Surviving victim must not flag LastFinisherLethal.");
                    Assert.IsNotNull(victim.Knockback, "Surviving victim must be knocked back on Coin 6 impact.");
                    break;
                }
            }
            Assert.IsTrue(reachedFinisher, "G Combo must reach FinisherHold.");

            StepSeconds(sim, 0.55f);
            float pushedDist = Vector2.Distance(victim.Position, anchor);
            Assert.GreaterOrEqual(pushedDist, 320f, "Non-lethal Coin 6 finisher must noticeably push the surviving enemy back.");
        }

        [Test]
        public void SavageTigerslayerCombo_CapturesEnemiesAlongPassLine_SparesSideOffLine_AndGuaranteesFinisherOnHeld()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var ally = SpawnLeiHeng(sim, 0, new Vector2(620f, 0f)); // on the pass line, must be ignored
            var primary = SpawnLeiHeng(sim, 1, new Vector2(450f, 0f));
            var onLineTank = SpawnLeiHeng(sim, 1, new Vector2(830f, 40f)); // 380u behind primary along +X pass line (outside 280u crater, inside Coin 2's +540u dash line!)
            var sideOffLine = SpawnLeiHeng(sim, 1, new Vector2(450f, 210f)); // 210u sideways off the 150u half-width line (must NOT be captured on Coins 1..5, though inside 280u Coin 6 crater)
            var outsideAll = SpawnLeiHeng(sim, 1, new Vector2(450f, 305f)); // 305u sideways: outside both 150u line and 280u crater
            var lateRunner = SpawnLeiHeng(sim, 1, new Vector2(700f, -380f)); // starts off-line, walks across the pass line mid-flurry

            primary.Health = 320f;
            onLineTank.MaxHealth = onLineTank.Health = 8000f;
            sideOffLine.MaxHealth = sideOffLine.Health = 8000f;
            lateRunner.Health = 320f;
            float allyStartHp = ally.Health;
            float outsideStartHp = outsideAll.Health;

            var combo = LeiHengCombo.Of(lh);
            Assert.AreEqual(350f, combo.Cooldown, 1e-4f);
            int gIdx = IndexOf<LeiHengCombo>(lh);
            sim.Apply(lh, Order.Cast(gIdx, primary.Position));

            // Wait until Rush hits primary -> primary is held; sideOffLine (210u sideways) & onLineTank (380u ahead) not captured yet.
            bool capturedStart = false;
            for (int t = 0; t < 120; t++)
            {
                sim.Step();
                if (combo.Stage == LeiHengComboStage.FlurryPause) { capturedStart = true; break; }
            }
            Assert.IsTrue(capturedStart, "Combo must enter FlurryPause after capturing primary.");
            Assert.IsTrue(LeiHengCombo.HasComboHoldFrom(primary, lh));
            Assert.IsFalse(LeiHengCombo.HasComboHoldFrom(sideOffLine, lh), "Enemy 210u sideways off the pass line must NOT be captured.");
            Assert.IsFalse(LeiHengCombo.HasComboHoldFrom(outsideAll, lh), "Enemy 305u sideways must not be captured.");
            Assert.IsFalse(LeiHengCombo.HasComboHoldFrom(ally, lh), "Ally on pass line must never be captured.");

            // Walk lateRunner across the pass line (at x=700, y=0) mid-combo!
            sim.Apply(lateRunner, Order.Move(new Vector2(700f, 0f)));
            bool onLineCaptured = false;
            bool sideEverHeld = false;
            bool lateCaptured = false;
            bool reachedFinisher = false;
            int cueForPrimary = 0, cueForLate = 0;
            float sideHpBeforeFinisher = sideOffLine.Health;
            Vector2 tankPosBeforeFinisher = onLineTank.Position;
            for (int t = 0; t < 720; t++)
            {
                sim.Step();
                if (!onLineCaptured && LeiHengCombo.HasComboHoldFrom(onLineTank, lh))
                    onLineCaptured = true;
                if (LeiHengCombo.HasComboHoldFrom(sideOffLine, lh))
                    sideEverHeld = true;
                if (combo.Stage == LeiHengComboStage.ReIgnite)
                    sideHpBeforeFinisher = sideOffLine.Health;
                if (!lateCaptured && LeiHengCombo.HasComboHoldFrom(lateRunner, lh))
                {
                    lateCaptured = true;
                    Assert.IsTrue(lateRunner.IsAlive, "Late-captured enemy must be held alive during passes.");
                }
                if (combo.Stage == LeiHengComboStage.FinisherHold)
                {
                    reachedFinisher = true;
                    for (int e = 0; e < sim.Events.Count; e++)
                    {
                        var ev = sim.Events[e];
                        if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == lh.Id && ev.AbilityIndex == gIdx)
                        {
                            if (ev.SecondaryId == primary.Id) cueForPrimary++;
                            if (ev.SecondaryId == lateRunner.Id) cueForLate++;
                        }
                    }
                    break;
                }
            }

            Assert.IsTrue(onLineCaptured, "Enemy standing on Coin 2's dash line (+380u) must be captured by the pass.");
            Assert.IsFalse(sideEverHeld, "Enemy standing 210u sideways off the dash line must never be captured by Coins 1..5.");
            Assert.AreEqual(8000f, sideHpBeforeFinisher, 1e-3f, "Off-line enemy must take zero pass damage during Coins 1..5.");
            Assert.Less(sideOffLine.Health, 8000f, "Off-line enemy inside 280u crater still takes Coin 6 crater slam.");
            Assert.IsTrue(lateCaptured, "Enemy walking onto the pass line mid-flurry must get pulled into the hold.");
            Assert.IsTrue(reachedFinisher, "Combo must complete into FinisherHold.");
            Assert.IsFalse(primary.IsAlive, "Primary low-HP victim must die on Coin 6.");
            Assert.IsFalse(lateRunner.IsAlive, "Late-captured low-HP enemy along the line must receive guaranteed Coin 6 finisher and die.");
            Assert.GreaterOrEqual(cueForPrimary, 1, "Primary lethal kill must emit AbilityCue for 3D bisection.");
            Assert.GreaterOrEqual(cueForLate, 1, "Secondary line-captured lethal kill must also emit AbilityCue for 3D bisection.");
            Assert.IsTrue(onLineTank.IsAlive, "High-HP on-line enemy must survive Coin 6.");
            Assert.Less(onLineTank.Health, 8000f, "On-line enemy captured 380u away (outside 280u crater) must still take guaranteed Coin 6 finisher.");
            Assert.IsNotNull(onLineTank.Knockback, "Surviving line-captured enemy must be knocked back & up on Coin 6.");
            Assert.IsFalse(LeiHengCombo.HasComboHoldFrom(onLineTank, lh), "Combo hold must clear from all victims on finisher.");
            Assert.AreEqual(allyStartHp, ally.Health, 1e-3f, "Ally on pass line must take no damage.");
            Assert.AreEqual(outsideStartHp, outsideAll.Health, 1e-3f, "Enemy 305u sideways outside both line and crater must take no damage.");

            StepSeconds(sim, 0.55f);
            Assert.GreaterOrEqual(Vector2.Distance(onLineTank.Position, tankPosBeforeFinisher), 300f, "Surviving line-captured victim must travel along finisher knockback.");
        }

        [Test]
        public void SavageTigerslayerCombo_CapturesActiveMaster_PreventsReturnDuringFlurry_AndDownsWithBisectionCue()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemyHero = SpawnLeiHeng(sim, 1, new Vector2(1800f, 0f));
            var enemyMaster = sim.SpawnMaster(enemyHero, Loadouts.Rin);

            // Manifest Master directly in front of Lei Heng with a short return timer already held by a stun
            Assert.IsTrue(MasterCore.Activate(sim, enemyMaster, 0.4f, new Vector2(450f, 0f)));
            sim.ApplyModifier<StunModifier>(enemyMaster, lh, 1.0f);
            enemyMaster.Health = 350f;

            var combo = LeiHengCombo.Of(lh);
            Assert.AreEqual(350f, combo.Cooldown, 1e-4f);
            int gIdx = IndexOf<LeiHengCombo>(lh);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(gIdx, enemyMaster.Position)));

            // Windup (0.72 s) + Rush contact (~0.10 s) happens before the 1.0 s stun expires -> Master must be captured!
            bool captured = false;
            for (int t = 0; t < 120; t++)
            {
                sim.Step();
                if (combo.Stage == LeiHengComboStage.FlurryPause && combo.VictimId == enemyMaster.Id) { captured = true; break; }
            }
            Assert.IsTrue(captured, "Lei Heng G Rush must capture an active enemy Master as primary target.");
            Assert.AreEqual(MasterState.Active, enemyMaster.MasterState);
            Assert.IsTrue(LeiHengCombo.HasComboHoldFrom(enemyMaster, lh));

            // Advance past the original 1.0 s stun -> ComboHold must keep Master Active on the field and >= 2 HP during Coins 1..5!
            StepSeconds(sim, 2.2f);
            Assert.AreEqual(MasterState.Active, enemyMaster.MasterState, "Pinned Master must not park/disappear during combo passes.");
            Assert.GreaterOrEqual(enemyMaster.Health, 1.5f, "Non-lethal passes must not down Master early.");

            // Finish Coin 6 -> Master must be Downed and emit AbilityCue for 3D bisection!
            bool reachedFinisher = false;
            int cueCount = 0;
            for (int t = 0; t < 600; t++)
            {
                sim.Step();
                if (combo.Stage == LeiHengComboStage.FinisherHold)
                {
                    reachedFinisher = true;
                    for (int e = 0; e < sim.Events.Count; e++)
                    {
                        var ev = sim.Events[e];
                        if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == lh.Id && ev.AbilityIndex == gIdx && ev.SecondaryId == enemyMaster.Id)
                            cueCount++;
                    }
                    break;
                }
            }
            Assert.IsTrue(reachedFinisher, "Combo on Master must reach FinisherHold.");
            Assert.AreEqual(MasterState.Downed, enemyMaster.MasterState, "Lethal Coin 6 must down the Master.");
            Assert.IsTrue(combo.LastFinisherLethal, "Downing a Master must set LastFinisherLethal.");
            Assert.GreaterOrEqual(cueCount, 1, "Downing a Master must emit AbilityCue for 3D vertical bisection.");
        }

        [Test]
        public void Snapshot_RoundTripsFullLeiHengState()
        {
            var server = new Simulation();
            var lh = SpawnLeiHeng(server, 0, Vector2.Zero);
            var enemy = SpawnLeiHeng(server, 1, new Vector2(520f, 0f));

            int fIdx = IndexOf<LeiHengF>(lh);
            Assert.IsTrue(server.Apply(lh, Order.CastOn(fIdx, enemy.Id, enemy.Position)));
            server.ApplyDamage(lh, enemy, 50f); // earns 1 Inner Strength stack
            LeiHengD.Of(lh).ApplyBurn(server, lh, enemy, 3);
            StepSeconds(server, 0.4f); // advance Inner Strength OutOfCombatTime so it's non-zero in snapshot

            // Start Q charge & queue early release
            server.Apply(lh, Order.Cast(0, enemy.Position));
            StepSeconds(server, 0.2f);
            server.Apply(lh, Order.Cast(0, enemy.Position)); // sets ReleaseQueued = true

            var mirror = new Simulation(isAuthority: false);
            var bytes = Snapshot(server);
            Restore(mirror, bytes);

            CollectionAssert.AreEqual(bytes, Snapshot(mirror), "Lei Heng charge + Prey + InnerStrength + Burn state must round-trip byte-for-byte.");

            // Also round-trip mid-W-recast 2nd slash pending state!
            StepSeconds(server, 0.36f); // Q launches
            int wSlot = Loadouts.Slots(Loadouts.LeiHeng)[1];
            Assert.IsTrue(server.Apply(lh, Order.Cast(wSlot, enemy.Position))); // stops Q dash, starts W charge
            StepSeconds(server, 0.55f);
            server.Apply(lh, Order.Cast(wSlot, enemy.Position)); // W launches
            server.Step();
            server.Apply(lh, Order.Cast(wSlot, enemy.Position)); // stops W dash, starts W recast
            StepSeconds(server, 0.20f); // past 0.14s cast -> PendingSecondSlash = true!
            Assert.IsTrue(LeiHengWRecast.Of(lh).PendingSecondSlash);

            var bytes2 = Snapshot(server);
            var mirror2 = new Simulation(isAuthority: false);
            Restore(mirror2, bytes2);
            CollectionAssert.AreEqual(bytes2, Snapshot(mirror2), "Lei Heng mid-W-recast state must round-trip byte-for-byte.");

            // Round-trip all new talent states (Red 1 Shin, Red 2 Overheat, Capo IIII defense/counter, Winged Tiger T, TremorFlavor, Prey trap)
            var s3 = new Simulation();
            var lh3 = SpawnLeiHeng(s3, 0, Vector2.Zero);
            var en3 = SpawnLeiHeng(s3, 1, new Vector2(520f, 0f));
            var em3 = s3.SpawnMaster(en3, Loadouts.Rin);
            Assert.IsTrue(MasterCore.Activate(s3, em3, 1f, new Vector2(400f, 0f)));
            s3.AddTalentCurrency(lh3, TalentTier.Yellow, 4);
            s3.AddTalentCurrency(lh3, TalentTier.Red, 2);
            Assert.IsTrue(s3.UnlockTalent(lh3, LeiHengTalents.CapoIIII));
            Assert.IsTrue(s3.UnlockTalent(lh3, LeiHengTalents.TiantuiStarsBlade));
            Assert.IsTrue(s3.UnlockTalent(lh3, LeiHengTalents.WingedTiger));
            Assert.IsTrue(s3.UnlockTalent(lh3, LeiHengTalents.UnrelentingHunt));
            Assert.IsTrue(s3.UnlockTalent(lh3, LeiHengTalents.TiantuiStar));

            int tIdx = IndexOf<LeiHengT>(lh3);
            Assert.IsTrue(s3.Apply(lh3, Order.Cast(tIdx, new Vector2(500f, 0f)))); // spends 1 bullet -> Overheat + UsesRemaining=2
            StepSeconds(s3, 0.25f);
            Assert.IsTrue(s3.Apply(lh3, Order.CastOn(IndexOf<LeiHengF>(lh3), em3.Id, em3.Position))); // Master Prey trap
            LeiHengD.Of(lh3).AddTremor(s3, lh3, en3, 2);
            Assert.IsTrue(s3.Apply(lh3, Order.Cast(IndexOf<LeiHengD>(lh3), Vector2.Zero))); // ProjectilesOnly defense active
            StepSeconds(s3, 0.2f);

            var bytes3 = Snapshot(s3);
            var mirror3 = new Simulation(isAuthority: false);
            Restore(mirror3, bytes3);
            CollectionAssert.AreEqual(bytes3, Snapshot(mirror3), "Lei Heng full talent state must round-trip byte-for-byte.");
        }

        [Test]
        public void Red1_LeiHeng_ExtremeStrength_Regen_OnceReload_BonusTremor_Minus10Dmg_AndShinUnstoppable()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 10000f, 300f, Loadouts.Proto);
            var d = LeiHengD.Of(lh);
            var f = LeiHengF.Of(lh);
            float baseMr = lh.MagicResistance;

            sim.AddTalentCurrency(lh, TalentTier.Red, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.LeiHengRed));

            // -15% all outgoing damage
            Assert.AreEqual(0.85f, lh.OutgoingDamageMultiplier, 1e-4f, "Red 1 must reduce all outgoing damage by 15%.");

            // Extreme Strength caps at 20, grants +0.5% MR & +1.5% dash speed per stack, never decreases OOC or on heal
            for (int i = 0; i < 20; i++) sim.ApplyDamage(lh, enemy, 20f);
            lh.Health = lh.MaxHealth * 0.50f; // +5 missing HP stacks -> capped at 20!
            sim.Step();
            var es = LeiHengInnerStrengthModifier.Of(lh);
            Assert.IsNotNull(es);
            Assert.IsTrue(es.IsExtremeStrength);
            Assert.AreEqual(20, es.Stacks);
            Assert.AreEqual(baseMr + 20f * LeiHengTalents.ExtremeStrengthMrPerStack, lh.MagicResistance, 1e-4f, "Extreme Strength must grant +0.35% MR per stack (+7% max).");
            Assert.AreEqual(lh.BaseStrength + 20f * 7f, lh.Strength, 1e-3f, "Extreme Strength must grant +7 Strength per stack (+140 max).");
            Assert.AreEqual(0.85f, lh.OutgoingDamageMultiplier, 1e-4f, "Red 1 -15% must still apply cleanly without outgoing damage % from Extreme Strength.");
            Assert.AreEqual(1.30f + 20f * LeiHengTalents.ExtremeStrengthDashSpeedPctPerStack * 0.01f, LeiHengD.ComputeDashSpeedMultiplier(lh, LeiHengAmmoKind.Tigermark), 1e-4f, "+30% ammo + +21% Extreme Strength dash speed.");

            // Wait 12 s out of combat -> starts regenerating 0.7%/s after 5 s AND stacks NEVER decrease!
            float hpBeforeWait = lh.Health;
            StepSeconds(sim, 4.5f);
            Assert.AreEqual(hpBeforeWait, lh.Health, 1e-2f, "OOC regen must not start before 5 s.");
            StepSeconds(sim, 7.5f); // ~7s past the 5s delay -> ~4.9% max HP regenerated, past 10s normal Inner Strength decay!
            Assert.Greater(lh.Health, hpBeforeWait + lh.MaxHealth * 0.038f, "Must regenerate 0.7% max HP/s after 5 s OOC.");
            Assert.Less(lh.Health, hpBeforeWait + lh.MaxHealth * 0.062f, "OOC regen must stay near 0.7% max HP/s.");
            Assert.AreEqual(20, LeiHengInnerStrengthModifier.Of(lh).Stacks, "Extreme Strength must never decrease OOC or when healing.");

            // +1 bonus Tremor on every skill hit
            d.AddTremor(sim, lh, enemy, 1);
            Assert.AreEqual(2, TremorModifier.Of(enemy)?.Stacks, "Red 1 must add +1 extra Tremor on all skills.");

            // Shin awakens after 6 rounds spent (1 standard cylinder); once-per-round reload still enforces cap.
            int dIdx = IndexOf<LeiHengD>(lh);
            for (int i = 0; i < 5; i++) d.ConsumeOneRound(sim, lh);
            Assert.AreEqual(1, d.Ammo);
            Assert.IsNull(LeiHengShinModifier.Of(lh), "Shin must not activate before 6 rounds spent.");
            Assert.AreEqual(1, LeiHengQ.Of(lh).EffectiveCombatLevel(lh), "Base Q LVL stays 1 before Shin awakens.");

            d.ConsumeOneRound(sim, lh); // 6th round spent -> Shin activates!
            Assert.AreEqual(0, d.Ammo);
            var shin = LeiHengShinModifier.Of(lh);
            Assert.IsNotNull(shin, "Spending 6 rounds under Red 1 must grant Shin (心) - Tiantui Star.");
            Assert.AreEqual(LeiHengTalents.ShinDamageReductionPct * 0.01f, lh.IncomingDamageReduction, 1e-4f, "Shin must reduce incoming damage by 10.5%.");

            // Shin does not grant any combat or defense LVL bonus.
            Assert.AreEqual(0, lh.CombatLevelBonus, "Shin must not grant any combat LVL bonus.");
            Assert.AreEqual(0, lh.DefenseLevelBonus, "Shin must not boost defense levels.");
            Assert.AreEqual(1, LeiHengQ.Of(lh).EffectiveCombatLevel(lh), "Q LVL must stay 1 under Shin.");
            Assert.AreEqual(1, LeiHengW.Of(lh).EffectiveCombatLevel(lh), "W LVL must stay 1 under Shin.");
            Assert.AreEqual(2, LeiHengE.Of(lh).EffectiveCombatLevel(lh), "E LVL must stay 2 under Shin.");
            Assert.AreEqual(3, LeiHengE.Of(lh).EffectiveHit3Level(lh), "E hit 3 LVL must stay 3 under Shin.");
            Assert.AreEqual(2, LeiHengR.Of(lh).EffectiveCombatLevel(lh), "R LVL must stay 2 under Shin.");
            Assert.AreEqual(3, LeiHengCombo.Of(lh).EffectiveCombatLevel(lh), "G combo LVL must stay 3 under Shin.");

            // Reload once -> refills to 6; after spending rounds, second reload in same round is blocked.
            Assert.IsTrue(sim.Apply(lh, Order.Cast(dIdx, Vector2.Zero)));
            StepSeconds(sim, 1.2f);
            Assert.AreEqual(6, d.Ammo);
            Assert.IsTrue(d.ReloadUsedThisRound);
            d.CooldownRemaining = 0f;
            for (int i = 0; i < 4; i++) d.ConsumeOneRound(sim, lh);
            Assert.IsFalse(sim.Apply(lh, Order.Cast(dIdx, Vector2.Zero)), "Red 1 without Capo IIII can only reload once per round.");
            Assert.IsTrue(d.IsExhausted(sim, lh));

            // 20% skill lifesteal from Shin
            lh.Health = lh.MaxHealth * 0.50f;
            float hpBeforeSkill = lh.Health;
            float dealt = sim.ApplyMagicalDamage(lh, enemy, 200f);
            Assert.AreEqual(hpBeforeSkill + dealt * (LeiHengTalents.ShinSkillLifestealPct * 0.01f), lh.Health, 0.5f, "Shin must heal 14% of skill damage dealt.");

            // Unstoppable Q/W/E strikes vs interruptible ChargeDash windup
            enemy.Position = new Vector2(180f, 0f);
            int eIdx = IndexOf<LeiHengE>(lh);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(eIdx, enemy.Position)));
            StepSeconds(sim, 0.15f);
            sim.ApplyModifier<StunModifier>(lh, enemy, 0.6f); // Stun during E windup!
            StepSeconds(sim, 1.2f);
            Assert.AreEqual(0, d.Ammo, "Unstoppable E under Shin must complete hits even when stunned.");
            Assert.Less(enemy.Health, 9500f);

            // Clear stun, move enemy far away -> Q ChargeDash windup MUST still be interruptible by stun!
            sim.Dispel(lh, strong: true, buffs: false, debuffs: true);
            enemy.Position = new Vector2(900f, 0f);
            LeiHengQ.Of(lh).CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(lh, Order.Cast(0, enemy.Position)));
            Assert.AreEqual(LeiHengSlashCastMode.ChargeDash, LeiHengQ.Of(lh).ActiveCastMode);
            StepSeconds(sim, 0.2f);
            sim.ApplyModifier<StunModifier>(lh, enemy, 0.5f);
            sim.Step();
            Assert.IsNull(lh.Casting, "Dash charge windup must still be interrupted by stun even with Shin.");

            // R under Shin: 1.0 s ground windup stays interruptible, but mid-air leap ignores normal stuns and lands the slam!
            sim.Dispel(lh, strong: true, buffs: false, debuffs: true);
            int rIdx = IndexOf<LeiHengR>(lh);
            var r = LeiHengR.Of(lh);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(rIdx, enemy.Position)));
            StepSeconds(sim, 0.3f);
            sim.ApplyModifier<StunModifier>(lh, enemy, 0.3f);
            sim.Step();
            Assert.IsNull(lh.Casting, "R ground windup must remain interruptible by stun even under Shin.");

            sim.Dispel(lh, strong: true, buffs: false, debuffs: true);
            r.CooldownRemaining = 0f;
            float enemyHpBeforeR = enemy.Health;
            Assert.IsTrue(sim.Apply(lh, Order.Cast(rIdx, enemy.Position)));
            for (int t = 0; t < 80 && !r.Leaping; t++) sim.Step();
            Assert.IsTrue(r.Leaping, "R leap should start after 1.0 s windup.");
            sim.ApplyModifier<StunModifier>(lh, enemy, 0.25f); // Normal stun mid-air!
            sim.Step();
            Assert.IsTrue(r.Leaping, "Shin must keep R leap unstoppable against normal stuns.");
            for (int t = 0; t < 60 && r.Leaping; t++) sim.Step();
            Assert.IsFalse(r.Leaping);
            Assert.Less(enemy.Health, enemyHpBeforeR - 100f, "Unstoppable R leap under Shin must land slam damage despite mid-air stun.");
        }

        [Test]
        public void Red2_TiantuiStar_SavageReload_Overheat_CooldownReduction_AndAmmoLevelShift()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(550f, 0f), 8000f, 300f, Loadouts.Proto);
            var d = LeiHengD.Of(lh);

            // Base Burn cap is 20 stacks; unlocking Red 2 (Tiantui Star) raises cap by +5 to 25 (including existing Burn).
            Assert.AreEqual(20, d.EffectiveBurnMaxStacks(lh));
            d.ApplyBurn(sim, lh, enemy, 25);
            Assert.AreEqual(20, BurnModifier.Of(enemy)?.Stacks, "Base Burn must cap at 20 stacks.");

            sim.AddTalentCurrency(lh, TalentTier.Red, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.TiantuiStar));
            Assert.AreEqual(25, d.EffectiveBurnMaxStacks(lh), "Red 2 Tiantui Star must raise Burn cap by +5 (20 -> 25).");
            d.ApplyBurn(sim, lh, enemy, 10);
            Assert.AreEqual(25, BurnModifier.Of(enemy)?.Stacks, "Red 2 Burn must stack up to 25.");
            Assert.AreEqual(25, BurnModifier.Of(enemy)?.MaxStacks);
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            enemy.Health = enemy.MaxHealth;

            // While loaded -> +1 LVL on all skills (Q 1->2, W/W2 1->2, E hits 1-2 2->3 & hit 3 3->4, R 2->3)
            Assert.AreEqual(2, LeiHengQ.Of(lh).EffectiveCombatLevel(lh));
            Assert.AreEqual(2, LeiHengW.Of(lh).EffectiveCombatLevel(lh));
            Assert.AreEqual(2, LeiHengWRecast.Of(lh).EffectiveCombatLevel(lh));
            Assert.AreEqual(3, LeiHengE.Of(lh).EffectiveCombatLevel(lh));
            Assert.AreEqual(4, LeiHengE.Of(lh).EffectiveHit3Level(lh));
            Assert.AreEqual(3, LeiHengR.Of(lh).EffectiveCombatLevel(lh));

            // Reloading loads Savage Tigermark Rounds (+50% dash speed, 2x Burn = 4)
            int dIdx = IndexOf<LeiHengD>(lh);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(dIdx, Vector2.Zero)));
            StepSeconds(sim, 1.2f);
            Assert.AreEqual(LeiHengAmmoKind.Savage, d.LoadedKind);
            Assert.AreEqual(1.50f, LeiHengD.ComputeDashSpeedMultiplier(lh, LeiHengAmmoKind.Savage), 1e-4f);

            // Spend 1 Savage bullet on Q dash -> double Burn (4), +1 Overheat (-3% out / +3% in), -2s CD on all skills
            LeiHengE.Of(lh).CooldownRemaining = 10f;
            Assert.IsTrue(sim.Apply(lh, Order.Cast(0, new Vector2(1200f, 0f))));
            StepSeconds(sim, 0.55f);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(0, new Vector2(1200f, 0f))));
            StepSeconds(sim, 0.35f);
            Assert.AreEqual(4, BurnModifier.Of(enemy)?.Stacks, "Savage rounds must double Burn stacks (2 -> 4).");
            var oh = LeiHengOverheatModifier.Of(lh);
            Assert.IsNotNull(oh);
            Assert.AreEqual(1, oh.Stacks);
            Assert.AreEqual(1.03f, lh.IncomingDamageMultiplier, 1e-4f);
            Assert.Less(LeiHengE.Of(lh).CooldownRemaining, 8.0f, "Spending a bullet must reduce all skill cooldowns by 2 s.");

            // Red 2 R spends only 1 Savage round (5 -> 4), keeps remaining bullets, pierces LVL 2 shield at LVL 3, and adds +1 Overheat after landing!
            lh.Position = Vector2.Zero;
            enemy.Position = new Vector2(600f, 0f);
            sim.ApplyDefense(enemy, enemy, level: 2, duration: 4f, angle: 360f, ParryKind.None); // LVL 2 shield: pierced by LVL 3, blocks LVL 1!
            int rIdx = IndexOf<LeiHengR>(lh);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(rIdx, enemy.Position)));
            StepSeconds(sim, 1.5f);
            Assert.AreEqual(4, d.Ammo, "Red 2 R must spend only 1 bullet and keep the remaining Savage rounds.");
            Assert.AreEqual(2, LeiHengOverheatModifier.Of(lh).Stacks);
            Assert.IsNull(enemy.FindModifier<DefenseModifier>(), "R slam fueled by spent Savage bullet must pierce LVL 2 shield at LVL 3.");

            // Spend remaining 4 rounds -> Ammo=0, Overheat=6 -> all levels drop by -1 (Q/Q2/W/W2 1->0, E 2->1 / hit3 3->2, R 2->1)
            while (d.Ammo > 0) d.ConsumeOneRound(sim, lh);
            Assert.AreEqual(0, d.Ammo);
            Assert.AreEqual(6, LeiHengOverheatModifier.Of(lh).Stacks);
            Assert.AreEqual(0, LeiHengQ.Of(lh).EffectiveCombatLevel(lh), "Without bullets, Q must drop from LVL 1 to LVL 0.");
            Assert.AreEqual(0, LeiHengQRecast.Of(lh).EffectiveCombatLevel(lh), "Without bullets, Q2 must drop from LVL 1 to LVL 0.");
            Assert.AreEqual(0, LeiHengW.Of(lh).EffectiveCombatLevel(lh), "Without bullets, W must drop from LVL 1 to LVL 0.");
            Assert.AreEqual(0, LeiHengWRecast.Of(lh).EffectiveCombatLevel(lh), "Without bullets, W2 must drop from LVL 1 to LVL 0.");
            Assert.AreEqual(1, LeiHengE.Of(lh).EffectiveCombatLevel(lh), "Without bullets, E hits 1-2 must drop from 2 to 1.");
            Assert.AreEqual(2, LeiHengE.Of(lh).EffectiveHit3Level(lh), "Without bullets, E hit 3 must drop from 3 to 2.");
            Assert.AreEqual(1, LeiHengR.Of(lh).EffectiveCombatLevel(lh), "Without bullets, R must drop from 2 to 1.");

            // LVL 0 degraded Q dash must still clash at LVL 0 and be blocked by a LVL 1 shield (never bypass defense as utility)
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            lh.Position = Vector2.Zero;
            enemy.Position = new Vector2(450f, 0f);
            float enemyHpBeforeZeroQ = enemy.Health;
            sim.ApplyDefense(enemy, enemy, level: 1, duration: 4f, angle: 360f, ParryKind.None);
            LeiHengQ.Of(lh).CooldownRemaining = 0f;
            LeiHengQ.Of(lh).RecastRemaining = 0f;
            Assert.IsTrue(sim.Apply(lh, Order.Cast(0, new Vector2(1000f, 0f))));
            StepSeconds(sim, 0.55f);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(0, new Vector2(1000f, 0f))));
            sim.Step();
            Assert.IsNotNull(lh.Dash);
            Assert.AreEqual(0, lh.Dash.Params.Level);
            Assert.IsTrue(lh.Dash.Params.ClashesAtZeroLevel, "Degraded LVL 0 Q dash must keep ClashesAtZeroLevel so it clashes and meets shields.");
            StepSeconds(sim, 0.45f);
            Assert.AreEqual(enemyHpBeforeZeroQ, enemy.Health, 1e-3f, "Degraded LVL 0 Q dash must be blocked by a LVL 1 shield.");
            Assert.IsNotNull(enemy.FindModifier<DefenseModifier>(), "Degraded LVL 0 Q dash must not pierce a LVL 1 shield.");
            sim.Dispel(enemy, strong: true, buffs: true, debuffs: false);
            if (LeiHengOverheatModifier.Of(lh) is LeiHengOverheatModifier ohReset) ohReset.OutOfCombatElapsed = 0f;

            // Overheat clears after 15 s out of combat
            StepSeconds(sim, 14.0f);
            Assert.IsNotNull(LeiHengOverheatModifier.Of(lh), "Overheat must remain before 15 s OOC.");
            StepSeconds(sim, 1.5f);
            Assert.IsNull(LeiHengOverheatModifier.Of(lh), "Overheat must clear after 15 s OOC.");
        }

        [Test]
        public void Yellow1_CapoIIII_BlocksLvl2Projectiles_CountersMeleeWithStunningDoubleSlash_AndWorksWithRed1()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var attacker = SpawnLeiHeng(sim, 1, new Vector2(200f, 0f));
            var d = LeiHengD.Of(lh);
            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.CapoIIII));

            // 1. LVL 2 projectile is blocked during Reload without interrupting reload
            d.Ammo = 1;
            int dIdx = IndexOf<LeiHengD>(lh);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(dIdx, Vector2.Zero)));
            sim.Step();
            float hpBeforeProj = lh.Health;
            sim.LaunchProjectile(attacker, attacker.Abilities[0], -Vector2.UnitX, 2000f, 600f, 1f,
                ProjectileParams.Linear(radius: 60f, level: 2, destroyOnHit: true));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(hpBeforeProj, lh.Health, 1e-3f, "Capo IIII must block LVL 2 projectiles during reload.");
            Assert.AreSame(d, lh.Casting, "Blocking a LVL 2 projectile must not cancel reload.");

            // 2. Enemy melee skill during Reload triggers Double Slash stun counter and refills bullets afterward
            float hpBeforeMelee = lh.Health;
            float attackerHpBefore = attacker.Health;
            Assert.IsTrue(sim.Apply(attacker, Order.Cast(0, lh.Position))); // Close-range Q melee slash!
            StepSeconds(sim, 0.26f); // Attacker's close Q Slash 1 hits reloading Lei Heng -> triggers Capo IIII counter!
            Assert.AreEqual(hpBeforeMelee, lh.Health, 1e-3f, "Capo IIII counter must negate triggering melee hit damage.");
            Assert.IsTrue(attacker.IsStunned, "Capo IIII Double Slash Slash 1 must stun the attacker.");
            Assert.Less(attacker.Health, attackerHpBefore, "Capo IIII counter must damage the attacker.");

            StepSeconds(sim, 0.35f); // Slash 2 lands -> refills ammo!
            Assert.AreEqual(6, d.Ammo, "After Double Slash counter completes, Lei Heng must receive his bullets as usual.");

            // 3. With Red 1 after reload already used this round: D is STILL castable as counter-only without refilling!
            sim.AddTalentCurrency(lh, TalentTier.Red, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.LeiHengRed));
            d.ReloadUsedThisRound = true;
            d.Ammo = 0;
            d.LoadedKind = LeiHengAmmoKind.None;
            d.CooldownRemaining = 0f;
            Assert.IsFalse(d.IsExhausted(sim, lh), "With Capo IIII + Red 1, D stays available as counter even after 1 reload.");
            Assert.IsTrue(sim.Apply(lh, Order.Cast(dIdx, Vector2.Zero)));
            StepSeconds(sim, 1.2f);
            Assert.AreEqual(0, d.Ammo, "Counter-only reload after Red 1's 1x refill must not refill ammo.");
        }

        [Test]
        public void Yellow2_TiantuiStarsBlade_TremorScorch_EntanglesWithVespaTremorBothDirections()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var vespaKv = HeroData.Hero(Loadouts.VespaHero);
            var vespa = sim.Spawn(0, new Vector2(0f, 150f), Kv1.Float(vespaKv, "StatusHealth", 2000f), Kv1.Float(vespaKv, "MovementSpeed", 315f), Loadouts.Vespa);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 10000f, 300f, Loadouts.Proto);

            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.TiantuiStarsBlade));
            sim.AddTalentCurrency(vespa, TalentTier.Yellow, 2);
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Beesting));
            Assert.IsTrue(sim.UnlockTalent(vespa, VespaTalents.Waspsting));

            // 1. Lei Heng applies Scorch, Vespa adds Hemorrhage + Reverb -> all 3 entangled!
            var d = LeiHengD.Of(lh);
            d.ApplyBurn(sim, lh, enemy, 5);
            d.AddTremor(sim, lh, enemy, 2);
            VespaD.ApplyTremor(sim, vespa, enemy, 2);
            var tremor = TremorModifier.Of(enemy);
            Assert.IsNotNull(tremor);
            Assert.AreEqual(4, tremor.Stacks);
            Assert.AreEqual(TremorFlavor.Hemorrhage | TremorFlavor.Reverb | TremorFlavor.Scorch, tremor.Flavors);

            // 2. Vespa bursts the entangled Tremor -> triggers Bleed + Reverb stat shred + Scorch damage & +1 Burn!
            float hpBeforeBurst = enemy.Health;
            VespaD.TriggerTremorBurst(sim, vespa, enemy);
            Assert.IsNull(TremorModifier.Of(enemy));
            Assert.Less(enemy.Health, hpBeforeBurst - 50f, "Entangled Scorch must deal Burn-scaled bonus damage even when Vespa bursts.");
            Assert.AreEqual(6, BurnModifier.Of(enemy)?.Stacks, "Tremor - Scorch burst must add +1 Burn without halving.");
            Assert.IsNotNull(enemy.FindModifier<TremorReverbDebuffModifier>(), "Entangled Reverb must apply stat shred.");
            Assert.Greater(VespaBleedModifier.Of(enemy)?.Stacks ?? 0, 2, "Entangled Hemorrhage must apply bonus Bleed.");

            // 3. Reverse direction: Vespa applies Hemorrhage+Reverb, Lei Heng adds Scorch & bursts -> all 3 trigger!
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            enemy.Health = enemy.MaxHealth;
            d.ApplyBurn(sim, lh, enemy, 4);
            VespaD.ApplyTremor(sim, vespa, enemy, 2);
            d.AddTremor(sim, lh, enemy, 2);
            float hpBeforeLhBurst = enemy.Health;
            d.TriggerTremorBurst(sim, lh, enemy, isScorch: false);
            Assert.IsNull(TremorModifier.Of(enemy));
            Assert.Less(enemy.Health, hpBeforeLhBurst - 40f, "Lei Heng burst must deal Scorch Burn-scaled damage.");
            Assert.AreEqual(5, BurnModifier.Of(enemy)?.Stacks, "Scorch burst must add +1 Burn.");
            Assert.IsNotNull(enemy.FindModifier<TremorReverbDebuffModifier>(), "Lei Heng bursting Vespa's entangled Tremor must trigger Reverb.");
        }

        [Test]
        public void Yellow3_WingedTiger_TSkill_SpendsBullet_ZeroCd_UpTo3UsesUntilReload()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var d = LeiHengD.Of(lh);
            var t = LeiHengT.Of(lh);
            int tIdx = IndexOf<LeiHengT>(lh);

            Assert.IsTrue(t.IsHiddenSlot(lh));
            Assert.IsFalse(sim.Apply(lh, Order.Cast(tIdx, new Vector2(600f, 0f))));

            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.WingedTiger));
            Assert.IsFalse(t.IsHiddenSlot(lh));

            // 3 consecutive dashes with 0 CD spending 3 bullets
            for (int use = 1; use <= 3; use++)
            {
                float xBefore = lh.Position.X;
                Assert.IsTrue(sim.Apply(lh, Order.Cast(tIdx, lh.Position + new Vector2(600f, 0f))), $"Use {use} must succeed.");
                Assert.AreEqual(0f, t.CooldownRemaining, 1e-4f, "Winged Tiger must have 0 cooldown.");
                StepSeconds(sim, 0.25f);
                Assert.Greater(lh.Position.X, xBefore + 400f);
                Assert.AreEqual(6 - use, d.Ammo);
                Assert.AreEqual(3 - use, t.UsesRemaining);
            }

            // 4th use blocked until reload even though bullets remain
            Assert.AreEqual(3, d.Ammo);
            Assert.IsFalse(sim.Apply(lh, Order.Cast(tIdx, lh.Position + new Vector2(600f, 0f))),
                "Winged Tiger must be capped at 3 uses until reload.");

            // Reload restores 3/3 uses
            Assert.IsTrue(sim.Apply(lh, Order.Cast(IndexOf<LeiHengD>(lh), Vector2.Zero)));
            StepSeconds(sim, 1.2f);
            Assert.AreEqual(3, t.UsesRemaining);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(tIdx, lh.Position + new Vector2(600f, 0f))));
            StepSeconds(sim, 0.25f);

            // Red 1 Shin mode: after awakening Shin (6 rounds spent), T becomes bullet-free on 8 s CD even at 0 ammo & 0 UsesRemaining,
            // and never spends loaded bullets while Shin is active!
            sim.AddTalentCurrency(lh, TalentTier.Red, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.LeiHengRed));
            while (d.RoundsSpentThisRound < LeiHengTalents.ShinRequiredRoundsSpent)
                d.ConsumeOneRound(sim, lh);
            Assert.IsNotNull(LeiHengShinModifier.Of(lh));
            Assert.IsTrue(LeiHengT.UsesShinCooldownMode(lh));
            Assert.AreEqual((0, 0), t.SlotCounter(lh), "Shin mode hides pre-reload charge counter.");
            Assert.AreEqual(LeiHengTalents.WingedTigerShinCooldown, t.EffectiveCooldown(lh), 1e-4f);

            // 1. Works at 0 ammo and 0 UsesRemaining, putting T on 8 s CD!
            d.Ammo = 0;
            t.UsesRemaining = 0;
            float xShinEmpty = lh.Position.X;
            Assert.IsTrue(sim.Apply(lh, Order.Cast(tIdx, lh.Position + new Vector2(600f, 0f))),
                "Winged Tiger under Shin must cast at 0 ammo and 0 UsesRemaining.");
            Assert.AreEqual(LeiHengTalents.WingedTigerShinCooldown, t.CooldownRemaining, 0.05f);
            Assert.AreEqual(LeiHengAmmoKind.None, t.ActiveDashAmmo);
            StepSeconds(sim, 0.25f);
            Assert.Greater(lh.Position.X, xShinEmpty + 400f);
            Assert.IsFalse(sim.Apply(lh, Order.Cast(tIdx, lh.Position + new Vector2(600f, 0f))),
                "Winged Tiger under Shin must respect its 8 s cooldown.");

            // 2. Even with loaded bullets after reload, Shin T does NOT spend ammo!
            StepSeconds(sim, LeiHengTalents.WingedTigerShinCooldown);
            d.LoadFullCylinder(sim, lh, LeiHengAmmoKind.Tigermark);
            int ammoBefore = d.Ammo;
            Assert.IsTrue(sim.Apply(lh, Order.Cast(tIdx, lh.Position + new Vector2(600f, 0f))));
            Assert.AreEqual(ammoBefore, d.Ammo, "Winged Tiger under Shin must not spend loaded bullets.");
            Assert.AreEqual(LeiHengTalents.WingedTigerShinCooldown, t.CooldownRemaining, 0.05f);
        }

        [Test]
        public void Yellow4_UnrelentingHunt_Repeatable15sCd_FogVision_Undispellable_AndTrapsEnemyMaster3s()
        {
            const int w = 24, h = 24;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[(w * 2) * (h * 2)];
            System.Array.Fill(flags, MapNavGrid.NavWalkable);
            System.Array.Fill(zones, MapNavGrid.ZoneArena);
            for (int row = 0; row < h; row++)
                flags[row * w + 10] = MapNavGrid.NavSightBlocked; // opaque sight wall at x=640..704
            var nav = MapNavGrid.Create(w, h, 64f, 0f, 0f, w * 2, h * 2, 32f, flags, zones, heights);

            var sim = new Simulation(isAuthority: true, nav: nav);
            var lh = SpawnLeiHeng(sim, 0, new Vector2(300f, 768f));
            var enemy = SpawnLeiHeng(sim, 1, new Vector2(450f, 768f));
            var enemyMaster = sim.SpawnMaster(enemy, Loadouts.Rin);
            int fIdx = IndexOf<LeiHengF>(lh);

            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.UnrelentingHunt));

            // Cast F on hero -> 15 s CD, repeatable (not exhausted), undispellable, reveals behind sight wall
            Assert.IsTrue(sim.Apply(lh, Order.CastOn(fIdx, enemy.Id, enemy.Position)));
            Assert.AreEqual(15f, LeiHengF.Of(lh).CooldownRemaining, 0.05f);
            Assert.IsFalse(LeiHengF.Of(lh).IsExhausted(sim, lh));

            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            Assert.IsNotNull(LeiHengPreyModifier.Of(enemy), "Yellow 4 Prey must not be dispellable.");

            enemy.Position = new Vector2(1000f, 768f); // behind sight-blocking wall
            Assert.IsTrue(sim.IsVisibleToTeam(enemy, lh.Team), "Yellow 4 Prey must reveal target through fog of war.");

            // Wait out 15 s CD and cast F a second time in the same round on active enemy Master!
            StepSeconds(sim, 15.2f);
            Assert.IsTrue(MasterCore.Activate(sim, enemyMaster, 0.5f, new Vector2(450f, 768f)));
            Assert.IsTrue(sim.Apply(lh, Order.CastOn(fIdx, enemyMaster.Id, enemyMaster.Position)),
                "Yellow 4 F must be repeatable and targetable on enemy Masters.");

            // Advance 2.5 s (well past Master's 0.5 s return timer, NOT stunned!) -> Master MUST stay trapped in battle!
            StepSeconds(sim, 2.5f);
            Assert.IsFalse(enemyMaster.IsStunned);
            Assert.AreEqual(MasterState.Active, enemyMaster.MasterState, "Master marked with Yellow 4 Prey must not escape for 3 s even unstunned.");

            // Advance another 0.8 s (past 3.0 s trap) -> Master now returns to holding!
            StepSeconds(sim, 0.8f);
            Assert.AreEqual(MasterState.Parked, enemyMaster.MasterState, "Master must return to holding once 3 s Prey trap expires.");
        }

        [Test]
        public void White1_ReloadMastery_ReducesQwerCooldownsBy1sOnly()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var d = LeiHengD.Of(lh);
            var q = LeiHengQ.Of(lh);
            var w = LeiHengW.Of(lh);
            var e = LeiHengE.Of(lh);
            var r = LeiHengR.Of(lh);
            var f = LeiHengF.Of(lh);
            var g = LeiHengCombo.Of(lh);

            sim.AddTalentCurrency(lh, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.ReloadMastery));

            d.Ammo = 2;
            q.CooldownRemaining = 6f;
            w.CooldownRemaining = 8f;
            e.CooldownRemaining = 9f;
            r.CooldownRemaining = 12f;
            f.CooldownRemaining = 10f;
            g.CooldownRemaining = 50f;

            Assert.IsTrue(sim.Apply(lh, Order.Cast(IndexOf<LeiHengD>(lh), Vector2.Zero)));
            StepSeconds(sim, d.CastTime + 0.05f);

            // ~1.15 s elapsed + 1.0 s Reload Mastery reduction on Q/W/E/R only
            Assert.AreEqual(6f - (d.CastTime + 0.05f) - 1f, q.CooldownRemaining, 0.15f);
            Assert.AreEqual(8f - (d.CastTime + 0.05f) - 1f, w.CooldownRemaining, 0.15f);
            Assert.AreEqual(9f - (d.CastTime + 0.05f) - 1f, e.CooldownRemaining, 0.15f);
            Assert.AreEqual(12f - (d.CastTime + 0.05f) - 1f, r.CooldownRemaining, 0.15f);
            Assert.AreEqual(10f - (d.CastTime + 0.05f), f.CooldownRemaining, 0.15f, "F must not get Reload Mastery CDR.");
            Assert.AreEqual(50f - (d.CastTime + 0.05f), g.CooldownRemaining, 0.15f, "G must not get Reload Mastery CDR.");
        }

        [Test]
        public void White2_BeastlyInstinct_Adds10PctDamage_OnlyAgainstHigherHpTargets()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var highHpEnemy = SpawnLeiHeng(sim, 1, new Vector2(200f, 0f));
            var lowHpEnemy = SpawnLeiHeng(sim, 1, new Vector2(200f, 100f));

            lh.Health = 1500f;
            highHpEnemy.Health = 1800f;
            lowHpEnemy.Health = 1500f;

            sim.AddTalentCurrency(lh, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.BeastlyInstinct));

            float multHigh = lh.OutgoingDamageMultiplierFor(highHpEnemy);
            Assert.AreEqual(lh.OutgoingDamageMultiplier * 1.10f, multHigh, 1e-4f);
            Assert.AreEqual(lh.OutgoingDamageMultiplier, lh.OutgoingDamageMultiplierFor(lowHpEnemy), 1e-4f);

            float dealtHigh = sim.ApplyDamage(lh, highHpEnemy, 100f);
            Assert.AreEqual(100f * multHigh, dealtHigh, 0.05f);
            float multLow = lh.OutgoingDamageMultiplierFor(lowHpEnemy);
            float dealtLow = sim.ApplyDamage(lh, lowHpEnemy, 100f);
            Assert.AreEqual(100f * multLow, dealtLow, 0.05f);
        }

        [Test]
        public void White3_LetsDance_FullChargeQW_Adds20PctDashSpeed_PartialChargeDoesNot()
        {
            // Full charge without Let's Dance
            var simA = new Simulation();
            var lhA = SpawnLeiHeng(simA, 0, Vector2.Zero);
            var qA = LeiHengQ.Of(lhA);
            Assert.IsTrue(simA.Apply(lhA, Order.Cast(IndexOf<LeiHengQ>(lhA), new Vector2(900f, 0f))));
            StepSeconds(simA, qA.CastTime + Simulation.TickDt);
            Assert.IsNotNull(lhA.Dash);
            float baseFullSpeed = lhA.Dash.Speed;

            // Full charge WITH Let's Dance -> +20% on top of +30% Tigermark (1.5x vs 1.3x)
            var simB = new Simulation();
            var lhB = SpawnLeiHeng(simB, 0, Vector2.Zero);
            simB.AddTalentCurrency(lhB, TalentTier.White, 1);
            Assert.IsTrue(simB.UnlockTalent(lhB, LeiHengTalents.LetsDance));
            var qB = LeiHengQ.Of(lhB);
            Assert.IsTrue(simB.Apply(lhB, Order.Cast(IndexOf<LeiHengQ>(lhB), new Vector2(900f, 0f))));
            StepSeconds(simB, qB.CastTime + Simulation.TickDt);
            Assert.IsNotNull(lhB.Dash);
            Assert.AreEqual(baseFullSpeed * (1.50f / 1.30f), lhB.Dash.Speed, 5f,
                "Full charge Q with Let's Dance must add +20% dash speed.");

            // Partial charge WITH Let's Dance -> no bonus
            var simC = new Simulation();
            var lhC = SpawnLeiHeng(simC, 0, Vector2.Zero);
            simC.AddTalentCurrency(lhC, TalentTier.White, 1);
            Assert.IsTrue(simC.UnlockTalent(lhC, LeiHengTalents.LetsDance));
            var qC = LeiHengQ.Of(lhC);
            Assert.IsTrue(simC.Apply(lhC, Order.Cast(IndexOf<LeiHengQ>(lhC), new Vector2(900f, 0f))));
            StepSeconds(simC, qC.MinChargeTime + 0.02f);
            Assert.IsTrue(simC.Apply(lhC, Order.Cast(IndexOf<LeiHengQ>(lhC), new Vector2(900f, 0f))));
            Assert.IsNotNull(lhC.Dash);
            float expectedPartial = (qC.MinDashSpeed + (qC.MaxDashSpeed - qC.MinDashSpeed) * ((qC.MinChargeTime + 0.02f - qC.MinChargeTime) / (qC.CastTime - qC.MinChargeTime))) * 1.30f;
            Assert.AreEqual(expectedPartial, lhC.Dash.Speed, 80f, "Partial charge must not receive Let's Dance bonus.");
        }

        [Test]
        public void White4_TheThumb_DiscountsBaseShopAndRelic20Pct_SafeRefund_NoBlackMarketDiscount()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            lh.Gold = 20000;

            sim.AddTalentCurrency(lh, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.TheThumb));

            int baseItemCost = ItemCatalog.Cost(ItemId.PigBrick);
            int discountedItemCost = sim.GetBaseShopItemCost(lh, ItemId.PigBrick);
            Assert.AreEqual((int)System.MathF.Round(baseItemCost * 0.80f), discountedItemCost);

            int goldBefore = lh.Gold;
            Assert.IsTrue(sim.BuyShopItem(lh, ItemId.PigBrick));
            Assert.AreEqual(goldBefore - discountedItemCost, lh.Gold);

            // Immediate grace sell must refund discounted price only (no gold exploit!), and post-grace sells for 50% of discounted price.
            int slot = lh.FindItemSlot(ItemId.PigBrick);
            Assert.AreEqual(discountedItemCost, sim.GetSellRefund(lh, slot));
            Assert.IsTrue(sim.SellItem(lh, slot));
            Assert.AreEqual(goldBefore, lh.Gold);

            Assert.IsTrue(sim.BuyShopItem(lh, ItemId.TeterivBeer));
            Assert.IsTrue(sim.BuyShopItem(lh, ItemId.TeterivBeer));
            int beerSlot = lh.FindItemSlot(ItemId.TeterivBeer);
            int discountedBeer = sim.GetBaseShopItemCost(lh, ItemId.TeterivBeer);
            StepSeconds(sim, RoundState.SellGraceDuration + 0.5f);
            Assert.AreEqual(discountedBeer / 2, sim.GetSellRefund(lh, beerSlot, wholeStack: false));
            Assert.AreEqual((discountedBeer / 2) * 2, sim.GetSellRefund(lh, beerSlot, wholeStack: true));
            Assert.IsTrue(sim.SellItem(lh, beerSlot, wholeStack: true));
            lh.Gold = goldBefore;

            // Personal Relic gets 20% discount (10000 -> 8000)
            Assert.AreEqual(8000, sim.GetHeroRelicCost(lh));
            Assert.IsTrue(sim.BuyHeroRelic(lh));
            Assert.AreEqual(goldBefore - 8000, lh.Gold);

            // Black Market item cost is unaffected
            Assert.AreEqual(ItemCatalog.Cost(ItemId.DanteClock), sim.GetBaseShopItemCost(lh, ItemId.DanteClock));
        }

        [Test]
        public void White5_BiggerWeapons_Holds8Rounds_AndReloadRestores8()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var d = LeiHengD.Of(lh);

            Assert.AreEqual(6, d.EffectiveMaxAmmo(lh));
            sim.AddTalentCurrency(lh, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.BiggerWeapons));
            Assert.AreEqual(8, d.EffectiveMaxAmmo(lh));
            Assert.AreEqual(8, d.Ammo);

            d.Ammo = 1;
            Assert.IsTrue(sim.Apply(lh, Order.Cast(IndexOf<LeiHengD>(lh), Vector2.Zero)));
            StepSeconds(sim, d.CastTime + 0.05f);
            Assert.AreEqual(8, d.Ammo);
        }

        [Test]
        public void White6_StaggeringStrength_QWDashStuns03s()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = SpawnLeiHeng(sim, 1, new Vector2(450f, 0f));

            sim.AddTalentCurrency(lh, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.StaggeringStrength));

            int qIdx = IndexOf<LeiHengQ>(lh);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(qIdx, new Vector2(900f, 0f))));
            StepSeconds(sim, LeiHengQ.Of(lh).CastTime + 0.25f);

            var stun = enemy.FindModifier<StunModifier>();
            Assert.IsNotNull(stun, "Q dash with Staggering Strength must stun hit enemies.");
            Assert.Greater(stun.Remaining, 0.05f);
            Assert.LessOrEqual(stun.Remaining, 0.31f);
        }

        [Test]
        public void White7_BladeDeflection_MeleeStrikesReflectLv1_NotLv2_NotDashes()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = SpawnLeiHeng(sim, 1, new Vector2(600f, 0f));
            Simulation.Face(lh, Vector2.UnitX, instant: true);

            sim.AddTalentCurrency(lh, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.BladeDeflection));

            // 1. LVL 1 projectile inside melee E slash arc -> reflected back to team 0!
            var p1 = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1200f, 1200f, 2f,
                new ProjectileParams { Radius = 40f, Level = 1, HitUnits = true, DestroyOnHit = true },
                origin: new Vector2(200f, 0f));
            LeiHengSlashDashBase.ExecuteArcSlash(sim, lh, LeiHengQ.Of(lh), Vector2.UnitX, 275f, 200f,
                50f, 1, 0, 0, 0f, 0f);
            Assert.IsTrue(p1.Parried, "Melee slash must reflect LVL 1 enemy projectile.");
            Assert.AreEqual(lh.Team, p1.Team);

            // 2. LVL 2 projectile inside melee slash arc -> NOT reflected!
            var p2 = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1200f, 1200f, 2f,
                new ProjectileParams { Radius = 40f, Level = 2, HitUnits = true, DestroyOnHit = true },
                origin: new Vector2(200f, 0f));
            LeiHengSlashDashBase.ExecuteArcSlash(sim, lh, LeiHengQ.Of(lh), Vector2.UnitX, 275f, 200f,
                50f, 1, 0, 0, 0f, 0f);
            Assert.IsFalse(p2.Parried, "Blade Deflection must NOT reflect LVL 2 projectiles.");
            Assert.AreEqual(enemy.Team, p2.Team);

            // 3. Q dash (not a melee strike) does NOT activate Blade Deflection!
            LeiHengD.Of(lh).CancelActive(sim, lh);
            var p3 = sim.LaunchProjectile(enemy, null, -Vector2.UnitX, 1200f, 1200f, 2f,
                new ProjectileParams { Radius = 40f, Level = 1, HitUnits = true, DestroyOnHit = true },
                origin: new Vector2(800f, 0f));
            Assert.IsTrue(sim.Apply(lh, Order.Cast(IndexOf<LeiHengQ>(lh), new Vector2(900f, 0f))));
            StepSeconds(sim, LeiHengQ.Of(lh).CastTime + Simulation.TickDt);
            Assert.AreEqual(0f, LeiHengD.Of(lh).SlashDeflectRemaining, 1e-4f, "Q dash must not trigger Blade Deflection.");
            Assert.IsFalse(p3.Parried);
        }

        [Test]
        public void White8_PowderChoke_BurnSlows10Pct_ReducesHeal25Pct_AndSnapshotRoundTrips()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = SpawnLeiHeng(sim, 1, new Vector2(200f, 0f));
            var d = LeiHengD.Of(lh);

            sim.AddTalentCurrency(lh, TalentTier.White, 2);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.PowderChoke));
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.TheThumb));

            float baseMs = enemy.CurrentMoveSpeed;
            d.ApplyBurn(sim, lh, enemy, 2);

            Assert.AreEqual(baseMs * 0.90f, enemy.CurrentMoveSpeed, 0.5f, "Powder Choke Burn must slow move speed by 10%.");
            enemy.Health = 1000f;
            float healed = sim.Heal(enemy, 200f);
            Assert.AreEqual(150f, healed, 0.1f, "Powder Choke Burn must reduce healing by 25%.");

            // Snapshot round-trip preserves ChokeActive, ShopDiscountPct, BeastlyInstinctActive, SlashDeflect
            sim.AddTalentCurrency(lh, TalentTier.White, 2);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.BeastlyInstinct));
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.BladeDeflection));
            d.TriggerBladeDeflection(sim, lh, Vector2.UnitX, 275f, 200f);

            var mirror = new Simulation(isAuthority: false);
            using (var ms = new System.IO.MemoryStream())
            {
                using (var bw = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(bw);
                ms.Position = 0;
                using (var br = new System.IO.BinaryReader(ms))
                    mirror.ReadState(br);
            }
            var mLh = mirror.GetUnit(lh.Id);
            var mEnemy = mirror.GetUnit(enemy.Id);
            Assert.AreEqual(20f, mLh.BaseShopDiscountPercent, 1e-4f);
            Assert.IsTrue(LeiHengPassiveStatsModifier.Of(mLh).BeastlyInstinctActive);
            Assert.IsTrue(BurnModifier.Of(mEnemy).ChokeActive);
            Assert.Greater(LeiHengD.Of(mLh).SlashDeflectRemaining, 0f);
        }

        [Test]
        public void LeiHengCombo_CastIsUninterruptible_ByLenOrdersSwapStunOrVanishStep()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var len = sim.SpawnMaster(lh, Loadouts.Len);
            len.MasterUpgraded = true;
            var enemy = SpawnLeiHeng(sim, 1, new Vector2(450f, 0f));

            Assert.IsTrue(MasterCore.Activate(sim, len, 10f, new Vector2(-250f, 0f)));
            Assert.IsTrue(sim.TryAddItem(lh, ItemId.VanishStep));
            int gIdx = IndexOf<LeiHengCombo>(lh);
            int qIdx = IndexOf<LeiHengQ>(lh);
            int lenFIdx = len.Abilities.Count - 2; // LenDream -> active LenSwap
            for (int i = 0; i < len.Abilities.Count; i++)
                if (len.Abilities[i] is LenDream) { lenFIdx = i; break; }

            Assert.IsTrue(sim.Apply(lh, Order.Cast(gIdx, enemy.Position)));
            var combo = LeiHengCombo.Of(lh);
            Assert.AreSame(combo, lh.Casting);
            Assert.IsTrue(lh.IsComboAnchored);

            StepSeconds(sim, 0.2f);
            // Len passive order-cancel (Move, Stop, other skill cast, AttackMove) must NOT cancel combo cast.
            sim.Apply(lh, Order.Move(new Vector2(-400f, 0f)));
            Assert.AreSame(combo, lh.Casting, "Len Move order must not cancel LeiHengCombo cast.");
            sim.Apply(lh, Order.Stop());
            Assert.AreSame(combo, lh.Casting, "Len Stop order must not cancel LeiHengCombo cast.");
            sim.Apply(lh, Order.Cast(qIdx, enemy.Position));
            Assert.AreSame(combo, lh.Casting, "Len other-cast order must not cancel LeiHengCombo cast.");
            sim.Apply(lh, Order.AttackMove(enemy.Position));
            Assert.AreSame(combo, lh.Casting, "Len AttackMove must not cancel LeiHengCombo cast.");

            // LenSwap, enemy stun, and VanishStep must NOT cancel combo cast.
            Assert.IsFalse(sim.Apply(lh, Order.Cast(lenFIdx, Vector2.Zero).WithMaster()), "LenSwap must be blocked during combo cast.");
            sim.ApplyModifier<StunModifier>(lh, enemy, 2f);
            Assert.IsFalse(lh.IsStunned, "Combo anchor must block stuns during LeiHengCombo cast.");
            Assert.IsFalse(sim.UseItem(lh, 0, new Vector2(-300f, 0f)), "VanishStep must not cancel LeiHengCombo cast.");
            Assert.AreSame(combo, lh.Casting);

            // Cast completes cleanly into Rush.
            StepSeconds(sim, 0.6f);
            Assert.IsNull(lh.Casting);
            Assert.IsTrue(combo.Active, "LeiHengCombo must complete cast and enter active combo.");
        }

        [Test]
        public void QWE_SwordStrikes_PushEnemyOnEveryHit_AndFollowUpStepsStillChain()
        {
            // 1. Close Q (2 hits): Hit 1 pushes enemy back and Hit 2 advances to connect + push again
            var simQ = new Simulation();
            var lhQ = SpawnLeiHeng(simQ, 0, Vector2.Zero);
            var enQ = simQ.Spawn(1, new Vector2(100f, 0f), 8000f, 315f, Loadouts.Proto);
            Assert.IsTrue(simQ.Apply(lhQ, Order.Cast(0, enQ.Position)));
            StepSeconds(simQ, LeiHengQ.Of(lhQ).CloseCastTime + 0.14f); // after Hit 1 push completes, before Hit 2 (0.22s)
            float enQAfterHit1 = enQ.Position.X;
            Assert.Greater(enQAfterHit1, 180f, "Close Q Hit 1 must push the enemy back.");
            Assert.AreEqual(1, TremorModifier.Of(enQ)?.Stacks ?? 0);
            StepSeconds(simQ, 0.35f); // Hit 2 + final push
            Assert.AreEqual(2, TremorModifier.Of(enQ)?.Stacks ?? 0, "Close Q Hit 2 must still connect after Hit 1 push.");
            Assert.Greater(lhQ.Position.X, 110f, "Lei Heng must step forward into the pushed enemy on Hit 2.");
            Assert.Greater(enQ.Position.X, enQAfterHit1 + 130f, "Close Q Hit 2 must push the enemy further back.");

            // 2. Close W (3 hits) near max CloseRange: every strike pushes and all 3 connect
            var simW = new Simulation();
            var lhW = SpawnLeiHeng(simW, 0, Vector2.Zero);
            var enW = simW.Spawn(1, new Vector2(265f, 0f), 8000f, 315f, Loadouts.Proto);
            int wSlot = Loadouts.Slots(Loadouts.LeiHeng)[1];
            Assert.IsTrue(simW.Apply(lhW, Order.Cast(wSlot, enW.Position)));
            StepSeconds(simW, LeiHengW.Of(lhW).CloseCastTime + 0.14f); // after Hit 1 push
            float enWAfterHit1 = enW.Position.X;
            Assert.Greater(enWAfterHit1, 345f, "Close W Hit 1 must push the enemy back.");
            StepSeconds(simW, LeiHengW.Of(lhW).CloseHitInterval); // after Hit 2 push
            float enWAfterHit2 = enW.Position.X;
            Assert.Greater(enWAfterHit2, enWAfterHit1 + 80f, "Close W Hit 2 must push the enemy back.");
            StepSeconds(simW, 0.35f); // after Hit 3 push
            Assert.AreEqual(3, TremorModifier.Of(enW)?.Stacks ?? 0, "All 3 Close W hits must connect even from near max CloseRange.");
            Assert.Greater(enW.Position.X, enWAfterHit2 + 130f, "Close W Hit 3 must push the enemy further back.");

            // 3. W Recast (2 hits): Hit 1 pushes and Hit 2 connects + pushes further
            var simW2 = new Simulation();
            var lhW2 = SpawnLeiHeng(simW2, 0, Vector2.Zero);
            var enW2 = simW2.Spawn(1, new Vector2(120f, 0f), 8000f, 315f, Loadouts.Proto);
            LeiHengW.Of(lhW2).RecastRemaining = 2.0f;
            Assert.IsTrue(simW2.Apply(lhW2, Order.Cast(wSlot, enW2.Position)));
            StepSeconds(simW2, LeiHengWRecast.Of(lhW2).CastTime + 0.14f); // after Hit 1 push
            float enW2AfterHit1 = enW2.Position.X;
            Assert.Greater(enW2AfterHit1, 210f, "W Recast Hit 1 must push the enemy back.");
            StepSeconds(simW2, 0.35f); // Hit 2 + finisher push
            Assert.AreEqual(2, TremorModifier.Of(enW2)?.Stacks ?? 0, "W Recast Hit 2 must connect after Hit 1 push.");
            Assert.Greater(enW2.Position.X, enW2AfterHit1 + 160f, "W Recast Hit 2 must push the enemy further back.");

            // 4. E (Blasting Shatterslash, 3 hits): Hits 1 & 2 each push, Hit 3 lunges in, launches + pushes, and bursts Tremor
            var simE = new Simulation();
            var lhE = SpawnLeiHeng(simE, 0, Vector2.Zero);
            var enE = simE.Spawn(1, new Vector2(140f, 0f), 8000f, 315f, Loadouts.Proto);
            var eAb = LeiHengE.Of(lhE);
            int eIdx = IndexOf<LeiHengE>(lhE);
            Assert.IsTrue(simE.Apply(lhE, Order.Cast(eIdx, enE.Position)));
            StepSeconds(simE, eAb.CastTime + 0.15f); // after Hit 1 push
            float enEAfterHit1 = enE.Position.X;
            Assert.Greater(enEAfterHit1, 240f, "E Hit 1 must push the enemy back.");
            Assert.AreEqual(1, TremorModifier.Of(enE)?.Stacks ?? 0);
            StepSeconds(simE, eAb.Hit1Interval + 0.02f); // after Hit 2 push
            float enEAfterHit2 = enE.Position.X;
            Assert.Greater(enEAfterHit2, enEAfterHit1 + 110f, "E Hit 2 must push the enemy back.");
            Assert.AreEqual(2, TremorModifier.Of(enE)?.Stacks ?? 0);
            StepSeconds(simE, eAb.Hit3Coil); // right after Hit 3 connects (~0.17 s post-impact, well inside 0.45 s burst stun)
            Assert.IsNull(TremorModifier.Of(enE), "E Hit 3 must still connect after Hits 1-2 push and detonate Tremor Burst.");
            Assert.IsTrue(enE.IsStunned, "E Hit 3 Tremor Burst must stun.");
            Assert.Greater(lhE.Position.X, 260f, "Lei Heng must advance across Hits 1-3 alongside the pushed enemy.");
            StepSeconds(simE, eAb.Hit3KnockupDuration); // finish Hit 3 knockup/push arc
            Assert.Greater(enE.Position.X, enEAfterHit2 + 110f, "E Hit 3 must push the enemy forward during knockup.");
        }

        [Test]
        public void Yellow4Prey_TrapsLenInLastStand_SnapshotRoundTripSucceeds_AndReturnClearsPrey()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 3000f, 315f, Loadouts.Proto);
            var len = sim.SpawnMaster(enemy, Loadouts.Len);
            Assert.IsTrue(MasterCore.Activate(sim, len, 10f, new Vector2(200f, 0f)));

            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.UnrelentingHunt));

            // Drop Len into LenLastStand (1.0 s duration), then mark with Yellow 4 Prey (3.0 s master trap).
            MasterCore.StartLenLastStand(sim, len, keepsHealth: false);
            Assert.AreEqual(MasterState.LenLastStand, len.MasterState);

            int fIdx = IndexOf<LeiHengF>(lh);
            Assert.IsTrue(sim.Apply(lh, Order.CastOn(fIdx, len.Id, len.Position)));
            Assert.IsTrue(len.PreventsMasterReturn, "Yellow 4 Prey must prevent Master return for 3 s.");

            // Step past LenLastStandDuration (1.0 s) while still trapped -> LastStandRemaining must clamp at 0, not go negative!
            StepSeconds(sim, 1.5f);
            Assert.AreEqual(MasterState.LenLastStand, len.MasterState, "Len must stay trapped past LastStandDuration.");
            Assert.GreaterOrEqual(MasterCoreAbility.Of(len).LastStandRemaining, 0f, "LastStandRemaining must clamp to >= 0.");

            // Snapshot round-trip must succeed without InvalidDataException!
            var mirror = new Simulation();
            SpawnLeiHeng(mirror, 0, Vector2.Zero);
            var mEnemy = mirror.Spawn(1, new Vector2(400f, 0f), 3000f, 315f, Loadouts.Proto);
            mirror.SpawnMaster(mEnemy, Loadouts.Len);
            Assert.DoesNotThrow(() => Restore(mirror, Snapshot(sim)));

            // Once the 3 s trap expires, Len returns to holding and undispellable Prey must be cleared (no vision leak).
            StepSeconds(sim, 2.0f);
            Assert.AreEqual(MasterState.Parked, len.MasterState, "Len must return to holding after 3 s trap expires.");
            Assert.IsNull(LeiHengPreyModifier.Of(len), "Undispellable Prey must be cleared on Master ReturnToHolding.");
            Assert.IsFalse(sim.HasTeamTargetReveal(len, lh.Team), "Parked Master must not remain revealed by Prey.");
        }

        [Test]
        public void Prey_BoostsLeiHengDefenseAgainstEnemyMelee_AndAvoidsDoubleClampWithRed2Empty()
        {
            // 1. Prey +1 LVL boosts Lei Heng's skill defense (LVL 1 -> 2), NOT item Guard Charm (stays LVL 1 vs LVL 2 melee).
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var vespa = sim.Spawn(1, new Vector2(150f, 0f), 3000f, 315f, Loadouts.Vespa);
            int fIdx = IndexOf<LeiHengF>(lh);
            Assert.IsTrue(sim.Apply(lh, Order.CastOn(fIdx, vespa.Id, vespa.Position)));
            Assert.IsNotNull(LeiHengPreyModifier.Of(vespa));

            sim.ApplyDefense(lh, lh, level: 1, duration: 3f, angle: 360f, ParryKind.None, persistent: true);
            float hpBefore = lh.Health;
            int vwIdx = IndexOf<VespaW>(vespa);
            VespaW.Of(vespa).CombatLevel = 2;
            Assert.IsTrue(sim.Apply(vespa, Order.CastOn(vwIdx, lh.Id, lh.Position)));
            StepSeconds(sim, 0.6f);
            Assert.Less(lh.Health, hpBefore, "Prey +1 LVL must NOT boost item Guard Charm (stays LVL 1 vs LVL 2 melee).");

            // 2. Red 2 empty (-1) + Prey (+1) on LVL 1 skill (Q) must equal LVL 1 (blocked by LVL 1 shield), NOT LVL 2!
            var sim2 = new Simulation();
            var lh2 = SpawnLeiHeng(sim2, 0, Vector2.Zero);
            var en2 = sim2.Spawn(1, new Vector2(120f, 0f), 3000f, 315f, Loadouts.Proto);
            sim2.AddTalentCurrency(lh2, TalentTier.Red, 1);
            Assert.IsTrue(sim2.UnlockTalent(lh2, LeiHengTalents.TiantuiStar));
            var d2 = LeiHengD.Of(lh2);
            d2.Ammo = 0;
            d2.LoadedKind = LeiHengAmmoKind.None;
            sim2.Step();
            Assert.AreEqual(-1, lh2.CombatLevelBonus);

            Assert.IsTrue(sim2.Apply(lh2, Order.CastOn(IndexOf<LeiHengF>(lh2), en2.Id, en2.Position)));
            sim2.ApplyDefense(en2, en2, level: 1, duration: 3f, angle: 360f, ParryKind.None);
            float en2HpBefore = en2.Health;
            Assert.IsTrue(sim2.Apply(lh2, Order.Cast(0, en2.Position))); // Close Q (Base LVL 1)
            StepSeconds(sim2, 0.6f);
            Assert.AreEqual(en2HpBefore, en2.Health, 1e-3f, "Base 1 + Red2 empty (-1) + Prey (+1) must be LVL 1, blocked by LVL 1 defense.");
            Assert.IsNotNull(en2.FindModifier<DefenseModifier>(), "LVL 1 attack must not pierce LVL 1 defense.");
        }

        [Test]
        public void BladeDeflection_IgnoresStationaryLenTraps_AndStopsWhenStunned()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 315f, Loadouts.Proto);
            var len = sim.SpawnMaster(enemy, Loadouts.Len);
            Assert.IsTrue(MasterCore.Activate(sim, len, 10f, new Vector2(200f, 0f)));

            sim.AddTalentCurrency(lh, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.BladeDeflection));

            // Stationary LVL 1 trap (Speed == 0) must NOT be parried by Blade Deflection!
            var trapParams = new ProjectileParams
            {
                Radius = 110f, ForwardRadius = -1f, CollisionRadius = 110f, Level = 1,
                HitUnits = true, DestroyOnHit = false, RehitDelay = -1f, TargetUnitId = -1,
            };
            var trap = sim.LaunchProjectile(len, len.Abilities[0], -Vector2.UnitX, speed: 0f, distance: 9999f, duration: 2f,
                trapParams, origin: new Vector2(100f, 0f));
            Assert.IsTrue(sim.Apply(lh, Order.Cast(0, enemy.Position)));
            StepSeconds(sim, 0.35f);
            Assert.AreEqual(enemy.Team, trap.Team, "Blade Deflection must not flip stationary Speed==0 Len traps.");
            Assert.IsFalse(trap.Parried, "Stationary trap must not be marked Parried.");

            // Stunned Lei Heng must stop reflecting flying projectiles.
            var d = LeiHengD.Of(lh);
            d.TriggerBladeDeflection(sim, lh, Vector2.UnitX, 260f, 180f);
            sim.ApplyModifier<StunModifier>(lh, enemy, 1.0f);
            var bolt = sim.LaunchProjectile(enemy, enemy.Abilities[0], -Vector2.UnitX, speed: 1200f, distance: 600f, duration: 1f,
                ProjectileParams.Linear(radius: 40f, level: 1, destroyOnHit: true), origin: new Vector2(120f, 0f));
            StepSeconds(sim, 0.2f);
            Assert.IsFalse(bolt.Parried, "Stunned Lei Heng must not reflect incoming projectiles.");
        }

        [Test]
        public void CapoIIII_IgnoresVespaBleed_BlocksCounteredDebuffs_AndDefenseLevelUnaffectedByRed2()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var vespa = sim.Spawn(1, new Vector2(200f, 0f), 3000f, 315f, Loadouts.Vespa);
            var d = LeiHengD.Of(lh);
            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            sim.AddTalentCurrency(lh, TalentTier.Red, 1);
            sim.AddTalentCurrency(lh, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.CapoIIII));
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.TiantuiStar));
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.ReloadMastery));

            // 1. Red 2 does NOT modify defense levels (Guard Charm stays LVL 1 when loaded; Capo IIII stays LVL 2 when empty).
            Assert.AreEqual(1, lh.CombatLevelBonus);
            Assert.AreEqual(0, lh.DefenseLevelBonus, "Red 2 must affect attack levels only, not defense levels.");
            d.Ammo = 0;
            d.LoadedKind = LeiHengAmmoKind.None;
            sim.Step();
            Assert.AreEqual(-1, lh.CombatLevelBonus);
            Assert.AreEqual(0, lh.DefenseLevelBonus, "Red 2 empty must not drop Capo IIII defense level below LVL 2.");

            // 2. Casting D while Bleeding from VespaBleedModifier must NOT self-trigger Capo IIII counter!
            VespaD.ApplyBleed(sim, vespa, lh, stacks: 4);
            Assert.IsNotNull(VespaBleedModifier.Of(lh));
            int dIdx = IndexOf<LeiHengD>(lh);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(dIdx, Vector2.Zero)));
            Assert.AreSame(d, lh.Casting, "Vespa Bleed DoT on D cast start must not trigger Capo IIII melee counter.");
            Assert.AreEqual(0, d.CounterHitsRemaining);

            // Empty-ammo Capo IIII shield is still LVL 2 (blocks LVL 2 projectile).
            float hpBeforeProj = lh.Health;
            sim.LaunchProjectile(vespa, vespa.Abilities[0], -Vector2.UnitX, 2000f, 600f, 1f,
                ProjectileParams.Linear(radius: 60f, level: 2, destroyOnHit: true));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(hpBeforeProj, lh.Health, 1e-3f, "Empty-ammo Capo IIII must still block LVL 2 projectiles.");

            // 3. Intercepting an enemy Lei Heng E3 melee hit must block Tremor, Burn, AND Tremor Burst!
            var sim2 = new Simulation();
            var defLh = SpawnLeiHeng(sim2, 0, Vector2.Zero);
            var atkLh = SpawnLeiHeng(sim2, 1, new Vector2(120f, 0f));
            sim2.AddTalentCurrency(defLh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim2.UnlockTalent(defLh, LeiHengTalents.CapoIIII));
            LeiHengD.Of(defLh).Ammo = 0;
            LeiHengD.Of(atkLh).AddTremor(sim2, atkLh, defLh, 2); // Pre-existing Tremor on defender
            Assert.IsTrue(sim2.Apply(defLh, Order.Cast(IndexOf<LeiHengD>(defLh), Vector2.Zero)));
            Assert.IsTrue(sim2.Apply(atkLh, Order.Cast(IndexOf<LeiHengE>(atkLh), defLh.Position)));
            StepSeconds(sim2, 0.35f);
            Assert.AreEqual(2, TremorModifier.Of(defLh)?.Stacks ?? 0, "Countered melee hit must not add Tremor or detonate it.");
            Assert.IsNull(BurnModifier.Of(defLh), "Countered melee hit must not apply Burn.");

            // 4. Red 1 + Capo IIII + Reload Mastery: counter-only D without ammo refill must NOT trigger Reload Mastery CDR!
            var sim3 = new Simulation();
            var lh3 = SpawnLeiHeng(sim3, 0, Vector2.Zero);
            sim3.AddTalentCurrency(lh3, TalentTier.Yellow, 1);
            sim3.AddTalentCurrency(lh3, TalentTier.Red, 1);
            sim3.AddTalentCurrency(lh3, TalentTier.White, 1);
            Assert.IsTrue(sim3.UnlockTalent(lh3, LeiHengTalents.CapoIIII));
            Assert.IsTrue(sim3.UnlockTalent(lh3, LeiHengTalents.LeiHengRed));
            Assert.IsTrue(sim3.UnlockTalent(lh3, LeiHengTalents.ReloadMastery));
            var d3 = LeiHengD.Of(lh3);
            d3.ReloadUsedThisRound = true;
            d3.Ammo = 0;
            d3.LoadedKind = LeiHengAmmoKind.None;
            LeiHengQ.Of(lh3).CooldownRemaining = 10f;
            Assert.IsTrue(sim3.Apply(lh3, Order.Cast(IndexOf<LeiHengD>(lh3), Vector2.Zero)));
            StepSeconds(sim3, 1.2f);
            Assert.AreEqual(0, d3.Ammo);
            Assert.Greater(LeiHengQ.Of(lh3).CooldownRemaining, 8.2f, "Counter-only D without ammo refill must not trigger Reload Mastery -3s CDR.");
        }

        [Test]
        public void Red2_BulletCdrExcludesDAndG_AndComboBulletsDeferOverheatUntilAfterFinisher()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(120f, 0f), 12000f, 315f, Loadouts.Proto);
            sim.AddTalentCurrency(lh, TalentTier.Red, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.TiantuiStar));

            // 1. Spending 1 bullet reduces Q/W/E/R/F CD by 2 s, but NOT D or G!
            var d = LeiHengD.Of(lh);
            d.CooldownRemaining = 15f;
            LeiHengCombo.Of(lh).CooldownRemaining = 80f;
            LeiHengE.Of(lh).CooldownRemaining = 10f;
            LeiHengF.Of(lh).CooldownRemaining = 10f;
            d.ConsumeOneRound(sim, lh);
            Assert.AreEqual(15f, d.CooldownRemaining, 1e-4f, "Red 2 bullet CDR must exclude D.");
            Assert.AreEqual(80f, LeiHengCombo.Of(lh).CooldownRemaining, 1e-4f, "Red 2 bullet CDR must exclude G.");
            Assert.AreEqual(8f, LeiHengE.Of(lh).CooldownRemaining, 1e-4f, "Red 2 bullet CDR must reduce E CD by 2 s.");
            Assert.AreEqual(8f, LeiHengF.Of(lh).CooldownRemaining, 1e-4f, "Red 2 bullet CDR must reduce F CD by 2 s.");

            // 2. G Combo bullets must NOT accumulate Overheat before Coin 6 Finisher, and must apply afterward!
            var sim2 = new Simulation();
            var lh2 = SpawnLeiHeng(sim2, 0, Vector2.Zero);
            var en2 = sim2.Spawn(1, new Vector2(300f, 0f), 20000f, 315f, Loadouts.Proto);
            sim2.AddTalentCurrency(lh2, TalentTier.Red, 1);
            Assert.IsTrue(sim2.UnlockTalent(lh2, LeiHengTalents.TiantuiStar));
            Assert.IsTrue(sim2.Apply(lh2, Order.Cast(IndexOf<LeiHengCombo>(lh2), en2.Position)));

            var combo = LeiHengCombo.Of(lh2);
            bool sawZeroOverheatInBlitz = false;
            for (int t = 0; t < 480; t++)
            {
                sim2.Step();
                if (combo.Stage == LeiHengComboStage.AerialBlitz)
                {
                    Assert.IsNull(LeiHengOverheatModifier.Of(lh2), "Combo bullets must not apply Overheat before Coin 6 Finisher.");
                    sawZeroOverheatInBlitz = true;
                }
                if (combo.Stage == LeiHengComboStage.FinisherHold) break;
            }
            Assert.IsTrue(sawZeroOverheatInBlitz, "Combo must reach AerialBlitz with 0 Overheat stacks.");
            var postOh = LeiHengOverheatModifier.Of(lh2);
            Assert.IsNotNull(postOh, "Deferred Overheat from combo bullets must apply right after Coin 6 Finisher.");
            Assert.GreaterOrEqual(postOh.Stacks, 6, "All 6 bullets spent in combo must convert to Overheat after Coin 6.");
        }

        [Test]
        public void BeastlyInstinct_PreservesComboNonLethalClamp_AndComboPreyHasZeroDamageAmp()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 5000f, 315f, Loadouts.Proto);
            lh.Health = 1000f; // lower HP than victim -> Beastly Instinct +10% outgoing damage active!
            enemy.Health = 1200f; // > lh.Health, low enough that Coins 1-5 would lethal without proper clamp!
            sim.AddTalentCurrency(lh, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.BeastlyInstinct));

            var combo = LeiHengCombo.Of(lh);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(IndexOf<LeiHengCombo>(lh), enemy.Position)));
            bool sawPrey = false;
            for (int t = 0; t < 480; t++)
            {
                sim.Step();
                if (combo.Stage >= LeiHengComboStage.FlurryPass && combo.Stage <= LeiHengComboStage.AerialBlitz)
                {
                    Assert.IsTrue(enemy.IsAlive, $"Beastly Instinct must not kill victim during {combo.Stage} before Coin 6.");
                    Assert.GreaterOrEqual(enemy.Health, 1f);
                    var prey = LeiHengPreyModifier.Of(enemy);
                    if (prey != null)
                    {
                        sawPrey = true;
                        Assert.AreEqual(0f, prey.DamageAmpPercent, 1e-4f, "G Combo Prey must grant +1 LVL only (0% damage amp).");
                    }
                }
                if (combo.Stage == LeiHengComboStage.FinisherHold) break;
            }
            Assert.IsTrue(sawPrey, "G Combo must apply Prey to the captured victim.");
        }

        [Test]
        public void Shin_ProtectsCloseFlurryCastStartAndAllowsCastSteerWhileStunned()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(150f, 0f), 8000f, 315f, Loadouts.Proto);
            sim.AddTalentCurrency(lh, TalentTier.Red, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.LeiHengRed));
            var d = LeiHengD.Of(lh);
            d.RoundsSpentThisRound = LeiHengTalents.ShinRequiredRoundsSpent;
            sim.Step();
            Assert.IsNotNull(LeiHengShinModifier.Of(lh), "Shin must activate after spending required rounds.");

            // Cast Close Q -> PrepareCast sets CloseFlurry & CloseCastTime immediately!
            Assert.IsTrue(sim.Apply(lh, Order.Cast(0, enemy.Position)));
            var q = LeiHengQ.Of(lh);
            Assert.AreEqual(LeiHengSlashCastMode.CloseFlurry, q.ActiveCastMode);
            Assert.AreEqual(q.CloseCastTime, lh.CastRemaining, 1e-4f);

            // Stun during CloseFlurry cast -> Shin keeps cast alive AND allows Order.Aim steering while stunned!
            sim.ApplyModifier<StunModifier>(lh, enemy, 1.0f);
            Assert.IsTrue(lh.IsStunned);
            Assert.IsFalse(Simulation.IsEffectivelyStunned(lh), "Shin must protect CloseFlurry cast against regular stuns.");
            Assert.IsTrue(sim.Apply(lh, Order.Aim(new Vector2(0f, 300f))), "Shin must allow steering steerable casts while stunned.");
            Assert.Greater(q.FlurryDirection.Y, 0.9f, "Aim order while stunned under Shin must steer FlurryDirection.");
        }

        [Test]
        public void Scorch2v2_NonScorchAllyDoesNotStealCredit_AndMultiTargetBurstEmitsCuePerTarget()
        {
            var sim = new Simulation();
            var lhScorch = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var lhPlain = SpawnLeiHeng(sim, 0, new Vector2(80f, 0f));
            var e1 = sim.Spawn(1, new Vector2(160f, 0f), 8000f, 315f, Loadouts.Proto);
            var e2 = sim.Spawn(1, new Vector2(170f, 40f), 8000f, 315f, Loadouts.Proto);

            sim.AddTalentCurrency(lhScorch, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lhScorch, LeiHengTalents.TiantuiStarsBlade));

            // Scorch Lei Heng applies Tremor (with Scorch) + Burn to both enemies.
            var dScorch = LeiHengD.Of(lhScorch);
            var dPlain = LeiHengD.Of(lhPlain);
            dScorch.AddTremor(sim, lhScorch, e1, 2);
            dScorch.ApplyBurn(sim, lhScorch, e1, 3);
            dScorch.AddTremor(sim, lhScorch, e2, 2);
            dScorch.ApplyBurn(sim, lhScorch, e2, 3);

            // Non-Scorch allied Lei Heng triggers Tremor Burst on e1 -> Scorch damage must credit lhScorch, NOT grant Inner Strength!
            int scorchStacksBefore = LeiHengF.Of(lhScorch).EarnedStacks;
            int plainStacksBefore = LeiHengF.Of(lhPlain).EarnedStacks;
            float e1HpBefore = e1.Health;
            dPlain.TriggerTremorBurst(sim, lhPlain, e1, isScorch: false);
            Assert.Less(e1.Health, e1HpBefore, "Entangled Scorch must still deal damage when non-Scorch ally bursts.");
            Assert.AreEqual(scorchStacksBefore, LeiHengF.Of(lhScorch).EarnedStacks, "Scorch Proc damage must not double-stack Inner Strength.");
            Assert.AreEqual(plainStacksBefore, LeiHengF.Of(lhPlain).EarnedStacks, "Non-Scorch ally must not steal Scorch credit.");

            // Multi-target burst on same tick must emit a distinct AbilityCue for EACH target!
            dScorch.AddTremor(sim, lhScorch, e1, 2);
            sim.Step();
            long burstTick = sim.Tick;
            dScorch.TriggerTremorBurst(sim, lhScorch, e1, isScorch: true);
            dScorch.TriggerTremorBurst(sim, lhScorch, e2, isScorch: true);

            int dIdx = IndexOf<LeiHengD>(lhScorch);
            bool sawE1 = false, sawE2 = false;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.Tick == burstTick && ev.UnitId == lhScorch.Id && ev.Kind == SimEventKind.AbilityCue
                    && ev.AbilityIndex == dIdx && LeiHengD.TryDecodeBurstCue(ev.SecondaryId, out int tid, out bool wasScorch))
                {
                    Assert.IsTrue(wasScorch);
                    if (tid == e1.Id) sawE1 = true;
                    if (tid == e2.Id) sawE2 = true;
                }
            }
            Assert.IsTrue(sawE1 && sawE2, "Same-tick multi-target Tremor Burst must emit an AbilityCue for each bursted target.");
        }

        [Test]
        public void Red2_TanglecleaverR_Spends1Bullet_DefersOverheatUntilAfterSlam_AndSnapshotRoundTrips()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(650f, 0f), 10000f, 300f, Loadouts.Proto);
            var d = LeiHengD.Of(lh);
            var r = LeiHengR.Of(lh);
            var e = LeiHengE.Of(lh);

            sim.AddTalentCurrency(lh, TalentTier.Red, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.TiantuiStar));
            d.LoadFullCylinder(sim, lh, LeiHengAmmoKind.Savage);
            e.CooldownRemaining = 10f;

            Assert.Greater(r.SavageBonusMultiplier, r.TigermarkBonusMultiplier, "Savage R bonus multiplier must exceed single-round Tigermark bonus.");
            Assert.AreEqual(6, r.SavageBurnStacks, "Savage R must apply 6 Burn stacks.");

            float expectedRaw = LeiHengD.AttackPower(lh) * r.SlamDamageMultiplier(LeiHengAmmoKind.Savage, 1, 1.50f);
            float expectedFullDmg = sim.EstimateHitDamage(lh, enemy, expectedRaw, magical: true);
            float enemyHpBefore = enemy.Health;

            int rIdx = IndexOf<LeiHengR>(lh);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(rIdx, enemy.Position)));
            for (int t = 0; t < 80 && !r.Leaping; t++) sim.Step();

            // Mid-leap: only 1 Savage bullet spent, 5 remain, Overheat deferred until landing!
            Assert.IsTrue(r.Leaping, "R must be mid-leap after castpoint.");
            Assert.AreEqual(5, d.Ammo, "Red 2 R must spend only 1 bullet and keep the rest of the Savage cylinder.");
            Assert.AreEqual(LeiHengAmmoKind.Savage, d.LoadedKind);
            Assert.AreEqual(1, r.LeapRoundsSpent);
            Assert.AreEqual(1.50f, r.LeapSpeedMult, 1e-4f, "Savage R must record 1.50x LeapSpeedMult.");
            Assert.AreEqual(1, r.DeferredOverheatRounds);
            Assert.IsNull(LeiHengOverheatModifier.Of(lh), "Red 2 R must defer Overheat until after landing slam.");
            Assert.Greater(e.CooldownRemaining, 6.5f, "1-bullet R must only reduce E CD by 2 s, not the whole cylinder.");
            Assert.Less(e.CooldownRemaining, 7.5f, "1-bullet R must still apply -2 s bullet CDR on launch.");

            // Snapshot round-trip mid-leap must preserve LeapSpeedMult and DeferredOverheatRounds byte-for-byte
            var bytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, bytes);
            CollectionAssert.AreEqual(bytes, Snapshot(mirror), "Mid-leap LeiHengR LeapSpeedMult & DeferredOverheatRounds must round-trip.");
            var mirrorR = LeiHengR.Of(mirror.GetUnit(lh.Id));
            Assert.AreEqual(1, mirrorR.DeferredOverheatRounds);
            Assert.AreEqual(1.50f, mirrorR.LeapSpeedMult, 1e-4f);

            // Step until the exact landing tick (before Burn ticks)
            for (int t = 0; t < 60 && r.Leaping; t++) sim.Step();
            Assert.IsFalse(r.Leaping, "R must complete landing.");
            Assert.AreEqual(0f, r.LeapSpeedMult, 1e-4f, "LeapSpeedMult must reset after landing.");
            float dealt = enemyHpBefore - enemy.Health;
            Assert.AreEqual(expectedFullDmg, dealt, 0.5f, "R landing slam must deal full non-Overheated speed-scaled Savage AP damage.");
            Assert.AreEqual(6, BurnModifier.Of(enemy)?.Stacks, "Savage R must inflict 6 Burn stacks.");
            Assert.AreEqual(1, LeiHengOverheatModifier.Of(lh)?.Stacks, "Deferred Overheat must apply immediately after landing slam.");
            Assert.AreEqual(0, r.DeferredOverheatRounds);

            // Early leap interruption (stun while alive) must still flush deferred Overheat
            var sim2 = new Simulation();
            var lh2 = SpawnLeiHeng(sim2, 0, Vector2.Zero);
            var enemy2 = sim2.Spawn(1, new Vector2(900f, 0f), 10000f, 300f, Loadouts.Proto);
            sim2.AddTalentCurrency(lh2, TalentTier.Red, 1);
            Assert.IsTrue(sim2.UnlockTalent(lh2, LeiHengTalents.TiantuiStar));
            LeiHengD.Of(lh2).LoadFullCylinder(sim2, lh2, LeiHengAmmoKind.Savage);
            var r2 = LeiHengR.Of(lh2);
            Assert.IsTrue(sim2.Apply(lh2, Order.Cast(IndexOf<LeiHengR>(lh2), enemy2.Position)));
            for (int t = 0; t < 80 && !r2.Leaping; t++) sim2.Step();
            Assert.IsTrue(r2.Leaping);
            Assert.IsNull(LeiHengOverheatModifier.Of(lh2));
            sim2.ApplyModifier<StunModifier>(lh2, enemy2, 0.5f);
            sim2.Step();
            Assert.IsFalse(r2.Leaping);
            Assert.AreEqual(0, r2.DeferredOverheatRounds);
            Assert.AreEqual(1, LeiHengOverheatModifier.Of(lh2)?.Stacks, "Interrupted leap while alive must still flush deferred Overheat.");
        }

        [Test]
        public void BaseR_DefersOverheatUntilAfterSlam()
        {
            // 1. Base R without Red 2 spends all rounds, stores DeferredOverheatRounds mid-leap, and clears on landing
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(650f, 0f), 10000f, 300f, Loadouts.Proto);
            var d = LeiHengD.Of(lh);
            var r = LeiHengR.Of(lh);
            d.Ammo = 4;

            Assert.IsTrue(sim.Apply(lh, Order.Cast(IndexOf<LeiHengR>(lh), enemy.Position)));
            for (int t = 0; t < 80 && !r.Leaping; t++) sim.Step();
            Assert.IsTrue(r.Leaping);
            Assert.AreEqual(0, d.Ammo, "Base R must spend all remaining rounds.");
            Assert.AreEqual(4, r.LeapRoundsSpent);
            Assert.AreEqual(4, r.DeferredOverheatRounds);
            Assert.IsNull(LeiHengOverheatModifier.Of(lh));

            for (int t = 0; t < 60 && r.Leaping; t++) sim.Step();
            Assert.IsFalse(r.Leaping);
            Assert.AreEqual(0, r.DeferredOverheatRounds);
            Assert.IsNull(LeiHengOverheatModifier.Of(lh));
            Assert.AreEqual(4 * r.BurnStacks, BurnModifier.Of(enemy)?.Stacks);

            // 2. ConsumeAllRounds(deferOverheat: true) defers all 4 rounds until strictly after slam if Red 2 is unlocked mid-leap
            var sim2 = new Simulation();
            var lh2 = SpawnLeiHeng(sim2, 0, Vector2.Zero);
            var enemy2 = sim2.Spawn(1, new Vector2(650f, 0f), 10000f, 300f, Loadouts.Proto);
            var d2 = LeiHengD.Of(lh2);
            var r2 = LeiHengR.Of(lh2);
            d2.Ammo = 4;
            float expectedRaw = LeiHengD.AttackPower(lh2) * r2.SlamDamageMultiplier(LeiHengAmmoKind.Tigermark, 4, 1.30f);
            float expectedFullDmg = sim2.EstimateHitDamage(lh2, enemy2, expectedRaw, magical: true);
            float hpBefore = enemy2.Health;

            Assert.IsTrue(sim2.Apply(lh2, Order.Cast(IndexOf<LeiHengR>(lh2), enemy2.Position)));
            for (int t = 0; t < 80 && !r2.Leaping; t++) sim2.Step();
            Assert.AreEqual(4, r2.DeferredOverheatRounds);

            sim2.AddTalentCurrency(lh2, TalentTier.Red, 1);
            Assert.IsTrue(sim2.UnlockTalent(lh2, LeiHengTalents.TiantuiStar));
            Assert.IsNull(LeiHengOverheatModifier.Of(lh2), "Overheat must remain deferred until after R lands.");

            for (int t = 0; t < 60 && r2.Leaping; t++) sim2.Step();
            Assert.AreEqual(expectedFullDmg, hpBefore - enemy2.Health, 0.5f, "Slam must deal full non-Overheated damage.");
            Assert.AreEqual(4, LeiHengOverheatModifier.Of(lh2)?.Stacks, "All 4 deferred Overheat stacks must apply after slam.");
            Assert.AreEqual(0, r2.DeferredOverheatRounds);
        }

        [Test]
        public void QW_DashSpeedDamageScaling_NormalizedAndCappedAt100Pct()
        {
            var simRef = new Simulation();
            var lhRef = SpawnLeiHeng(simRef, 0, Vector2.Zero);
            var qRef = LeiHengQ.Of(lhRef);
            var wRef = LeiHengW.Of(lhRef);

            // Direct formula checks (+10% dash damage per +10% bonus dash speed, capped at +100% at +100% bonus speed)
            Assert.AreEqual(1.00f, LeiHengSlashDashBase.DashSpeedDamageFactor(1.00f), 1e-5f);
            Assert.AreEqual(1.30f, LeiHengSlashDashBase.DashSpeedDamageFactor(1.30f), 1e-5f);
            Assert.AreEqual(1.50f, LeiHengSlashDashBase.DashSpeedDamageFactor(1.50f), 1e-5f);
            Assert.AreEqual(1.70f, LeiHengSlashDashBase.DashSpeedDamageFactor(1.70f), 1e-5f);
            Assert.AreEqual(2.00f, LeiHengSlashDashBase.DashSpeedDamageFactor(2.00f), 1e-5f);
            Assert.AreEqual(2.00f, LeiHengSlashDashBase.DashSpeedDamageFactor(2.75f), 1e-5f, "Speed damage bonus must cap at +100%.");
            Assert.AreEqual(qRef.MinDamageMultiplier, qRef.DashDamageMultiplier(0f, 1.00f), 1e-5f);
            Assert.AreEqual(qRef.MaxDamageMultiplier * 1.30f, qRef.DashDamageMultiplier(1f, 1.30f), 1e-5f);
            Assert.AreEqual(qRef.MaxDamageMultiplier * 1.50f, qRef.DashDamageMultiplier(qRef.MaxDashSpeed * 1.50f), 1e-5f);
            Assert.AreEqual(qRef.MaxDamageMultiplier * 2.00f, qRef.DashDamageMultiplier(qRef.MaxDashSpeed * 2.50f), 1e-5f);
            Assert.AreEqual(wRef.MaxDamageMultiplier * 1.70f, wRef.DashDamageMultiplier(1f, 1.70f), 1e-5f);

            // Live simulation verification: empty (1.0x), Tigermark (1.30x), Savage (1.50x), Savage + Let's Dance (1.70x)
            (float dealt, float expected) RunFullChargeQ(LeiHengAmmoKind ammoKind, bool letsDance, bool verifySnapshot)
            {
                var s = new Simulation();
                var lh = SpawnLeiHeng(s, 0, Vector2.Zero);
                var en = s.Spawn(1, new Vector2(550f, 0f), 10000f, 300f, Loadouts.Proto);
                var d = LeiHengD.Of(lh);
                var q = LeiHengQ.Of(lh);
                if (ammoKind == LeiHengAmmoKind.None) { d.Ammo = 0; d.LoadedKind = LeiHengAmmoKind.None; }
                else d.LoadFullCylinder(s, lh, ammoKind);
                if (letsDance)
                {
                    s.AddTalentCurrency(lh, TalentTier.White, 1);
                    Assert.IsTrue(s.UnlockTalent(lh, LeiHengTalents.LetsDance));
                }

                float speedMult = LeiHengD.ComputeDashSpeedMultiplier(lh, ammoKind, letsDance ? LeiHengTalents.LetsDanceDashSpeedBonusPct : 0f);
                float expectedDmg = s.EstimateHitDamage(lh, en, LeiHengD.AttackPower(lh) * q.DashDamageMultiplier(1f, speedMult), magical: true);
                float hpBefore = en.Health;

                Assert.IsTrue(s.Apply(lh, Order.Cast(0, new Vector2(1200f, 0f))));
                bool checkedSnap = false;
                for (int t = 0; t < 120; t++)
                {
                    s.Step();
                    if (verifySnapshot && !checkedSnap && lh.Dash != null)
                    {
                        checkedSnap = true;
                        var bytes = Snapshot(s);
                        var mirror = new Simulation(isAuthority: false);
                        Restore(mirror, bytes);
                        CollectionAssert.AreEqual(bytes, Snapshot(mirror), "ActiveDashChargeT and ActiveDashSpeedMult must round-trip.");
                        var mq = LeiHengQ.Of(mirror.GetUnit(lh.Id));
                        Assert.AreEqual(1f, mq.ActiveDashChargeT, 0.02f);
                        Assert.AreEqual(speedMult, mq.ActiveDashSpeedMult, 1e-4f);
                    }
                    if (en.Health < hpBefore) break;
                }
                if (verifySnapshot) Assert.IsTrue(checkedSnap, "Must observe active Q dash for snapshot check.");
                return (hpBefore - en.Health, expectedDmg);
            }

            var (dEmpty, eEmpty) = RunFullChargeQ(LeiHengAmmoKind.None, letsDance: false, verifySnapshot: false);
            var (dTiger, eTiger) = RunFullChargeQ(LeiHengAmmoKind.Tigermark, letsDance: false, verifySnapshot: false);
            var (dSavage, eSavage) = RunFullChargeQ(LeiHengAmmoKind.Savage, letsDance: false, verifySnapshot: false);
            var (dDance, eDance) = RunFullChargeQ(LeiHengAmmoKind.Savage, letsDance: true, verifySnapshot: true);

            Assert.AreEqual(eEmpty, dEmpty, 1.0f, "Empty Q dash must deal base 1.80x AP.");
            Assert.AreEqual(eTiger, dTiger, 1.0f, "Tigermark Q dash must gain +30% dash damage.");
            Assert.AreEqual(eSavage, dSavage, 1.0f, "Savage Q dash must gain +50% dash damage.");
            Assert.AreEqual(eDance, dDance, 1.0f, "Savage + Let's Dance Q dash must gain +70% dash damage.");
            Assert.Less(dEmpty, dTiger);
            Assert.Less(dTiger, dSavage);
            Assert.Less(dSavage, dDance);
        }

        [Test]
        public void TanglecleaverR_DashSpeedDamageScaling_NormalizedAndIncludesExtremeStrength()
        {
            var simRef = new Simulation();
            var lhRef = SpawnLeiHeng(simRef, 0, Vector2.Zero);
            var rRef = LeiHengR.Of(lhRef);

            // Normalized baseline: dash-speed damage bonus scales 1:1 with speed bonus and caps at +100%
            Assert.AreEqual(rRef.DamageMultiplier, rRef.SlamDamageMultiplier(LeiHengAmmoKind.None, 0, 1.00f), 1e-4f);
            Assert.AreEqual((rRef.DamageMultiplier + 6 * rRef.TigermarkBonusMultiplier) * 1.30f, rRef.SlamDamageMultiplier(LeiHengAmmoKind.Tigermark, 6, 1.30f), 1e-4f);
            Assert.AreEqual((rRef.DamageMultiplier + rRef.SavageBonusMultiplier) * 1.50f, rRef.SlamDamageMultiplier(LeiHengAmmoKind.Savage, 1, 1.50f), 1e-4f);
            Assert.AreEqual(rRef.DamageMultiplier * 2.00f, rRef.SlamDamageMultiplier(LeiHengAmmoKind.None, 0, 2.75f), 1e-4f,
                "R dash-speed damage bonus must cap at +100%.");

            (float dealt, float expected) RunR(
                LeiHengAmmoKind ammoKind, int rounds, bool red1MaxExtreme, bool outerOnly = false)
            {
                var s = new Simulation();
                var lh = SpawnLeiHeng(s, 0, Vector2.Zero);
                var landingPoint = new Vector2(650f, 0f);
                var targetPos = outerOnly ? landingPoint + new Vector2(350f, 0f) : landingPoint;
                var enemy = s.Spawn(1, targetPos, 10000f, 300f, Loadouts.Proto);
                var d = LeiHengD.Of(lh);
                var r = LeiHengR.Of(lh);
                if (ammoKind == LeiHengAmmoKind.None || rounds <= 0)
                {
                    d.Ammo = 0;
                    d.LoadedKind = LeiHengAmmoKind.None;
                }
                else
                {
                    d.LoadFullCylinder(s, lh, ammoKind);
                    d.Ammo = rounds;
                }
                if (red1MaxExtreme)
                {
                    s.AddTalentCurrency(lh, TalentTier.Red, 1);
                    Assert.IsTrue(s.UnlockTalent(lh, LeiHengTalents.LeiHengRed));
                    LeiHengF.Of(lh).EarnedStacks = LeiHengTalents.ExtremeStrengthMaxStacks;
                    s.Step();
                }

                float speedMult = LeiHengD.ComputeDashSpeedMultiplier(lh, rounds > 0 ? ammoKind : LeiHengAmmoKind.None);
                float rawInner = LeiHengD.AttackPower(lh) * r.SlamDamageMultiplier(lh, rounds > 0 ? ammoKind : LeiHengAmmoKind.None, rounds, speedMult);
                float rawTarget = outerOnly ? (rounds > 0 ? rawInner * 0.5f : 0f) : rawInner;
                float exp = rawTarget > 0f ? s.EstimateHitDamage(lh, enemy, rawTarget, magical: true) : 0f;
                float hpBefore = enemy.Health;

                Assert.IsTrue(s.Apply(lh, Order.Cast(IndexOf<LeiHengR>(lh), landingPoint)));
                for (int t = 0; t < 80 && !r.Leaping; t++) s.Step();
                Assert.IsTrue(r.Leaping);
                Assert.AreEqual(speedMult, r.LeapSpeedMult, 1e-4f);
                for (int t = 0; t < 60 && r.Leaping; t++) s.Step();
                Assert.IsFalse(r.Leaping);

                return (hpBefore - enemy.Health, exp);
            }

            var (inEmpty, expEmpty) = RunR(LeiHengAmmoKind.None, 0, red1MaxExtreme: false);
            var (inRed1Empty, expRed1Empty) = RunR(LeiHengAmmoKind.None, 0, red1MaxExtreme: true);
            var (inTiger6, expTiger6) = RunR(LeiHengAmmoKind.Tigermark, 6, red1MaxExtreme: false);
            var (outTiger6, expOutTiger6) = RunR(LeiHengAmmoKind.Tigermark, 6, red1MaxExtreme: false, outerOnly: true);
            var (inExtreme, expExtreme) = RunR(LeiHengAmmoKind.Tigermark, 6, red1MaxExtreme: true);
            var (outExtreme, expOutExtreme) = RunR(LeiHengAmmoKind.Tigermark, 6, red1MaxExtreme: true, outerOnly: true);

            Assert.AreEqual(expEmpty, inEmpty, 0.5f, "Empty R must deal base 1.75x AP.");
            Assert.AreEqual(expRed1Empty, inRed1Empty, 0.5f, "Red 1 empty R must apply +0.75x base bonus (2.50x) and Extreme Strength speed scaling.");
            Assert.Greater(inRed1Empty, inEmpty * 2f, "Red 1 empty R at 20 Extreme Strength stacks must comfortably exceed non-Red 1 empty R.");
            Assert.AreEqual(expTiger6, inTiger6, 0.5f, "6-Tigermark R must deal normalized ~4.38x AP with +30% dash-speed scaling.");
            Assert.AreEqual(expOutTiger6, outTiger6, 0.5f, "Outer R shockwave must scale proportionally with dash speed.");
            Assert.AreEqual(expExtreme, inExtreme, 0.5f, "Red 1 Extreme Strength +30% dash speed and +0.75x base bonus must scale R slam damage.");
            Assert.AreEqual(expOutExtreme, outExtreme, 0.5f, "Red 1 Extreme Strength +30% dash speed and +0.75x base bonus must scale R outer shockwave.");
        }

        [Test]
        public void BurnDoT_NotReducedByRed1OrOverheat()
        {
            float MeasureTwoTicks(bool red1, int overheatStacks)
            {
                var s = new Simulation();
                var lh = SpawnLeiHeng(s, 0, Vector2.Zero);
                var en = s.Spawn(1, new Vector2(400f, 0f), 10000f, 300f, Loadouts.Proto);
                if (red1)
                {
                    s.AddTalentCurrency(lh, TalentTier.Red, 1);
                    Assert.IsTrue(s.UnlockTalent(lh, LeiHengTalents.LeiHengRed));
                }
                else if (overheatStacks > 0)
                {
                    s.AddTalentCurrency(lh, TalentTier.Red, 1);
                    Assert.IsTrue(s.UnlockTalent(lh, LeiHengTalents.TiantuiStar));
                    LeiHengD.Of(lh).AddOverheatStacks(s, lh, overheatStacks);
                }
                s.Step();
                LeiHengD.Of(lh).ApplyBurn(s, lh, en, 10); // 10 * 7 = 70 raw/s
                float hpBefore = en.Health;
                StepSeconds(s, 1.02f); // 2 ticks at 0.5s & 1.0s
                return hpBefore - en.Health;
            }

            float baseDmg = MeasureTwoTicks(red1: false, overheatStacks: 0);
            float red1Dmg = MeasureTwoTicks(red1: true, overheatStacks: 0);
            float overheatDmg = MeasureTwoTicks(red1: false, overheatStacks: 10);
            float extremeOverheatDmg = MeasureTwoTicks(red1: false, overheatStacks: 40);

            float expectedTenStackDps = LeiHengD.FromData().BurnDpsPerStack * 10f;
            Assert.AreEqual(expectedTenStackDps, baseDmg, 0.5f, "10 Burn stacks over 1 s must match 10 * BurnDpsPerStack raw (Proto has 0% MR).");
            Assert.AreEqual(baseDmg, red1Dmg, 0.5f, "Red 1 -10% outgoing penalty must not reduce Burn DoT.");
            Assert.AreEqual(baseDmg, overheatDmg, 0.5f, "Red 2 Overheat outgoing penalty must not reduce Burn DoT.");
            Assert.AreEqual(baseDmg, extremeOverheatDmg, 0.5f, "Even >=100% Overheat penalty must not zero out Burn DoT.");
        }

        [Test]
        public void Red1_CapoIIII_FullAmmoReload_DoesNotWasteOncePerRoundReload()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var attacker = SpawnLeiHeng(sim, 1, new Vector2(180f, 0f));
            var d = LeiHengD.Of(lh);
            var q = LeiHengQ.Of(lh);
            int dIdx = IndexOf<LeiHengD>(lh);

            sim.AddTalentCurrency(lh, TalentTier.Red, 1);
            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            sim.AddTalentCurrency(lh, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.LeiHengRed));
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.CapoIIII));
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.ReloadMastery));

            // 1. Full-ammo D that finishes cleanly does not waste ReloadUsedThisRound or trigger Reload Mastery
            q.CooldownRemaining = 10f;
            Assert.AreEqual(6, d.Ammo);
            Assert.IsTrue(sim.Apply(lh, Order.Cast(dIdx, Vector2.Zero)));
            StepSeconds(sim, 1.2f);
            Assert.IsFalse(d.ReloadUsedThisRound, "Uninterrupted full-ammo D must not consume Red 1's once-per-round reload.");
            Assert.Greater(q.CooldownRemaining, 8.2f, "Full-ammo D must not trigger Reload Mastery.");

            // 2. Full-ammo D interrupted by Capo IIII melee counter spends 2 rounds on Double Slash,
            //    yet must NOT waste ReloadUsedThisRound, refill ammo, or trigger Reload Mastery!
            d.CooldownRemaining = 0f;
            q.CooldownRemaining = 10f;
            Assert.IsTrue(sim.Apply(lh, Order.Cast(dIdx, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(attacker, Order.Cast(0, lh.Position))); // Close Q triggers Capo IIII!
            StepSeconds(sim, 0.26f); // Slash 1 landed (6 -> 5), Slash 2 pending!
            Assert.AreEqual(1, d.CounterHitsRemaining);

            // Snapshot mid-counter must preserve reloadStartedFull
            var midBytes = Snapshot(sim);
            var mirror = new Simulation(isAuthority: false);
            Restore(mirror, midBytes);
            CollectionAssert.AreEqual(midBytes, Snapshot(mirror), "Mid-counter reloadStartedFull must round-trip.");

            StepSeconds(sim, 0.35f); // Slash 2 lands (5 -> 4) and counter completes
            Assert.AreEqual(0, d.CounterHitsRemaining);
            Assert.AreEqual(4, d.Ammo, "Full-ammo Red 1 Capo IIII counter must keep spent ammo instead of burning round reload.");
            Assert.IsFalse(d.ReloadUsedThisRound, "Full-ammo Capo IIII counter must NOT burn Red 1's once-per-round reload.");
            Assert.Greater(q.CooldownRemaining, 8.2f, "Full-ammo Capo IIII counter must NOT trigger Reload Mastery.");

            // 3. Subsequent reload while below max ammo (4/6) STILL refills to 6/6, marks ReloadUsedThisRound, and triggers Reload Mastery!
            d.CooldownRemaining = 0f;
            q.CooldownRemaining = 10f;
            Assert.IsTrue(sim.Apply(lh, Order.Cast(dIdx, Vector2.Zero)));
            StepSeconds(sim, 1.2f);
            Assert.AreEqual(6, d.Ammo);
            Assert.IsTrue(d.ReloadUsedThisRound, "Non-full reload must consume Red 1's once-per-round reload.");
            Assert.Less(q.CooldownRemaining, 8.2f, "Actual refill must trigger Reload Mastery -1 s CDR.");
        }

        [Test]
        public void CapoIIII_CountersZenitsuDirectOnlyDash_WithoutBeingStunnedOrMarked()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var zenKv = HeroData.Hero(Loadouts.ZenitsuHero);
            var zenitsu = sim.Spawn(1, new Vector2(250f, 0f), Kv1.Float(zenKv, "StatusHealth", 1800f), Kv1.Float(zenKv, "MovementSpeed", 315f), Loadouts.Zenitsu);

            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.CapoIIII));
            sim.AddTalentCurrency(zenitsu, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(zenitsu, ZenitsuTalents.LightningForm));

            // Fully charge Zenitsu reserve so Q launches immediately as an IsDirectOnly full-charge dash
            var zenD = ZenitsuD.Of(zenitsu);
            zenD.StoredCharge = zenD.MaxCharge;

            // Lei Heng begins Reload (D)
            Assert.IsTrue(sim.Apply(lh, Order.Cast(IndexOf<LeiHengD>(lh), Vector2.Zero)));
            sim.Step();

            float lhHpBefore = lh.Health;
            float zenHpBefore = zenitsu.Health;

            // Zenitsu dashes directly through reloading Lei Heng at max speed
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, new Vector2(-950f, 0f))));
            Assert.IsNotNull(zenitsu.Dash);

            bool lhEverStunned = false;
            bool zenEverStunned = false;
            bool zenEverFinishing = false;
            for (int t = 0; t < 120; t++)
            {
                sim.Step();
                if (lh.IsStunned) lhEverStunned = true;
                if (zenitsu.IsStunned) zenEverStunned = true;
                if (zenD.Finishing) zenEverFinishing = true;
            }

            Assert.AreEqual(lhHpBefore, lh.Health, 1e-3f, "Capo IIII must negate Zenitsu dash damage.");
            Assert.IsFalse(lhEverStunned, "Zenitsu must not stun Lei Heng when countered by Capo IIII.");
            Assert.IsFalse(zenEverFinishing, "Zenitsu must not enter D finisher after being countered by Capo IIII.");
            Assert.IsFalse(zenD.HasMark(lh.Id), "Zenitsu must not leave a D mark on Lei Heng after being countered.");
            Assert.IsTrue(zenEverStunned, "Capo IIII counter must hit and stun IsDirectOnly Zenitsu.");
            Assert.Less(zenitsu.Health, zenHpBefore, "Capo IIII counter must deal damage through Zenitsu's IsDirectOnly dash.");
            Assert.IsNotNull(BurnModifier.Of(zenitsu), "Capo IIII counter must apply Burn to IsDirectOnly Zenitsu.");
            Assert.GreaterOrEqual(TremorModifier.Of(zenitsu)?.Stacks ?? 0, 1, "Capo IIII counter must apply Tremor to IsDirectOnly Zenitsu.");
        }

        [Test]
        public void SlashDashAndRecasts_ExposeCloseInnerRangeAndFrontalConeHints()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var q = LeiHengQ.Of(lh);
            var w = LeiHengW.Of(lh);
            var q2 = LeiHengQRecast.Of(lh);
            var w2 = LeiHengWRecast.Of(lh);

            Assert.AreEqual(q.CloseRange, q.InnerRangeHintFor(lh), 1e-3f, "Q must expose CloseRange as inner range hint.");
            Assert.AreEqual(w.CloseRange, w.InnerRangeHintFor(lh), 1e-3f, "W must expose CloseRange as inner range hint.");
            Assert.AreEqual(0f, q.ConeAngleHintFor(lh), 1e-3f);
            Assert.AreEqual(q2.SlashAngle, q2.ConeAngleHintFor(lh), 1e-3f, "Q2 recast must aim as a frontal cone, not a cursor circle.");
            Assert.AreEqual(q2.SlashRadius, q2.AreaHintFor(lh), 1e-3f);
            Assert.AreEqual(w2.SlashAngle, w2.ConeAngleHintFor(lh), 1e-3f, "W2 recast must aim as a frontal cone, not a cursor circle.");
            Assert.AreEqual(w2.SlashRadius, w2.AreaHintFor(lh), 1e-3f);
        }

        [Test]
        public void TanglecleaverR_And_ComboFinisher_KnockUpAndStunIndependentlyOfTremor()
        {
            // 1. R inner slam with 0 pre-existing Tremor (burst alone is only 1 stack = 0.15 s) still knocks straight up and stuns >= 0.30 s.
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var enemy = SpawnLeiHeng(sim, 1, new Vector2(450f, 0f));
            enemy.MaxHealth = enemy.Health = 5000f;
            var r = LeiHengR.Of(lh);

            Assert.IsTrue(sim.Apply(lh, Order.Cast(IndexOf<LeiHengR>(lh), enemy.Position)));
            for (int t = 0; t < 150 && enemy.Knockback == null; t++) sim.Step();

            Assert.IsNotNull(enemy.Knockback, "R inner slam must apply vertical knockup.");
            Assert.GreaterOrEqual(enemy.Knockback.Height, 150f, "R inner slam knockup must lift target visibly upward.");
            Assert.AreEqual(r.SlamKnockupDuration, enemy.Knockback.Duration, 1e-3f);
            Assert.AreEqual(0f, Vector2.Distance(enemy.Knockback.Start, enemy.Knockback.End), 1e-2f, "R knockup should be vertical without pushing away.");
            Assert.IsTrue(enemy.IsStunned);
            Assert.GreaterOrEqual(enemy.MaxStunRemaining, r.SlamStunDuration - 0.03f, "R slam stun must be >= 0.30 s regardless of 1-stack Tremor (0.15 s).");

            // Larger Tremor Burst stun (e.g. 6 stacks -> 0.90 s) must still take precedence over the 0.30 s base slam stun.
            r.CooldownRemaining = 0f;
            lh.LockRemaining = 0f;
            enemy.Knockback = null;
            sim.Dispel(enemy, strong: true);
            LeiHengD.Of(lh).AddTremor(sim, lh, enemy, 5); // +1 on slam = 6 stacks -> 0.90 s
            Assert.IsTrue(sim.Apply(lh, Order.Cast(IndexOf<LeiHengR>(lh), enemy.Position)));
            for (int t = 0; t < 150 && enemy.Knockback == null; t++) sim.Step();
            Assert.GreaterOrEqual(enemy.MaxStunRemaining, 0.85f, "Longer Tremor Burst stun must not be truncated by 0.30 s slam stun.");

            // 2. G Combo Coin 6 Finisher knocks up (Height >= 195 u) and stuns >= 0.30 s even for a fresh enemy entering only for Coin 6 (1 Tremor = 0.15 s).
            var simG = new Simulation();
            var lhG = SpawnLeiHeng(simG, 0, Vector2.Zero);
            var primary = SpawnLeiHeng(simG, 1, new Vector2(450f, 0f));
            var lateTank = SpawnLeiHeng(simG, 1, new Vector2(2000f, 0f));
            primary.MaxHealth = primary.Health = 8000f;
            lateTank.MaxHealth = lateTank.Health = 8000f;
            var gc = LeiHengCombo.Of(lhG);
            Assert.IsTrue(simG.Apply(lhG, Order.Cast(IndexOf<LeiHengCombo>(lhG), primary.Position)));

            bool movedLate = false;
            bool finished = false;
            for (int t = 0; t < 700; t++)
            {
                simG.Step();
                if (!movedLate && gc.Stage == LeiHengComboStage.AerialBlitz)
                {
                    movedLate = true;
                    lateTank.Position = gc.VictimAnchor + new Vector2(0f, 180f); // inside 280u FinisherAoeRadius, 0 prior Tremor
                }
                if (gc.Stage == LeiHengComboStage.FinisherHold) { finished = true; break; }
            }
            Assert.IsTrue(finished);
            Assert.IsNotNull(lateTank.Knockback, "Coin 6 finisher must knock surviving targets up and back.");
            Assert.GreaterOrEqual(lateTank.Knockback.Height, 195f, "Coin 6 finisher must lift surviving targets visibly upward.");
            Assert.IsTrue(lateTank.IsStunned);
            Assert.GreaterOrEqual(lateTank.MaxStunRemaining, gc.FinisherStunDuration - 0.03f,
                "Coin 6 finisher must apply >= 0.30 s stun even when enemy only had 1 Tremor stack (0.15 s).");
        }

        [Test]
        public void CooldownMultiplier_ScalesLeiHengF_NotLeiHengCombo()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var master = sim.SpawnMaster(lh, Loadouts.Shiro); // Stage 1 Shirou -> CooldownMultiplier = 1.20f
            var enemy = SpawnLeiHeng(sim, 1, new Vector2(450f, 0f));
            var f = LeiHengF.Of(lh);
            var combo = LeiHengCombo.Of(lh);
            int fIdx = IndexOf<LeiHengF>(lh);
            int gIdx = IndexOf<LeiHengCombo>(lh);

            float slowMult = lh.CooldownMultiplier;
            Assert.Greater(slowMult, 1f, "Stage 1 Shirou must slow cooldowns");

            // Base LeiHengF and Yellow 4 UnrelentingHunt both scale with CooldownMultiplier.
            Assert.AreEqual(f.Cooldown * slowMult, f.EffectiveCooldown(lh), 1e-4f);
            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.UnrelentingHunt));
            Assert.AreEqual(LeiHengTalents.UnrelentingHuntCooldown * slowMult, f.EffectiveCooldown(lh), 1e-4f);

            Assert.IsTrue(sim.Apply(lh, Order.CastOn(fIdx, enemy.Id, enemy.Position)));
            Assert.AreEqual(LeiHengTalents.UnrelentingHuntCooldown * slowMult, f.CooldownRemaining, 0.05f,
                "LeiHengF cast must apply CooldownMultiplier");

            // LeiHengCombo uses raw Cooldown (unscaled by CooldownMultiplier), matching all other hero combos.
            Assert.IsTrue(sim.Apply(lh, Order.Cast(gIdx, new Vector2(0f, 500f))));
            Assert.AreSame(combo, lh.Casting);
            Assert.AreEqual(combo.Cooldown, combo.CooldownRemaining, 1e-4f,
                "LeiHengCombo OnCastStart must assign raw Cooldown");

            StepSeconds(sim, combo.CastTimeFor(lh) + 0.02f);
            Assert.IsNull(lh.Casting);
            Assert.AreEqual(combo.Cooldown - combo.CastTimeFor(lh), combo.CooldownRemaining, 0.15f,
                "LeiHengCombo Execute must assign raw Cooldown minus CastTime");

            sim.ForceEndHeroCombos(lh);
            if (lh.Dash != null) sim.EndDash(lh, DashEnd.Interrupted);
            combo.CooldownRemaining = 0f;
            combo.ApplyInterruptCooldown(sim, lh, startCooldown: true, beforeCastStart: true);
            Assert.AreEqual(combo.Cooldown, combo.CooldownRemaining, 1e-4f,
                "LeiHengCombo ApplyInterruptCooldown(beforeCastStart) must assign raw Cooldown");

            // Stage 6+ Shirou CDR: F shrinks while Combo still uses raw Cooldown.
            sim.Rounds.UniversalShop = true;
            ShiroEvolution.Sync(sim, master);
            float fastMult = lh.CooldownMultiplier;
            Assert.Less(fastMult, 1f, "Stage 6+ Shirou must reduce cooldowns");
            Assert.AreEqual(LeiHengTalents.UnrelentingHuntCooldown * fastMult, f.EffectiveCooldown(lh), 1e-4f);
            combo.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(lh, Order.Cast(gIdx, new Vector2(0f, 500f))));
            Assert.AreEqual(combo.Cooldown, combo.CooldownRemaining, 1e-4f,
                "LeiHengCombo must ignore CDR CooldownMultiplier too");
        }

        static Unit SpawnVespa(Simulation sim, int team, Vector2 pos)
        {
            var kv = HeroData.Hero(Loadouts.VespaHero);
            return sim.Spawn(team, pos, Kv1.Float(kv, "StatusHealth", 2000f), Kv1.Float(kv, "MovementSpeed", 315f), Loadouts.Vespa);
        }

        static Unit SpawnZenitsu(Simulation sim, int team, Vector2 pos)
        {
            var kv = HeroData.Hero(Loadouts.ZenitsuHero);
            return sim.Spawn(team, pos, Kv1.Float(kv, "StatusHealth", 1800f), Kv1.Float(kv, "MovementSpeed", 315f), Loadouts.Zenitsu);
        }

        [Test]
        public void CapoIIII_CountersHighSpeedZenitsuAndVespaDashes_WithRealisticViewLag()
        {
            // 1. Zenitsu full-charge Q (10000 u/s) dashing straight through reloading Lei Heng with ViewLag = 6 ticks.
            var simZ = new Simulation();
            var lhZ = SpawnLeiHeng(simZ, 0, Vector2.Zero);
            var zen = SpawnZenitsu(simZ, 1, new Vector2(500f, 0f));
            lhZ.ViewLag = 6f;
            simZ.AddTalentCurrency(lhZ, TalentTier.Yellow, 1);
            Assert.IsTrue(simZ.UnlockTalent(lhZ, LeiHengTalents.CapoIIII));
            simZ.AddTalentCurrency(zen, TalentTier.Yellow, 1);
            Assert.IsTrue(simZ.UnlockTalent(zen, ZenitsuTalents.LightningForm));
            var zenD = ZenitsuD.Of(zen);
            zenD.StoredCharge = zenD.MaxCharge;
            var lhZD = LeiHengD.Of(lhZ);
            lhZD.Ammo = 2;

            Assert.IsTrue(simZ.Apply(lhZ, Order.Cast(IndexOf<LeiHengD>(lhZ), Vector2.Zero)));
            StepSeconds(simZ, 0.15f);
            float lhHpBefore = lhZ.Health;
            float zenHpBefore = zen.Health;

            Assert.IsTrue(simZ.Apply(zen, Order.Cast(0, new Vector2(-950f, 0f))));
            bool zenHalted = false;
            bool zenStunned = false;
            bool lhStunned = false;
            int zenSlashHits = 0;
            for (int t = 0; t < 60; t++)
            {
                float hpBeforeTick = zen.Health;
                simZ.Step();
                if (lhZ.IsStunned) lhStunned = true;
                if (zen.IsStunned) zenStunned = true;
                if (lhZD.CounterHitsRemaining > 0 && zen.Dash == null) zenHalted = true;
                if (hpBeforeTick - zen.Health > 30f) zenSlashHits++;
            }
            Assert.AreEqual(lhHpBefore, lhZ.Health, 1e-3f, "Capo IIII must negate Zenitsu Q damage even at ViewLag = 6.");
            Assert.IsFalse(lhStunned, "Zenitsu Q must not stun Lei Heng when countered.");
            Assert.IsTrue(zenHalted, "Capo IIII must immediately halt Zenitsu's dash at contact.");
            Assert.IsTrue(zenStunned, "Capo IIII counter must hit and stun Zenitsu even at ViewLag = 6.");
            Assert.AreEqual(2, zenSlashHits, "Both Capo IIII counter slashes must connect with Zenitsu.");
            Assert.Less(zen.Health, zenHpBefore - 100f);
            Assert.IsFalse(zenD.HasMark(lhZ.Id));
            Assert.AreEqual(lhZD.EffectiveMaxAmmo(lhZ), lhZD.Ammo, "Counter completion must refill Lei Heng's cylinder.");

            // 2. Vespa F 3+ stack flurry (8400 u/s) with Client ViewLag = 6.
            var simV = new Simulation();
            var lhV = SpawnLeiHeng(simV, 0, Vector2.Zero);
            var vespa = SpawnVespa(simV, 1, new Vector2(1600f, 0f));
            lhV.ViewLag = 6f;
            simV.AddTalentCurrency(lhV, TalentTier.Yellow, 1);
            Assert.IsTrue(simV.UnlockTalent(lhV, LeiHengTalents.CapoIIII));
            var vF = VespaF.Of(vespa);
            Assert.IsTrue(simV.Apply(vespa, Order.Cast(IndexOf<VespaF>(vespa), Vector2.Zero)));
            StepSeconds(simV, vF.CastTime + 0.05f);
            Assert.IsTrue(vF.BuffActive, "Vespa F speed buff must be active after castpoint.");

            float lhVHpBefore = lhV.Health;
            float vespaHpBefore = vespa.Health;

            // Walk Vespa toward Lei Heng to build >= 3 F stacks (~1200 u) and auto-trigger flurry into reloading Lei Heng.
            Assert.IsTrue(simV.Apply(vespa, Order.Move(lhV.Position)));
            bool startedReload = false;
            bool vespaStunned = false;
            bool sawFlurryTrigger = false;
            int vespaSlashHits = 0;
            for (int t = 0; t < 180; t++)
            {
                if (!startedReload && Vector2.Distance(vespa.Position, lhV.Position) <= 550f)
                {
                    startedReload = true;
                    Assert.IsTrue(simV.Apply(lhV, Order.Cast(IndexOf<LeiHengD>(lhV), Vector2.Zero)));
                }
                float hpBeforeTick = vespa.Health;
                simV.Step();
                if (vF.FlurryActive) sawFlurryTrigger = true;
                if (vespa.IsStunned) vespaStunned = true;
                if (hpBeforeTick - vespa.Health > 30f) vespaSlashHits++;
            }
            Assert.IsTrue(startedReload);
            Assert.IsTrue(sawFlurryTrigger, "Vespa F flurry must have triggered against Lei Heng.");
            Assert.AreEqual(lhVHpBefore, lhV.Health, 1e-3f, "Capo IIII must negate Vespa F flurry damage and abort remaining passes.");
            Assert.IsFalse(vF.FlurryActive, "Vespa F flurry must terminate immediately on Capo IIII counter.");
            Assert.IsTrue(vespaStunned, "Capo IIII must stun Vespa out of F flurry even at ViewLag = 6.");
            Assert.AreEqual(2, vespaSlashHits, "Both Capo IIII counter slashes must hit Vespa.");
            Assert.Less(vespa.Health, vespaHpBefore - 100f);
        }

        [Test]
        public void CapoIIII_GapCloseDashesMidRangeVespaW_AndRoundTripsMidDashSnapshot()
        {
            var sim = new Simulation();
            var lh = SpawnLeiHeng(sim, 0, Vector2.Zero);
            var vespa = SpawnVespa(sim, 1, new Vector2(220f, 0f));
            lh.ViewLag = 5f;
            sim.AddTalentCurrency(lh, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(lh, LeiHengTalents.CapoIIII));
            var d = LeiHengD.Of(lh);
            d.Ammo = 1;

            Assert.IsTrue(sim.Apply(lh, Order.Cast(IndexOf<LeiHengD>(lh), Vector2.Zero)));
            sim.Step();

            float lhHpBefore = lh.Health;
            float vespaHpBefore = vespa.Health;
            // Vespa dashes backward to (430, 0) (> 240 u instant range, <= 450 u Vespa W thrust reach & 500 u Capo IIII range).
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(IndexOf<VespaW>(vespa), new Vector2(430f, 0f))));

            bool sawGapDash = false;
            bool roundTripped = false;
            int slashHits = 0;
            for (int t = 0; t < 80; t++)
            {
                float hpBeforeTick = vespa.Health;
                sim.Step();
                if (hpBeforeTick - vespa.Health > 30f) slashHits++;
                if (!sawGapDash && d.IsCounterGapDashing(lh))
                {
                    sawGapDash = true;
                    Assert.AreEqual(2, d.CounterHitsRemaining);
                    Assert.IsTrue(vespa.IsStunned, "Gap-close counter must apply pre-dash stagger stun to unshielded attacker.");
                    var snap = Snapshot(sim);
                    var mirror = new Simulation(isAuthority: false);
                    Restore(mirror, snap);
                    CollectionAssert.AreEqual(snap, Snapshot(mirror), "Mid-gap-dash Capo IIII state must round-trip.");
                    roundTripped = true;
                }
            }

            Assert.IsTrue(sawGapDash, "Countering Vespa W from 430 u must launch Capo IIII gap-close dash.");
            Assert.IsTrue(roundTripped);
            Assert.AreEqual(lhHpBefore, lh.Health, 1e-3f, "Capo IIII must negate Vespa W damage.");
            Assert.AreEqual(2, slashHits, "Gap-close Capo IIII must close distance and land both slashes.");
            Assert.Less(vespa.Health, vespaHpBefore - 90f);
            Assert.Greater(lh.Position.X, 200f, "Lei Heng must have dashed toward Vespa.");
            Assert.AreEqual(d.EffectiveMaxAmmo(lh), d.Ammo, "Reload must complete after gap-close Double Slash.");
        }

        [Test]
        public void CapoIIII_HaltsHwandoVespaE2AndEWave_AndDoesNotProcOnZeroDamageHwandoD()
        {
            // 1. Hwando Vespa E2 (IgnoresStunDuringDash == true): Capo IIII must halt the dash, prevent Gungnir impale, and land both slashes.
            var sim1 = new Simulation();
            var lh1 = SpawnLeiHeng(sim1, 0, Vector2.Zero);
            var vespa1 = SpawnVespa(sim1, 1, new Vector2(400f, 0f));
            lh1.ViewLag = 4f;
            sim1.AddTalentCurrency(lh1, TalentTier.Yellow, 1);
            Assert.IsTrue(sim1.UnlockTalent(lh1, LeiHengTalents.CapoIIII));
            sim1.AddTalentCurrency(vespa1, TalentTier.Red, 1);
            Assert.IsTrue(sim1.UnlockTalent(vespa1, VespaTalents.Hwando));

            var stinger = VespaE.Of(vespa1).Stinger;
            Assert.IsNotNull(stinger);
            Assert.IsTrue(sim1.Apply(lh1, Order.Cast(IndexOf<LeiHengD>(lh1), Vector2.Zero)));
            sim1.Step();
            float lh1Hp = lh1.Health;
            float v1Hp = vespa1.Health;

            stinger.Execute(sim1, vespa1, CastTarget.At(new Vector2(-400f, 0f)));
            Assert.IsNotNull(vespa1.Dash, "Hwando Vespa E2 Stinger dash must start.");
            Assert.IsTrue(stinger.IgnoresStunDuringDash(vespa1, vespa1.Dash), "Hwando E2 must ignore stuns during dash.");
            bool e2StoppedEarly = false;
            bool lh1Stunned = false;
            int e2SlashHits = 0;
            for (int t = 0; t < 80; t++)
            {
                float hpBeforeTick = vespa1.Health;
                sim1.Step();
                if (lh1.IsStunned) lh1Stunned = true;
                if (LeiHengD.Of(lh1).CounterHitsRemaining > 0 && vespa1.Dash == null) e2StoppedEarly = true;
                if (hpBeforeTick - vespa1.Health > 30f) e2SlashHits++;
            }
            Assert.AreEqual(lh1Hp, lh1.Health, 1e-3f, "Capo IIII must negate Hwando E2 damage.");
            Assert.IsFalse(lh1Stunned, "Countered Hwando E2 must not stun or impale Lei Heng.");
            Assert.IsTrue(e2StoppedEarly, "Capo IIII must halt stun-immune Hwando E2 dash via EndDash.");
            Assert.AreEqual(2, e2SlashHits, "Both Capo IIII slashes must land on halted Hwando Vespa.");
            Assert.Less(vespa1.Health, v1Hp - 100f);

            // 2. Hwando Vespa E melee cleave: countered -> must NOT fire the 3.8x AGI wave projectile or deal damage.
            var sim2 = new Simulation();
            var lh2 = SpawnLeiHeng(sim2, 0, Vector2.Zero);
            var vespa2 = SpawnVespa(sim2, 1, new Vector2(220f, 0f));
            sim2.AddTalentCurrency(lh2, TalentTier.Yellow, 1);
            Assert.IsTrue(sim2.UnlockTalent(lh2, LeiHengTalents.CapoIIII));
            sim2.AddTalentCurrency(vespa2, TalentTier.Red, 1);
            Assert.IsTrue(sim2.UnlockTalent(vespa2, VespaTalents.Hwando));

            Assert.IsTrue(sim2.Apply(lh2, Order.Cast(IndexOf<LeiHengD>(lh2), Vector2.Zero)));
            Assert.IsTrue(sim2.Apply(vespa2, Order.Cast(IndexOf<VespaE>(vespa2), lh2.Position)));
            float lh2Hp = lh2.Health;
            float v2Hp = vespa2.Health;
            bool waveSpawned = false;
            int eSlashHits = 0;
            for (int t = 0; t < 90; t++)
            {
                float hpBeforeTick = vespa2.Health;
                sim2.Step();
                if (sim2.Projectiles.Count > 0) waveSpawned = true;
                if (hpBeforeTick - vespa2.Health > 30f) eSlashHits++;
            }
            Assert.IsFalse(waveSpawned, "Countered Hwando Vespa E must not launch its 3.8x AGI wave projectile.");
            Assert.AreEqual(lh2Hp, lh2.Health, 1e-3f, "Lei Heng must take 0 damage from countered Hwando Vespa E.");
            Assert.AreEqual(2, eSlashHits, "Hwando Vespa must take both Capo IIII slashes.");
            Assert.Less(vespa2.Health, v2Hp - 100f);

            // 3. Hwando Vespa D (0-damage spin): must NOT proc Capo IIII; stuns and interrupts Reload as intended.
            var sim3 = new Simulation();
            var lh3 = SpawnLeiHeng(sim3, 0, Vector2.Zero);
            var vespa3 = SpawnVespa(sim3, 1, new Vector2(180f, 0f));
            sim3.AddTalentCurrency(lh3, TalentTier.Yellow, 1);
            Assert.IsTrue(sim3.UnlockTalent(lh3, LeiHengTalents.CapoIIII));
            sim3.AddTalentCurrency(vespa3, TalentTier.Red, 1);
            Assert.IsTrue(sim3.UnlockTalent(vespa3, VespaTalents.Hwando));
            var d3 = LeiHengD.Of(lh3);

            Assert.IsTrue(sim3.Apply(lh3, Order.Cast(IndexOf<LeiHengD>(lh3), Vector2.Zero)));
            Assert.IsTrue(sim3.Apply(vespa3, Order.Cast(IndexOf<VespaHwandoD>(vespa3), Vector2.Zero)));
            float v3Hp = vespa3.Health;
            bool lh3Stunned = false;
            bool counterEverTriggered = false;
            for (int t = 0; t < 40; t++)
            {
                sim3.Step();
                if (lh3.IsStunned) lh3Stunned = true;
                if (d3.CounterHitsRemaining > 0) counterEverTriggered = true;
            }
            Assert.IsFalse(counterEverTriggered, "Zero-damage Hwando Vespa D must NOT proc Capo IIII.");
            Assert.IsTrue(lh3Stunned, "Zero-damage Hwando Vespa D must stun reloading Lei Heng.");
            Assert.AreEqual(v3Hp, vespa3.Health, 1e-3f, "Hwando Vespa must take 0 damage from non-proccing Reload.");
        }

        [Test]
        public void CapoIIII_BlocksZenitsuRed1RetaliationAndCloseTPasses()
        {
            // 1. Red 1 Zenitsu near max charge dashing into Capo IIII: Retaliation burst must not damage or stun Lei Heng.
            var sim1 = new Simulation();
            var lh1 = SpawnLeiHeng(sim1, 0, Vector2.Zero);
            var zen1 = SpawnZenitsu(sim1, 1, new Vector2(300f, 0f));
            sim1.AddTalentCurrency(lh1, TalentTier.Yellow, 1);
            Assert.IsTrue(sim1.UnlockTalent(lh1, LeiHengTalents.CapoIIII));
            sim1.AddTalentCurrency(zen1, TalentTier.Red, 1);
            Assert.IsTrue(sim1.UnlockTalent(zen1, ZenitsuTalents.ThunderRetaliation));
            var zen1D = ZenitsuD.Of(zen1);
            zen1D.StoredCharge = zen1D.EffectiveMaxCharge(zen1) - 0.05f; // Any counter hit pushes to max and fires Retaliation

            Assert.IsTrue(sim1.Apply(lh1, Order.Cast(IndexOf<LeiHengD>(lh1), Vector2.Zero)));
            sim1.Step();
            float lh1Hp = lh1.Health;
            Assert.IsTrue(sim1.Apply(zen1, Order.Cast(0, new Vector2(-600f, 0f))));
            bool lh1Stunned = false;
            for (int t = 0; t < 90; t++)
            {
                sim1.Step();
                if (lh1.IsStunned) lh1Stunned = true;
            }
            Assert.AreEqual(lh1Hp, lh1.Health, 1e-3f, "Zenitsu Red 1 Retaliation triggered by counter Slash 1 must deal 0 damage to Lei Heng.");
            Assert.IsFalse(lh1Stunned, "Zenitsu Red 1 Retaliation triggered by counter Slash 1 must not stun Lei Heng.");

            // 2. Zenitsu T close opening (from 320 u -> triggers Capo IIII gap-close dash) must not launch passes.
            var sim2 = new Simulation();
            var lh2 = SpawnLeiHeng(sim2, 0, Vector2.Zero);
            var zen2 = SpawnZenitsu(sim2, 1, new Vector2(320f, 0f));
            sim2.AddTalentCurrency(lh2, TalentTier.Yellow, 1);
            Assert.IsTrue(sim2.UnlockTalent(lh2, LeiHengTalents.CapoIIII));
            var zen2D = ZenitsuD.Of(zen2);
            zen2D.StoredCharge = zen2D.MaxCharge;
            var zen2T = ZenitsuT.Of(zen2);

            Assert.IsTrue(sim2.Apply(lh2, Order.Cast(IndexOf<LeiHengD>(lh2), Vector2.Zero)));
            sim2.Step();
            float lh2Hp = lh2.Health;
            float zen2Hp = zen2.Health;
            Assert.IsTrue(sim2.Apply(zen2, Order.CastOn(IndexOf<ZenitsuT>(zen2), lh2.Id, lh2.Position)));
            bool enteredPasses = false;
            bool sawGapDash = false;
            int zen2SlashHits = 0;
            for (int t = 0; t < 90; t++)
            {
                float hpBeforeTick = zen2.Health;
                sim2.Step();
                if (zen2T.Stage == ThunderDanceStage.Passes) enteredPasses = true;
                if (LeiHengD.Of(lh2).IsCounterGapDashing(lh2)) sawGapDash = true;
                if (hpBeforeTick - zen2.Health > 30f) zen2SlashHits++;
            }
            Assert.IsFalse(enteredPasses, "Countered Zenitsu T close opening must not launch pass dashes.");
            Assert.IsTrue(sawGapDash, "Countering Zenitsu T opening from 320 u must gap-close dash.");
            Assert.AreEqual(lh2Hp, lh2.Health, 1e-3f, "Capo IIII must negate Zenitsu T close opening hit.");
            Assert.AreEqual(2, zen2SlashHits, "Capo IIII gap-close counter must land both slashes on Zenitsu.");
            Assert.Less(zen2.Health, zen2Hp - 100f);
        }

        [Test]
        public void CapoIIII_StrikesAtLevel3_PiercesLevel1And2Shields_BlockedByLevel3UnlessBoosted()
        {
            // 1. Red 2 TiantuiStar at 0 ammo (-1 CombatLevelBonus) STILL strikes at LVL 3 and pierces LVL 2 shield!
            var sim1 = new Simulation();
            var lh1 = SpawnLeiHeng(sim1, 0, Vector2.Zero);
            var enemy1 = SpawnVespa(sim1, 1, new Vector2(180f, 0f));
            sim1.AddTalentCurrency(lh1, TalentTier.Yellow, 1);
            Assert.IsTrue(sim1.UnlockTalent(lh1, LeiHengTalents.CapoIIII));
            sim1.AddTalentCurrency(lh1, TalentTier.Red, 1);
            Assert.IsTrue(sim1.UnlockTalent(lh1, LeiHengTalents.TiantuiStar));
            var d1 = LeiHengD.Of(lh1);
            d1.Ammo = 0;
            d1.LoadedKind = LeiHengAmmoKind.None;
            sim1.Step();
            Assert.AreEqual(-1, lh1.CombatLevelBonus, "Red 2 at 0 ammo gives -1 CombatLevelBonus.");
            Assert.AreEqual(3, d1.EffectiveCounterCombatLevel(lh1, out _), "Capo IIII counter floor must stay LVL 3 even when empty.");

            sim1.ApplyDefense(enemy1, enemy1, level: 2, duration: 2f, angle: 360f, ParryKind.None, persistent: true);
            Assert.IsTrue(sim1.Apply(lh1, Order.Cast(IndexOf<LeiHengD>(lh1), Vector2.Zero)));
            sim1.Step();
            float e1HpBefore = enemy1.Health;
            Assert.IsTrue(sim1.Apply(enemy1, Order.Cast(IndexOf<VespaW>(enemy1), lh1.Position)));
            int e1SlashHits = 0;
            for (int t = 0; t < 50; t++)
            {
                float hpBeforeTick = enemy1.Health;
                sim1.Step();
                if (hpBeforeTick - enemy1.Health > 30f) e1SlashHits++;
            }
            Assert.IsTrue(enemy1.modifiers.Exists(m => m is DefenseModifier dm && dm.Level == 2), "Persistent LVL 2 shield must have remained active during counter.");
            Assert.AreEqual(2, e1SlashHits, "LVL 3 Capo IIII counter must pierce LVL 2 shield on both slashes.");
            Assert.Less(enemy1.Health, e1HpBefore - 80f);

            // 2. Base Capo IIII (LVL 3) vs LVL 3 shield at mid-range (360 u gap-close): blocked (0 dmg, no free stagger stun).
            var sim2 = new Simulation();
            var lh2 = SpawnLeiHeng(sim2, 0, Vector2.Zero);
            var enemy2 = SpawnVespa(sim2, 1, new Vector2(200f, 0f));
            sim2.AddTalentCurrency(lh2, TalentTier.Yellow, 1);
            Assert.IsTrue(sim2.UnlockTalent(lh2, LeiHengTalents.CapoIIII));
            sim2.ApplyDefense(enemy2, enemy2, level: 3, duration: 2f, angle: 360f, ParryKind.None, persistent: true);

            Assert.IsTrue(sim2.Apply(lh2, Order.Cast(IndexOf<LeiHengD>(lh2), Vector2.Zero)));
            sim2.Step();
            float e2HpBefore = enemy2.Health;
            // Dash away to (360, 0) so Capo IIII triggers gap-close dash against enemy2's LVL 3 shield.
            Assert.IsTrue(sim2.Apply(enemy2, Order.Cast(IndexOf<VespaW>(enemy2), new Vector2(360f, 0f))));
            bool enemy2EverStunned = false;
            bool sawGapDash2 = false;
            for (int t = 0; t < 60; t++)
            {
                sim2.Step();
                if (LeiHengD.Of(lh2).IsCounterGapDashing(lh2)) sawGapDash2 = true;
                if (enemy2.IsStunned) enemy2EverStunned = true;
            }
            Assert.IsTrue(sawGapDash2, "Capo IIII must gap-close dash against mid-range LVL 3 shielded attacker.");
            Assert.AreEqual(e2HpBefore, enemy2.Health, 1e-3f, "LVL 3 shield must block base LVL 3 Capo IIII counter slashes.");
            Assert.IsFalse(enemy2EverStunned, "LVL 3 shield must prevent pre-dash stagger stun and slash stuns.");

            // 3. Boosted Capo IIII (Red 2 loaded -> +1 LVL = LVL 4) pierces LVL 3 shield!
            var sim3 = new Simulation();
            var lh3 = SpawnLeiHeng(sim3, 0, Vector2.Zero);
            var enemy3 = SpawnVespa(sim3, 1, new Vector2(180f, 0f));
            sim3.AddTalentCurrency(lh3, TalentTier.Yellow, 1);
            Assert.IsTrue(sim3.UnlockTalent(lh3, LeiHengTalents.CapoIIII));
            sim3.AddTalentCurrency(lh3, TalentTier.Red, 1);
            Assert.IsTrue(sim3.UnlockTalent(lh3, LeiHengTalents.TiantuiStar));
            sim3.Step();
            Assert.AreEqual(4, LeiHengD.Of(lh3).EffectiveCounterCombatLevel(lh3, out _));
            sim3.ApplyDefense(enemy3, enemy3, level: 3, duration: 2f, angle: 360f, ParryKind.None, persistent: true);

            Assert.IsTrue(sim3.Apply(lh3, Order.Cast(IndexOf<LeiHengD>(lh3), Vector2.Zero)));
            sim3.Step();
            float e3HpBefore = enemy3.Health;
            Assert.IsTrue(sim3.Apply(enemy3, Order.Cast(IndexOf<VespaW>(enemy3), lh3.Position)));
            int e3SlashHits = 0;
            for (int t = 0; t < 50; t++)
            {
                float hpBeforeTick = enemy3.Health;
                sim3.Step();
                if (hpBeforeTick - enemy3.Health > 30f) e3SlashHits++;
            }
            Assert.AreEqual(2, e3SlashHits, "LVL 4 boosted Capo IIII counter must pierce LVL 3 shield on both slashes.");
            Assert.Less(enemy3.Health, e3HpBefore - 100f);
        }
    }
}

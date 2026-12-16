using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    public sealed class ZenitsuTalentTests
    {
        static readonly Vector2 East = new Vector2(2000f, 0f);

        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static void Unlock(Simulation sim, Unit hero, params int[] nodes)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                Assert.IsTrue(TalentCatalog.TryGetNode(hero.Loadout, nodes[i], out var def));
                sim.AddTalentCurrency(hero, def.Tier, def.Cost);
                Assert.IsTrue(sim.UnlockTalent(hero, nodes[i]), $"Failed to unlock talent {nodes[i]}");
            }
        }

        static void Run(Simulation sim, double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        static byte[] Snapshot(Simulation sim)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) sim.WriteState(w);
            return ms.ToArray();
        }

        static Simulation Restore(byte[] bytes, bool authority = false)
        {
            var copy = new Simulation(authority);
            using (var r = new BinaryReader(new MemoryStream(bytes))) copy.ReadState(r);
            return copy;
        }

        static MapNavGrid BuildGrid(int width, int height, Action<byte[]> configure = null)
        {
            const float cell = 64f;
            int count = width * height;
            int hw = width * 2, hh = height * 2;
            var flags = new byte[count];
            var zones = new byte[count];
            var heights = new float[hw * hh];
            for (int i = 0; i < count; i++)
            {
                flags[i] = MapNavGrid.NavWalkable;
                zones[i] = MapNavGrid.ZoneArena;
            }
            configure?.Invoke(flags);
            for (int i = 0; i < count; i++)
                if (flags[i] == 0) zones[i] = MapNavGrid.ZoneOutside;
            return MapNavGrid.Create(width, height, cell, 0f, 0f, hw, hh, cell * 0.5f, flags, zones, heights);
        }

        [Test]
        public void ZenitsuTree_AllowsAllYellowsSimultaneously_AndMutuallyExclusiveReds()
        {
            var tree = TalentCatalog.TreeForHero(Loadouts.Zenitsu);
            Assert.AreSame(TalentCatalog.ZenitsuTree, tree);
            Assert.AreEqual(TalentCatalog.TotalCount, tree.Count);

            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            Unlock(sim, zen,
                ZenitsuTalents.OverchargedMarks,
                ZenitsuTalents.LightningForm,
                ZenitsuTalents.ThunderBreathing,
                ZenitsuTalents.RicochetFlash);
            Assert.IsTrue(ZenitsuTalents.HasOverchargedMarks(zen));
            Assert.IsTrue(ZenitsuTalents.HasLightningForm(zen));
            Assert.IsTrue(ZenitsuTalents.HasThunderBreathing(zen));
            Assert.IsTrue(ZenitsuTalents.HasRicochetFlash(zen));

            Unlock(sim, zen, ZenitsuTalents.ThunderRetaliation);
            Assert.IsTrue(TalentCatalog.IsExcluded(Loadouts.Zenitsu, zen.TalentMask, ZenitsuTalents.EndlessThunder));
            sim.AddTalentCurrency(zen, TalentTier.Red, 1);
            Assert.IsFalse(sim.UnlockTalent(zen, ZenitsuTalents.EndlessThunder));
        }

        [Test]
        public void ZenitsuRelic_OnlyUnlocksCombo_NotFOrMarkChargeGain()
        {
            var sim = new Simulation();
            var s0 = new Vector2(-1000f, 0f);
            var s1 = new Vector2(1000f, 0f);
            var zen = sim.Spawn(0, s0, 2000f, 350f, Loadouts.Zenitsu);
            sim.Spawn(1, s1, 2000f, 350f, Loadouts.Ikki);
            sim.StartMatch(s0, s1, Vector2.Zero);

            Assert.IsTrue(ZenitsuCombo.Of(zen).IsLocked(sim, zen));
            Assert.IsTrue(ZenitsuF.Of(zen).IsHiddenSlot(zen));
            Assert.AreEqual(0f, ZenitsuD.Of(zen).EffectiveMarkChargeGain(zen));

            zen.Gold = ItemCatalog.RelicCost;
            Assert.IsTrue(sim.BuyHeroRelic(zen));
            Assert.IsFalse(ZenitsuCombo.Of(zen).IsLocked(sim, zen), "Relic must unlock Combo (G).");
            Assert.IsTrue(ZenitsuF.Of(zen).IsHiddenSlot(zen), "Relic must not unlock F (moved to Yellow 4).");
            Assert.IsFalse(sim.Apply(zen, Order.Cast(4, Vector2.Zero)), "F stays uncastable without Yellow 4.");
            Assert.AreEqual(0f, ZenitsuD.Of(zen).EffectiveMarkChargeGain(zen), "Relic must not grant D mark charge gain (moved to Yellow 1).");
        }

        [Test]
        public void Red1_ThunderRetaliation_BuildsChargeOnDamage_ProcsAtMaxCharge_StrongDispelsNoKnockbackWith30sCd()
        {
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 4000f, 350f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, new Vector2(200f, 0f), 4000f, 350f, Loadouts.Ikki);
            var d = ZenitsuD.Of(zen);
            Unlock(sim, zen, ZenitsuTalents.ThunderRetaliation);

            // 500 damage -> +5 charge, below max -> no lightning yet.
            sim.ApplyDamage(enemy, zen, 500f);
            Assert.AreEqual(5f, d.StoredCharge, 0.01f);
            Assert.AreEqual(4000f, enemy.Health);
            Assert.AreEqual(0f, d.RetaliationCooldownRemaining);

            // Apply a pre-existing stun; another 500 damage hits max charge (10) -> strong debuff dispel, 6 non-overlapping lightnings, NO knockback, 30s CD.
            sim.ApplyModifier<StunModifier>(zen, enemy, 2f);
            Assert.IsTrue(zen.IsStunned);
            sim.ApplyDamage(enemy, zen, 500f);
            Assert.AreEqual(10f, d.StoredCharge, 0.01f);
            Assert.IsFalse(zen.IsStunned, "Retaliation proc must strong-dispel debuffs/stuns on Zenitsu.");
            // Same-tick dispellable stun from the triggering attack is also rejected.
            Assert.IsNull(sim.ApplyModifier<StunModifier>(zen, enemy, 1f));
            Assert.IsFalse(zen.IsStunned);

            float expectedDmg = zen.Agility * ZenitsuCombo.Of(zen).LightningDamage * (1f - enemy.MagicResistance);
            var stored = ZenitsuStoredDamageModifier.Find(enemy, zen);
            Assert.IsNotNull(stored, "Red 1 retaliation lightnings must stack deferred damage onto the enemy hero.");
            Assert.AreEqual(4000f, enemy.Health, 0.01f, "Red 1 ability damage must be stored instead of subtracted immediately.");
            Assert.AreEqual(expectedDmg, stored.StoredDamage, 0.05f, "Enemy stores retaliation lightning damage once.");
            Assert.IsFalse(enemy.IsStunned, "Retaliation lightnings must not stun.");
            Assert.IsNull(enemy.Knockback, "Retaliation must no longer knock enemies back.");
            Assert.AreEqual(ZenitsuTalents.RetaliationCooldown, d.RetaliationCooldownRemaining, 1e-4f);

            var boltPositions = new List<Vector2>();
            for (int i = 0; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.UnitId != zen.Id || ev.Kind != SimEventKind.AbilityCue) continue;
                if (ev.SecondaryId >= ZenitsuD.CueRetaliationLightningBase
                    && ev.SecondaryId < ZenitsuD.CueRetaliationLightningBase + ZenitsuTalents.RetaliationLightningCount)
                    boltPositions.Add(ev.Position);
            }
            Assert.AreEqual(6, boltPositions.Count);
            float boltDiameter = ZenitsuCombo.Of(zen).LightningRadius * 2f;
            for (int i = 0; i < boltPositions.Count; i++)
            {
                Assert.AreEqual(ZenitsuTalents.RetaliationRingRadius, boltPositions[i].Length(), 0.1f);
                for (int j = i + 1; j < boltPositions.Count; j++)
                    Assert.Greater(Vector2.Distance(boltPositions[i], boltPositions[j]), boltDiameter,
                        "Adjacent retaliation lightning bolts must not overlap.");
            }

            // Snapshot round-trip preserves 30s retaliation cooldown, last retaliation tick, and stored damage modifier.
            var snap = Snapshot(sim);
            var mirror = Restore(snap, authority: true);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));

            // While on 30s CD, taking damage at max charge does NOT re-proc lightnings.
            float storedBeforeCdHit = stored.StoredDamage;
            sim.ApplyDamage(enemy, zen, 200f);
            Assert.AreEqual(10f, d.StoredCharge, 0.01f);
            Assert.AreEqual(storedBeforeCdHit, stored.StoredDamage, 0.01f, "Retaliation must not re-proc while on 30s CD.");

            // After 30s CD finishes (during which the first stack decayed away), taking damage while ALREADY at max charge (10/10) MUST proc retaliation!
            Run(sim, ZenitsuTalents.RetaliationCooldown + 0.05);
            Assert.AreEqual(0f, d.RetaliationCooldownRemaining, 1e-4f);
            Assert.AreEqual(10f, d.StoredCharge, 0.01f);
            Assert.IsNull(ZenitsuStoredDamageModifier.Find(enemy, zen), "Stored damage must fully decay over 23 s without hits.");
            sim.ApplyModifier<StunModifier>(zen, enemy, 2f);
            sim.ApplyDamage(enemy, zen, 100f);
            Assert.IsFalse(zen.IsStunned, "Proc while already at 10/10 charge must strong-dispel Zenitsu.");
            var secondStored = ZenitsuStoredDamageModifier.Find(enemy, zen);
            Assert.IsNotNull(secondStored, "Retaliation must proc when taking damage while already at 10/10 charge.");
            Assert.AreEqual(expectedDmg, secondStored.StoredDamage, 0.05f);
            Assert.IsNull(enemy.Knockback);
            Assert.AreEqual(ZenitsuTalents.RetaliationCooldown, d.RetaliationCooldownRemaining, 1e-4f);
        }

        [Test]
        public void Red1_ThunderRetaliation_StacksSkillsAndDMarks_DecaysAfter3s_TeleportsAndDetonatesOnAttackOrder()
        {
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 3000f, 350f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 4000f, 0f, Loadouts.MetalBat);
            var d = ZenitsuD.Of(zen);
            var q = (ZenitsuQ)zen.Abilities[0];
            Unlock(sim, zen, ZenitsuTalents.ThunderRetaliation);

            // 1. Regular skill (Q) + D mark burst stack post-mitigation damage on enemy hero instead of subtracting HP.
            d.StoredCharge = 3f;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, enemy.Position)));
            for (int i = Ticks(1.5); i > 0 && d.LastBurstTick < 0; i--) sim.Step();
            Assert.GreaterOrEqual(d.LastBurstTick, 0, "Q dash must finish and burst the D mark.");

            Assert.AreEqual(4000f, enemy.Health, 0.01f, "Q and D mark must defer damage instead of subtracting HP immediately.");
            var stored = ZenitsuStoredDamageModifier.Find(enemy, zen);
            Assert.IsNotNull(stored, "Enemy hero must carry ZenitsuStoredDamageModifier after Q + D mark.");
            float expectedQ = zen.Agility * q.MaxDamageMultiplier * (1f - enemy.MagicResistance);
            float expectedMark = zen.Agility * d.EffectiveDamageMultiplier(zen) * (1f - enemy.MagicResistance);
            float expectedTotal = expectedQ + expectedMark;
            Assert.AreEqual(expectedTotal, stored.StoredDamage, 1.0f,
                $"Stored damage must equal Q ({expectedQ}) + D mark ({expectedMark}). LastFinisher={d.LastFinisherTick}, LastBurst={d.LastBurstTick}, Finishing={d.Finishing}, Lock={zen.LockRemaining}, Pos={zen.Position}, Slow={ZenitsuMarkSlowModifier.Of(enemy) != null}");
            Assert.IsNotNull(ZenitsuMarkSlowModifier.Of(enemy), "D mark slow must still apply when damage is deferred.");

            // Undispellable by strong dispel.
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            Assert.AreSame(stored, ZenitsuStoredDamageModifier.Find(enemy, zen), "Stored damage must survive strong dispel.");

            // 2. Grace pause of 3 s: after 2.5 s no decay yet; after 3 s + 2 s, drops by 10% (-5%/s of peak).
            float beforeWait = stored.StoredDamage;
            Run(sim, 2.5);
            Assert.AreEqual(beforeWait, stored.StoredDamage, 0.05f, "Stored damage must not decay during the 3 s grace pause.");
            Run(sim, 2.5); // remaining 0.5 s pause + 2.0 s decay => -10%
            Assert.AreEqual(beforeWait * 0.90f, stored.StoredDamage, 2.0f, "Stored damage must decay by 5%/s after the 3 s pause.");

            // 3. Out-of-range A-click (> 1400 u) and plain RMB attack order (in range) must NOT teleport or detonate.
            zen.Position = new Vector2(enemy.Position.X - (ZenitsuTalents.RetaliationExecuteRange + 200f), enemy.Position.Y);
            float storedBeforeFar = stored.StoredDamage;
            Assert.IsTrue(sim.Apply(zen, Order.AttackUnit(enemy.Id, enemy.Position, fromAttackCommand: true)));
            Assert.AreEqual(4000f, enemy.Health, 0.01f, "Out-of-range attack order must not detonate stored damage.");
            Assert.AreEqual(0f, d.ExecuteCooldownRemaining, 1e-4f);
            Assert.AreEqual(storedBeforeFar, stored.StoredDamage, 0.1f);

            zen.Position = new Vector2(enemy.Position.X - 900f, enemy.Position.Y);
            sim.Step();
            float storedBeforeRmb = stored.StoredDamage;
            Assert.IsTrue(sim.Apply(zen, Order.AttackUnit(enemy.Id, enemy.Position, fromAttackCommand: false)));
            Assert.AreEqual(4000f, enemy.Health, 0.01f, "Plain RMB click on enemy must NOT trigger Red 1 teleport detonation.");
            Assert.Greater(Vector2.Distance(zen.Position, enemy.Position), 500f, "Plain RMB must not teleport Zenitsu.");
            Assert.AreEqual(0f, d.ExecuteCooldownRemaining, 1e-4f);
            Assert.AreEqual(storedBeforeRmb, stored.StoredDamage, 0.1f);

            // 4. In-range explicit Attack-Move (A) order (<= 1400 u) teleports Zenitsu with lightning cues, sets 20 s CD, and deals all stored damage.
            float dmgToDetonate = stored.StoredDamage;
            var eventsBefore = sim.Events.Count;
            Assert.IsTrue(sim.Apply(zen, Order.AttackUnit(enemy.Id, enemy.Position, fromAttackCommand: true)));

            Assert.Less(Vector2.Distance(zen.Position, enemy.Position), 200f, "Zenitsu must teleport next to the target.");
            Assert.IsNull(ZenitsuStoredDamageModifier.Find(enemy, zen), "Detonation must consume the stored damage modifier.");
            Assert.AreEqual(4000f - dmgToDetonate, enemy.Health, 0.5f, "Detonation must deal exact stored damage without double-scaling.");
            Assert.AreEqual(ZenitsuTalents.RetaliationExecuteCooldown, d.ExecuteCooldownRemaining, 1e-4f);

            bool sawOrigin = false, sawDest = false;
            for (int i = eventsBefore; i < sim.Events.Count; i++)
            {
                var ev = sim.Events[i];
                if (ev.UnitId != zen.Id || ev.Kind != SimEventKind.AbilityCue) continue;
                if (ev.SecondaryId == ZenitsuD.CueRetaliationExecuteOrigin) sawOrigin = true;
                if (ev.SecondaryId == ZenitsuD.CueRetaliationExecuteDest) sawDest = true;
            }
            Assert.IsTrue(sawOrigin && sawDest, "Teleport detonation must emit origin and destination lightning cues.");

            // Snapshot round-trip preserves 20 s execute cooldown.
            var snap = Snapshot(sim);
            var mirror = Restore(snap, authority: true);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.AreEqual(d.ExecuteCooldownRemaining, ZenitsuD.Of(mirror.GetUnit(zen.Id)).ExecuteCooldownRemaining, 1e-4f);

            // 5. While on 20 s CD, regular skills STILL stack damage onto enemy heroes instead of dealing HP immediately.
            q.CooldownRemaining = 0f;
            d.StoredCharge = 3f;
            float hpBeforeCdQ = enemy.Health;
            zen.Position = enemy.Position - new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, enemy.Position)));
            Run(sim, 1.2);
            Assert.AreEqual(hpBeforeCdQ, enemy.Health, 0.01f, "Skills must still stack damage while teleport is on 20 s CD.");
            Assert.IsNotNull(ZenitsuStoredDamageModifier.Find(enemy, zen));

            // Attack-Move (A) while on 20 s CD must NOT teleport/detonate.
            zen.Position = enemy.Position - new Vector2(700f, 0f);
            Assert.IsTrue(sim.Apply(zen, Order.AttackUnit(enemy.Id, enemy.Position, fromAttackCommand: true)));
            Assert.AreEqual(hpBeforeCdQ, enemy.Health, 0.01f, "Must not detonate while on 20 s CD.");
            Assert.Greater(Vector2.Distance(zen.Position, enemy.Position), 500f);

            // Ground A-click (Order.AttackMove) near stacked enemy after CD finishes MUST also teleport & detonate!
            Run(sim, ZenitsuTalents.RetaliationExecuteCooldown + 0.05);
            d.StoredCharge = 3f;
            q.CooldownRemaining = 0f;
            zen.Position = enemy.Position - new Vector2(300f, 0f);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, enemy.Position)));
            Run(sim, 1.0);
            var stored2 = ZenitsuStoredDamageModifier.Find(enemy, zen);
            Assert.IsNotNull(stored2);
            float hpBeforeGroundA = enemy.Health;
            float dmg2 = stored2.StoredDamage;
            zen.Position = enemy.Position - new Vector2(800f, 0f);
            Assert.IsTrue(sim.Apply(zen, Order.AttackMove(enemy.Position)));
            Assert.Less(Vector2.Distance(zen.Position, enemy.Position), 200f, "Ground A-click near stacked enemy must teleport.");
            Assert.AreEqual(hpBeforeGroundA - dmg2, enemy.Health, 1.0f, "Ground A-click must detonate stored damage.");

            // 6. G-combo and item/non-ability damage MUST still deal immediate HP damage (never deferred).
            float hpBeforeCombo = enemy.Health;
            var combo = ZenitsuCombo.Of(zen);
            using (sim.BeginAbilityDamageScope(zen, combo))
                sim.ApplyMagicalDamage(zen, enemy, 200f);
            Assert.Less(enemy.Health, hpBeforeCombo, "G-combo damage must deal immediate HP damage.");

            float hpBeforeItem = enemy.Health;
            var prevSource = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.Item;
            try { sim.ApplyDamage(zen, enemy, 150f); }
            finally { sim.activeDamageSource = prevSource; }
            Assert.AreEqual(hpBeforeItem - 150f, enemy.Health, 0.1f, "Item damage must deal immediate HP damage.");
        }

        [Test]
        public void Red2_EndlessThunder_GrantsMaxChargeOnRoundStart_AndAddsPassiveRegen()
        {
            var sim = new Simulation();
            var s0 = new Vector2(-1000f, 0f);
            var s1 = new Vector2(1000f, 0f);
            var zen = sim.Spawn(0, s0, 2000f, 350f, Loadouts.Zenitsu);
            sim.Spawn(1, s1, 2000f, 350f, Loadouts.Ikki);
            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 2f);

            var d = ZenitsuD.Of(zen);
            Assert.AreEqual(0f, d.StoredCharge);
            // No passive charge during buy phase.
            Run(sim, 1.5);
            Assert.AreEqual(0f, d.StoredCharge, 0.001f, "Base passive charge must not tick during buy phase.");
            // Once combat begins, base Zenitsu passively regenerates 0.1 charge/s.
            Run(sim, 0.6);
            d.StoredCharge = 0f;
            Run(sim, 5.0);
            Assert.AreEqual(0.5f, d.StoredCharge, 0.02f, "Base Zenitsu must passively regenerate 0.1 charge/s in combat.");

            // Unlocking Red 2 in buy phase of round 2 fills max charge and adds +0.1/s (0.2/s total) in combat.
            sim.EndRound(0);
            sim.Step();
            Assert.AreEqual(2, sim.Rounds.RoundNumber);
            Unlock(sim, zen, ZenitsuTalents.EndlessThunder);
            Assert.AreEqual(d.MaxCharge, d.StoredCharge, 0.001f, "Unlocking Red 2 in buy phase fills charge.");

            // Drain reserve, end round, next round starts at max charge again.
            d.StoredCharge = 2f;
            sim.EndRound(0);
            sim.Step();
            Assert.AreEqual(3, sim.Rounds.RoundNumber);
            Assert.AreEqual(d.MaxCharge, d.StoredCharge, 0.001f);

            // Advance past buy phase, then verify 0.2 charge/s regen (0.1 base + 0.1 Red 2).
            Run(sim, 2.1);
            d.StoredCharge = 0f;
            Run(sim, 5.0);
            Assert.AreEqual(1.0f, d.StoredCharge, 0.02f, "Red 2 must add +0.1/s to base 0.1/s (0.2/s total).");
        }

        [Test]
        public void Red2_EndlessThunder_MarkLightningAndClickableTeleportBeacon_AndRoundTripsSnapshot()
        {
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 4000f, 0f);
            var d = ZenitsuD.Of(zen);
            var q = (ZenitsuQ)zen.Abilities[0];
            var combo = ZenitsuCombo.Of(zen);

            Assert.IsFalse(d.CanRightClickToggle(zen), "D RMB beacon toggle requires Endless Thunder.");
            Unlock(sim, zen, ZenitsuTalents.EndlessThunder);
            sim.Step();

            // 1. Beacon spawns within 300..1000 u, lives 10 s, sets 20 s cooldown, supports D RMB mode toggle, and survives snapshot round-trip.
            Assert.IsTrue(d.BeaconActive);
            Assert.IsTrue(d.CanRightClickToggle(zen));
            Assert.IsFalse(d.BeaconRightClick, "Default Red 2 beacon click mode is Attack-Move.");
            Assert.IsTrue(((IGroundZoneInteractAbility)d).UsesAttackMoveInteract(zen));
            int dIndex = Loadouts.Slots(Loadouts.Zenitsu)[3];
            Assert.AreSame(d, zen.Abilities[dIndex]);
            Assert.IsTrue(sim.ToggleAbilityMode(zen, dIndex));
            Assert.IsTrue(d.BeaconRightClick);
            Assert.IsTrue(d.IsToggleOn(zen));
            Assert.IsFalse(((IGroundZoneInteractAbility)d).UsesAttackMoveInteract(zen));
            float dist = Vector2.Distance(zen.Position, d.BeaconPosition);
            Assert.GreaterOrEqual(dist, ZenitsuTalents.EndlessBeaconMinSpawnRadius - 1f);
            Assert.LessOrEqual(dist, ZenitsuTalents.EndlessBeaconSpawnRadius + 1f);
            Assert.AreEqual(ZenitsuTalents.EndlessBeaconDuration, d.BeaconRemaining, 0.05f);
            Assert.AreEqual(ZenitsuTalents.EndlessBeaconCooldown, d.BeaconCooldownRemaining, 0.05f);

            var snap = Snapshot(sim);
            var mirror = Restore(snap, authority: true);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));
            Assert.IsTrue(ZenitsuD.Of(mirror.GetUnit(zen.Id)).BeaconRightClick);
            Assert.IsTrue(sim.ToggleAbilityMode(zen, dIndex));
            Assert.IsFalse(d.BeaconRightClick);

            // 2. Clicking outside the 300u beacon OR beyond 1000u click range fails; clicking inside within 1000u teleports, grants +1 charge, -1.5s non-combo CDs (not G).
            d.StoredCharge = 2f;
            q.CooldownRemaining = 10f;
            combo.CooldownRemaining = 200f;
            Assert.IsFalse(sim.Apply(zen, Order.Interact(d.BeaconPosition + new Vector2(ZenitsuTalents.EndlessBeaconRadius + 50f, 0f))));

            var savedPos = zen.Position;
            zen.Position = d.BeaconPosition + new Vector2(ZenitsuTalents.EndlessBeaconInteractRange + 120f, 0f);
            Assert.IsFalse(sim.Apply(zen, Order.Interact(d.BeaconPosition)),
                "Beacon click beyond EndlessBeaconInteractRange (1000 u) must be rejected.");
            Assert.IsTrue(d.BeaconActive, "Rejected out-of-range click must leave beacon active.");

            zen.Position = savedPos;
            var toBeacon = Vector2.Normalize(d.BeaconPosition - zen.Position);
            var clickPoint = d.BeaconPosition - toBeacon * 50f;
            Assert.IsTrue(sim.Apply(zen, Order.Interact(clickPoint)));
            Assert.IsFalse(d.BeaconActive);
            Assert.AreEqual(clickPoint.X, zen.Position.X, 1f);
            Assert.AreEqual(clickPoint.Y, zen.Position.Y, 1f);
            Assert.AreEqual(3f, d.StoredCharge, 0.05f, "Beacon teleport must grant +1 charge.");
            Assert.AreEqual(8.5f, q.CooldownRemaining, 0.05f, "Beacon teleport must reduce non-combo CDs by 1.5 s.");
            Assert.AreEqual(200f, combo.CooldownRemaining, 0.05f, "Beacon teleport must NOT reduce Combo G cooldown.");

            // 3. D mark burst strikes enemy with F lightning: 3% enemy max HP, no micro-stun, +1 charge, and -5 s beacon CD.
            zen.Position = Vector2.Zero;
            q.CooldownRemaining = 0f;
            d.StoredCharge = 3f;
            float beaconCdBeforeMark = d.BeaconCooldownRemaining;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(1200f, 0f))));
            for (int i = Ticks(0.6); i > 0 && zen.Dash != null; i--) sim.Step();
            Assert.IsTrue(d.Finishing);
            float hpBeforeBurst = enemy.Health;
            float chargeBeforeBurst = d.StoredCharge;
            for (int i = Ticks(1.0); i > 0 && d.LastBurstTick < 0; i--) sim.Step();
            Assert.AreEqual(sim.Tick, d.LastBurstTick);

            float expectedBurstAndBolt = zen.Agility * d.EffectiveDamageMultiplier(zen) + enemy.MaxHealth * ZenitsuTalents.EndlessMarkLightningMaxHpPct;
            Assert.AreEqual(hpBeforeBurst - expectedBurstAndBolt, enemy.Health, 0.1f, "Red 2 mark burst must add 3% enemy max HP lightning damage.");
            Assert.AreEqual(0f, ZenitsuTalents.EndlessMarkLightningStun);
            Assert.IsFalse(enemy.IsStunned, "Red 2 mark lightning must not apply a micro-stun.");
            Assert.GreaterOrEqual(d.StoredCharge, chargeBeforeBurst + 0.99f, "Red 2 mark burst must grant +1 charge.");
            Assert.LessOrEqual(d.BeaconCooldownRemaining, beaconCdBeforeMark - ZenitsuTalents.EndlessBeaconCooldownReductionOnMark + 0.05f,
                "Red 2 mark proc must reduce 20 s beacon CD by 5 s.");
        }

        [Test]
        public void Yellow1_OverchargedMarks_Adds15MarkCharge_AndReducesSkillMaxChargeBy25Percent()
        {
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, new Vector2(350f, 0f), 4000f, 350f, Loadouts.Zenitsu);
            var d = ZenitsuD.Of(zen);
            var q = (ZenitsuQ)zen.Abilities[0];
            var r = ZenitsuR.Of(zen);
            var f = ZenitsuF.Of(zen);
            Unlock(sim, zen, ZenitsuTalents.OverchargedMarks, ZenitsuTalents.RicochetFlash);

            Assert.AreEqual(1.5f, d.EffectiveMarkChargeGain(zen), 0.001f);
            Assert.AreEqual(2.25f, q.CastTimeFor(zen), 0.001f);
            Assert.AreEqual(4.5f, r.CastTimeFor(zen), 0.001f);
            Assert.AreEqual(7.5f, f.EffectiveMaxCharge(zen), 0.001f);

            // 3.0 reserve -> casting Q consumes only 2.25 (leaving 0.75) and immediately launches a full LVL 2 dash.
            d.StoredCharge = 3f;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, East)));
            Assert.IsNull(zen.Casting);
            Assert.AreEqual(0.75f, d.StoredCharge, 0.001f);
            Assert.AreEqual(q.MaxSpeed, zen.Dash.Speed, 0.01f);
            Assert.AreEqual(2, zen.Dash.Params.Level);

            // Dash completes & D mark bursts -> +1.5 charge + 0.1/s passive regen over 1.0 s (0.75 + 1.5 + 0.1 = 2.35).
            Run(sim, 1.0);
            Assert.AreEqual(2.25f + ZenitsuD.BasePassiveChargePerSecond * 1.0f, d.StoredCharge, 0.02f);

            // F with 7.5 reserve hits full 10 segments immediately.
            d.StoredCharge = 10f;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(4, Vector2.Zero)));
            Assert.AreEqual(2.5f, d.StoredCharge, 0.001f);
            Assert.AreEqual(7.5f, f.GatheredCharge(zen), 0.001f);
            Assert.AreEqual((0, 10), f.SlotCounter(zen));
        }

        [Test]
        public void Yellow2_LightningForm_GatesPureDamageAndWallPassThrough()
        {
            // Wall across cols 5..7 (x = 320..512), rows 0..3.
            var nav = BuildGrid(16, 6, flags =>
            {
                for (int r = 0; r < 4; r++)
                    for (int c = 5; c <= 7; c++)
                        flags[r * 16 + c] = 0;
            });
            var sim = new Simulation(isAuthority: true, nav: nav);
            var zenBase = sim.Spawn(0, nav.CellCenter(2, 2), 2000f, 350f, Loadouts.Zenitsu);
            var enemyBase = sim.Spawn(1, nav.CellCenter(4, 2), 2000f, 0f, Loadouts.Zenitsu);

            // Baseline full Q: stops at wall and deals Magical damage (25% MR).
            ZenitsuD.Of(zenBase).StoredCharge = 3f;
            Assert.IsTrue(sim.Apply(zenBase, Order.Cast(0, new Vector2(1500f, zenBase.Position.Y))));
            Assert.AreEqual(DashTerrainMode.Stop, zenBase.Dash.Params.TerrainMode);
            Assert.IsFalse(zenBase.IsDirectOnly, "Baseline full Q must NOT grant AoE immunity without Yellow 2.");
            for (int i = Ticks(1); i > 0 && zenBase.Dash != null; i--) sim.Step();
            Assert.Less(zenBase.Position.X, 5f * nav.Cell, "Baseline Zenitsu Q must stop at building wall.");
            float expectedMag = zenBase.Agility * 2.625f * (1f - enemyBase.MagicResistance);
            Assert.AreEqual(2000f - expectedMag, enemyBase.Health, 0.05f, "Baseline full Q deals Magical damage.");

            // With Yellow 2 (LightningForm): full Q and full E pass straight through walls and report PassesThroughTerrain = true.
            var zenLight = sim.Spawn(0, nav.CellCenter(2, 1), 2000f, 350f, Loadouts.Zenitsu);
            var enemyLight = sim.Spawn(1, nav.CellCenter(4, 1), 2000f, 0f, Loadouts.Zenitsu);
            Assert.IsFalse(((IVectorBounceAbility)ZenitsuE.Of(zenBase)).PassesThroughTerrain(zenBase));
            Unlock(sim, zenLight, ZenitsuTalents.LightningForm);
            Assert.IsTrue(((IVectorBounceAbility)ZenitsuE.Of(zenLight)).PassesThroughTerrain(zenLight));
            ZenitsuD.Of(zenLight).StoredCharge = 3f;
            Assert.IsTrue(sim.Apply(zenLight, Order.Cast(0, new Vector2(1500f, zenLight.Position.Y))));
            Assert.AreEqual(DashTerrainMode.PassThroughAndSettle, zenLight.Dash.Params.TerrainMode);
            Assert.IsFalse(zenLight.IsDirectOnly, "Yellow 2 full Q must NOT grant AoE immunity.");
            for (int i = Ticks(1); i > 0 && zenLight.Dash != null; i--) sim.Step();
            Assert.Greater(zenLight.Position.X, 8f * nav.Cell, "Yellow 2 Q must pass through the building.");
            float expectedPure = zenLight.Agility * 2.625f;
            Assert.AreEqual(2000f - expectedPure, enemyLight.Health, 0.05f, "Yellow 2 full Q deals Pure damage.");

            // Full E with Yellow 2 passes straight through the building wall and drags caught enemy across it without air stun.
            var simE = new Simulation(isAuthority: true, nav: nav);
            var zenELight = simE.Spawn(0, nav.CellCenter(2, 2), 2000f, 350f, Loadouts.Zenitsu);
            var enemyELight = simE.Spawn(1, nav.CellCenter(4, 2), 2000f, 0f, Loadouts.Zenitsu);
            Unlock(simE, zenELight, ZenitsuTalents.LightningForm);
            ZenitsuD.Of(zenELight).StoredCharge = 3f;
            Assert.IsTrue(simE.Apply(zenELight, Order.Cast(3, new Vector2(1500f, zenELight.Position.Y))));
            Assert.AreEqual(DashTerrainMode.PassThroughAndSettle, zenELight.Dash.Params.TerrainMode);
            for (int i = Ticks(1.5); i > 0 && zenELight.Dash != null; i--) simE.Step();
            Assert.Greater(zenELight.Position.X, 8f * nav.Cell, "Yellow 2 E must pass through the building wall.");
            Assert.Greater(enemyELight.Position.X, 8f * nav.Cell, "Yellow 2 full E must drag caught enemy through the wall.");
            Assert.IsTrue(ZenitsuE.Of(zenELight).Airborne);
            Assert.IsFalse(enemyELight.IsStunned, "Airborne E must not stun before landing");

            // Close T passes through obstacles by default even WITHOUT Yellow 2.
            var zenCloseT = sim.Spawn(0, nav.CellCenter(4, 2), 2000f, 350f, Loadouts.Zenitsu);
            var targetCloseT = sim.Spawn(1, nav.CellCenter(4, 1), 4000f, 0f, Loadouts.Zenitsu);
            ZenitsuD.Of(zenCloseT).StoredCharge = 6f;
            Assert.IsTrue(sim.Apply(zenCloseT, Order.CastOn(8, targetCloseT.Id, targetCloseT.Position)));
            Assert.AreEqual(ThunderDanceStage.Passes, ZenitsuT.Of(zenCloseT).Stage);
            Assert.AreEqual(DashTerrainMode.PassThroughAndSettle, zenCloseT.Dash.Params.TerrainMode,
                "Close T passes must pass through obstacles by default without Yellow 2.");
        }

        [Test]
        public void Yellow3_ThunderBreathing_Has30sCd_HealsGraduallyAt100HpPerSecond_SupportsSelfCancel_AndSurvivesSnapshots()
        {
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 350f, Loadouts.Ikki);
            var d = ZenitsuD.Of(zen);

            // Base D (without Yellow 3) CANNOT be self-canceled via Move, Stop, or re-pressing D (orders buffer instead of canceling).
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Run(sim, 0.1);
            sim.Apply(zen, Order.Move(East));
            Assert.AreSame(d, zen.Casting, "Base D must not cancel on Move without Thunder Breathing.");
            sim.Apply(zen, Order.Cast(1, Vector2.Zero));
            Assert.AreSame(d, zen.Casting, "Base D must not cancel on re-press without Thunder Breathing.");
            sim.Apply(zen, Order.Stop());
            Assert.AreSame(d, zen.Casting, "Base D must not cancel on Stop without Thunder Breathing.");
            sim.CancelCast(zen, startCooldown: false);
            Assert.IsNull(zen.Casting);
            Assert.IsFalse(d.Used);

            Unlock(sim, zen, ZenitsuTalents.ThunderBreathing);
            Assert.AreEqual(ZenitsuTalents.BreathCooldown, d.EffectiveCooldown(zen), 0.001f);
            Assert.IsFalse(d.IsExhausted(sim, zen));

            // Full HP -> channels base cast time and grants default 3 charge + 30 s CD.
            Assert.AreEqual(d.CastTime, d.CastTimeFor(zen), 0.001f);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Run(sim, d.CastTime + 0.05);
            Assert.IsNull(zen.Casting);
            Assert.IsFalse(d.Used);
            Assert.AreEqual(3f + ZenitsuD.BasePassiveChargePerSecond * (d.CastTime + 0.05f), d.StoredCharge, 0.02f, "Full-HP Thunder Breathing D must grant default 3 charge plus passive regen.");
            Assert.AreEqual(ZenitsuTalents.BreathCooldown, d.CooldownRemaining, 0.1f);
            Run(sim, ZenitsuTalents.BreathCooldown);
            Assert.IsTrue(d.IsReady);
            d.StoredCharge = 0f;

            // Lose 500 HP -> cast time = 5.0 s -> heals gradually at 100 HP/s (+1 charge/s) + default 3 charge on completion = 8 charge.
            sim.ApplyDamage(enemy, zen, 500f);
            Assert.AreEqual(1500f, zen.Health, 0.01f);
            Assert.AreEqual(5.0f, d.CastTimeFor(zen), 0.001f);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Assert.AreEqual(5.0f, zen.CastRemaining, 0.001f);

            // After 2.0 s: gradually healed +200 HP (1700) and +2 charge (+0.2 passive); snapshot round-trips mid-channel.
            Run(sim, 2.0);
            Assert.AreEqual(1700f, zen.Health, 2f, "Must heal gradually at 100 HP/s during cast.");
            Assert.AreEqual(2f + ZenitsuD.BasePassiveChargePerSecond * 2.0f, d.StoredCharge, 0.05f, "Must gain matching 1 charge/s + passive regen during cast.");
            var snap = Snapshot(sim);
            var mirror = Restore(snap, authority: true);
            CollectionAssert.AreEqual(snap, Snapshot(mirror));

            // Finish remaining 3.0 s -> full 2000 HP, 5 heal + 3 base = 8 charge, D goes on 30 s CD (NOT once-per-round exhausted).
            Run(sim, 3.1);
            Assert.IsFalse(d.Used);
            Assert.IsFalse(d.IsExhausted(sim, zen));
            Assert.AreEqual(ZenitsuTalents.BreathCooldown, d.CooldownRemaining, 0.15f);
            Assert.AreEqual(2000f, zen.Health, 0.05f);
            Assert.AreEqual(8f + ZenitsuD.BasePassiveChargePerSecond * 5.1f, d.StoredCharge, 0.05f, "Completed Thunder Breathing D must grant heal charge (5) + base charge (3) + passive regen.");

            // After 30 s CD expires, D is castable again; self-canceling via Move keeps only partial heal/charge (no base +3) and starts 30 s CD.
            Run(sim, ZenitsuTalents.BreathCooldown);
            Assert.IsTrue(d.IsReady);
            d.StoredCharge = 0f;
            sim.ApplyDamage(enemy, zen, 500f);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Run(sim, 1.5);
            Assert.AreEqual(1650f, zen.Health, 2f);
            Assert.IsTrue(sim.Apply(zen, Order.Move(East)));
            Assert.IsNull(zen.Casting, "Move order must self-cancel D cast.");
            Assert.IsFalse(d.Used);
            Assert.AreEqual(ZenitsuTalents.BreathCooldown, d.CooldownRemaining, 0.05f, "Self-canceling talented D starts 30s CD.");
            Assert.AreEqual(1650f, zen.Health, 2f);
            Assert.AreEqual(1.5f + ZenitsuD.BasePassiveChargePerSecond * 1.5f, d.StoredCharge, 0.05f, "Early cancel must keep only heal charge + passive regen without base +3 completion bonus.");

            // Re-pressing D also self-cancels cleanly without granting base completion charge.
            Run(sim, ZenitsuTalents.BreathCooldown + 0.05);
            d.StoredCharge = 0f;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Run(sim, 0.5);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Assert.IsNull(zen.Casting, "Re-pressing D must cancel D cast.");
            Assert.AreEqual(ZenitsuTalents.BreathCooldown, d.CooldownRemaining, 0.05f);
            Assert.AreEqual(0.5f + ZenitsuD.BasePassiveChargePerSecond * 0.5f, d.StoredCharge, 0.05f, "Re-press cancel must keep only heal charge + passive regen without base +3.");

            // Missing > 1000 HP caps heal at 1000 HP (10.0 s cast) and clamps charge (10 + 3) to EffectiveMaxCharge (10).
            sim.Wtf = true;
            d.StoredCharge = 0f;
            zen.Health = 500f;
            Assert.AreEqual(10.0f, d.CastTimeFor(zen), 0.001f);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(1, Vector2.Zero)));
            Run(sim, 10.1);
            Assert.AreEqual(1500f, zen.Health, 0.05f);
            Assert.AreEqual(10f, d.StoredCharge, 0.05f);
        }

        [Test]
        public void Yellow4_VectorQER_BouncesOffBuilding_WorksWithYellow2_AndRoundTripsPackets()
        {
            // 40x32 grid (2560x2048u): vertical building wall at cols 22..24, rows 4..28.
            var nav = BuildGrid(40, 32, flags =>
            {
                for (int r = 4; r <= 28; r++)
                    for (int c = 22; c <= 24; c++)
                        flags[r * 40 + c] = 0;
            });

            // Wire round-trip check for Order.CastVector.
            var frames = new List<InputFrame> { new InputFrame(7, Order.CastVector(0, new Vector2(800f, 500f), -2.2f), 10.0) };
            var decoded = new List<InputFrame>();
            Assert.IsTrue(InputPacket.TryRead(InputPacket.Write(frames), decoded));
            Assert.AreEqual(1, decoded.Count);
            Assert.IsTrue(decoded[0].Order.IsVector);
            Assert.AreEqual(-2.2f, decoded[0].Order.Angle, 1e-5f);

            var sim = new Simulation(isAuthority: true, nav: nav);
            var zen = sim.Spawn(0, nav.CellCenter(14, 16), 2000f, 350f, Loadouts.Zenitsu);
            // Q/E/R vector ricochet is baseline (no RicochetFlash required).
            Assert.IsTrue(((ZenitsuQ)zen.Abilities[0]).CanVectorCast(zen));
            Assert.IsTrue(ZenitsuE.Of(zen).CanVectorCast(zen));
            Assert.IsTrue(ZenitsuR.Of(zen).CanVectorCast(zen));
            Unlock(sim, zen, ZenitsuTalents.LightningForm);

            // Victim placed along the bounce-back path north-west of the wall hit point (well inside the 40x32 grid).
            var wallAim = new Vector2(nav.CellCenter(23, 16).X, zen.Position.Y);
            float bounceAngle = MathF.PI * 0.75f; // NW bounce off west face of wall (-X, +Y)
            var q = (ZenitsuQ)zen.Abilities[0];
            Assert.IsTrue(q.ComputeVectorRoute(sim, zen, wallAim, bounceAngle, out var hit1, out var normal, out var end2));
            Assert.Less(normal.X, -0.9f, "West face of wall must have -X outward normal.");
            Assert.Greater(Vector2.Distance(hit1, end2), 1100f, "Second leg must extend full dash distance.");

            var victimOnLeg2 = sim.Spawn(1, Vector2.Lerp(hit1, end2, 0.5f), 2000f, 0f, Loadouts.Zenitsu);

            // Even WITH Yellow 2 (PassThroughAndSettle) unlocked, vector Q bounces off the building onto leg 2!
            ZenitsuD.Of(zen).StoredCharge = 3f;
            Assert.IsTrue(sim.Apply(zen, Order.CastVector(0, wallAim, bounceAngle)));
            Assert.IsNotNull(zen.Dash);
            Assert.AreEqual(2, zen.Dash.Waypoints.Length, "Vector cast hitting wall creates a 2-leg bounce dash even with Yellow 2.");
            for (int i = Ticks(1.5); i > 0 && zen.Dash != null; i--) sim.Step();
            Assert.Less(victimOnLeg2.Health, 2000f, "Bounced second leg must hit enemies along the ricochet path.");
            Assert.Less(Vector2.Distance(zen.Position, end2), 120f);

            // Vector cast in open air (aiming West, no wall within 1200u) does NOT produce a second leg.
            var zenOpen = sim.Spawn(0, nav.CellCenter(20, 2), 2000f, 350f, Loadouts.Zenitsu);
            Unlock(sim, zenOpen, ZenitsuTalents.RicochetFlash);
            ZenitsuD.Of(zenOpen).StoredCharge = 3f;
            var openAim = zenOpen.Position + new Vector2(-1000f, 0f);
            Assert.IsFalse(((ZenitsuQ)zenOpen.Abilities[0]).ComputeVectorRoute(sim, zenOpen, openAim, 0f, out _, out _, out _));
            Assert.IsTrue(sim.Apply(zenOpen, Order.CastVector(0, openAim, 0f)));
            Assert.IsNull(zenOpen.Dash.Waypoints, "Without a building hit on leg 1, no bounce leg is added.");

            // Vector R hitting an enemy on Leg 2 launches and completes the full R circle + final sequence!
            var zenR = sim.Spawn(0, nav.CellCenter(14, 16), 2000f, 350f, Loadouts.Zenitsu);
            Unlock(sim, zenR, ZenitsuTalents.RicochetFlash);
            ZenitsuD.Of(zenR).StoredCharge = 6f;
            var rTarget = sim.Spawn(1, Vector2.Lerp(hit1, end2, 0.4f), 4000f, 0f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.Apply(zenR, Order.CastVector(7, wallAim, bounceAngle)));
            Assert.AreEqual(2, zenR.Dash.Waypoints.Length);
            Run(sim, 4.0);
            Assert.AreEqual(ThunderLaunchStage.None, ZenitsuR.Of(zenR).Stage);
            Assert.GreaterOrEqual(ZenitsuR.Of(zenR).HitTargets.Count, 2, "Vector R must land approach and final dash on leg 2 target.");
            Assert.Less(rTarget.Health, 3750f);

            // Vector E hitting an enemy on Leg 1 drags them around the wall bounce to end of Leg 2 and lifts them without air stun!
            var zenE = sim.Spawn(0, nav.CellCenter(14, 16), 2000f, 350f, Loadouts.Zenitsu);
            Unlock(sim, zenE, ZenitsuTalents.RicochetFlash);
            ZenitsuD.Of(zenE).StoredCharge = 3.9f;
            var eTarget = sim.Spawn(1, nav.CellCenter(18, 16), 4000f, 0f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.Apply(zenE, Order.CastVector(3, wallAim, bounceAngle)));
            Assert.AreEqual(2, zenE.Dash.Waypoints.Length);
            for (int i = Ticks(2.0); i > 0 && zenE.Dash != null; i--) sim.Step();
            Assert.IsTrue(ZenitsuE.Of(zenE).Airborne, "Vector full E must lift enemy caught before bounce.");
            Assert.IsFalse(eTarget.IsStunned, "Vector full E must not stun enemy while airborne.");
            Assert.Greater(eTarget.Position.Y, zenE.Position.Y - 10f);
            Assert.Greater(eTarget.Position.Y, nav.CellCenter(18, 16).Y + 400f, "Enemy must be dragged along the bounced leg 2.");
        }

        [Test]
        public void Yellow4_NoChargeLightningPulses_AndWStaysPlainZigzag()
        {
            // Narrow corridor: verify W no longer adds wall-ricochet bounces even with RicochetFlash.
            var nav = BuildGrid(32, 12, flags =>
            {
                for (int c = 0; c < 32; c++)
                {
                    flags[0 * 32 + c] = 0;
                    flags[1 * 32 + c] = 0;
                    flags[10 * 32 + c] = 0;
                    flags[11 * 32 + c] = 0;
                }
            });
            var simNav = new Simulation(isAuthority: true, nav: nav);
            var zenW = simNav.Spawn(0, nav.CellCenter(2, 5), 2000f, 350f, Loadouts.Zenitsu);
            Unlock(simNav, zenW, ZenitsuTalents.RicochetFlash);
            var w = (ZenitsuW)zenW.Abilities[2];
            var route = new List<Vector2>();
            w.BuildRoute(simNav, zenW, zenW.Position, new Vector2(zenW.Position.X + 1400f, zenW.Position.Y), Vector2.UnitX, 1f, route);
            Assert.AreEqual(w.MaxJumps, route.Count, "W must use plain zigzag without wall-ricochet waypoints.");
            Assert.AreEqual(w.DamagePerJump, w.EffectiveDamagePerJump(zenW), 1e-4f);

            // Charging Q past 50% with RicochetFlash must NOT emit charge lightning pulses.
            var sim = new Simulation();
            var zen = sim.Spawn(0, Vector2.Zero, 4000f, 350f, Loadouts.Zenitsu);
            var nearEnemy = sim.Spawn(1, new Vector2(200f, 0f), 4000f, 350f, Loadouts.Ikki);
            Unlock(sim, zen, ZenitsuTalents.RicochetFlash);

            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(0f, 1000f))));
            Run(sim, 2.5);
            Assert.AreEqual(4000f, nearEnemy.Health, 0.01f, "Yellow 4 must not deal charge lightning pulse damage on Q.");
            Assert.IsFalse(nearEnemy.IsStunned, "Yellow 4 must not stun nearby enemies while charging Q.");

            // Charging F past 50% with RicochetFlash must NOT emit charge lightning pulses either.
            var simF = new Simulation();
            var zenF = simF.Spawn(0, Vector2.Zero, 4000f, 350f, Loadouts.Zenitsu);
            var fEnemy = simF.Spawn(1, new Vector2(180f, 0f), 4000f, 350f, Loadouts.Ikki);
            Unlock(simF, zenF, ZenitsuTalents.RicochetFlash);
            Assert.IsTrue(simF.Apply(zenF, Order.Cast(4, Vector2.Zero)));
            Run(simF, 7.0);
            Assert.AreEqual(4000f, fEnemy.Health, 0.01f, "Yellow 4 must not deal charge lightning pulse damage on F.");
            Assert.IsFalse(fEnemy.IsStunned, "Yellow 4 must not stun nearby enemies while charging F.");
        }
    }
}

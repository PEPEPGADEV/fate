using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    public sealed class LiShuwenTTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnLiShuwen(Simulation sim, int team, float x, float y)
        {
            var kv = HeroData.Hero(Loadouts.LiShuwenHero);
            return sim.Spawn(team, new Vector2(x, y), Kv1.Float(kv, "StatusHealth"), Kv1.Float(kv, "MovementSpeed"), Loadouts.LiShuwen);
        }

        [Test]
        public void T_DirectCast_StartsChargeImmediately_HasNoArmorOrStunGuard_AndStarts38sCooldown()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(900f, 0f), 10000f, 300f, Loadouts.Proto);
            var t = LiShuwenT.Of(li);
            Assert.IsNotNull(t);
            Assert.AreEqual(7, Loadouts.Slots(Loadouts.LiShuwen)[6], "LiShuwen T must occupy slot T (index 6)");
            Assert.AreEqual(LiShuwenCombo.AbilitySlotIndex, Loadouts.Slots(Loadouts.LiShuwen)[7], "Slot G must map to LiShuwenCombo");
            Assert.AreEqual(400f, t.ConeLength, 1e-3f, "T cone length must match KV (400)");
            Assert.AreEqual(0, t.CombatLevel, "T must have no CombatLevel");
            Assert.AreEqual(0, t.EffectiveCombatLevel(li));
            Assert.AreEqual(26.3f, t.Cooldown, 1e-3f, "T cooldown must match KV (26.3s)");
            Assert.AreEqual(25.5f, LiShuwenR.Of(li).Cooldown, 1e-3f, "R cooldown must match KV (25.5s)");
            Assert.AreEqual(0f, t.DamageReduction, 1e-4f, "T must have no damage reduction");

            Assert.IsTrue(sim.Apply(li, Order.Cast(7, new Vector2(500f, 0f))));
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage, "Pressing T must immediately begin Charge without Walk stage");
            Assert.Greater(t.CooldownRemaining, 25f, "Cooldown must start immediately on direct cast");
            Assert.AreEqual(0f, li.IncomingDamageReduction, 1e-4f);
            Assert.IsNull(LiShuwenTStanceModifier.Of(li));
            Assert.AreEqual(-1f, t.ActiveWindowFraction(sim, li, out _), 1e-4f);

            // Incoming damage is NOT reduced; knockback alone stays resisted while active.
            float hpBefore = li.Health;
            float dealt = sim.ApplyDamage(enemy, li, 100f);
            Assert.AreEqual(100f, dealt, 0.5f, "T must not reduce incoming damage");
            Assert.AreEqual(hpBefore - 100f, li.Health, 0.5f);

            sim.ApplyKnockback(li, enemy, -Vector2.UnitX, 400f, 0.3f);
            Assert.IsNull(li.Knockback);

            // Stun is NOT blocked and immediately cancels T.
            Assert.IsNotNull(sim.ApplyModifier<StunModifier>(li, enemy, 0.5f), "T must not block stuns");
            Assert.IsTrue(li.IsStunned);
            Assert.AreEqual(LiShuwenTStage.None, t.Stage, "Stun must immediately cancel T");
        }

        [Test]
        public void T_DirectCast_Delivers4EscalatingTicks_Applies4ShredStacks_HasNoLvl_AndRespectsShortenedCone()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var front = sim.Spawn(1, new Vector2(140f, 0f), 10000f, 300f, Loadouts.Proto);
            var behind = sim.Spawn(1, new Vector2(310f, 25f), 10000f, 300f, Loadouts.Proto);
            var tooFar = sim.Spawn(1, new Vector2(460f, 0f), 10000f, 300f, Loadouts.Proto);
            var outside = sim.Spawn(1, new Vector2(260f, 360f), 10000f, 300f, Loadouts.Proto);
            Simulation.Face(front, -Vector2.UnitX, instant: true);

            // Give front enemy a LVL 2 frontal shield -> no-LVL T bypasses LVL defense checks cleanly.
            var shield = sim.ApplyDefense(front, front, level: 2, duration: 5f, angle: 180f, ParryKind.None);
            Assert.IsNotNull(shield);

            var t = LiShuwenT.Of(li);
            Assert.IsTrue(sim.Apply(li, Order.Cast(7, new Vector2(400f, 0f))));
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage, "Direct cast must enter Charge immediately");
            Assert.AreEqual(front.Id, t.PrimaryTargetId);
            Assert.Greater(t.CooldownRemaining, 30f);

            // Step through Charge (1.16s: 0.56s charge + jab + 0.60s post-jab delay) -> Burst (4 ticks) -> Recovery.
            bool sawFlashCue = false;
            bool sawJabCue = false;
            int burstTickCues = 0;
            bool sawFinalCue = false;
            float prevFrontHp = front.Health;
            int damageDrops = 0;
            for (int i = 0; i < TestTime.Ticks(1.9f); i++)
            {
                sim.Step();
                if (front.Health < prevFrontHp - 1e-3f)
                {
                    damageDrops++;
                    prevFrontHp = front.Health;
                }
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    var ev = sim.Events[e];
                    if (ev.Tick != sim.Tick || ev.UnitId != li.Id || ev.Kind != SimEventKind.AbilityCue) continue;
                    if (ev.SecondaryId == LiShuwenT.CueCrimsonFlash) sawFlashCue = true;
                    else if (ev.SecondaryId == LiShuwenT.CuePunchJab) sawJabCue = true;
                    else if (ev.SecondaryId >= LiShuwenT.CueBurstTickBase && ev.SecondaryId < LiShuwenT.CueBurstFinal) burstTickCues++;
                    else if (ev.SecondaryId == LiShuwenT.CueBurstFinal) sawFinalCue = true;
                }
            }

            Assert.AreEqual(LiShuwenTStage.None, t.Stage);
            Assert.IsTrue(sawFlashCue, "Must emit crimson flash cue during Charge");
            Assert.IsTrue(sawJabCue, "Must emit punch jab cue before post-jab delay");
            Assert.AreEqual(3, burstTickCues, "Must emit 3 intermediate burst tick cues");
            Assert.IsTrue(sawFinalCue, "Must emit final burst explosion cue");
            Assert.AreEqual(4, damageDrops, "Front target must receive 4 separate damage ticks");

            var shred = LiShuwenShredModifier.Of(front);
            Assert.IsNotNull(shred);
            Assert.AreEqual(4, shred.Stacks, "4 ticks must apply 4 LiShuwenD shred stacks");

            Assert.Less(behind.Health, 10000f, "Enemy behind primary target inside shortened 340u cone must be hit");
            Assert.AreEqual(10000f, tooFar.Health, 1e-3f, "Enemy beyond shortened 340u cone must be untouched");
            Assert.AreEqual(10000f, outside.Health, 1e-3f, "Enemy laterally outside cone must be untouched");
            Assert.Greater(front.Position.X, 450f, "Final tick must knock enemies backward along StrikeDir");
        }

        [Test]
        public void T_NoLvlBypassesLvl3Shield_AndChargeClosesToChestContact()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var blocker = sim.Spawn(1, new Vector2(150f, 0f), 10000f, 300f, Loadouts.Proto);
            Simulation.Face(blocker, -Vector2.UnitX, instant: true);
            sim.ApplyDefense(blocker, blocker, level: 3, duration: 5f, angle: 180f, ParryKind.None);

            var t = LiShuwenT.Of(li);
            Assert.IsTrue(sim.Apply(li, Order.Cast(7, new Vector2(150f, 0f))));
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage);

            for (int i = 0; i < TestTime.Ticks(0.24f); i++) sim.Step();
            float distAtFlash = Vector2.Distance(li.Position, blocker.Position);
            Assert.LessOrEqual(distAtFlash, 92f, "Charge must close smoothly to chest-contact distance (~88 u)");
            Assert.GreaterOrEqual(distAtFlash, 84f, "Charge must not clip inside enemy hull");

            for (int i = 0; i < TestTime.Ticks(1.7f); i++) sim.Step();
            Assert.Less(blocker.Health, 10000f, "No-LVL T must ignore LVL 3 blocks (LVL 0 rule)");
            Assert.IsNotNull(blocker.FindModifier<DefenseModifier>(), "No-LVL attack neither gets blocked nor pierces defenses");
        }

        [Test]
        public void T_SnapshotRoundTrip_PreservesStageModifierAndCueEvents()
        {
            var server = new Simulation();
            var li = SpawnLiShuwen(server, 0, 0f, 0f);
            var enemy = server.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            var t = LiShuwenT.Of(li);

            Assert.IsTrue(server.Apply(li, Order.Cast(7, enemy.Position)));
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage);

            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                server.WriteState(w);
            ms.Position = 0;

            var copy = new Simulation();
            using (var r = new BinaryReader(ms))
                copy.ReadState(r);

            var liCopy = copy.GetUnit(li.Id);
            var tCopy = LiShuwenT.Of(liCopy);
            Assert.AreEqual(t.Stage, tCopy.Stage);
            Assert.AreEqual(t.Timer, tCopy.Timer, 1e-4f);
            Assert.AreEqual(t.PrimaryTargetId, tCopy.PrimaryTargetId);
            Assert.IsNull(LiShuwenTStanceModifier.Of(liCopy));
            bool foundCue = false;
            for (int i = 0; i < copy.Events.Count; i++)
                if (copy.Events[i].Kind == SimEventKind.AbilityCue && copy.Events[i].SecondaryId == LiShuwenT.CueChargeStart)
                    foundCue = true;
            Assert.IsTrue(foundCue, "AbilityCue SimEvent must survive snapshot serialization");
        }

        [Test]
        public void PassiveStacks_ScaleKnockbackDistanceAndSpeed_From100PercentBase()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var lowStacks = sim.Spawn(1, new Vector2(150f, 0f), 10000f, 300f, Loadouts.Proto);
            var highStacks = sim.Spawn(1, new Vector2(150f, 400f), 10000f, 300f, Loadouts.Proto);
            var d = LiShuwenD.Of(li);
            Assert.AreEqual(1.0f, d.KnockbackBaseMultiplier, 1e-4f);

            // At 0 stacks: full 1.0x base distance and speed (base KV values already reflect the 65% baseline).
            Assert.AreEqual(1.0f, LiShuwenTalents.KnockbackDistanceMultiplier(li, lowStacks), 1e-4f);
            Assert.AreEqual(1.0f, LiShuwenTalents.KnockbackSpeedMultiplier(li, lowStacks), 1e-4f);

            // Stack 25 LiShuwenShredModifier stacks on highStacks enemy.
            for (int i = 0; i < 25; i++)
                LiShuwenTalents.DealSkillDamage(sim, li, highStacks, 1f, out _);
            Assert.AreEqual(25, LiShuwenShredModifier.Of(highStacks).Stacks);

            float lowDistMult = LiShuwenTalents.KnockbackDistanceMultiplier(li, lowStacks);
            float highDistMult = LiShuwenTalents.KnockbackDistanceMultiplier(li, highStacks);
            float lowSpeedMult = LiShuwenTalents.KnockbackSpeedMultiplier(li, lowStacks);
            float highSpeedMult = LiShuwenTalents.KnockbackSpeedMultiplier(li, highStacks);
            Assert.Greater(highDistMult, 2.0f);
            Assert.Greater(highSpeedMult, 2.2f);
            Assert.Greater(highDistMult, lowDistMult);
            Assert.Greater(highSpeedMult, lowSpeedMult);

            // Apply identical base knockback to both targets and verify distance AND velocity scaling.
            LiShuwenTalents.ApplyScaledKnockback(sim, lowStacks, li, Vector2.UnitX, 400f, 0.40f);
            LiShuwenTalents.ApplyScaledKnockback(sim, highStacks, li, Vector2.UnitX, 400f, 0.40f);
            Assert.IsNotNull(lowStacks.Knockback);
            Assert.IsNotNull(highStacks.Knockback);

            float lowDist = Vector2.Distance(lowStacks.Knockback.Start, lowStacks.Knockback.End);
            float highDist = Vector2.Distance(highStacks.Knockback.Start, highStacks.Knockback.End);
            float lowSpeed = lowDist / lowStacks.Knockback.Duration;
            float highSpeed = highDist / highStacks.Knockback.Duration;
            Assert.AreEqual(400f * lowDistMult, lowDist, 1e-2f);
            Assert.AreEqual(400f * highDistMult, highDist, 1e-2f);
            Assert.AreEqual((400f / 0.40f) * lowSpeedMult, lowSpeed, 1f);
            Assert.AreEqual((400f / 0.40f) * highSpeedMult, highSpeed, 1f);
            Assert.Greater(highSpeed, lowSpeed * 2.0f, "25 passive stacks must more than double knockback speed vs 0 stacks");
        }

        [Test]
        public void R_TeleportsAndFollowsAroundObstacles_AndRed1DashStopsAtBuildingWith25StackCap()
        {
            // 24x16 grid (64u cells): solid building wall at cols 10..11 (x = 640..768) across rows 4..11,
            // plus an obstacle pillar at col 8, row 8 (x = 512..576, y = 512..576) right in front of Li Shuwen.
            int w = 24, h = 16;
            float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * h];
            for (int r = 0; r < h; r++)
            for (int c = 0; c < w; c++)
            {
                int idx = r * w + c;
                bool building = (c == 10 || c == 11) && r >= 4 && r <= 11;
                bool pillar = c == 8 && r == 8;
                flags[idx] = (building || pillar) ? (byte)0 : MapNavGrid.NavWalkable;
                zones[idx] = MapNavGrid.ZoneArena;
            }
            var nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w, h, cell, flags, zones, heights);
            var sim = new Simulation(nav: nav);

            // 1. R against an enemy backed right up against the building wall (x = 605, wall starts at 640)
            //    with an obstacle pillar (x = 512..576) right in front of Li Shuwen (x = 465, dist = 140 <= 175 CastRange):
            //    Li Shuwen must teleport onto the enemy's walkable side of the wall and land all 6 strikes cleanly.
            var li = SpawnLiShuwen(sim, 0, 465f, 544f);
            var enemy = sim.Spawn(1, new Vector2(605f, 544f), 10000f, 300f, Loadouts.Proto);
            var rAb = LiShuwenR.Of(li);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
            Assert.AreSame(rAb, li.Casting, "R must begin cast within CastRange even with an obstacle in front");
            for (int i = 0; i < TestTime.Ticks(2.5f) && (li.Casting != null || rAb.Active); i++) sim.Step();
            Assert.IsFalse(rAb.Active);
            Assert.AreEqual(6, rAb.HitSeq, "R must complete all 6 strikes even with obstacles and wall behind target");
            Assert.Less(li.Position.X, 640f, "R teleport must keep Li Shuwen on the enemy's side of the solid building wall");
            Assert.IsTrue(nav.IsTraversable(li.Position.X, li.Position.Y));

            // 2. Red #1 dash (armed by skill hit) stops at solid building wall below 100% Destruction,
            //    and Red #1 passive stacks equal % of enemy Max HP dealt (capped at 50).
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));
            var d = LiShuwenD.Of(li);
            Assert.AreEqual(50, d.Red1ShredMaxStacks);

            li.Position = new Vector2(580f, 448f); // clear of pillar, directly west of building wall at x = 640
            enemy.Position = new Vector2(1200f, 448f);
            Simulation.Face(enemy, -Vector2.UnitX, instant: true);
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, 1200f); // 30 Destruction (below 100%)
            // Cast E (north, away from wall) to arm RedBlinkReady.
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(580f, 100f))));
            for (int i = 0; i < TestTime.Ticks(0.6f) && (li.Casting != null || li.Dash != null); i++) sim.Step();
            Assert.IsTrue(d.HasBlinkReady(li));

            li.Position = new Vector2(580f, 448f);
            float destBeforeSubFullDash = d.Destruction;
            float baseDashSpeed = d.RedBlinkSpeed * d.DestructionSpeedMultiplier(li);
            Assert.IsTrue(sim.Apply(li, Order.AttackMove(new Vector2(900f, 448f))));
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(baseDashSpeed, li.Dash.Speed, 1e-1f);
            Assert.AreEqual(destBeforeSubFullDash, d.Destruction, 1e-2f, "Red #1 dash must NOT spend Destruction");
            Assert.IsFalse(d.HasBlinkReady(li));
            for (int i = 0; i < TestTime.Ticks(0.45f) && li.Dash != null; i++) sim.Step();
            Assert.IsNull(li.Dash);
            Assert.Less(li.Position.X, 640f, "Red #1 Attack-Move dash must stop at solid building walls below 100% Destruction");

            enemy.MaxHealth = enemy.Health = 100000f;
            enemy.modifiers.Clear();
            for (int i = 0; i < 12; i++)
            {
                enemy.Health = enemy.MaxHealth;
                LiShuwenTalents.DealSkillDamage(sim, li, enemy, 10000f, out _); // 10% Max HP each -> 120% total, capped at 100
            }
            var shred = LiShuwenShredModifier.Of(enemy);
            Assert.IsNotNull(shred);
            Assert.AreEqual(50, shred.Stacks, "Red #1 passive stacks must cap at 50");

            // 3. At 100% Destruction: dash speed doubles (1900 -> 3800), Shadow F speed doubles (2028 -> 4056), range = 950,
            //    and Red #1 Attack-Move dash (armed by Shadow F) passes straight through buildings without spending Destruction!
            var sf = LiShuwenShadowF.Of(li);
            Assert.AreEqual(950f, sf.CloneRange, 1e-2f);
            Assert.AreEqual(2028f, sf.CloneSpeed, 1e-2f);
            Assert.AreEqual(d.DestructionMax, d.Destruction, 1e-3f);
            Assert.IsTrue(d.IsDestructionFull(li));
            Assert.AreEqual(d.RedBlinkSpeed * 2f, d.RedBlinkSpeed * d.DestructionSpeedMultiplier(li), 1e-2f);
            Assert.AreEqual(sf.CloneSpeed * 2f, sf.EffectiveCloneSpeed(li), 1e-2f);

            Assert.IsTrue(sim.Apply(li, Order.Cast(4, new Vector2(980f, 448f)))); // Shadow F arms RedBlinkReady
            Assert.IsTrue(d.HasBlinkReady(li));
            li.Position = new Vector2(580f, 448f);
            Assert.IsTrue(sim.Apply(li, Order.AttackMove(new Vector2(980f, 448f))));
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(d.RedBlinkSpeed * 2f, li.Dash.Speed, 1e-1f, "100% Destruction must double Red #1 dash speed back to 3800");
            Assert.AreEqual(d.DestructionMax, d.Destruction, 1e-2f, "100% Destruction dash must NOT spend Destruction");
            for (int i = 0; i < TestTime.Ticks(0.30f) && li.Dash != null; i++) sim.Step();
            Assert.IsNull(li.Dash);
            Assert.Greater(li.Position.X, 768f, "At 100% Destruction, Red #1 Attack-Move dash must pass through solid buildings");
            Assert.IsTrue(nav.IsTraversable(li.Position.X, li.Position.Y));
        }

        [Test]
        public void PassiveD_HarmonyAndDestructionBars_ScaleStatsMrHeal_AndRedTalentsLockPathsAndZeroMr()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(2200f, 0f), 10000f, 300f, Loadouts.Proto);
            var d = LiShuwenD.Of(li);

            // 1. Base Li Shuwen exposes BOTH Harmony (primary) and Destruction (secondary) bars.
            Assert.IsTrue(sim.TryGetResourceBar(li, out var bar1));
            Assert.IsTrue(sim.TryGetSecondaryResourceBar(li, out var bar2));
            Assert.AreEqual(ResourceBarStyle.Harmony, bar1.Style);
            Assert.AreEqual(ResourceBarStyle.Destruction, bar2.Style);

            float baseStr = li.BaseStrength;
            float baseAgi = li.BaseAgility;
            float baseInt = li.BaseIntelligence;
            float baseMr = li.BaseMagicResistance;

            // 2. Meditate 2.5 s (0.5 s stand delay + 2.0 s meditation) -> +25 Harmony (+2.5% MR, 0 stats, +25% heal efficiency).
            li.Health = 500f;
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 2.0f); i++) sim.Step();
            Assert.AreEqual(25f, d.Harmony, 1.0f);
            Assert.AreEqual(baseMr + d.Harmony * 0.001f, li.MagicResistance, 1e-4f);
            Assert.AreEqual(baseStr, li.Strength, 1e-2f, "Harmony must NOT grant stats");
            Assert.AreEqual(baseAgi, li.Agility, 1e-2f, "Harmony must NOT grant stats");
            Assert.AreEqual(baseInt, li.Intelligence, 1e-2f, "Harmony must NOT grant stats");
            Assert.AreEqual(1f + d.Harmony * 0.01f, li.HealingMultiplier, 1e-3f);

            float healed = sim.Heal(li, 100f);
            Assert.AreEqual(100f * (1f + d.Harmony * 0.01f), healed, 0.5f, "Harmony must amplify healing by +1% per point");

            // 3. Dealing skill damage drains Harmony and builds Destruction (3.75/100 dmg; up to +15 all stats, +200 MS & +1% incoming damage per point).
            float harmBefore = d.Harmony;
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, 400f / (1f - enemy.MagicResistance));
            Assert.Less(d.Harmony, harmBefore, "Dealing skill damage must reduce Harmony");
            Assert.AreEqual(15.0f, d.Destruction, 0.2f, "Dealing 400 skill dmg must grant 15.0 Destruction");
            Assert.AreEqual(0.15f, d.DestructionStatsPerPoint, 1e-4f);
            Assert.AreEqual(2.0f, d.DestructionMoveSpeedPerPoint, 1e-4f);
            Assert.AreEqual(baseStr + d.Destruction * 0.15f, li.Strength, 1e-2f);
            Assert.AreEqual(baseAgi + d.Destruction * 0.15f, li.Agility, 1e-2f);
            Assert.AreEqual(baseInt + d.Destruction * 0.15f, li.Intelligence, 1e-2f);
            Assert.AreEqual(350f + d.Destruction * 2.0f, li.CurrentMoveSpeed, 1e-2f);
            Assert.AreEqual(1f + d.Destruction * 0.01f, li.IncomingDamageMultiplier, 1e-3f);

            // Max Destruction (100) grants +15 to all stats, +200 MS (550 total), and doubles incoming damage (+100%, 1:1).
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, 5000f / (1f - enemy.MagicResistance));
            Assert.AreEqual(100f, d.Destruction, 1e-3f);
            Assert.AreEqual(baseStr + 15f, li.Strength, 1e-2f, "100 Destruction must grant +15 Strength");
            Assert.AreEqual(baseAgi + 15f, li.Agility, 1e-2f, "100 Destruction must grant +15 Agility");
            Assert.AreEqual(baseInt + 15f, li.Intelligence, 1e-2f, "100 Destruction must grant +15 Intelligence");
            Assert.AreEqual(550f, li.CurrentMoveSpeed, 1e-2f);
            Assert.AreEqual(2.0f, li.IncomingDamageMultiplier, 1e-3f);
            li.Health = li.MaxHealth;
            float takenAt100 = sim.ApplyDamage(enemy, li, 100f);
            Assert.AreEqual(200f, takenAt100, 0.5f, "100 Destruction must amplify incoming damage by +100% (1:1)");

            // 4. Taking damage reduces Destruction; meditating also reduces Destruction.
            float destBeforeHit = d.Destruction;
            sim.ApplyDamage(enemy, li, 200f);
            Assert.Less(d.Destruction, destBeforeHit, "Taking damage must reduce Destruction");

            float destBeforeMed = d.Destruction;
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 0.5f); i++) sim.Step();
            Assert.Less(d.Destruction, destBeforeMed, "Meditating must drain Destruction");

            // 5. Red #1 (Path of Destruction): removes Harmony bar, zeroes Harmony, and forces Li Shuwen's MR to 0!
            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));
            Assert.AreEqual(0f, d.Harmony, 1e-4f);
            Assert.AreEqual(0f, li.MagicResistance, 1e-4f, "Red #1 must force Li Shuwen's magic resistance to 0");
            Assert.IsTrue(sim.TryGetResourceBar(li, out var red1Bar));
            Assert.AreEqual(ResourceBarStyle.Destruction, red1Bar.Style);
            Assert.IsFalse(sim.TryGetSecondaryResourceBar(li, out _), "Red #1 must remove the Harmony bar");

            // 6. Red #2 (Path of Harmony): removes Destruction bar, caps Harmony MR at +10%, and meditation at 100 Harmony
            //    grants persistent invisibility (surviving skill casts & hits) until Harmony drops to 50!
            Assert.IsTrue(sim.ResetTalents(li));
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, 400f / (1f - enemy.MagicResistance));
            Assert.Greater(d.Destruction, 0f);
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));
            Assert.AreEqual(0f, d.Destruction, 1e-4f);
            Assert.AreEqual(1.0f, li.IncomingDamageMultiplier, 1e-4f);
            Assert.IsTrue(sim.TryGetResourceBar(li, out var red2Bar));
            Assert.AreEqual(ResourceBarStyle.Harmony, red2Bar.Style);
            Assert.IsFalse(sim.TryGetSecondaryResourceBar(li, out _), "Red #2 must remove the Destruction bar");
            Assert.AreEqual(baseMr, li.MagicResistance, 1e-4f);
            Assert.IsFalse(li.IsInvisible);

            // Meditate to 100 Harmony -> +10% MR (0 stats) & Harmony Stealth activates.
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 10.5f); i++) sim.Step();
            Assert.AreEqual(100f, d.Harmony, 1e-3f);
            Assert.AreEqual(baseMr + 0.10f, li.MagicResistance, 1e-4f, "100 Harmony must grant +10% magic resistance");
            Assert.AreEqual(baseAgi, li.Agility, 1e-2f, "100 Harmony must grant 0 stats");
            Assert.IsTrue(d.HarmonyStealthActive);
            Assert.IsTrue(li.IsInvisible, "Meditating to 100 Harmony with Harmony talent must grant invisibility");
            Assert.AreEqual(400f, li.CurrentMoveSpeed, 1e-2f, "Harmony stealth must grant +50 move speed (350 -> 400)");

            // Snapshot round-trip preserves HarmonyStealthActive.
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new System.IO.MemoryStream())
            {
                using (var w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w, includeHistory: false);
                ms.Position = 0;
                using (var r = new System.IO.BinaryReader(ms))
                    mirror.ReadState(r);
            }
            var mLi = mirror.GetUnit(li.Id);
            Assert.IsTrue(LiShuwenD.Of(mLi).HarmonyStealthActive);
            Assert.IsTrue(mLi.IsInvisible);

            // Casting E must NOT break Harmony invisibility; dealing damage briefly reveals for 0.25s, then re-stealths while Harmony > 50!
            Assert.IsTrue(sim.Apply(li, Order.Cast(2, new Vector2(300f, 0f))));
            Assert.IsTrue(li.IsInvisible, "Casting a skill must NOT break Harmony invisibility");
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, 400f / (1f - enemy.MagicResistance)); // -32 Harmony -> 68
            Assert.AreEqual(68f, d.Harmony, 1e-2f);
            Assert.IsTrue(d.HarmonyStealthActive, "Harmony stealth must stay armed above 50 Harmony");
            Assert.IsFalse(li.IsInvisible, "Dealing damage must temporarily reveal Harmony invisibility for 0.25s");
            for (int i = 0; i < TestTime.Ticks(d.HarmonyStealthBreakDuration + 0.05f); i++) sim.Step();
            Assert.IsTrue(li.IsInvisible, "Harmony invisibility must return after 0.25s while above 50 Harmony");

            // Draining Harmony down to <= 50 immediately drops Harmony invisibility.
            LiShuwenTalents.DealSkillDamage(sim, li, enemy, 300f / (1f - enemy.MagicResistance)); // -24 Harmony -> 44 <= 50
            Assert.LessOrEqual(d.Harmony, 50f);
            Assert.IsFalse(d.HarmonyStealthActive);
            Assert.IsFalse(li.IsInvisible, "Harmony invisibility must drop once Harmony reaches 50");
        }

        [Test]
        public void T_StopsCaughtEnemyKnockback_OnCastAndMidChargeCatch()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            var t = LiShuwenT.Of(li);

            // 1. Enemy already flying away on knockback: casting T catches them and clears knockback immediately.
            sim.ApplyKnockback(enemy, li, Vector2.UnitX, 500f, 0.40f);
            Assert.IsNotNull(enemy.Knockback);
            float xBeforeCatch = enemy.Position.X;
            Assert.IsTrue(sim.Apply(li, Order.Cast(7, enemy.Position)));
            Assert.AreEqual(LiShuwenTStage.Charge, t.Stage);
            Assert.AreEqual(enemy.Id, t.PrimaryTargetId);
            Assert.IsNull(enemy.Knockback, "T must immediately clear knockback on caught enemy");
            for (int i = 0; i < 6; i++) sim.Step();
            Assert.AreEqual(xBeforeCatch, enemy.Position.X, 1e-2f, "Caught enemy must stay stopped instead of flying out of T");

            // Let T finish and reset cooldown.
            for (int i = 0; i < TestTime.Ticks(1.9f); i++) sim.Step();
            t.CooldownRemaining = 0f;

            // 2. Mid-charge catch: Li Shuwen starts T with no target in front, then an enemy is knocked into his front.
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(360f, 0f);
            enemy.Knockback = null;
            Assert.IsTrue(sim.Apply(li, Order.Cast(7, new Vector2(300f, 0f))));
            Assert.AreEqual(-1, t.PrimaryTargetId);
            sim.ApplyKnockback(enemy, li, -Vector2.UnitX, 400f, 0.30f);
            for (int i = 0; i < TestTime.Ticks(0.25f) && enemy.Knockback != null; i++) sim.Step();
            Assert.IsNull(enemy.Knockback, "T charge must catch and stop a knocked-back enemy flying into Li Shuwen's front");
            Assert.AreEqual(enemy.Id, t.PrimaryTargetId);
        }

        [Test]
        public void T_HarmonyTalent_SlowsFrontalEnemyBy25PlusHarmonyCappedAt95_AndClearsOnBurst()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var front = sim.Spawn(1, new Vector2(150f, 0f), 10000f, 300f, Loadouts.Proto);
            var side = sim.Spawn(1, new Vector2(0f, 300f), 10000f, 300f, Loadouts.Proto);
            var dasher = SpawnLiShuwen(sim, 1, 520f, 0f);
            var d = LiShuwenD.Of(li);
            var t = LiShuwenT.Of(li);

            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GrandmasterFlow));

            // 1. At 0 Harmony: 25% full-unit TimeScale slow in front (0.75x), 1.0x outside cone.
            Assert.AreEqual(0f, d.Harmony, 1e-3f);
            Assert.IsTrue(sim.Apply(li, Order.Cast(7, front.Position)));
            var slow = LiShuwenTSlowModifier.Of(front);
            Assert.IsNotNull(slow);
            Assert.AreEqual(25f, slow.SlowPercent, 1e-2f);
            Assert.AreEqual(0.75f, front.TimeScale, 1e-3f, "Harmony T must slow the enemy's entire TimeScale (movement, dashes, casts)");
            Assert.AreEqual(1.0f, side.TimeScale, 1e-3f, "Enemy outside T cone must keep 1.0x TimeScale");
            Assert.IsNull(LiShuwenTSlowModifier.Of(side));

            // Step until Burst starts -> slow must be stripped and TimeScale restored to 1.0x immediately!
            for (int i = 0; i < TestTime.Ticks(1.5f) && t.Stage == LiShuwenTStage.Charge; i++) sim.Step();
            Assert.AreEqual(LiShuwenTStage.Burst, t.Stage);
            Assert.IsNull(LiShuwenTSlowModifier.Of(front), "Harmony T slow must be removed as soon as burst strikes start");
            Assert.AreEqual(1.0f, front.TimeScale, 1e-3f, "TimeScale must restore to 1.0x immediately on Burst");

            for (int i = 0; i < TestTime.Ticks(1.0f); i++) sim.Step();
            t.CooldownRemaining = 0f;
            front.Position = new Vector2(150f, 0f);
            front.Knockback = null;

            // 2. Meditate unseen into mid-range Harmony (~40..55) -> 25 + Harmony (1:1) TimeScale slow.
            front.Position = new Vector2(2200f, 0f);
            side.Position = new Vector2(2200f, 300f);
            dasher.Position = new Vector2(2200f, -300f);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 4.0f); i++) sim.Step();
            front.Position = new Vector2(150f, 0f);
            side.Position = new Vector2(0f, 300f);
            Assert.Greater(d.Harmony, 35f);
            Assert.Less(d.Harmony, 60f);
            float expectedMid = 25f + d.Harmony;
            Assert.IsTrue(sim.Apply(li, Order.Cast(7, front.Position)));
            slow = LiShuwenTSlowModifier.Of(front);
            Assert.IsNotNull(slow);
            Assert.AreEqual(expectedMid, slow.SlowPercent, 0.5f);
            Assert.AreEqual(1f - expectedMid / 100f, front.TimeScale, 1e-2f);

            // 3. At >= 80 Harmony: capped at 95% TimeScale slow (0.05x); acts as a live phase-long frontal zone
            //    catching an enemy who dashes INTO the cone mid-charge (slowing their dash to 0.05x) and releasing if they leave.
            for (int i = 0; i < TestTime.Ticks(2.0f); i++) sim.Step();
            t.CooldownRemaining = 0f;
            front.Knockback = null;
            front.Position = new Vector2(2200f, 0f);
            side.Position = new Vector2(2200f, 300f);
            dasher.Position = new Vector2(2200f, -300f);
            for (int i = 0; i < TestTime.Ticks(d.StandDelay + 8.5f); i++) sim.Step();
            front.Position = new Vector2(150f, 0f);
            dasher.Position = new Vector2(520f, 0f);
            Assert.GreaterOrEqual(d.Harmony, 80f);
            Assert.IsTrue(sim.Apply(li, Order.Cast(7, front.Position)));
            slow = LiShuwenTSlowModifier.Of(front);
            Assert.IsNotNull(slow);
            Assert.AreEqual(95f, slow.SlowPercent, 1e-2f, "Harmony T slow must cap at 95%");
            Assert.AreEqual(0.05f, front.TimeScale, 1e-3f);
            Assert.AreEqual(1.0f, dasher.TimeScale, 1e-3f, "Enemy outside cone at cast click starts un-slowed");

            // Dasher starts E dash from outside (x=520) straight into the frontal cone (-X) during Charge!
            Assert.IsTrue(sim.Apply(dasher, Order.Cast(2, new Vector2(0f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.35f) && LiShuwenTSlowModifier.Of(dasher) == null; i++) sim.Step();
            Assert.IsNotNull(LiShuwenTSlowModifier.Of(dasher), "Frontal field must continuously catch enemies entering mid-Charge");
            Assert.AreEqual(0.05f, dasher.TimeScale, 1e-3f, "Enemy dashing into Harmony T field must be time-slowed to 0.05x");
            Assert.IsNotNull(dasher.Dash, "Dasher's dash must be actively slowed inside the field");
            float dasherX = dasher.Position.X;
            sim.Step();
            float slowedDashStep = System.MathF.Abs(dasherX - dasher.Position.X);
            Assert.Less(slowedDashStep, 5f, "95% time-slowed E dash (2200 u/s * 0.05) must move < 5 u/tick instead of 36.7 u/tick");

            // Snapshot round-trip preserves LiShuwenTSlowModifier and effective TimeScale (0.05x).
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w, includeHistory: false);
                ms.Position = 0;
                using (var r = new BinaryReader(ms))
                    mirror.ReadState(r);
            }
            var mFront = mirror.GetUnit(front.Id);
            var mSlow = LiShuwenTSlowModifier.Of(mFront);
            Assert.IsNotNull(mSlow);
            Assert.AreEqual(95f, mSlow.SlowPercent, 1e-2f);
            Assert.AreEqual(0.05f, mFront.TimeScale, 1e-3f);

            // Stepping out of the frontal cone immediately removes the slow and restores 1.0x TimeScale.
            front.Position = new Vector2(0f, 500f);
            sim.Step();
            Assert.IsNull(LiShuwenTSlowModifier.Of(front));
            Assert.AreEqual(1.0f, front.TimeScale, 1e-3f);
        }

        [Test]
        public void T_DestructionTalent_FirstJabLocksTarget_AllBurstTicksHitFromAfarWithLockedCues_AndRoundTrips()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            var bystander = sim.Spawn(1, new Vector2(200f, 0f), 10000f, 300f, Loadouts.Proto);
            var t = LiShuwenT.Of(li);

            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Red, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.LethalShadow));

            // 1. Destruction T accepts BOTH unit target AND ground point cast; cast on enemy in front and step to first jab (~0.448s).
            Assert.IsTrue(t.RequiresUnitTargetFor(li), "T supports unit targeting");
            Assert.IsTrue(t.AllowsPointTarget(li), "T also allows ground point casts");
            Assert.AreEqual(t.ManualSnapRadius, t.UnitCastRangeFor(li), 1e-3f);
            Assert.IsTrue(t.IsValidTarget(sim, li, CastTarget.At(enemy.Position)), "T must allow non-targeted ground cast");
            Assert.IsTrue(sim.Apply(li, Order.CastOn(7, enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(0.60f) && !t.JabEmitted; i++) sim.Step();
            Assert.IsTrue(t.JabEmitted);
            Assert.AreEqual(enemy.Id, t.LockedTargetId, "Destruction T must lock the target hit by the first jab");
            Assert.IsTrue(enemy.IsStunned, "First jab must stun target for 0.3s");

            // Snapshot round-trip preserves LockedTargetId.
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w, includeHistory: false);
                ms.Position = 0;
                using (var r = new BinaryReader(ms))
                    mirror.ReadState(r);
            }
            Assert.AreEqual(enemy.Id, LiShuwenT.Of(mirror.GetUnit(li.Id)).LockedTargetId);

            // Enemy dashes far away and faces away from Li Shuwen during PostJabDelay.
            enemy.Position = new Vector2(1800f, 600f);
            enemy.Facing = Vector2.Normalize(new Vector2(1800f, 600f));
            float enemyHpBefore = enemy.Health;
            float bystanderHpBefore = bystander.Health;
            int lockedBurstCues = 0, lockedVictimCues = 0, coneBurstCues = 0;
            long lastEvId = sim.Events.Count > 0 ? sim.Events[sim.Events.Count - 1].Id : 0;

            for (int i = 0; i < TestTime.Ticks(1.5f) && t.Active; i++)
            {
                sim.Step();
                foreach (var ev in sim.Events)
                {
                    if (ev.Id <= lastEvId) continue;
                    lastEvId = ev.Id;
                    if (ev.Kind != SimEventKind.AbilityCue || ev.UnitId != li.Id || ev.AbilityIndex != 7) continue;
                    if (ev.SecondaryId >= LiShuwenT.CueLockedVictimHitBase) lockedVictimCues++;
                    else if (ev.SecondaryId >= LiShuwenT.CueLockedBurstTickBase && ev.SecondaryId <= LiShuwenT.CueLockedBurstFinal) lockedBurstCues++;
                    else if (ev.SecondaryId >= LiShuwenT.CueBurstTickBase && ev.SecondaryId <= LiShuwenT.CueBurstFinal) coneBurstCues++;
                }
            }

            Assert.AreEqual(4, lockedBurstCues, "All 4 burst ticks must emit locked-mode cues");
            Assert.AreEqual(4, lockedVictimCues, "All 4 burst ticks must emit QQQQQ victim hit cues on the locked enemy");
            Assert.AreEqual(0, coneBurstCues, "Locked Destruction T must not emit frontal cone shockwave cues");
            Assert.AreEqual(bystanderHpBefore, bystander.Health, 1e-2f, "Locked single-target strikes must not hit other units in the cone");
            Assert.Greater(enemyHpBefore - enemy.Health, 100f, "Fled locked target must take all 4 pure ticks from afar");
            int expectedRed1Stacks = (int)System.MathF.Floor(((enemyHpBefore - enemy.Health) / enemy.MaxHealth) * 100f * LiShuwenD.Of(li).Red1ShredStacksPerMaxHpPercent + 1e-4f);
            Assert.AreEqual(expectedRed1Stacks, LiShuwenShredModifier.Of(enemy)?.Stacks ?? 0, "Destruction locked ticks must accumulate % Max HP stacks");
            Assert.IsNotNull(enemy.Knockback, "Final locked tick must still knock back the locked enemy");

            // 2. If target dodges BEFORE the first jab, LockedTargetId stays -1 and Burst falls back to normal cone.
            t.CooldownRemaining = 0f;
            enemy.Position = new Vector2(120f, 0f);
            enemy.Knockback = null;
            enemy.Health = enemy.MaxHealth;
            enemy.modifiers.Clear();
            bystander.Position = new Vector2(1500f, 300f);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(7, enemy.Id, enemy.Position)));
            for (int i = 0; i < TestTime.Ticks(0.20f); i++) sim.Step();
            enemy.Position = new Vector2(1500f, 0f);
            float fledHp = enemy.Health;
            int fallbackConeCues = 0;
            lastEvId = sim.Events.Count > 0 ? sim.Events[sim.Events.Count - 1].Id : 0;
            for (int i = 0; i < TestTime.Ticks(1.7f) && t.Active; i++)
            {
                sim.Step();
                foreach (var ev in sim.Events)
                {
                    if (ev.Id <= lastEvId) continue;
                    lastEvId = ev.Id;
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == li.Id && ev.AbilityIndex == 7
                        && ev.SecondaryId >= LiShuwenT.CueBurstTickBase && ev.SecondaryId <= LiShuwenT.CueBurstFinal)
                        fallbackConeCues++;
                }
            }
            Assert.AreEqual(-1, t.LockedTargetId);
            Assert.AreEqual(4, fallbackConeCues, "Missed first jab must fall back to normal cone burst");
            Assert.AreEqual(fledHp, enemy.Health, 1e-2f, "Enemy who dodged before first jab must not be hit");

            // 3. Distant enemy inside the 400u cone (280u > DestructionJabRange 150u) must NOT trigger locked remote pokes
            //    and must NOT be stunned by the point-blank first jab; burst shockwave still hits at range.
            t.CooldownRemaining = 0f;
            li.Position = Vector2.Zero;
            enemy.Position = new Vector2(280f, 0f);
            enemy.Knockback = null;
            enemy.Health = enemy.MaxHealth;
            enemy.modifiers.Clear();
            Assert.IsTrue(sim.Apply(li, Order.Cast(7, new Vector2(400f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.60f) && !t.JabEmitted; i++) sim.Step();
            Assert.IsTrue(t.JabEmitted);
            Assert.AreEqual(-1, t.LockedTargetId, "Distant enemy (> 150u) in cone must NOT lock Destruction T");
            Assert.IsFalse(enemy.IsStunned, "Point-blank first jab must NOT stun distant enemies (> 150u)");

            float distHpBefore = enemy.Health;
            int distConeCues = 0, distLockedCues = 0, distLockedVictimCues = 0;
            lastEvId = sim.Events.Count > 0 ? sim.Events[sim.Events.Count - 1].Id : 0;
            for (int i = 0; i < TestTime.Ticks(1.5f) && t.Active; i++)
            {
                sim.Step();
                foreach (var ev in sim.Events)
                {
                    if (ev.Id <= lastEvId) continue;
                    lastEvId = ev.Id;
                    if (ev.Kind != SimEventKind.AbilityCue || ev.UnitId != li.Id || ev.AbilityIndex != 7) continue;
                    if (ev.SecondaryId >= LiShuwenT.CueLockedVictimHitBase) distLockedVictimCues++;
                    else if (ev.SecondaryId >= LiShuwenT.CueLockedBurstTickBase && ev.SecondaryId <= LiShuwenT.CueLockedBurstFinal) distLockedCues++;
                    else if (ev.SecondaryId >= LiShuwenT.CueBurstTickBase && ev.SecondaryId <= LiShuwenT.CueBurstFinal) distConeCues++;
                }
            }
            Assert.AreEqual(4, distConeCues, "Distant Destruction T must fire normal 4-tick cone wave");
            Assert.AreEqual(0, distLockedCues, "Distant Destruction T must NOT emit locked burst cues");
            Assert.AreEqual(0, distLockedVictimCues, "Distant Destruction T must NOT emit locked victim pokes");
            Assert.Less(enemy.Health, distHpBefore, "Distant enemy staying in cone still takes normal cone wave damage");
        }

        [Test]
        public void R_ProjectileTalent_CastAndStrikesAre35PercentFaster_WhileUnitCastStaysBaseSpeed()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var enemy = sim.Spawn(1, new Vector2(140f, 0f), 20000f, 300f, Loadouts.Proto);
            var r = LiShuwenR.Of(li);
            Assert.IsNotNull(r);

            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 1));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.PhantomAssault));
            Assert.AreEqual(35f, r.GlassesSpeedBonusPercent, 1e-3f);
            Assert.AreEqual(1.35f, r.GlassesSpeedMultiplier, 1e-4f);

            // 1. Unit-targeted R keeps normal cast time and normal strike cadence.
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, enemy.Id, enemy.Position)));
            Assert.AreSame(r, li.Casting);
            Assert.AreEqual(r.CastTime, li.CastRemaining, 1e-3f, "Unit-targeted R cast must stay at base speed");
            Assert.AreEqual(r.CastTime, r.CastTimeFor(li), 1e-3f);
            Assert.AreEqual(1f, r.CastAnimationRateScale(li), 1e-3f);
            for (int i = 0; i < TestTime.Ticks(1.0f) && !r.Active; i++) sim.Step();
            Assert.IsTrue(r.Active);
            Assert.IsFalse(r.IsProjectileCombo);
            Assert.AreEqual(r.StrikeWindup, r.EffectiveStrikeWindup, 1e-4f);
            Assert.AreEqual(r.StrikeInterval, r.EffectiveStrikeInterval, 1e-4f);
            int baseStrikeTicks = 0;
            for (int i = 0; i < TestTime.Ticks(2.5f) && r.Active; i++)
            {
                sim.Step();
                baseStrikeTicks++;
            }
            Assert.AreEqual(6, r.HitSeq);

            // 2. Point-targeted projectile R casts 35% faster and executes all 6 strikes 35% faster.
            r.CooldownRemaining = 0f;
            li.Position = new Vector2(0f, 0f);
            enemy.Position = new Vector2(450f, 0f);
            enemy.Knockback = null;
            Assert.IsTrue(sim.Apply(li, Order.Cast(3, enemy.Position)));
            Assert.AreSame(r, li.Casting);
            Assert.AreEqual(r.CastTime / 1.35f, li.CastRemaining, 1e-3f, "Projectile R cast must be 35% faster");
            Assert.AreEqual(r.GlassesCastTime, r.CastTimeFor(li), 1e-3f);
            Assert.AreEqual(1.35f, r.CastAnimationRateScale(li), 1e-3f);

            int castTicks = 0;
            for (int i = 0; i < TestTime.Ticks(1.0f) && li.Casting == r; i++)
            {
                sim.Step();
                castTicks++;
            }
            Assert.Less(castTicks, TestTime.Ticks(r.CastTime) - 5, "Projectile R cast must finish noticeably earlier than 0.50s");

            // Step until glasses projectile hits enemy and triggers fast strike combo.
            for (int i = 0; i < TestTime.Ticks(1.0f) && !r.Active; i++) sim.Step();
            Assert.IsTrue(r.Active);
            Assert.IsTrue(r.IsProjectileCombo);
            Assert.AreEqual(r.StrikeWindup / 1.35f, r.EffectiveStrikeWindup, 1e-4f);
            Assert.AreEqual(r.StrikeInterval / 1.35f, r.EffectiveStrikeInterval, 1e-4f);

            // Snapshot round-trip preserves IsProjectileCombo.
            var mirror = new Simulation(isAuthority: false);
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                    sim.WriteState(w, includeHistory: false);
                ms.Position = 0;
                using (var br = new BinaryReader(ms))
                    mirror.ReadState(br);
            }
            Assert.IsTrue(LiShuwenR.Of(mirror.GetUnit(li.Id)).IsProjectileCombo);

            int projStrikeTicks = 0;
            int hitsBefore = r.HitSeq;
            for (int i = 0; i < TestTime.Ticks(2.5f) && r.Active; i++)
            {
                sim.Step();
                projStrikeTicks++;
            }
            Assert.AreEqual(hitsBefore + 6, r.HitSeq, "Projectile R must land all 6 fast strikes");
            Assert.AreEqual(1.35f, baseStrikeTicks / (float)projStrikeTicks, 0.08f,
                $"Projectile R strikes must run 35% faster (base={baseStrikeTicks} ticks, proj={projStrikeTicks} ticks)");
        }

        [Test]
        public void Kit_CooldownsDoubledExceptR_NoLvlOnWT_StatScaling_AndQ2Window1sOr15s()
        {
            var sim = new Simulation();
            var li = SpawnLiShuwen(sim, 0, 0f, 0f);
            var q = LiShuwenQ.Of(li);
            var q2 = LiShuwenQRecast.Of(li);
            var w = LiShuwenW.Of(li);
            var e = LiShuwenE.Of(li);
            var r = LiShuwenR.Of(li);
            var f = LiShuwenF.Of(li);
            var sf = LiShuwenShadowF.Of(li);
            var t = LiShuwenT.Of(li);
            var g = LiShuwenCombo.Of(li);

            // 1. Cooldowns (Q = 12.8s, W = 8s, E = 11.5s, F = 30s, ShadowF = 20s, R = 25.5s, T = 26.3s).
            Assert.AreEqual(12.8f, q.Cooldown, 1e-3f);
            Assert.AreEqual(8f, w.Cooldown, 1e-3f);
            Assert.AreEqual(11.5f, e.Cooldown, 1e-3f);
            Assert.AreEqual(25.5f, r.Cooldown, 1e-3f);
            Assert.AreEqual(30f, f.Cooldown, 1e-3f);
            Assert.AreEqual(20f, sf.Cooldown, 1e-3f);
            Assert.AreEqual(26.3f, t.Cooldown, 1e-3f);
            Assert.AreEqual(240f, g.Cooldown, 1e-3f);

            // 1b. Stat scaling multipliers (unified KV scalings across Base, Harmony, and Destruction).
            Assert.AreEqual(1.1f, q.MinDamageMultiplier, 1e-4f);
            Assert.AreEqual(3.02f, q.MaxDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.1f, q.WallDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.0f, q2.DamageMultiplier, 1e-4f);
            Assert.AreEqual(1.54f, w.DamageMultiplier, 1e-4f);
            Assert.AreEqual(1.1f, w.WallDamageMultiplier, 1e-4f);
            Assert.AreEqual(0.465f, w.FlurryStrikeDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.21f, w.FlurryFinisherDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.21f, e.DamageMultiplier, 1e-4f);
            Assert.AreEqual(1.1f, e.WallDamageMultiplier, 1e-4f);
            Assert.AreEqual(0.635f, r.StrikeDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.375f, f.StrikeDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.92f, f.BurstDamageMultiplier, 1e-4f);
            Assert.AreEqual(2.2f, f.TornadoDamageMultiplier, 1e-4f);
            Assert.AreEqual(1.1f, sf.DamageMultiplier, 1e-4f);
            Assert.AreEqual(2.155f, t.DamageMultiplier, 1e-4f);
            Assert.AreEqual(7.15f, g.FinisherDamageMultiplier, 1e-4f);

            // 2. Q2, W, R strikes, and T have no CombatLevel (0 even with Ilyasviel Blessing or Red #1 LethalShadow),
            //    while R's PhantomAssault glasses projectile is LVL 1.
            Assert.AreEqual(0, q2.BaseCombatLevel);
            Assert.AreEqual(0, q2.EffectiveCombatLevel(li));
            Assert.AreEqual(0, w.BaseCombatLevel);
            Assert.AreEqual(0, w.EffectiveCombatLevel(li));
            Assert.AreEqual(0, r.BaseCombatLevel);
            Assert.AreEqual(0, r.EffectiveCombatLevel(li));
            Assert.AreEqual(1, r.GlassesCombatLevel);
            Assert.AreEqual(1, r.EffectiveGlassesCombatLevel(li));
            Assert.AreEqual(0, t.BaseCombatLevel);
            Assert.AreEqual(0, t.EffectiveCombatLevel(li));
            sim.ApplyModifier<IlyasvielBlessingModifier>(li, li, 10f);
            Assert.AreEqual(0, w.EffectiveCombatLevel(li), "No-LVL W must stay 0 under Ilyasviel Blessing");
            Assert.AreEqual(0, r.EffectiveCombatLevel(li), "No-LVL R strikes must stay 0 under Ilyasviel Blessing");
            Assert.AreEqual(0, t.EffectiveCombatLevel(li), "No-LVL T must stay 0 under Ilyasviel Blessing");

            // 3. Q2 window is 1.0s base and 1.5s with GhostLunge.
            Assert.AreEqual(1.0f, q.EffectiveRecastWindow(li), 1e-4f);
            var enemy = sim.Spawn(1, new Vector2(280f, 0f), 20000f, 300f, Loadouts.Proto);
            enemy.BaseMagicResistance = 0f;
            enemy.MagicResistance = 0f;
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(700f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.15f); i++) sim.Step();
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(700f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.5f) && li.Dash != null; i++) sim.Step();
            Assert.IsTrue(q.RecastOpen);
            Assert.LessOrEqual(q.RecastRemaining, 1.01f);
            for (int i = 0; i < TestTime.Ticks(1.05f); i++) sim.Step();
            Assert.IsFalse(q.RecastOpen, "Base Q2 mark must expire after 1.0s");

            Assert.IsTrue(sim.AddTalentCurrency(li, TalentTier.Yellow, 2));
            Assert.IsTrue(sim.UnlockTalent(li, LiShuwenTalents.GhostLunge));
            Assert.AreEqual(1.5f, q.EffectiveRecastWindow(li), 1e-4f);
            q.CooldownRemaining = 0f;
            li.Position = Vector2.Zero;
            enemy.Position = new Vector2(280f, 0f);
            enemy.Knockback = null;
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(700f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.15f); i++) sim.Step();
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(700f, 0f))));
            for (int i = 0; i < TestTime.Ticks(0.5f) && li.Dash != null; i++) sim.Step();
            Assert.IsTrue(q.RecastOpen);
            for (int i = 0; i < TestTime.Ticks(1.15f); i++) sim.Step();
            Assert.IsTrue(q.RecastOpen, "GhostLunge Q2 mark must still be open at 1.15s");
            for (int i = 0; i < TestTime.Ticks(0.45f); i++) sim.Step();
            Assert.IsFalse(q.RecastOpen, "GhostLunge Q2 mark must expire after 1.5s");

            // 4. Stat scaling check with distinct STR (120) vs AGI (40):
            //    Q/Q2/E/base W/W-finisher = STR, W-clone-pokes/R = AGI, T = AGI + STR.
            var statSim = new Simulation();
            var hero = SpawnLiShuwen(statSim, 0, 0f, 0f);
            hero.BaseStrength = 120f;
            hero.BaseAgility = 40f;
            var dummy = statSim.Spawn(1, new Vector2(130f, 0f), 50000f, 300f, Loadouts.Proto);
            dummy.BaseMagicResistance = 0f;
            dummy.MagicResistance = 0f;
            var hT = LiShuwenT.Of(hero);
            var hW = LiShuwenW.Of(hero);

            // T scales with AGI + STR (40 + 120 = 160 * 2.155 = 344.8 before Destruction & MR-shred bonus ticks).
            float hpBeforeT = dummy.Health;
            Assert.IsTrue(statSim.Apply(hero, Order.Cast(7, dummy.Position)));
            for (int i = 0; i < TestTime.Ticks(1.8f) && hT.Active; i++) statSim.Step();
            float tDmg = hpBeforeT - dummy.Health;
            Assert.Greater(tDmg, 340f, "T must scale with BOTH Agility and Strength (160 * 2.155 = 344.8+)");
            Assert.Less(tDmg, 385f, "T damage must reflect 2.155x multiplier");

            // W with FlurryOfStrikes: 3 clone strikes scale with AGI (40), finisher scales with STR (120).
            Assert.IsTrue(statSim.AddTalentCurrency(hero, TalentTier.Yellow, 1));
            Assert.IsTrue(statSim.UnlockTalent(hero, LiShuwenTalents.FlurryOfStrikes));
            hero.Position = Vector2.Zero;
            dummy.Position = new Vector2(130f, 0f);
            dummy.Knockback = null;
            dummy.modifiers.Clear();
            float strBeforeW = hero.Strength;
            float agiBeforeW = hero.Agility;
            float[] hitDeltas = new float[4];
            int hitIdx = 0;
            float prevHp = dummy.Health;
            Assert.IsTrue(statSim.Apply(hero, Order.CastOn(1, dummy.Id, dummy.Position)));
            for (int i = 0; i < TestTime.Ticks(1.5f) && hW.Active; i++)
            {
                statSim.Step();
                if (dummy.Health < prevHp - 1e-3f && hitIdx < 4)
                {
                    hitDeltas[hitIdx++] = prevHp - dummy.Health;
                    prevHp = dummy.Health;
                }
            }
            Assert.AreEqual(4, hitIdx);
            Assert.AreEqual(agiBeforeW * hW.FlurryStrikeDamageMultiplier, hitDeltas[0], 1.5f, "W clone poke 1 must scale with Agility");
            Assert.Greater(hitDeltas[3], strBeforeW * hW.FlurryFinisherDamageMultiplier - 1f, "W clone finisher must scale with Strength");
        }

        [Test]
        public void Balance_AllPathsUseUnifiedScaling_DestructionGives01StatsPerPoint_AndQuarterPercentMrShred()
        {
            // 1. Verify MR shred constants (0.25% base / 0.50% Red #2 Harmony), T scaling (2.155x),
            //    0.1 Destruction stats per point (max +10), and unified 1.0x skill scaling across all paths.
            var baseWSim = new Simulation();
            var baseWLi = SpawnLiShuwen(baseWSim, 0, 0f, 0f);
            var baseWEnemy = baseWSim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            baseWEnemy.BaseMagicResistance = 0.25f;

            var harmWSim = new Simulation();
            var harmWLi = SpawnLiShuwen(harmWSim, 0, 0f, 0f);
            Assert.IsTrue(harmWSim.AddTalentCurrency(harmWLi, TalentTier.Red, 1));
            Assert.IsTrue(harmWSim.UnlockTalent(harmWLi, LiShuwenTalents.GrandmasterFlow));
            var harmWEnemy = harmWSim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            harmWEnemy.BaseMagicResistance = 0.25f;

            var destWSim = new Simulation();
            var destWLi = SpawnLiShuwen(destWSim, 0, 0f, 0f);
            Assert.IsTrue(destWSim.AddTalentCurrency(destWLi, TalentTier.Red, 1));
            Assert.IsTrue(destWSim.UnlockTalent(destWLi, LiShuwenTalents.LethalShadow));
            var destWEnemy = destWSim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            destWEnemy.BaseMagicResistance = 0.25f;
            Simulation.Face(destWEnemy, -Vector2.UnitX, instant: true);

            var baseD = LiShuwenD.Of(baseWLi);
            var harmD = LiShuwenD.Of(harmWLi);
            var destD = LiShuwenD.Of(destWLi);
            Assert.AreEqual(0.0025f, baseD.ShredMagicResistPerTick, 1e-6f);
            Assert.AreEqual(0.005f, baseD.Red2ShredMagicResistPerTick, 1e-6f);
            Assert.AreEqual(0.0025f, baseD.EffectiveShredMagicResistPerTick(baseWLi), 1e-6f);
            Assert.AreEqual(0.005f, harmD.EffectiveShredMagicResistPerTick(harmWLi), 1e-6f);
            Assert.AreEqual(0f, destD.EffectiveShredMagicResistPerTick(destWLi), 1e-6f);
            Assert.AreEqual(0.15f, destD.DestructionStatsPerPoint, 1e-5f);
            Assert.AreEqual(2.155f, LiShuwenT.Of(baseWLi).DamageMultiplier, 1e-4f);

            // EstimateSkillDamage: Base & Harmony use 1.0x magical; Destruction uses 1.0x Pure (and 2x from behind).
            float estBase = LiShuwenTalents.EstimateSkillDamage(baseWSim, baseWLi, baseWEnemy, 100f);
            float estHarm = LiShuwenTalents.EstimateSkillDamage(harmWSim, harmWLi, harmWEnemy, 100f);
            float estDestFront = LiShuwenTalents.EstimateSkillDamage(destWSim, destWLi, destWEnemy, 100f);
            Assert.AreEqual(75f, estBase, 1e-3f);
            Assert.AreEqual(estBase, estHarm, 1e-3f, "Base and Harmony must share 1.0x KV skill damage scaling");
            Assert.AreEqual(100f, estDestFront, 1e-3f, "Destruction frontal estimate must be 1.0x Pure (ignoring 25% MR)");
            Simulation.Face(destWEnemy, Vector2.UnitX, instant: true);
            float estDestBack = LiShuwenTalents.EstimateSkillDamage(destWSim, destWLi, destWEnemy, 100f);
            Assert.AreEqual(200f, estDestBack, 1e-3f, "Destruction backstab estimate must be 2.0x Pure");
            Simulation.Face(destWEnemy, -Vector2.UnitX, instant: true);

            // 2. Base W vs Harmony W (3 split ticks, 1.0x raw, -0.5% MR/tick) vs Destruction W (1.0x Pure frontal).
            var baseW = LiShuwenW.Of(baseWLi);
            var harmW = LiShuwenW.Of(harmWLi);
            float baseWHp = baseWEnemy.Health;
            float harmWHp = harmWEnemy.Health;
            float destWHp = destWEnemy.Health;
            Assert.IsTrue(baseWSim.Apply(baseWLi, Order.CastOn(1, baseWEnemy.Id, baseWEnemy.Position)));
            Assert.IsTrue(harmWSim.Apply(harmWLi, Order.CastOn(1, harmWEnemy.Id, harmWEnemy.Position)));
            Assert.IsTrue(destWSim.Apply(destWLi, Order.CastOn(1, destWEnemy.Id, destWEnemy.Position)));
            for (int i = 0; i < TestTime.Ticks(baseW.CastTime + 0.05f); i++)
            {
                baseWSim.Step();
                harmWSim.Step();
                destWSim.Step();
            }

            float baseWDealt = baseWHp - baseWEnemy.Health;
            float harmWDealt = harmWHp - harmWEnemy.Health;
            float destWDealt = destWHp - destWEnemy.Health;
            float expectedBaseW = baseWLi.BaseStrength * baseW.DamageMultiplier * (1f - 0.25f);
            float tickHarmW = harmWLi.BaseStrength * harmW.DamageMultiplier / 3f;
            float expectedHarmW = tickHarmW * (1f - 0.25f) + tickHarmW * (1f - 0.245f) + tickHarmW * (1f - 0.240f);
            float expectedDestW = destWLi.BaseStrength * baseW.DamageMultiplier;
            Assert.AreEqual(expectedBaseW, baseWDealt, 0.25f);
            Assert.AreEqual(expectedHarmW, harmWDealt, 0.25f, "Harmony W must deal 1.0x default KV damage across 3 shredded ticks");
            Assert.AreEqual(expectedDestW, destWDealt, 0.25f, "Destruction frontal W must deal 1.0x Pure damage");
            Assert.AreEqual(0.25f - 0.0025f, baseWEnemy.MagicResistance, 1e-5f, "Base W must shred 0.25% MR");
            Assert.AreEqual(0.25f - 3f * 0.005f, harmWEnemy.MagicResistance, 1e-5f, "Harmony 3-tick W must shred 3 x 0.50% = 1.50% MR");
            Assert.AreEqual(0.25f, destWEnemy.MagicResistance, 1e-5f, "Destruction W must not shred MR");

            // 3. Base T vs Harmony T (1.0x of 2.155x, -0.50% MR/tick) vs Destruction T (1.0x of 2.155x Pure with 0.15 all-stats/Destruction).
            var baseTSim = new Simulation();
            var baseTLi = SpawnLiShuwen(baseTSim, 0, 0f, 0f);
            var baseTEnemy = baseTSim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            baseTEnemy.BaseMagicResistance = 0.25f;
            var baseT = LiShuwenT.Of(baseTLi);

            var harmTSim = new Simulation();
            var harmTLi = SpawnLiShuwen(harmTSim, 0, 0f, 0f);
            Assert.IsTrue(harmTSim.AddTalentCurrency(harmTLi, TalentTier.Red, 1));
            Assert.IsTrue(harmTSim.UnlockTalent(harmTLi, LiShuwenTalents.GrandmasterFlow));
            var harmTEnemy = harmTSim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            harmTEnemy.BaseMagicResistance = 0.25f;
            var harmT = LiShuwenT.Of(harmTLi);

            var destTSim = new Simulation();
            var destTLi = SpawnLiShuwen(destTSim, 0, 0f, 0f);
            Assert.IsTrue(destTSim.AddTalentCurrency(destTLi, TalentTier.Red, 1));
            Assert.IsTrue(destTSim.UnlockTalent(destTLi, LiShuwenTalents.LethalShadow));
            var destTEnemy = destTSim.Spawn(1, new Vector2(120f, 0f), 10000f, 300f, Loadouts.Proto);
            destTEnemy.BaseMagicResistance = 0.25f;
            Simulation.Face(destTEnemy, -Vector2.UnitX, instant: true);
            var destT = LiShuwenT.Of(destTLi);

            float baseTHp = baseTEnemy.Health;
            float harmTHp = harmTEnemy.Health;
            float destTHp = destTEnemy.Health;
            Assert.IsTrue(baseTSim.Apply(baseTLi, Order.Cast(7, baseTEnemy.Position)));
            Assert.IsTrue(harmTSim.Apply(harmTLi, Order.Cast(7, harmTEnemy.Position)));
            Assert.IsTrue(destTSim.Apply(destTLi, Order.CastOn(7, destTEnemy.Id, destTEnemy.Position)));
            for (int i = 0; i < TestTime.Ticks(2.5f) && (baseT.Active || harmT.Active || destT.Active); i++)
            {
                baseTSim.Step();
                harmTSim.Step();
                destTSim.Step();
            }
            Assert.IsFalse(baseT.Active);
            Assert.IsFalse(harmT.Active);
            Assert.IsFalse(destT.Active);

            float harmTDealt = harmTHp - harmTEnemy.Health;
            float destTDealt = destTHp - destTEnemy.Health;
            float statSum = harmTLi.BaseStrength + harmTLi.BaseAgility;
            float harmTRawTotal = statSum * 2.155f;
            float expectedHarmT =
                harmTRawTotal * 0.15f * (1f - 0.25f)
                + harmTRawTotal * 0.20f * (1f - 0.245f)
                + harmTRawTotal * 0.25f * (1f - 0.240f)
                + harmTRawTotal * 0.40f * (1f - 0.235f);
            Assert.AreEqual(expectedHarmT, harmTDealt, 0.5f, "Harmony T must deal 1.0x of 2.155x across 4 ticks with 0.50% MR shred");
            Assert.AreEqual(0.25f - 4f * 0.0025f, baseTEnemy.MagicResistance, 1e-5f, "Base T 4 ticks must shred 4 x 0.25% = 1.00% MR");
            Assert.AreEqual(0.25f - 4f * 0.005f, harmTEnemy.MagicResistance, 1e-5f, "Harmony T 4 ticks must shred 4 x 0.50% = 2.00% MR");
            Assert.AreEqual(0.25f, destTEnemy.MagicResistance, 1e-5f, "Destruction T must not shred MR");

            float[] weights = { 0.15f, 0.20f, 0.25f, 0.40f };
            float simDest = 0f, expectedDestT = 0f, simRem = 0f;
            int simStacks = 0;
            var dInfo = LiShuwenD.Of(destTLi);
            for (int i = 0; i < weights.Length; i++)
            {
                float curStatSum = statSum + 2f * simDest * dInfo.DestructionStatsPerPoint;
                float hit = curStatSum * 2.155f * weights[i] * (1f + simStacks * dInfo.Red1ShredDamageAmpPerStack / 100f);
                expectedDestT += hit;
                simDest = System.Math.Min(dInfo.DestructionMax, simDest + (hit / 100f) * dInfo.DestructionGainPer100Damage);
                float totalPct = simRem + (hit / destTEnemy.MaxHealth) * 100f * dInfo.Red1ShredStacksPerMaxHpPercent;
                int gained = (int)System.MathF.Floor(totalPct + 1e-4f);
                simStacks = System.Math.Min(dInfo.Red1ShredMaxStacks, simStacks + gained);
                simRem = System.Math.Max(0f, totalPct - gained);
            }
            Assert.AreEqual(expectedDestT, destTDealt, 0.5f, "Destruction frontal T must deal 1.0x of 2.155x Pure damage with 0.15 all-stats/Destruction and +1%/stack amp");
            Assert.Greater(baseTHp - baseTEnemy.Health, 150f);
        }
    }
}

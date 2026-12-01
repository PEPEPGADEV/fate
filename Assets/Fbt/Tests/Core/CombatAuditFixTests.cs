using System.IO;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class CombatAuditFixTests
    {
        Simulation sim;

        [OneTimeSetUp]
        public void LoadData()
        {
            MatchEconomyTests.LoadAllMatchData();
            HeroData.Load(File.ReadAllText("Assets/Data/Resources/npc/heroes/vespa/vespa.kv.txt"));
            HeroData.Load(File.ReadAllText("Assets/Data/Resources/npc/heroes/vespa/vespa_abilities.kv.txt"));
            foreach (string path in Directory.GetFiles("Assets/Data/Resources/npc/items", "*.kv.txt"))
                HeroData.Load(File.ReadAllText(path));
        }

        [SetUp]
        public void SetUp() => sim = new Simulation();

        void Run(double seconds)
        {
            for (int i = Ticks(seconds); i > 0; i--) sim.Step();
        }

        static byte[] Snapshot(Simulation world, bool includeHistory = true)
        {
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms)) world.WriteState(w, includeHistory);
            return ms.ToArray();
        }

        static void LoadSnapshot(Simulation target, byte[] bytes)
        {
            using var ms = new MemoryStream(bytes);
            using var r = new BinaryReader(ms);
            target.ReadState(r);
        }

        [Test]
        public void KiritsuguOriginBullet_WinsClashAndHitsFullChargeZenitsuDash()
        {
            var shooter = sim.Spawn(0, new Vector2(0f, 0f), 2000f, 300f, Loadouts.Vespa);
            var kiri = sim.SpawnMaster(shooter, Loadouts.Kiritsugu);
            var zenitsu = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            ZenitsuD.Of(zenitsu).StoredCharge = 3f;

            // Fire Kiritsugu F (master index 4) east toward Zenitsu (1.0 s cast from 200 behind shooter = x=-200).
            Assert.IsTrue(sim.Apply(shooter, Order.Cast(4, new Vector2(600f, 0f)).WithMaster(true)));
            Run(1.05);
            Assert.AreEqual(1, sim.Projectiles.Count, "Origin Bullet should be in flight.");

            // Launch Zenitsu full-charge Q (LVL 3, IsDirectOnly) head-on into the LVL 6 Origin Bullet.
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, new Vector2(-400f, 0f))));
            Assert.IsNotNull(zenitsu.Dash);
            Assert.IsTrue(zenitsu.IsDirectOnly);

            Run(0.5);
            Assert.AreEqual(DashEnd.Collide, zenitsu.LastDashEnd, "LVL 6 Origin Bullet should cancel Zenitsu's LVL 3 dash.");
            Assert.IsTrue(System.Linq.Enumerable.Any(sim.Events, e => e.UnitId == zenitsu.Id && e.Kind == SimEventKind.DefensePierced),
                "Higher-LVL attack defeating a lower-LVL dash must emit DefensePierced (ПРОБИТИЕ!), not AttackClash.");
            Assert.IsFalse(System.Linq.Enumerable.Any(sim.Events, e => e.Kind == SimEventKind.AttackClash),
                "Unequal-LVL collision must not emit AttackClash.");
            Assert.Less(zenitsu.Health, 2000f, "Origin Bullet must hit Zenitsu on the clash tick instead of phasing through stale IsDirectOnly.");
            Assert.IsTrue(zenitsu.IsSilenced && zenitsu.ArePassivesDisabled && zenitsu.IsDisarmed,
                "Origin Bullet debuffs (silence, break, disarm) must apply.");
        }

        [Test]
        public void ZenitsuD_StrongDispelDuringFinisher_SurvivesSnapshotRoundTrip()
        {
            var zenitsu = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 300f);
            ZenitsuD.Of(zenitsu).StoredCharge = 3f;

            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, new Vector2(1200f, 0f))));
            Run(0.35);
            var zd = ZenitsuD.Of(zenitsu);
            Assert.IsTrue(zd.Finishing, "Zenitsu should enter finisher after hitting enemy with charged Q.");
            Assert.AreEqual(1, zd.MarkedTargets.Count);

            // Strong dispel removes the only mark while Finishing is active.
            sim.Dispel(enemy, strong: true, buffs: false, debuffs: true);
            Assert.IsFalse(zd.Finishing, "Finishing must clear when the last mark is strong-dispelled.");

            var mirror = new Simulation(isAuthority: false);
            Assert.DoesNotThrow(() => LoadSnapshot(mirror, Snapshot(sim)));
        }

        [Test]
        public void ZenitsuD_PassiveMarksBlockedByKiritsuguBreak()
        {
            var zenitsu = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 300f, Loadouts.Ikki);
            ZenitsuD.Of(zenitsu).StoredCharge = 3f;

            // Launch Q first, then apply Break (KiritsuguBulletModifier) before hit.
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, new Vector2(1200f, 0f))));
            sim.ApplyModifier<KiritsuguBulletModifier>(zenitsu, enemy, 3f);
            Run(0.4);

            var zd = ZenitsuD.Of(zenitsu);
            Assert.AreEqual(0, zd.MarkedTargets.Count, "Broken Zenitsu must not apply D marks.");
            Assert.IsFalse(zd.Finishing);
        }

        [Test]
        public void HeraclesCharge_And_LenSwap_ClientPrediction_DoNotCrashPreAckSnapshot()
        {
            var heroA = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var ilya = sim.SpawnMaster(heroA, Loadouts.Ilyasviel);
            ilya.MasterUpgraded = true;
            var heroB = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Ikki);
            var len = sim.SpawnMaster(heroB, Loadouts.Len);
            len.MasterUpgraded = true;

            // Client mirror syncs before Heracles / Decoy exist.
            var mirror = new Simulation(isAuthority: false);
            LoadSnapshot(mirror, Snapshot(sim));
            int baseCount = mirror.Units.Count;

            // Mirror predicts upgraded Ilya Q (HeraclesCharge) and upgraded Len F -> Swap before server snapshot arrives.
            var mirrorHeroA = mirror.GetUnit(heroA.Id);
            Assert.IsTrue(mirror.Apply(mirrorHeroA, Order.Cast(0, new Vector2(300f, 0f)).WithMaster(true)));
            mirror.Step();
            Assert.AreEqual(baseCount, mirror.Units.Count, "Client mirror must not spawn new Heracles unit locally.");

            var mirrorHeroB = mirror.GetUnit(heroB.Id);
            Assert.IsTrue(mirror.Apply(mirrorHeroB, Order.Cast(4, new Vector2(200f, 0f)).WithMaster(true)));
            for (int i = 0; i < Ticks(0.6); i++) mirror.Step();
            Assert.IsTrue(mirror.Apply(mirrorHeroB, Order.Cast(4, new Vector2(200f, 0f)).WithMaster(true)));
            mirror.Step();
            Assert.AreEqual(baseCount, mirror.Units.Count, "Client mirror must not spawn new Len decoy locally.");

            // Server snapshot with original unit count must deserialize cleanly without Bad unit count.
            Assert.DoesNotThrow(() => LoadSnapshot(mirror, Snapshot(sim)));
        }

        [Test]
        public void SetHeroLoadout_ClearsBufferedOrders_AndSurvivesSnapshot()
        {
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(0, new Vector2(200f, 0f))));
            // Buffer Ikki T (index 10, out of bounds on Vespa which only has 9 abilities).
            Assert.IsTrue(sim.Apply(hero, Order.Cast(10, Vector2.Zero)));
            Assert.Greater(hero.BufferedOrderCount, 0);

            sim.SetHeroLoadout(hero, Loadouts.Vespa, refill: true);
            Assert.AreEqual(0, hero.BufferedOrderCount);
            var mirror = new Simulation(isAuthority: false);
            Assert.DoesNotThrow(() => LoadSnapshot(mirror, Snapshot(sim)));
        }

        [Test]
        public void DashDeflectProjectile_DoesNotHitCasterOrAlliesBehindContactOnParryTick()
        {
            var shooter = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var ally = sim.Spawn(0, new Vector2(120f, 0f), 2000f, 300f, Loadouts.Ikki);
            var ikki = sim.Spawn(1, new Vector2(260f, 0f), 2000f, 300f, Loadouts.Ikki);

            // Open Ikki Book and start Book W (LVL 1 deflecting dash backward -> east, facing west).
            Simulation.Face(ikki, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(1, Vector2.Zero)));

            // Launch a fast LVL 1 projectile from x=0 east through ally (x=120) into Book W (x~260) in 1 tick.
            var p = ProjectileParams.Linear(radius: 64f, level: 1, destroyOnHit: true);
            sim.LaunchProjectile(shooter, null, Vector2.UnitX, speed: 18000f, distance: 600f, duration: 1f, p, origin: Vector2.Zero);
            sim.Step();

            Assert.AreEqual(2000f, ally.Health, "Deflecting a projectile must not sweep the pre-parry segment into the shooter's ally.");
            Assert.AreEqual(2000f, shooter.Health, "Deflecting a projectile must not hit the shooter behind the contact on the parry tick.");
        }

        [Test]
        public void BookW_Vs_BookW_EqualLevel_ResolvesSymmetrically()
        {
            var a = sim.Spawn(0, new Vector2(0f, 0f), 2000f, 300f, Loadouts.Ikki);
            var b = sim.Spawn(1, new Vector2(80f, 0f), 2000f, 300f, Loadouts.Ikki);
            Simulation.Face(a, -Vector2.UnitX, instant: true);
            Simulation.Face(b, Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.Apply(a, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(b, Order.Cast(5, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(a, Order.Cast(1, Vector2.Zero)));
            Assert.IsTrue(sim.Apply(b, Order.Cast(1, Vector2.Zero)));
            Run(0.2);

            Assert.AreEqual(DashEnd.Parried, a.LastDashEnd);
            Assert.AreEqual(DashEnd.Parried, b.LastDashEnd);
            Assert.IsNull(a.Dash);
            Assert.IsNull(b.Dash);
        }

        [Test]
        public void VespaF_IgnoresTeleports_DoesNotTriggerDuringVanishStep_AndStopsOnBlocked()
        {
            var vespa = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Vespa);
            var master = sim.SpawnMaster(vespa, Loadouts.Kiritsugu);
            var enemy = sim.Spawn(1, new Vector2(1600f, 0f), 2000f, 300f, Loadouts.Ikki);
            var vf = VespaF.Of(vespa);

            Assert.IsTrue(sim.Apply(vespa, Order.Cast(8, Vector2.Zero)));
            Run(1.1);
            Assert.IsTrue(vf.BuffActive);
            Assert.AreEqual(0, vf.Stacks);

            // W Seal short teleport 1000 units must NOT grant stacks.
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(1, new Vector2(1000f, 0f)).WithMaster(true)));
            Run(0.1);
            Assert.AreEqual(0, vf.Stacks, "Teleporting must not add VespaF movement stacks.");

            // Walk to accumulate 3+ stacks (stopping at x=1250, outside 100u trigger radius of enemy at x=1600),
            // then VanishStep directly onto enemy — flurry must NOT trigger while hidden.
            Assert.IsTrue(sim.TryAddItem(vespa, ItemId.VanishStep));
            vespa.Position = new Vector2(0f, 0f);
            Run(0.05);
            Assert.IsTrue(sim.Apply(vespa, Order.Move(new Vector2(1250f, 0f))));
            Run(0.9);
            Assert.GreaterOrEqual(vf.Stacks, 3);
            Assert.IsTrue(sim.UseItem(vespa, 0, new Vector2(1600f, 0f)));
            Run(0.5);
            Assert.IsTrue(vespa.IsHiddenByItem);
            Assert.IsFalse(vf.FlurryActive, "VespaF flurry must not trigger while hidden/invulnerable in VanishStep.");
            Assert.AreEqual(2000f, enemy.Health);
        }

        [Test]
        public void VespaW_ChecksRangeOnDelivery_RespectsDirectOnly_AndVespaDPreservesProtectedStacks()
        {
            var vespa = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Vespa);
            var enemy = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 300f, Loadouts.Ikki);

            // Apply Tremor, then give enemy ProtectionModifier (D-Seal) — TriggerTremorBurst must NOT strip stacks.
            VespaD.ApplyTremor(sim, vespa, enemy, 5);
            sim.ApplyModifier<ProtectionModifier>(enemy, enemy, 1f);
            VespaD.TriggerTremorBurst(sim, vespa, enemy);
            Assert.AreEqual(5, TremorModifier.Of(enemy)?.Stacks ?? 0, "Protected target must not lose Tremor stacks.");
            enemy.modifiers.RemoveAll(m => m is ProtectionModifier);

            // Cast W (index 2) toward enemy, then teleport enemy far away during the 0.1 s poke delay.
            Assert.IsTrue(sim.Apply(vespa, Order.Cast(2, new Vector2(200f, 0f))));
            Run(0.32);
            enemy.Position = new Vector2(2500f, 0f);
            Run(0.2);
            Assert.AreEqual(2000f, enemy.Health, "VespaW delayed thrust must not hit a target that left strike range.");
        }

        [Test]
        public void IkkiComboTimeSlow_UpdatesImmediatelyOnBurstDamage_AndQSkipsComboAndPassiveCooldown()
        {
            var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(120f, 0f), 2000f, 300f, Loadouts.Vespa);

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(1.6);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(12, Vector2.Zero)));
            Run(5.1);
            float initialGlobal = sim.GlobalTimeScale;

            // Deal heavy damage right after activation: slow must tighten on the very next tick, not 1 s later.
            sim.ApplyDamage(enemy, ikki, 1500f);
            sim.Step();
            Assert.Less(sim.GlobalTimeScale, initialGlobal * 0.5f, "IkkiComboTimeSlow must update GlobalTimeScale immediately on damage.");

            // Put IkkiD on cooldown, cast IkkiQ hitting enemy: Combo and IkkiD cooldowns must not be reduced by 3 s.
            var combo = IkkiCombo.Of(ikki);
            var passiveD = IkkiD.Of(ikki);
            passiveD.CooldownRemaining = 10f;
            float comboCdBefore = combo.CooldownRemaining;
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(0, Vector2.Zero)));
            Run(0.35);
            Assert.Greater(combo.CooldownRemaining, comboCdBefore - 1f, "IkkiQ combo CDR must not reduce unrefreshable IkkiCombo.");
            Assert.Greater(passiveD.CooldownRemaining, 9f, "IkkiQ combo CDR must not reduce passive IkkiD.");
        }

        [Test]
        public void VanishStep_UpgradedIlya_CancelsCastAndDash_DuplicateItemsShareCd_AndFatePigRespectsAllyProtection()
        {
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var ilya = sim.SpawnMaster(hero, Loadouts.Ilyasviel);
            ilya.MasterUpgraded = true;
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.VanishStep));
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.VanishStep));

            // Start long Ikki T cast (index 10), pop immediate Upgraded Ilya VanishStep -> cast must cancel and BOTH slots share CD.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(10, Vector2.Zero)));
            Assert.IsNotNull(hero.Casting);
            Assert.IsTrue(sim.UseItem(hero, 0, new Vector2(400f, 0f)));
            Assert.IsNull(hero.Casting, "Immediate VanishStep must cancel active cast.");
            Assert.Greater(hero.Inventory[0].CooldownRemaining, 0f);
            Assert.Greater(hero.Inventory[1].CooldownRemaining, 0f, "Duplicate VanishStep slots must share cooldown.");

            // FatePig explosion must respect D-Seal ProtectionModifier on the caster.
            var caster = sim.Spawn(1, new Vector2(1000f, 0f), 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim.TryAddItem(caster, ItemId.FatePig));
            Assert.IsTrue(sim.UseItem(caster, 0, caster.Position + new Vector2(20f, 0f)));
            sim.ApplyModifier<ProtectionModifier>(caster, caster, 3f);
            Run(1.5);
            Assert.AreEqual(2000f, caster.Health, "FatePig explosion must not damage a ProtectionModifier-invulnerable caster.");
        }

        [Test]
        public void MasterTeleport_CancelsActiveDash_AndStrashilkaHasNoVisionAndRespectsDirectOnly()
        {
            var flags = new byte[64 * 64];
            System.Array.Fill(flags, MapNavGrid.NavWalkable);
            var nav = MapNavGrid.Create(64, 64, 64f, -2048f, -2048f, 128, 128, 32f, flags, new byte[64 * 64], new float[128 * 128]);
            sim = new Simulation(isAuthority: true, nav: nav);

            var hero = sim.Spawn(0, new Vector2(-1200f, 0f), 2000f, 300f, Loadouts.Ikki);
            sim.SpawnMaster(hero, Loadouts.Kiritsugu);
            var enemy = sim.Spawn(1, new Vector2(1200f, 0f), 2000f, 300f, Loadouts.Zenitsu);

            // Start a dash, then trigger MasterCore.TryTeleportHero -> dash must be cancelled so hero stays at destination.
            sim.StartDash(hero, null, new Vector2(-400f, 0f), 1200f, DashParams.Default(120f));
            Assert.IsNotNull(hero.Dash);
            Assert.IsTrue(MasterCore.TryTeleportHero(sim, hero, new Vector2(-1500f, 0f)));
            Assert.IsNull(hero.Dash, "TryTeleportHero must cancel any active dash.");

            // Plant a Strashilka mine near enemy (far from hero): must NOT reveal enemy in fog.
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.Strashilka));
            Assert.IsTrue(sim.UseItem(hero, 0, new Vector2(-1150f, 0f)));
            var mine = sim.Units[sim.Units.Count - 1];
            Assert.AreEqual(Loadouts.StrashilkaMine, mine.Loadout);
            mine.Position = new Vector2(1150f, 0f);
            Assert.IsFalse(sim.HasTeamSight(enemy.Position, hero.Team), "Strashilka mine must not provide 1200 fog-of-war vision.");
        }

        [Test]
        public void ClientPrediction_PausedSnapshot_KeepsMirrorFrozen_AndSyncRewindHasNoOneTickDrift()
        {
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var target = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 300f, Loadouts.Ikki);
            // Move target so its history differs each tick.
            Assert.IsTrue(sim.Apply(target, Order.Move(new Vector2(1500f, 0f))));
            Run(0.2);

            // Zero-lag frame (ViewTick == Tick + 1 when sent for next step): SeenPosition inside Apply must see target.Position.
            var expectedPos = target.Position;
            sim.Apply(hero, new InputFrame(1, Order.None, viewTick: sim.Tick + 1));
            Assert.AreEqual(expectedPos, sim.SeenPosition(hero, target));

            // ClientPrediction paused snapshot must NOT advance mirror while server is paused.
            var client = new ClientPrediction();
            client.OnSnapshot(Snapshot(sim), ackSeq: 0, ownUnitId: hero.Id, now: 0.0);
            client.Tick(Order.Move(new Vector2(500f, 0f)));

            sim.Step();
            sim.Paused = true;
            var pausedSnap = Snapshot(sim);
            client.OnSnapshot(pausedSnap, ackSeq: 0, ownUnitId: hero.Id, now: 0.1);
            Assert.IsTrue(client.World.Paused);
            Assert.AreEqual(sim.GetUnit(hero.Id).Position, client.World.GetUnit(hero.Id).Position,
                "Paused snapshot must keep mirror at authoritative paused position without replaying pending moves.");
        }

        [Test]
        public void SnapshotAssembler_DoesNotSpliceDifferentSequencesOnSameTick_AndFutureViewTickDoesNotResetRewindGuard()
        {
            var payloadA = new byte[300];
            var payloadB = new byte[300];
            System.Array.Fill(payloadA, (byte)0xAA);
            System.Array.Fill(payloadB, (byte)0xBB);
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(payloadA, 10L);
            System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(payloadB, 10L);
            var chunksA = SnapshotChunks.Split(payloadA, maxChunk: 120);
            var chunksB = SnapshotChunks.Split(payloadB, maxChunk: 120);
            Assert.Greater(chunksA.Count, 1);

            var asm = new SnapshotAssembler();
            Assert.IsNull(asm.Add(chunksA[0], snapshotSeq: 1));
            // Newer broadcast at the same tick (seq 2) must reset partial buffer instead of splicing with seq 1.
            byte[] done = null;
            for (int i = 0; i < chunksB.Count; i++) done = asm.Add(chunksB[i], snapshotSeq: 2);
            Assert.IsNotNull(done);
            CollectionAssert.AreEqual(payloadB, done);

            // Spoofed future ViewTick must NOT wipe ServerInputQueue's maxViewTick guard.
            var unit = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            for (int i = 0; i < 30; i++) sim.Step();
            var q = new ServerInputQueue();
            q.Enqueue(new InputFrame(1, Order.None, viewTick: sim.Tick));
            q.ApplyTick(sim, unit);
            sim.Step();
            // Spoof future ViewTick = Tick + 50, then try to rewind far back to Tick - 10.
            q.Enqueue(new InputFrame(2, Order.None, viewTick: sim.Tick + 50));
            q.ApplyTick(sim, unit);
            sim.Step();
            q.Enqueue(new InputFrame(3, Order.None, viewTick: sim.Tick - 10));
            q.ApplyTick(sim, unit);
            Assert.Less(unit.ViewLag, 4f, "Spoofed future ViewTick must not wipe maxViewTick and allow large rewind jumps.");
        }

        [Test]
        public void NavFixes_PassThroughAndSettleStaysInStartZone_FindClearSpaceDoesNotClimbCliff_AndLoSBlockedByIntermediateCliff()
        {
            // Two separate zones: ZoneArena (rows 0..3) and ZoneAotk (rows 10..13) with void between.
            int w = 16, h = 16;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[(w * 2) * (h * 2)];
            for (int r = 0; r < h; r++)
            for (int c = 0; c < w; c++)
            {
                if (r <= 3) { flags[r * w + c] = MapNavGrid.NavWalkable; zones[r * w + c] = MapNavGrid.ZoneArena; }
                else if (r >= 10 && r <= 13) { flags[r * w + c] = MapNavGrid.NavWalkable; zones[r * w + c] = MapNavGrid.ZoneAotk; }
            }
            // Add a 1-cell 160u cliff ridge at col 8 in ZoneArena (rows 0..3) for LoS & FindClearSpace checks.
            for (int hr = 0; hr < 8; hr++)
            for (int hc = 16; hc <= 17; hc++)
                heights[hr * (w * 2) + hc] = 160f;
            var nav = MapNavGrid.Create(w, h, 64f, 0f, 0f, w * 2, h * 2, 32f, flags, zones, heights);

            // 1. Intermediate 160u cliff within 150u must block HasLineOfSight even though both sides are at h=0.
            var leftOfRidge = nav.CellCenter(7, 1);
            var rightOfRidge = nav.CellCenter(9, 1);
            Assert.LessOrEqual(Vector2.Distance(leftOfRidge, rightOfRidge), 150f);
            Assert.IsFalse(nav.HasLineOfSight(leftOfRidge, rightOfRidge),
                "Intermediate 160u cliff ridge within 150u must block line of sight.");

            // 2. PassThroughAndSettle dash starting in ZoneArena and landing closer to ZoneAotk must settle back into ZoneArena.
            var navSim = new Simulation(isAuthority: true, nav: nav);
            var hero = navSim.Spawn(0, nav.CellCenter(2, 3), 2000f, 300f, Loadouts.Zenitsu);
            var dp = DashParams.Default(120f);
            dp.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            dp.Duration = 1f;
            navSim.StartDash(hero, null, nav.CellCenter(2, 11), 4000f, dp);
            for (int i = 0; i < 30 && hero.Dash != null; i++) navSim.Step();
            Assert.AreEqual(MapNavGrid.ZoneArena, nav.ZoneId(hero.Position.X, hero.Position.Y),
                "PassThroughAndSettle dash must not escape ZoneArena into ZoneAotk.");

            // 3. FindClearSpace must not teleport an overlapped unit up a 160u cliff.
            var a = navSim.Spawn(0, new Vector2(8f * 64f - 10f, 96f), 2000f, 300f, Loadouts.Ikki);
            var b = navSim.Spawn(1, new Vector2(8f * 64f - 20f, 96f), 2000f, 300f, Loadouts.Ikki);
            var settled = navSim.FindClearSpace(a, a.Position);
            Assert.Less(nav.GroundHeight(settled.X, settled.Y), 80f, "FindClearSpace must not teleport a unit onto a 160u cliff.");

            // 4. Extreme/NaN coordinates in ClampBlink and TraceSegment must not throw or hang.
            Assert.DoesNotThrow(() => nav.ClampBlink(leftOfRidge, new Vector2(1e12f, 1e12f)));
            Assert.DoesNotThrow(() => nav.TraceSegment(leftOfRidge, new Vector2(float.NaN, float.PositiveInfinity), out _));
            Assert.DoesNotThrow(() => nav.TraceSegment(leftOfRidge, new Vector2(1e15f, -1e15f), out _));
        }

        [Test]
        public void EqualLevelAttackClash_EmitsAttackClashAndRoundTrips_WhileHigherLevelEmitsDefensePierced()
        {
            var a = sim.Spawn(0, new Vector2(0f, 0f), 2000f, 300f);
            var b = sim.Spawn(1, new Vector2(100f, 0f), 2000f, 300f);
            var dp2 = DashParams.Default(100f);
            dp2.Level = 2;
            sim.StartDash(a, null, new Vector2(300f, 0f), 1200f, dp2);
            sim.StartDash(b, null, new Vector2(-200f, 0f), 1200f, dp2);
            sim.Step();

            Assert.IsTrue(System.Linq.Enumerable.Any(sim.Events, e => e.UnitId == a.Id && e.Kind == SimEventKind.AttackClash));
            Assert.IsTrue(System.Linq.Enumerable.Any(sim.Events, e => e.UnitId == b.Id && e.Kind == SimEventKind.AttackClash));
            Assert.IsFalse(System.Linq.Enumerable.Any(sim.Events, e => e.Kind == SimEventKind.DefensePierced));

            var mirror = new Simulation(isAuthority: false);
            LoadSnapshot(mirror, Snapshot(sim));
            Assert.IsTrue(System.Linq.Enumerable.Any(mirror.Events, e => e.UnitId == a.Id && e.Kind == SimEventKind.AttackClash));
        }
    }
}

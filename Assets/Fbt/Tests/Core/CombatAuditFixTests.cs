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
        public void LoadData() => TestData.EnsureNpcLoaded();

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
            sim.AddTalentCurrency(zenitsu, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(zenitsu, ZenitsuTalents.LightningForm));
            ZenitsuD.Of(zenitsu).StoredCharge = 3f;

            // Fire Kiritsugu F (master index 4) east toward Zenitsu (1.0 s cast from 200 behind shooter = x=-200).
            Assert.IsTrue(sim.Apply(shooter, Order.Cast(4, new Vector2(600f, 0f)).WithMaster(true)));
            Run(1.05);
            Assert.AreEqual(1, sim.Projectiles.Count, "Origin Bullet should be in flight.");

            // Launch Zenitsu full-charge Q (LVL 2) head-on into the LVL 6 Origin Bullet.
            Assert.IsTrue(sim.Apply(zenitsu, Order.Cast(0, new Vector2(-400f, 0f))));
            Assert.IsNotNull(zenitsu.Dash);
            Assert.IsFalse(zenitsu.IsDirectOnly);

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
            var zd = ZenitsuD.Of(zenitsu);
            for (int i = 0; i < Ticks(1.0) && !zd.Finishing; i++) sim.Step();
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

            // Mirror predicts upgraded Ilya R (HeraclesCharge, index 8) and upgraded Len F -> Swap before server snapshot arrives.
            var mirrorHeroA = mirror.GetUnit(heroA.Id);
            Assert.IsTrue(mirror.Apply(mirrorHeroA, Order.Cast(8, new Vector2(300f, 0f)).WithMaster(true)));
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
            Run(1.55);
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

            // Deal heavy damage right after activation: slow must tighten on the very next tick, not 1 s later, and cap at 50% base.
            sim.ApplyDamage(enemy, ikki, 1500f);
            sim.Step();
            Assert.Less(sim.GlobalTimeScale, initialGlobal, "IkkiComboTimeSlow must update GlobalTimeScale immediately on damage.");
            Assert.AreEqual(0.5f, sim.GlobalTimeScale, 0.01f, "Base IkkiComboTimeSlow caps at 50% slow (0.5 time scale).");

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
        public void VanishStep_UpgradedIlya_IsNotImmediate_DuplicateItemsShareCd_AndFatePigRespectsAllyProtection()
        {
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var ilya = sim.SpawnMaster(hero, Loadouts.Ilyasviel);
            ilya.MasterUpgraded = true;
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.VanishStep));
            Assert.IsTrue(sim.TryAddItem(hero, ItemId.VanishStep));

            // Upgraded Ilyasviel no longer makes VanishStep immediate: cannot cancel active cast, still uses 1.0s fade delay, and shares CD across duplicate slots.
            Assert.IsTrue(sim.Apply(hero, Order.Cast(10, Vector2.Zero)));
            Assert.IsNotNull(hero.Casting);
            Assert.IsFalse(sim.UseItem(hero, 0, new Vector2(400f, 0f)), "Non-immediate VanishStep must not cast mid-cast even with Upgraded Ilyasviel.");
            sim.CancelCast(hero, startCooldown: false);
            Assert.IsTrue(sim.UseItem(hero, 0, new Vector2(400f, 0f)));
            Assert.IsFalse(hero.IsHiddenByItem, "VanishStep uses 1.0s fade delay even with Upgraded Ilyasviel.");
            Assert.Greater(hero.Inventory[0].CooldownRemaining, 0f);
            Assert.Greater(hero.Inventory[1].CooldownRemaining, 0f, "Duplicate VanishStep slots must share cooldown.");
            Run(0.5);
            Assert.IsFalse(hero.IsHiddenByItem, "VanishStep must still be fading at 0.5s.");
            Run(0.55);
            Assert.IsTrue(hero.IsHiddenByItem);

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

        [Test]
        public void ZenitsuCombo_RoundResetClearsStaleLightning_SoShiftedCaptureZoneSnapshotRoundTrips()
        {
            var grid = new Vector2[RoundState.ZoneSlotCount];
            for (int c = 0; c < RoundState.ZoneColumnCount; c++)
                for (int r = 0; r < RoundState.ZoneRowCount; r++)
                    grid[RoundState.ZoneSlotIndex(c, r)] = new Vector2((c - 2) * 2000f, (r - 1) * 1600f);
            sim.StartMatch(new Vector2(-4000f, 0f), new Vector2(4000f, 0f), captureZoneCenter: null,
                startRoundImmediately: true, buyTime: 0f, captureZoneGrid: grid, zoneActivationDelay: 0f, zoneRngSeed: 7u);

            var zen = sim.Spawn(0, sim.Rounds.ZoneCenter, 2000f, 300f, Loadouts.Zenitsu);
            var foe = sim.Spawn(1, sim.Rounds.ZoneCenter + new Vector2(800f, 0f), 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim.TryAddItem(zen, ItemId.ZenitsuRelic));

            Assert.IsTrue(sim.Apply(zen, Order.Cast(9, foe.Position)));
            Run(6.0); // Enter flight and trigger at least one lightning strike inside Round 1's zone.
            var combo = ZenitsuCombo.Of(zen);
            Assert.Greater(combo.LightningPositions.Count, 0, "Expected combo flight lightning strike in Round 1.");

            // Score gap shifts Round 2's capture zone far away (>1200u) from Round 1's zone.
            for (int i = 0; i < 4; i++) sim.EndRound(winner: 0);
            sim.Step(); // Starts next round on shifted zone column.

            Assert.AreEqual(0, combo.LightningPositions.Count, "OnRoundReset must clear previous round lightning points.");
            var mirror = new Simulation(isAuthority: false);
            Assert.DoesNotThrow(() => LoadSnapshot(mirror, Snapshot(sim)));
        }

        [Test]
        public void LeiHengBurnModifier_TickAccumNeverUnderflowsBelowZeroInSnapshots()
        {
            var lei = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.LeiHeng);
            var target = sim.Spawn(1, new Vector2(200f, 0f), 4000f, 300f, Loadouts.Vespa);
            var burn = sim.ApplyModifier<BurnModifier>(target, lei, 8f);
            Assert.IsNotNull(burn);
            burn.Stacks = 5;
            burn.MaxStacks = 10;
            burn.DpsPerStack = 10f;
            burn.TotalDuration = 8f;
            burn.TickAccum = BurnModifier.TickInterval - 1e-5f;

            var mirror = new Simulation(isAuthority: false);
            for (int i = 0; i < Ticks(3.0); i++)
            {
                sim.Step();
                Assert.GreaterOrEqual(burn.TickAccum, 0f);
                Assert.DoesNotThrow(() => LoadSnapshot(mirror, Snapshot(sim)));
            }
        }

        [Test]
        public void ZenitsuR_AndZenitsuF_SnapshotStateRemainsValidWithFullStoredCharge()
        {
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);
            var foe = sim.Spawn(1, new Vector2(260f, 0f), 4000f, 300f, Loadouts.Ikki);
            sim.AddTalentCurrency(zen, TalentTier.Yellow, 1);
            Assert.IsTrue(sim.UnlockTalent(zen, ZenitsuTalents.RicochetFlash));

            ZenitsuD.Of(zen).StoredCharge = 10f;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(4, foe.Position))); // ZenitsuF with full stored charge
            var mirror = new Simulation(isAuthority: false);
            Assert.DoesNotThrow(() => LoadSnapshot(mirror, Snapshot(sim)));
            sim.Apply(zen, Order.Stop());

            ZenitsuD.Of(zen).StoredCharge = 3f;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(7, foe.Position))); // ZenitsuR full charge
            for (int i = 0; i < Ticks(2.0); i++)
            {
                sim.Step();
                Assert.DoesNotThrow(() => LoadSnapshot(mirror, Snapshot(sim)));
            }
            var r = ZenitsuR.Of(zen);
            Assert.IsFalse(r.Sequencing && zen.Dash == null, "ZenitsuR must not stay in dash stage without an active dash.");
        }

        [Test]
        public void HeraclesCharge_GrabDragOverDashPassableProp_SettlesVictimOntoWalkableCell()
        {
            const int w = 24, h = 10;
            const float cell = 64f;
            var flags = new byte[w * h];
            var zones = new byte[w * h];
            var heights = new float[w * 2 * h * 2];
            for (int i = 0; i < w * h; i++) { flags[i] = MapNavGrid.NavWalkable; zones[i] = MapNavGrid.ZoneArena; }
            // Band of NavDashPassable-only cells (trees/small props) across the grab-drag finish region.
            for (int c = 11; c <= 19; c++)
                for (int r = 2; r <= 7; r++)
                    flags[r * w + c] = MapNavGrid.NavDashPassable;
            sim.Nav = MapNavGrid.Create(w, h, cell, 0f, 0f, w * 2, h * 2, cell * 0.5f, flags, zones, heights);

            var hero = sim.Spawn(0, new Vector2(200f, 320f), 2000f, 300f, Loadouts.Ikki);
            var ilya = sim.SpawnMaster(hero, Loadouts.Ilyasviel);
            ilya.MasterUpgraded = true;
            ilya.Position = hero.Position;
            var victim = sim.Spawn(1, new Vector2(560f, 320f), 4000f, 300f, Loadouts.Ikki);
            IkkiD.Of(victim).Radius = 0f;

            var hCharge = HeraclesCharge.Of(ilya);
            Assert.IsTrue(sim.Apply(hero, Order.Cast(8, victim.Position).WithMaster()));
            Run(hCharge.HoldTime + HeraclesCharge.RoarTime + 0.05);
            for (int i = 0; i < Ticks(2.5) && hCharge.Stage != HeraclesStage.None; i++) sim.Step();

            Assert.IsTrue(sim.Nav.IsWalkablePoint(victim.Position.X, victim.Position.Y),
                $"Victim left on non-walkable cell after Heracles GrabDrag at {victim.Position}.");
            // Confirm victim can actually walk afterward once stun ends.
            Run(1.5);
            var beforeWalk = victim.Position;
            Assert.IsTrue(sim.Apply(victim, Order.Move(new Vector2(200f, 320f))));
            Run(0.3);
            Assert.Greater(Vector2.Distance(beforeWalk, victim.Position), 20f, "Victim must be able to walk after Heracles grab.");
        }

        [Test]
        public void IkkiCombo_WhileTemporarilyFrozen_DoesNotPinFreezeTimeScale()
        {
            var ikki = sim.Spawn(0, Vector2.Zero, 3000f, 300f, Loadouts.Ikki);
            var foe = sim.Spawn(1, new Vector2(500f, 0f), 3000f, 300f, Loadouts.LiShuwen);
            Assert.IsTrue(sim.TryAddItem(ikki, ItemId.IkkiRelic));

            Assert.IsTrue(sim.Apply(ikki, Order.Cast(4, Vector2.Zero)));
            Run(IkkiF.StanceTime + 0.05);
            Assert.IsTrue(sim.Apply(ikki, Order.Cast(12, foe.Position)));
            // Simulate temporary external BaseTimeScale freeze (e.g. LiShuwenF) right before combo finishes casting.
            ikki.BaseTimeScale = 0.0001f;
            sim.SyncTimeScales();
            sim.CompleteCast(ikki);

            var slow = IkkiComboTimeSlowModifier.Of(ikki);
            Assert.IsNotNull(slow);
            Assert.AreEqual(1f, slow.PinnedScale, 1e-4f, "Ikki G must never pin a temporary <1f BaseTimeScale freeze.");
        }

        [Test]
        public void ShiroProjection_BlackMarketGuard_GrantsModifierInsteadOfBrickingSlot()
        {
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            Assert.IsTrue(sim.CanReceiveItem(hero, ItemId.BlackMarketGuard, projected: true));
            Assert.IsTrue(sim.GrantProjectedItem(hero, ItemId.BlackMarketGuard));
            Assert.IsTrue(hero.HasBlackMarketGuard, "Projected BlackMarketGuard must grant BlackMarketGuardModifier");
            Assert.IsFalse(hero.HasItem(ItemId.BlackMarketGuard), "BlackMarketGuard must not occupy an unusable inventory slot");
            Assert.IsFalse(sim.CanReceiveItem(hero, ItemId.BlackMarketGuard, projected: true), "Cannot project duplicate BlackMarketGuard");
        }

        [Test]
        public void BaseShopRefund_UsesPaidUnitCost_PreventingDiscountGoldExploit()
        {
            sim.StartMatch(Vector2.Zero, new Vector2(1000f, 0f), captureZoneCenter: null, startRoundImmediately: true);
            var lei = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.LeiHeng);
            sim.AddTalentCurrency(lei, TalentTier.White, 1);
            Assert.IsTrue(sim.UnlockTalent(lei, LeiHengTalents.TheThumb));
            lei.Gold = 5000;

            int discountedCost = sim.GetBaseShopItemCost(lei, ItemId.GuardCharm);
            int baseCost = ItemCatalog.Cost(ItemId.GuardCharm);
            Assert.Less(discountedCost, baseCost, "TheThumb must discount Base Shop purchases");
            Assert.IsTrue(sim.BuyShopItem(lei, ItemId.GuardCharm));
            int afterBuy = lei.Gold;

            // Losing discount within grace window must still only refund the discounted price actually paid.
            Assert.IsTrue(sim.ResetTalents(lei, refundCurrency: true));
            int slot = lei.FindItemSlot(ItemId.GuardCharm);
            Assert.AreEqual(discountedCost, sim.GetSellRefund(lei, slot));
            Assert.IsTrue(sim.SellItem(lei, slot));
            Assert.AreEqual(afterBuy + discountedCost, lei.Gold);
        }

        [Test]
        public void TrackingProjectile_AbsorbedOnProtectedTarget_InsteadOfParkingAtZeroDistance()
        {
            var thrower = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var target = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 300f, Loadouts.Vespa);
            Assert.IsTrue(sim.TryAddItem(thrower, ItemId.PigBrick));

            int slot = thrower.FindItemSlot(ItemId.PigBrick);
            Assert.IsTrue(sim.UseItem(thrower, slot, target.Position, target.Id));
            Assert.AreEqual(1, sim.Projectiles.Count);
            sim.ApplyModifier<ProtectionModifier>(target, target, 1.0f);

            Run(0.5); // PigBrick reaches protected target and must be absorbed before 1.0 s protection ends.
            Assert.AreEqual(0, sim.Projectiles.Count, "Tracking projectile must not park on protected target");
            Run(0.7);
            Assert.AreEqual(2000f, target.Health, 0.01f, "Protected target must take no delayed damage after protection expires");
        }

        [Test]
        public void SetHeroLoadout_ScrubsCrossUnitReferences_SoSnapshotsStayValid()
        {
            var ikki = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var foe = sim.Spawn(1, new Vector2(180f, 0f), 4000f, 300f, Loadouts.Vespa);
            var ikkiT = IkkiT.Of(ikki);
            sim.ApplyHeavySlashSlow(foe, ikki, ikkiT);
            sim.ApplyKnockback(foe, ikki, Vector2.UnitX, 200f, 0.5f, source: ikkiT);
            var dp = DashParams.Default(100f);
            sim.StartDash(foe, null, new Vector2(-400f, 0f), 600f, dp);

            // Switch Ikki (13 abilities + IkkiT/IkkiD captor) to Li Shuwen (10 abilities) while refs exist on foe.
            sim.SetHeroLoadout(ikki, Loadouts.LiShuwen);
            var mirror = new Simulation(isAuthority: false);
            Assert.DoesNotThrow(() => LoadSnapshot(mirror, Snapshot(sim)));
        }

        [Test]
        public void DanteClock_WithLeiHengBurnDeath_RevivesCleanlyAndSurvivesEverySnapshot()
        {
            var victim = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Zenitsu);
            var lei = sim.Spawn(1, new Vector2(200f, 0f), 2000f, 300f, Loadouts.LeiHeng);
            sim.StartMatch(new Vector2(-500f, 0f), new Vector2(500f, 0f), Vector2.Zero);

            Assert.IsTrue(sim.TryAddItem(victim, ItemId.DanteClock));
            int clockSlot = victim.FindItemSlot(ItemId.DanteClock);
            victim.Health = 1200f;
            Assert.IsTrue(sim.UseItem(victim, clockSlot));
            Assert.IsTrue(victim.RoundRevivePending);
            Assert.IsNotNull(DanteClockModifier.Of(victim));

            // Apply heavy burn and drop victim low enough that burn DoT kills them while Dante's Clock runs.
            LeiHengD.Of(lei).ApplyBurn(sim, lei, victim, 20);
            victim.Health = 15f;

            var mirror = new Simulation(isAuthority: false);
            bool sawDead = false;
            for (int tick = 0; tick < Ticks(5.5); tick++)
            {
                sim.Step();
                Assert.DoesNotThrow(() => LoadSnapshot(mirror, Snapshot(sim)), $"Snapshot failed at tick {tick}");
                if (!victim.IsAlive)
                {
                    sawDead = true;
                    Assert.IsTrue(victim.RoundRevivePending, "RoundRevivePending must hold round open while dead.");
                    Assert.Less(sim.Rounds.DefeatRemaining0, 0f, "Defeat timer must not start while Dante Clock revive is pending.");
                }
            }

            Assert.IsTrue(sawDead, "Burn should have killed victim during Dante's Clock.");
            Assert.IsTrue(victim.IsAlive, "Dante's Clock must revive victim after burn death.");
            Assert.IsFalse(victim.RoundRevivePending);
            Assert.AreEqual(1200f, victim.Health, 1f, "Dante's Clock must restore saved HP on revive.");
            Assert.IsNull(BurnModifier.Of(victim), "Death clears burn DoT before revive.");
            Assert.IsTrue(sim.Rounds.Active, "Round must still be active after successful Dante's Clock revive.");
        }

        [Test]
        public void StrashilkaMine_HiddenFromEnemiesEvenWithTrueSight_StealthedForAllies()
        {
            var planter = sim.Spawn(0, Vector2.Zero, 2000f, 300f, Loadouts.Ikki);
            var ally = sim.Spawn(0, new Vector2(100f, 0f), 2000f, 300f, Loadouts.Vespa);
            var enemy = sim.Spawn(1, new Vector2(450f, 0f), 2000f, 300f, Loadouts.Zenitsu);
            Assert.IsTrue(sim.TryAddItem(planter, ItemId.Strashilka));
            Assert.IsTrue(sim.UseItem(planter, planter.FindItemSlot(ItemId.Strashilka), new Vector2(80f, 0f)));
            Run(0.1);

            Unit mine = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Loadout == Loadouts.StrashilkaMine) { mine = sim.Units[i]; break; }
            Assert.IsNotNull(mine, "Strashilka mine should spawn.");
            Assert.IsTrue(mine.IsInvisible, "Armed Strashilka mine must be invisible (stealthed for allies).");
            Assert.IsTrue(sim.IsVisibleToTeam(mine, ally.Team), "Allies must see the stealthed mine.");
            Assert.IsFalse(sim.IsVisibleToTeam(mine, enemy.Team), "Enemies must not see the armed mine.");

            // Even a Sentry Ward placed right beside the mine must not expose the armed bait to enemies.
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.WardSentry));
            enemy.Position = new Vector2(420f, 0f);
            Assert.IsTrue(sim.UseItem(enemy, enemy.FindItemSlot(ItemId.WardSentry), new Vector2(120f, 0f)));
            Run(0.1);
            Assert.IsFalse(sim.IsVisibleToTeam(mine, enemy.Team), "Armed Strashilka mine must stay hidden from enemies even under Sentry True Sight.");

            // Stepping into trigger radius opens the chest and reveals it.
            enemy.Position = mine.Position + new Vector2(50f, 0f);
            Run(0.15);
            Assert.AreEqual(StrashilkaMineStage.Opening, StrashilkaMineAbility.Of(mine).Stage);
            Assert.IsTrue(sim.IsVisibleToTeam(mine, enemy.Team), "Triggered opening Strashilka chest becomes visible.");
        }

        [Test]
        public void LevelOnePigBrick_NeverInterruptsOrDamages_LevelTwoDash_LiveOrLagComp()
        {
            // 1. Targeted LVL 1 PigBrick vs full-charge Zenitsu Q (LVL 2) -> PigBrick is destroyed in clash, 0 damage, no stun.
            var zen = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            var thrower = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 350f, Loadouts.Ikki);
            Simulation.Face(thrower, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.TryAddItem(thrower, ItemId.PigBrick));
            ZenitsuD.Of(zen).StoredCharge = 3f;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(1200f, 0f))));
            Assert.IsNotNull(zen.Dash);
            Assert.AreEqual(2, zen.Dash.Params.Level);
            Assert.IsTrue(sim.UseItem(thrower, thrower.FindItemSlot(ItemId.PigBrick), zen.Position, zen.Id));
            Run(0.35);
            Assert.AreEqual(DashEnd.Completed, zen.LastDashEnd, "LVL 1 PigBrick must never cancel LVL 2 Zenitsu Q.");
            Assert.IsFalse(zen.IsStunned, "LVL 1 PigBrick must never stun LVL 2 dasher.");
            Assert.AreEqual(2000f, zen.Health, 0.01f, "LVL 1 PigBrick destroyed by LVL 2 clash must deal 0 damage.");

            // 2. Linear LVL 1 PigBrickPoint vs full-charge Zenitsu Q (LVL 2) -> destroyed in clash, 0 damage, no stun.
            sim = new Simulation();
            zen = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Zenitsu);
            thrower = sim.Spawn(1, new Vector2(500f, 0f), 2000f, 350f, Loadouts.Ikki);
            Simulation.Face(thrower, -Vector2.UnitX, instant: true);
            Assert.IsTrue(sim.TryAddItem(thrower, ItemId.PigBrickPoint));
            ZenitsuD.Of(zen).StoredCharge = 3f;
            Assert.IsTrue(sim.Apply(zen, Order.Cast(0, new Vector2(1200f, 0f))));
            Assert.IsTrue(sim.UseItem(thrower, thrower.FindItemSlot(ItemId.PigBrickPoint), zen.Position));
            Run(0.35);
            Assert.AreEqual(DashEnd.Completed, zen.LastDashEnd, "LVL 1 PigBrickPoint must never cancel LVL 2 Zenitsu Q.");
            Assert.IsFalse(zen.IsStunned);
            Assert.AreEqual(2000f, zen.Health, 0.01f);

            // 3. Lag-comped LVL 1 PigBrickPoint aimed at Li Shuwen's delayed SeenPosition while Li Shuwen is in LVL 2 E dash -> still blocked by LVL clash!
            sim = new Simulation();
            var li = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.LiShuwen);
            thrower = sim.Spawn(1, new Vector2(0f, 220f), 2000f, 350f, Loadouts.Vespa);
            Simulation.Face(li, Vector2.UnitX, instant: true);
            Simulation.Face(thrower, -Vector2.UnitY, instant: true);
            thrower.ViewLag = 0.25f;
            Assert.IsTrue(sim.TryAddItem(thrower, ItemId.PigBrickPoint));
            Run(0.3); // populate history at (0, 0)
            // Start Li Shuwen Q (LVL 2 dash moving fast along +X so live body moves away from x=0 while SeenPosition stays at (0,0)).
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1200f, 0f))));
            sim.Step();
            Assert.IsTrue(sim.Apply(li, Order.Cast(0, new Vector2(1200f, 0f))));
            for (int i = 0; i < Ticks(0.25) && li.Dash == null; i++) sim.Step();
            Assert.IsNotNull(li.Dash);
            Assert.AreEqual(2, li.Dash.Params.Level);
            // Fire LVL 1 PigBrickPoint straight at Li Shuwen's old SeenPosition (0, 0) while Li is actively dashing at LVL 2.
            Assert.IsTrue(sim.UseItem(thrower, thrower.FindItemSlot(ItemId.PigBrickPoint), Vector2.Zero));
            Run(0.25);
            Assert.IsFalse(li.IsStunned, "Lag-comped LVL 1 PigBrickPoint must never stun an active LVL 2 dasher.");
            Assert.AreEqual(2000f, li.Health, 0.01f, "Lag-comped LVL 1 PigBrickPoint must be destroyed by LVL 2 clash instead of dealing damage.");
        }

        [Test]
        public void ZenitsuCombo_InFlight_DoesNotFreezeDefeatTimerOrRoundClock()
        {
            var s0 = new Vector2(-800f, 0f);
            var s1 = new Vector2(800f, 0f);
            var zen = sim.Spawn(0, s0, 2000f, 350f, Loadouts.Zenitsu);
            var enemy = sim.Spawn(1, s1, 2000f, 350f, Loadouts.Ikki);
            sim.StartMatch(s0, s1, Vector2.Zero, buyTime: 0f);
            Assert.IsTrue(sim.TryAddItem(zen, ItemId.ZenitsuRelic));

            // Cast Zenitsu G and reach InFlight stage.
            var g = ZenitsuCombo.Of(zen);
            int gIdx = -1;
            for (int i = 0; i < zen.Abilities.Count; i++)
                if (zen.Abilities[i] == g) { gIdx = i; break; }
            Assert.GreaterOrEqual(gIdx, 0);
            Assert.IsTrue(sim.Apply(zen, Order.Cast(gIdx, Vector2.Zero)));
            for (int i = 0; i < Ticks(12.0) && !g.InFlight; i++) sim.Step();
            Assert.IsTrue(g.InFlight, "Zenitsu should be in G flight.");
            Assert.IsTrue(zen.IsComboProtected, "Zenitsu stays combo-protected during flight.");
            Assert.IsFalse(zen.PausesDefeatTimer, "Zenitsu G flight must NOT pause defeat timer.");

            // Kill enemy during Zenitsu G flight -> 7 s defeat timer must count down normally and finish the round!
            sim.ApplyDamage(zen, enemy, 5000f);
            Assert.IsFalse(enemy.IsAlive);
            sim.Step();
            Assert.Greater(sim.Rounds.DefeatRemaining1, 0f);
            float initialDefeat = sim.Rounds.DefeatRemaining1;
            Run(2.0);
            Assert.Less(sim.Rounds.DefeatRemaining1, initialDefeat - 1.8f,
                "Defeat timer must count down normally while Zenitsu is flying in G.");
            Run(5.5);
            Assert.AreEqual(1, sim.Rounds.Team0Score, "Round must end cleanly after 7 s defeat countdown even while Zenitsu is in G flight.");
        }

        [Test]
        public void OrdinaryAbilityCooldowns_KeepTickingWhileHeroIsDead()
        {
            var hero = sim.Spawn(0, Vector2.Zero, 2000f, 350f, Loadouts.Ikki);
            var killer = sim.Spawn(1, new Vector2(300f, 0f), 2000f, 350f, Loadouts.Vespa);
            var q = hero.Abilities[0];
            var d = IkkiD.Of(hero);
            q.CooldownRemaining = 10f;
            d.CooldownRemaining = 10f;

            sim.ApplyDamage(killer, hero, 5000f);
            Assert.IsFalse(hero.IsAlive);

            Run(3.0);
            Assert.AreEqual(7f, q.CooldownRemaining, 0.05f, "Ordinary skill cooldowns must keep ticking down while dead.");
            Assert.AreEqual(7f, d.CooldownRemaining, 0.05f, "Passive cooldowns ticking via TicksCooldownWhileDead must not double-tick.");
        }
    }
}

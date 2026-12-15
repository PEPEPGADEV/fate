using System;
using System.IO;
using System.Numerics;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [TestFixture]
    public sealed class BrunoTalentTests
    {
        [OneTimeSetUp]
        public void LoadData() => TestData.EnsureNpcLoaded();

        static Unit SpawnBruno(Simulation sim, int team, Vector2 pos) =>
            sim.Spawn(team, pos, 2000f, 330f, Loadouts.Bruno);

        static void Unlock(Simulation sim, Unit hero, int node)
        {
            var def = TalentCatalog.TreeForHero(hero.Loadout)[node];
            Assert.IsTrue(sim.AddTalentCurrency(hero, def.Tier, 1));
            Assert.IsTrue(sim.UnlockTalent(hero, node), $"Failed to unlock Bruno talent node {node}");
        }

        static int AbilityIndex(Unit u, Ability ab)
        {
            for (int i = 0; i < u.Abilities.Count; i++)
                if (ReferenceEquals(u.Abilities[i], ab)) return i;
            return -1;
        }

        static void StepSeconds(Simulation sim, float seconds)
        {
            int ticks = TestTime.Ticks(seconds);
            for (int i = 0; i < ticks; i++) sim.Step();
        }

        static BrunoZipperPortal PlacePortal(Simulation sim, Unit bruno, Vector2 pos)
        {
            var d = BrunoD.Of(bruno);
            d.CooldownRemaining = 0f;
            if (d.Charges <= 0) d.Charges = 1;
            int idx = AbilityIndex(bruno, d);
            int before = d.PortalCount;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(idx, pos)), "Open Zipper cast must start");
            StepSeconds(sim, 0.34f);
            Assert.GreaterOrEqual(d.PortalCount, Math.Min(before + 1, d.EffectiveMaxZippers(bruno)), "Portal must open after cast");
            return d.GetPortal(d.PortalCount - 1);
        }

        static void EnterPortalUntilHidden(Simulation sim, Unit bruno, BrunoZipperPortal portal)
        {
            var d = BrunoD.Of(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(portal.Position)), "Interact on portal must start");
            for (int i = 0; i < TestTime.Ticks(2.5f); i++)
            {
                sim.Step();
                if (d.Phase == BrunoZipperPhase.Hidden) break;
            }
            Assert.AreEqual(BrunoZipperPhase.Hidden, d.Phase, "Bruno must enter Hidden phase");
            StepSeconds(sim, 0.24f);
        }

        sealed class TestAllyShot : Ability
        {
            public float RawDamage = 150f;
            public int HitsCount;
            public Vector2 LastHitPos;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                var p = ProjectileParams.Linear(radius: 55f, level: 1, destroyOnHit: true);
                sim.LaunchProjectile(caster, this, target.Point - caster.Position, speed: 1800f, distance: 1600f, duration: 1.5f, p);
            }

            protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
            {
                HitsCount++;
                LastHitPos = target.Position;
                sim.ApplyMagicalDamage(source, target, RawDamage);
            }
        }

        // ── Red 1: Old opezdal memories ──────────────────────────────────────────

        [Test]
        public void OldOpezdalMemories_TwoCharges_LongerHide_AndStunImmuneEntering()
        {
            // Base Bruno: entering IS interrupted by stun, 1 charge, 3 s hide.
            var simBase = new Simulation();
            var brunoBase = SpawnBruno(simBase, 0, Vector2.Zero);
            var enemyBase = simBase.Spawn(1, new Vector2(400f, 0f), 2000f, 330f);
            var dBase = BrunoD.Of(brunoBase);
            Assert.AreEqual(1, dBase.MaxEnterCharges(brunoBase));
            Assert.AreEqual(1, dBase.EnterCharges);
            var pBase = PlacePortal(simBase, brunoBase, new Vector2(60f, 0f));
            Assert.IsTrue(simBase.Apply(brunoBase, Order.Interact(pBase.Position)));
            StepSeconds(simBase, 0.12f);
            Assert.AreEqual(BrunoZipperPhase.Entering, dBase.Phase);
            simBase.ApplyModifier<StunModifier>(brunoBase, enemyBase, 0.8f);
            simBase.Step();
            Assert.AreEqual(BrunoZipperPhase.None, dBase.Phase, "Base Bruno entering must be interrupted by stun");

            // Red 1 Bruno: 2 charges, 4 s hide, entering is NOT interrupted by stun (but blocked if already stunned before start).
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 330f);
            Unlock(sim, bruno, BrunoTalents.OldOpezdalMemories);
            var d = BrunoD.Of(bruno);
            Assert.AreEqual(2, d.MaxEnterCharges(bruno));
            Assert.AreEqual(2, d.EnterCharges);
            Assert.AreEqual(4.0f, d.EffectiveMaxHideDuration(bruno), 1e-3f);

            var p = PlacePortal(sim, bruno, new Vector2(60f, 0f));

            // Cannot initiate while already stunned.
            sim.ApplyModifier<StunModifier>(bruno, enemy, 0.35f);
            Assert.IsFalse(sim.Apply(bruno, Order.Interact(p.Position)), "Cannot start entering while stunned");
            StepSeconds(sim, 0.45f);

            // Once entering starts, stun does NOT cancel it!
            Assert.IsTrue(sim.Apply(bruno, Order.Interact(p.Position)));
            StepSeconds(sim, 0.12f);
            Assert.AreEqual(BrunoZipperPhase.Entering, d.Phase);
            sim.ApplyModifier<StunModifier>(bruno, enemy, 0.50f);
            for (int i = 0; i < TestTime.Ticks(0.9f); i++)
            {
                sim.Step();
                if (d.Phase == BrunoZipperPhase.Hidden) break;
            }
            Assert.AreEqual(BrunoZipperPhase.Hidden, d.Phase, "Red 1 entering must survive stun and finish hiding");
            Assert.AreEqual(1, d.EnterCharges, "1st entry leaves 1 charge ready");

            // Verify Bruno stays hidden past 3.2 s (up to 4.0 s total).
            StepSeconds(sim, 3.25f);
            Assert.AreEqual(BrunoZipperPhase.Hidden, d.Phase, "Red 1 must allow staying hidden past 3 s");
            StepSeconds(sim, 1.40f);
            Assert.AreEqual(BrunoZipperPhase.None, d.Phase, "Bruno must emerge after 4 s hide + exit");

            // Second charge lets Bruno re-enter immediately without waiting 5 s!
            Assert.AreEqual(1, d.EnterCharges);
            Assert.IsTrue(d.CanInitiateZipperEnter(bruno), "2nd charge allows immediate re-entry");
            EnterPortalUntilHidden(sim, bruno, p);
            Assert.AreEqual(0, d.EnterCharges);
        }

        [Test]
        public void OldOpezdalMemories_FreeExitWithin1000_OpensTempRift_AndTriggersUppercut()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(1450f, 0f), 2000f, 330f);
            Unlock(sim, bruno, BrunoTalents.OldOpezdalMemories);
            var d = BrunoD.Of(bruno);

            var p1 = PlacePortal(sim, bruno, new Vector2(80f, 0f));
            bruno.Position = new Vector2(600f, 0f);
            var p2 = PlacePortal(sim, bruno, new Vector2(650f, 0f));
            bruno.Position = new Vector2(80f, 0f);

            EnterPortalUntilHidden(sim, bruno, p1);

            // Exit W (Uppercut) at (1450, 0) which is 800 u from linked portal p2 (within 1000 u!).
            int wIdx = AbilityIndex(bruno, BrunoW.Of(bruno));
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(wIdx, new Vector2(1450f, 0f))));
            Assert.AreEqual(BrunoZipperPhase.UppercutWindup, d.Phase);
            Assert.IsTrue(d.HasTempExitRift, "Free exit must open a temporary rift");
            Assert.Less(Vector2.Distance(d.TempExitRiftPosition, new Vector2(1450f, 0f)), 40f);

            StepSeconds(sim, 0.55f);
            Assert.Less(enemy.Health, 2000f, "Free exit W uppercut must hit enemy at the temp rift spot");
            Assert.IsNotNull(enemy.Knockback, "Free exit W uppercut must knock up enemy");
            Assert.Less(Vector2.Distance(bruno.Position, new Vector2(1450f, 0f)), 90f);

            // Temp rift closes cleanly once its hold expires.
            StepSeconds(sim, 1.8f);
            Assert.IsFalse(d.HasTempExitRift, "Temporary exit rift must close after hold duration");
        }

        // ── Red 2: Random bullshit go ────────────────────────────────────────────

        [Test]
        public void RandomBullshitGo_CastRange_HiddenItems_BlocksTeleports_AndTrueSight()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(1250f, 0f), 2000f, 330f);
            Unlock(sim, bruno, BrunoTalents.RandomBullshitGo);
            var d = BrunoD.Of(bruno);

            Assert.AreEqual(700f, d.EffectiveCastRange(bruno), 1e-3f, "Red 2 adds +200 cast range (500 -> 700)");

            // Place p1 near Bruno and p2 at x=900 (linked within 2000 u).
            var p1 = PlacePortal(sim, bruno, new Vector2(80f, 0f));
            bruno.Position = new Vector2(400f, 0f);
            var p2 = PlacePortal(sim, bruno, new Vector2(900f, 0f));
            bruno.Position = new Vector2(80f, 0f);

            // Give Bruno Squash (point), BlinkDagger (teleport), DustOfAppearance (no-target).
            Assert.IsTrue(sim.TryAddItem(bruno, ItemId.Squash));
            Assert.IsTrue(sim.TryAddItem(bruno, ItemId.BlinkDagger));
            Assert.IsTrue(sim.TryAddItem(bruno, ItemId.DustOfAppearance));

            EnterPortalUntilHidden(sim, bruno, p1);
            Assert.IsTrue(bruno.IsHiddenFromMap);

            // Aim cursor near p2 (900, 0) and cast Squash toward (1150, 0): must deploy from p2, keeping Bruno hidden!
            Assert.IsTrue(sim.Apply(bruno, Order.Aim(new Vector2(920f, 0f))));
            Assert.IsTrue(sim.Apply(bruno, Order.UseItem(0, new Vector2(1150f, 0f))), "Non-teleport item must cast while hidden");
            Assert.AreEqual(BrunoZipperPhase.Hidden, d.Phase, "Casting item must keep Bruno hidden inside portal");
            Unit squashUnit = null;
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Loadout == Loadouts.Squash && sim.Units[i].IsAlive) { squashUnit = sim.Units[i]; break; }
            Assert.IsNotNull(squashUnit, "Squash must be planted from cursor portal");
            Assert.Less(Vector2.Distance(squashUnit.Position, new Vector2(1150f, 0f)), 40f);

            // Teleport items (BlinkDagger) must be blocked while hidden!
            Assert.IsFalse(sim.Apply(bruno, Order.UseItem(1, new Vector2(1200f, 0f))), "Teleport items must be blocked while hidden");
            Assert.AreEqual(BrunoZipperPhase.Hidden, d.Phase);

            // Enemy has no True Sight at p2 initially, then gets True Sight via Sentry Ward or Dust!
            Assert.IsFalse(sim.HasTrueSightAtPoint(p2.SurfacePosition, enemy.Team));
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.DustOfAppearance));
            enemy.Position = new Vector2(950f, 0f);
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(0)));
            Assert.IsTrue(sim.HasTrueSightAtPoint(p2.SurfacePosition, enemy.Team), "Dust must grant True Sight over invisible portal");
        }

        [Test]
        public void RandomBullshitGo_WallPortalRedirectsAlliedProjectile_PreservingDirection()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(-200f, 0f), 2000f, 330f);
            var allyShot = ally.AddAbility(new TestAllyShot());
            var enemy = sim.Spawn(1, new Vector2(1050f, 500f), 2000f, 330f);
            Unlock(sim, bruno, BrunoTalents.RandomBullshitGo);
            var d = BrunoD.Of(bruno);

            // Manually install a linked wall portal at (100, 0) facing -X (so shot flying +X enters its face)
            // and an exit portal at (600, 500) directly west of enemy at (1050, 500)!
            var p1 = new BrunoZipperPortal(1, new Vector2(80f, 0f), new Vector2(100f, 0f), new Vector2(-1f, 0f), isWall: true);
            var p2 = new BrunoZipperPortal(2, new Vector2(600f, 500f), new Vector2(600f, 500f), Vector2.UnitX, isWall: false);
            var p3 = new BrunoZipperPortal(3, new Vector2(1200f, -400f), new Vector2(1200f, -400f), Vector2.UnitX, isWall: false);

            // Inject via snapshot round-trip helper or PlacePortal + reflection-free test setup? Use snapshot!
            // Build portals cleanly via Open Zipper then overwrite normal/isWall via reflection? No — let's check if BrunoD has internal helper or place 2 portals & test via snapshot buffer!
            // Actually BrunoD.ReadState is internal and visible to Fbt.Core.Tests via InternalsVisibleTo!
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                {
                    w.Write((byte)3);
                    w.Write(4);
                    void WriteP(BrunoZipperPortal p)
                    {
                        w.Write(p.Id);
                        w.Write(p.Position.X); w.Write(p.Position.Y);
                        w.Write(p.SurfacePosition.X); w.Write(p.SurfacePosition.Y);
                        w.Write(p.Normal.X); w.Write(p.Normal.Y);
                        w.Write((byte)(p.IsWall ? 1 : 0));
                    }
                    WriteP(p1); WriteP(p2); WriteP(p3);
                    w.Write((byte)BrunoZipperPhase.None);
                    w.Write((byte)BrunoZipperExitKind.Plain);
                    w.Write(0f); w.Write(0f); w.Write(0f);
                    w.Write(-1); w.Write(-1); w.Write(-1); w.Write(-1);
                    w.Write((byte)0);
                    w.Write(0f);
                    w.Write((byte)3);
                    w.Write(0f);
                    // Talent snapshot tail
                    w.Write((byte)1); w.Write((byte)0); w.Write((byte)0);
                }
                ms.Position = 0;
                using var r = new BinaryReader(ms);
                d.ReadState(r, sim, bruno);
            }

            // Ally fires east (+X) from (-200, 0) into wall portal p1 at (100, 0).
            // Nearest linked portal to p1 is p2 at (600, 500) -> projectile exits p2 flying +X and hits enemy at (1050, 500)!
            Assert.IsTrue(sim.Apply(ally, Order.Cast(0, new Vector2(300f, 0f))));
            StepSeconds(sim, 0.70f);
            Assert.AreEqual(1, allyShot.HitsCount, "Allied projectile entering wall portal must warp to nearest linked portal preserving +X direction and hit enemy");
            Assert.Less(enemy.Health, 2000f);

            // Now Bruno sits inside p1 with cursor aimed at p3 (1200, -400): projectile must warp out of p3 instead of p2!
            var enemy2 = sim.Spawn(1, new Vector2(1550f, -400f), 2000f, 330f);
            bruno.Position = new Vector2(80f, 0f);
            EnterPortalUntilHidden(sim, bruno, p1);
            Assert.IsTrue(sim.Apply(bruno, Order.Aim(p3.Position)));
            Assert.AreEqual(p3.Id, d.SelectedExitZipperId);

            allyShot.HitsCount = 0;
            Assert.IsTrue(sim.Apply(ally, Order.Cast(0, new Vector2(300f, 0f))));
            StepSeconds(sim, 0.70f);
            Assert.AreEqual(1, allyShot.HitsCount, "While Bruno is hidden, wall portal must redirect projectiles to cursor-selected portal");
            Assert.Less(enemy2.Health, 2000f);
        }

        // ── Yellow 1: Are you prepared? ──────────────────────────────────────────

        [Test]
        public void AreYouPrepared_GrabBeatdownInsidePortal_AndHighKnockupForBrunoT()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(500f, 0f), 3000f, 330f);
            Unlock(sim, bruno, BrunoTalents.AreYouPrepared);
            var d = BrunoD.Of(bruno);

            var p1 = PlacePortal(sim, bruno, new Vector2(80f, 0f));
            bruno.Position = new Vector2(460f, 0f);
            var p2 = PlacePortal(sim, bruno, new Vector2(500f, 0f));
            bruno.Position = new Vector2(80f, 0f);

            EnterPortalUntilHidden(sim, bruno, p1);

            // Aim p2 and trigger F -> E grab.
            int eIdx = AbilityIndex(bruno, BrunoE.Of(bruno));
            Assert.IsTrue(sim.Apply(bruno, Order.Aim(p2.Position)));
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(eIdx, p2.Position)));

            bool enteredBeatdown = false;
            bool beatdownSpit = false;
            float hpBeforeSpit = enemy.Health;
            for (int i = 0; i < TestTime.Ticks(3.0f); i++)
            {
                sim.Step();
                if (d.Phase == BrunoZipperPhase.GrabBeatdown)
                {
                    enteredBeatdown = true;
                    hpBeforeSpit = enemy.Health;
                }
                else if (enteredBeatdown && d.Phase == BrunoZipperPhase.Exiting)
                {
                    beatdownSpit = true;
                    break;
                }
            }

            Assert.IsTrue(enteredBeatdown, "Are you prepared? must transition F->E grab into GrabBeatdown phase");
            Assert.IsTrue(beatdownSpit, "GrabBeatdown must complete and spit victim out");
            Assert.AreEqual(BrunoTalents.AreYouPreparedBeatdownHits, d.GrabBeatdownHitsDone, "All 8 beatdown hits must land");
            Assert.Less(hpBeforeSpit, 3000f, "Beatdown inside portal must deal damage before spit-out");
            Assert.IsNotNull(enemy.Knockback, "Victim must be launched upward on spit-out");
            Assert.GreaterOrEqual(enemy.Knockback.Height, 300f, "Spit-out knockup must be high enough for Bruno T");

            // Wait for Bruno's short emerge, then verify Bruno T can immediately lock on and cast!
            StepSeconds(sim, 0.34f);
            var t = BrunoT.Of(bruno);
            Assert.IsTrue(BrunoT.IsAirborneTarget(sim, enemy), "Enemy must still be airborne after Bruno finishes emerging");
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, t), enemy.Position)), "Bruno T must work directly off Are you prepared? spit-out");
        }

        // ── Yellow 2: Free taxi ──────────────────────────────────────────────────

        [Test]
        public void FreeTaxi_AllyEntersSteersExits_AndGets20sPersonalCooldown()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(80f, 0f), 2000f, 330f, Loadouts.Ikki);
            var d = BrunoD.Of(bruno);

            var p1 = PlacePortal(sim, bruno, new Vector2(80f, 0f));
            bruno.Position = new Vector2(700f, 0f);
            var p2 = PlacePortal(sim, bruno, new Vector2(700f, 0f));

            // Without Free taxi, ally cannot interact with portal.
            Assert.IsFalse(sim.Apply(ally, Order.Interact(p1.Position)), "Ally cannot enter portals without Free taxi");

            Unlock(sim, bruno, BrunoTalents.FreeTaxi);

            // With Free taxi, ally dives into p1.
            Assert.IsTrue(sim.Apply(ally, Order.Interact(p1.Position)), "Ally must be able to enter portal with Free taxi");
            BrunoAllyPortalModifier mod = null;
            for (int i = 0; i < TestTime.Ticks(1.2f); i++)
            {
                sim.Step();
                mod = BrunoAllyPortalModifier.Of(ally);
                if (mod != null && mod.Phase == BrunoAllyPortalPhase.Hidden) break;
            }
            Assert.IsNotNull(mod);
            Assert.AreEqual(BrunoAllyPortalPhase.Hidden, mod.Phase);
            Assert.IsTrue(ally.IsHiddenFromMap);

            // Step past min hide duration, aim p2, exit via RMB (Order.Move).
            StepSeconds(sim, 0.25f);
            Assert.IsTrue(sim.Apply(ally, Order.Aim(p2.Position)));
            Assert.AreEqual(p2.Id, mod.SelectedExitPortalId);
            Assert.IsTrue(sim.Apply(ally, Order.Move(p2.Position)));

            StepSeconds(sim, 0.65f);
            Assert.IsNull(BrunoAllyPortalModifier.Of(ally), "Ally portal modifier must clear after exiting");
            Assert.Less(Vector2.Distance(ally.Position, p2.Position), 90f, "Ally must emerge at chosen linked portal p2");

            // 20 s personal cooldown blocks immediate re-entry.
            var cdMod = BrunoAllyPortalCooldownModifier.Of(ally);
            Assert.IsNotNull(cdMod, "Ally must receive 20 s personal Free taxi cooldown");
            Assert.Greater(cdMod.Remaining, 18.5f);
            Assert.IsFalse(sim.Apply(ally, Order.Interact(p2.Position)), "Ally cannot re-enter during 20 s cooldown");
        }

        [Test]
        public void FreeTaxi_RepeatedClicksWhileApproachingAndAttackMove_EnterPortalCleanly()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(-420f, 0f), 2000f, 330f, Loadouts.Ikki);
            var d = BrunoD.Of(bruno);
            Unlock(sim, bruno, BrunoTalents.FreeTaxi);

            var p1 = PlacePortal(sim, bruno, new Vector2(0f, 0f));
            bruno.Position = new Vector2(700f, 0f);
            var p2 = PlacePortal(sim, bruno, new Vector2(700f, 0f));

            // 1. Clicking p1 from afar starts Approaching; spamming Interact on p1 keeps Approaching without duplicating/cancelling.
            Assert.IsTrue(sim.Apply(ally, Order.Interact(p1.Position)));
            var mod = BrunoAllyPortalModifier.Of(ally);
            Assert.IsNotNull(mod);
            Assert.AreEqual(BrunoAllyPortalPhase.Approaching, mod.Phase);
            Assert.IsTrue(d.CanAllyInteract(sim, bruno, ally), "Client must still detect portal as interactable while ally is approaching");

            StepSeconds(sim, 0.25f);
            Assert.IsTrue(sim.Apply(ally, Order.Interact(p1.Position)), "Repeated Interact click on portal must keep approaching");
            Assert.IsTrue(sim.Apply(ally, Order.AttackMove(p1.Position)), "Repeated A-click on portal must not cancel approaching");
            int modCount = 0;
            for (int i = 0; i < ally.Modifiers.Count; i++)
                if (ally.Modifiers[i] is BrunoAllyPortalModifier) modCount++;
            Assert.AreEqual(1, modCount, "Re-clicking portal must reuse the single BrunoAllyPortalModifier");
            Assert.AreEqual(BrunoAllyPortalPhase.Approaching, BrunoAllyPortalModifier.Of(ally)?.Phase);

            // Walk all the way into p1 and hide.
            for (int i = 0; i < TestTime.Ticks(2.5f); i++)
            {
                sim.Step();
                if (BrunoAllyPortalModifier.Of(ally)?.Phase == BrunoAllyPortalPhase.Hidden) break;
            }
            Assert.AreEqual(BrunoAllyPortalPhase.Hidden, BrunoAllyPortalModifier.Of(ally)?.Phase,
                "Ally must enter portal after repeated clicks while approaching");

            // Exit at p2, clear cooldown, verify AttackMove directly enters portal and plain Move away cancels Approaching.
            StepSeconds(sim, 0.25f);
            Assert.IsTrue(sim.Apply(ally, Order.Move(p2.Position)));
            StepSeconds(sim, 0.55f);
            Assert.Less(Vector2.Distance(ally.Position, p2.Position), 90f);

            var ally2 = sim.Spawn(0, new Vector2(-380f, 0f), 2000f, 330f, Loadouts.Vespa);
            Assert.IsTrue(sim.Apply(ally2, Order.AttackMove(p1.Position)), "A-click on portal must start ally approach/entry");
            Assert.AreEqual(BrunoAllyPortalPhase.Approaching, BrunoAllyPortalModifier.Of(ally2)?.Phase);

            // Moving away to empty ground still cancels approach cleanly.
            Assert.IsTrue(sim.Apply(ally2, Order.Move(new Vector2(-600f, 300f))));
            Assert.IsNull(BrunoAllyPortalModifier.Of(ally2), "Moving away from portal must cancel ally approach");
        }

        // ── Yellow 3: Unzip your ass ─────────────────────────────────────────────

        [Test]
        public void UnzipYourAss_SkillStacks_DetonatesAt600Range_AndIgnoresGAndAutoAttacks()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(260f, 0f), 4000f, 330f);
            Unlock(sim, bruno, BrunoTalents.UnzipYourAss);

            // 1. Q hook applies 1 mark.
            var q = BrunoQ.Of(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, q), enemy.Position)));
            StepSeconds(sim, 0.55f);
            var mark = BrunoZipperMarkModifier.Of(enemy, bruno);
            Assert.IsNotNull(mark, "Bruno Q hit must apply 1 Unzip your ass mark");
            Assert.AreEqual(1, mark.Stacks);

            // Wait for Q launch to settle, verify Stand basic attack applies 0 marks!
            StepSeconds(sim, 1.30f);
            int stacksBeforeAuto = BrunoZipperMarkModifier.TotalStacks(enemy);
            enemy.Position = new Vector2(120f, 0f);
            sim.Apply(bruno, Order.AttackUnit(enemy.Id, enemy.Position));
            StepSeconds(sim, 1.0f);
            Assert.AreEqual(stacksBeforeAuto, BrunoZipperMarkModifier.TotalStacks(enemy), "Stand auto-attacks must NOT apply marks");

            // 2. Bruno R full barrage + finisher applies 5 marks.
            enemy.modifiers.Clear();
            enemy.Position = new Vector2(180f, 0f);
            var r = BrunoR.Of(bruno);
            r.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, r), enemy.Position)));
            StepSeconds(sim, 2.30f);
            Assert.AreEqual(5, BrunoZipperMarkModifier.TotalStacks(enemy), "Full Bruno R must apply exactly 5 marks");

            // 3. Moving enemy >= 600 u away from Bruno detonates all 5 marks for 5 * 0.50 * AGI magical damage
            //    once >= 0.5 s has passed without new mark applications!
            StepSeconds(sim, 0.55f); // let grace settle while close (< 600 u) -> must NOT detonate while close
            Assert.AreEqual(5, BrunoZipperMarkModifier.TotalStacks(enemy), "Marks must not detonate while enemy is within 600 u");
            float hpBefore = enemy.Health;
            float expectedDmg = sim.EstimateHitDamage(bruno, enemy, 5 * BrunoTalents.UnzipMarkDamagePerStackAgiMult * bruno.Agility, magical: true);
            enemy.Position = bruno.Position + new Vector2(620f, 0f);
            sim.Step();
            Assert.AreEqual(0, BrunoZipperMarkModifier.TotalStacks(enemy), "Marks older than 0.5 s must detonate immediately upon crossing 600 u");
            Assert.AreEqual(hpBefore - expectedDmg, enemy.Health, 1.5f, "Detonation must deal stacks * UnzipMarkDamagePerStackAgiMult * AGI magical damage");

            // 4. Bruno G (Passione Gang combo) applies 0 marks.
            enemy.modifiers.Clear();
            enemy.Health = 4000f;
            enemy.Position = bruno.Position + new Vector2(180f, 0f);
            var g = BrunoCombo.Of(bruno);
            g.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, g), enemy.Position)));
            StepSeconds(sim, 2.0f);
            Assert.AreEqual(0, BrunoZipperMarkModifier.TotalStacks(enemy), "Bruno G combo must NOT apply Unzip your ass marks");
        }

        // ── Yellow 4: ZIPPER MINE ────────────────────────────────────────────────

        [Test]
        public void ZipperMine_SnapsFromAnyRangeAndWhileHidden_EjectsAlliesHarmlessly_AndDeletesPortal()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(80f, 0f), 2000f, 330f, Loadouts.Ikki);
            var enemy = sim.Spawn(1, new Vector2(80f, 0f), 2000f, 330f);
            Unlock(sim, bruno, BrunoTalents.ZipperMine);
            Unlock(sim, bruno, BrunoTalents.FreeTaxi);
            var d = BrunoD.Of(bruno);
            int dIdx = AbilityIndex(bruno, d);

            var p1 = PlacePortal(sim, bruno, new Vector2(80f, 0f));

            // Both Bruno AND ally hide inside p1, while enemy walks right on top of p1.
            EnterPortalUntilHidden(sim, bruno, p1);
            Assert.IsTrue(sim.Apply(ally, Order.Interact(p1.Position)));
            for (int i = 0; i < TestTime.Ticks(1.2f); i++)
            {
                sim.Step();
                if (BrunoAllyPortalModifier.Of(ally)?.Phase == BrunoAllyPortalPhase.Hidden) break;
            }
            Assert.AreEqual(BrunoAllyPortalPhase.Hidden, BrunoAllyPortalModifier.Of(ally)?.Phase);

            enemy.Position = p1.Position;
            d.CooldownRemaining = 0f;
            int chargesBeforeMine = d.Charges;
            Assert.Greater(chargesBeforeMine, 0);
            float brunoHp = bruno.Health;
            float allyHp = ally.Health;
            float enemyHp = enemy.Health;

            // Cannot cast ZIPPER MINE at 0 charges.
            d.Charges = 0;
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(dIdx, p1.Position)), "ZIPPER MINE must require at least 1 F charge");
            d.Charges = chargesBeforeMine;

            // Press F while hidden -> snaps portal shut and spends 1 F charge!
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(dIdx, p1.Position)), "ZIPPER MINE must cast while hidden inside portal");
            Assert.AreEqual(chargesBeforeMine - 1, d.Charges, "ZIPPER MINE must spend 1 F charge");
            Assert.Greater(d.CooldownRemaining, 0f, "ZIPPER MINE must apply inter-cast F cooldown");
            Assert.Greater(d.ChargeRestoreRemaining, 0f, "ZIPPER MINE must run F charge recharge");

            // Enemy takes damage + 1.5 s waist-deep stun; Bruno & ally are ejected harmlessly without damage/stun!
            var mineMod = BrunoZipperMineModifier.Of(enemy, bruno);
            Assert.IsNotNull(mineMod, "Enemy standing on portal must be trapped by BrunoZipperMineModifier");
            Assert.AreEqual(1.5f, mineMod.Remaining, 0.05f);
            Assert.Less(enemy.Health, enemyHp, "ZIPPER MINE must deal damage to enemy");

            Assert.AreEqual(BrunoZipperPhase.None, d.Phase, "Bruno inside snapped portal must be ejected");
            Assert.IsNull(BrunoAllyPortalModifier.Of(ally), "Ally inside snapped portal must be ejected");
            Assert.AreEqual(brunoHp, bruno.Health, 1e-3f, "Bruno must take zero damage from ejection");
            Assert.AreEqual(allyHp, ally.Health, 1e-3f, "Ally must take zero damage from ejection");
            Assert.IsFalse(Simulation.IsEffectivelyStunned(bruno));
            Assert.IsFalse(Simulation.IsEffectivelyStunned(ally));
            Assert.IsTrue(d.GetPortal(0).IsMineSnapped);

            // After 1.5 s, stun ends and the portal disappears!
            StepSeconds(sim, 1.60f);
            Assert.IsNull(BrunoZipperMineModifier.Of(enemy, bruno));
            Assert.AreEqual(0, d.PortalCount, "Snapped portal must disappear after 1.5 s stun");
        }

        [Test]
        public void ZipperMine_RespectsInterruptSafetyGuards()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(80f, 0f), 2000f, 330f);
            Unlock(sim, bruno, BrunoTalents.ZipperMine);
            var d = BrunoD.Of(bruno);
            int dIdx = AbilityIndex(bruno, d);

            // 1. Real GuardCharm (ReactionCharm): triggers on ZIPPER MINE damage (> 75 raw) and dispels the trap cleanly.
            var p1 = PlacePortal(sim, bruno, new Vector2(80f, 0f));
            enemy.Position = p1.Position;
            Assert.IsTrue(sim.TryAddItem(enemy, ItemId.GuardCharm));
            Assert.IsTrue(sim.Apply(enemy, Order.UseItem(0)));
            d.CooldownRemaining = 0f;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(dIdx, p1.Position)));
            StepSeconds(sim, 0.08f);
            Assert.IsNull(BrunoZipperMineModifier.Of(enemy, bruno), "GuardCharm reaction must dispel ZIPPER MINE trap");

            // 2. Explicit StunGuardActive ReactionCharm blocks trapping on tick 0.
            var p2 = PlacePortal(sim, bruno, new Vector2(180f, 0f));
            enemy.Position = p2.Position;
            enemy.modifiers.Clear();
            var guard = sim.ApplyModifier<ReactionCharmModifier>(enemy, enemy, 2.0f);
            guard.StunGuardActive = true;
            d.CooldownRemaining = 0f;
            d.RefillCharges(bruno);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(dIdx, p2.Position)));
            Assert.IsNull(BrunoZipperMineModifier.Of(enemy, bruno), "ZIPPER MINE must NOT trap through StunGuardActive");
        }

        // ── Snapshot round-trip ──────────────────────────────────────────────────

        [Test]
        public void BrunoTalents_SnapshotRoundTripPreservesAllTalentStates()
        {
            var src = new Simulation();
            var bruno = SpawnBruno(src, 0, Vector2.Zero);
            var ally = src.Spawn(0, new Vector2(80f, 0f), 2000f, 330f, Loadouts.Ikki);
            var enemy = src.Spawn(1, new Vector2(200f, 0f), 2000f, 330f);
            Unlock(src, bruno, BrunoTalents.OldOpezdalMemories);
            Unlock(src, bruno, BrunoTalents.FreeTaxi);
            Unlock(src, bruno, BrunoTalents.UnzipYourAss);

            var p1 = PlacePortal(src, bruno, new Vector2(80f, 0f));
            BrunoZipperMarkModifier.ApplyMarks(src, bruno, enemy, 3);
            Assert.IsTrue(src.Apply(ally, Order.Interact(p1.Position)));
            StepSeconds(src, 0.2f);
            EnterPortalUntilHidden(src, bruno, p1);
            int qIdx = AbilityIndex(bruno, BrunoQ.Of(bruno));
            Assert.IsTrue(src.Apply(bruno, Order.Cast(qIdx, new Vector2(520f, 0f))));
            StepSeconds(src, 0.05f);

            // Also test Dust True Sight zone serialization!
            Assert.IsTrue(src.TryAddItem(enemy, ItemId.DustOfAppearance));
            src.Apply(enemy, Order.UseItem(0));

            byte[] snap;
            using (var ms = new MemoryStream())
            {
                using (var bw = new BinaryWriter(ms)) src.WriteState(bw);
                snap = ms.ToArray();
            }
            var dst = new Simulation();
            using (var br = new BinaryReader(new MemoryStream(snap))) dst.ReadState(br);

            var dstBruno = dst.GetUnit(bruno.Id);
            var dstAlly = dst.GetUnit(ally.Id);
            var dstEnemy = dst.GetUnit(enemy.Id);
            var dstD = BrunoD.Of(dstBruno);

            Assert.AreEqual(BrunoD.Of(bruno).EnterCharges, dstD.EnterCharges);
            Assert.AreEqual(BrunoD.Of(bruno).HasTempExitRift, dstD.HasTempExitRift);
            Assert.AreEqual(BrunoD.Of(bruno).TempExitRiftPosition, dstD.TempExitRiftPosition);
            Assert.AreEqual(3, BrunoZipperMarkModifier.TotalStacks(dstEnemy));
            Assert.AreEqual(
                BrunoZipperMarkModifier.Of(enemy, bruno).DetonateGraceRemaining,
                BrunoZipperMarkModifier.Of(dstEnemy, dstBruno).DetonateGraceRemaining,
                1e-4f);
            Assert.IsNotNull(BrunoAllyPortalModifier.Of(dstAlly));
            Assert.IsTrue(dst.HasTrueSightAtPoint(enemy.Position, enemy.Team));
        }

        // ── Audit regressions ────────────────────────────────────────────────────

        [Test]
        public void Audit_BrunoQAndW_DealMagicalDamageRespectingMagicResistance()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(260f, 0f), 4000f, 330f);
            enemy.BaseMagicResistance = 0.50f;

            // Q hit + launch must respect 50% MR.
            var q = BrunoQ.Of(bruno);
            float expectedQ = sim.EstimateHitDamage(bruno, enemy, bruno.Agility * (q.HitDamageMultiplier + q.LaunchDamageMultiplier), magical: true);
            float hpBeforeQ = enemy.Health;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, q), enemy.Position)));
            StepSeconds(sim, 1.50f);
            Assert.AreEqual(hpBeforeQ - expectedQ, enemy.Health, 1.5f, "Bruno Q hit + launch must deal magical damage reduced by MR");

            // W kick must respect 50% MR.
            var w = BrunoW.Of(bruno);
            enemy.modifiers.Clear();
            enemy.Knockback = null;
            enemy.Position = bruno.Position + new Vector2(180f, 0f);
            float expectedW = sim.EstimateHitDamage(bruno, enemy, bruno.Agility * w.KickDamageMultiplier, magical: true);
            float hpBeforeW = enemy.Health;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, w), enemy.Position)));
            StepSeconds(sim, 0.28f); // riding along zipper toward enemy
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, q), enemy.Position)), "Q mid-ride must trigger W kick");
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(hpBeforeW - expectedW, enemy.Health, 1.5f, "Bruno W kick must deal magical damage reduced by MR");
        }

        [Test]
        public void Audit_BrunoT_VisibilityChecksTargetToCaster_NotCasterToTarget()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(220f, 0f), 3000f, 330f);
            var t = BrunoT.Of(bruno);
            int tIdx = AbilityIndex(bruno, t);

            // Launch enemy upward so IsAirborneTarget is true.
            sim.ApplyKnockback(enemy, bruno, Vector2.UnitX, 40f, 1.0f, height: 320f);
            sim.Step();
            Assert.IsTrue(BrunoT.IsAirborneTarget(sim, enemy));

            // 1. Invisible enemy (no True Sight for Bruno): Bruno T must NOT see/target them!
            sim.ApplyModifier<InvisibleModifier>(enemy, enemy, 5f);
            Assert.IsFalse(t.CanCast(sim, bruno), "Bruno T must NOT target an invisible enemy");
            Assert.IsFalse(sim.Apply(bruno, Order.Cast(tIdx, enemy.Position)));

            // 2. Visible enemy while Bruno himself is invisible: Bruno T MUST target them!
            enemy.modifiers.Clear();
            sim.ApplyModifier<InvisibleModifier>(bruno, bruno, 5f);
            Assert.IsTrue(t.CanCast(sim, bruno), "Invisible Bruno must still cast T onto a visible airborne enemy");
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(tIdx, enemy.Position)));
        }

        [Test]
        public void Audit_BrunoCombo_EarlyDeathCleansUpLongComboStunOnVictim()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(260f, 0f), 4000f, 330f, Loadouts.MetalBat);
            int gIdx = Loadouts.Slots(Loadouts.Bruno)[7];
            var combo = BrunoCombo.Of(bruno);

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIdx, enemy.Position)));
            StepSeconds(sim, 0.45f);
            Assert.AreEqual(BrunoComboStage.StandRush, combo.Stage);
            Assert.IsTrue(Simulation.IsEffectivelyStunned(enemy), "Victim must be stunned during StandRush");

            // Force-end Bruno's combo mid-StandRush (e.g. enemy counter-combo or forced abort) -> strips long StunModifier!
            sim.ForceEndHeroCombos(bruno);
            sim.Step();
            Assert.AreEqual(BrunoComboStage.None, combo.Stage);
            Assert.IsFalse(Simulation.IsEffectivelyStunned(enemy), "Aborted BrunoCombo must NOT leave victim stranded in an 8 s stun");
        }

        [Test]
        public void Audit_OldOpezdalMemories_StunDuringEnterDoesNotLeaveBrunoStunnedInsideHidden()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(400f, 0f), 2000f, 330f);
            Unlock(sim, bruno, BrunoTalents.OldOpezdalMemories);
            var d = BrunoD.Of(bruno);
            var p = PlacePortal(sim, bruno, new Vector2(60f, 0f));

            Assert.IsTrue(sim.Apply(bruno, Order.Interact(p.Position)));
            StepSeconds(sim, 0.12f);
            Assert.AreEqual(BrunoZipperPhase.Entering, d.Phase);

            // Apply a long 2.5 s basic stun while entering -> must be blocked so Bruno isn't stunned once Hidden!
            sim.ApplyModifier<StunModifier>(bruno, enemy, 2.5f);
            for (int i = 0; i < TestTime.Ticks(0.8f); i++)
            {
                sim.Step();
                if (d.Phase == BrunoZipperPhase.Hidden) break;
            }
            Assert.AreEqual(BrunoZipperPhase.Hidden, d.Phase);
            Assert.IsFalse(bruno.IsStunned, "Basic stun during Old opezdal memories Entering must not persist into Hidden");

            StepSeconds(sim, 0.25f);
            int qIdx = AbilityIndex(bruno, BrunoQ.Of(bruno));
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(qIdx, new Vector2(300f, 0f))), "Bruno must be able to exit via Q immediately");
            Assert.AreEqual(BrunoZipperPhase.Exiting, d.Phase);
        }

        [Test]
        public void Audit_ExitWUppercut_StandKeepsAimedStrikeSpotThroughSameTickTeleport()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var d = BrunoD.Of(bruno);
            var standCtrl = BrunoStandController.Of(bruno);

            var p1 = PlacePortal(sim, bruno, new Vector2(80f, 0f));
            bruno.Position = new Vector2(600f, 0f);
            var p2 = PlacePortal(sim, bruno, new Vector2(600f, 0f));
            bruno.Position = new Vector2(80f, 0f);

            EnterPortalUntilHidden(sim, bruno, p1);

            // Aim p2 and exit W offset 160 u east of p2 -> Stand must stay anchored near strike spot after Step()!
            var strikeAim = p2.Position + new Vector2(160f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Aim(p2.Position)));
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, BrunoW.Of(bruno)), strikeAim)));
            sim.Step();

            var stand = standCtrl.GetActiveStand(sim);
            Assert.IsNotNull(stand);
            Assert.Greater(standCtrl.AnchorOverrideRemaining, 0f, "FollowAfterDashes must NOT clear AnchorOverrideRemaining on F->W exit");
            Assert.Greater(stand.Position.X, p2.Position.X + 40f, "Sticky Fingers must stay forward at the aimed uppercut spot");
        }

        [Test]
        public void Audit_FreeTaxi_PortalEvictionEjectsAlly_AndCooldownResetsOnNextRound()
        {
            var sim = new Simulation();
            sim.StartMatch(new Vector2(-400f, 0f), new Vector2(400f, 0f), startRoundImmediately: true);
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var ally = sim.Spawn(0, new Vector2(80f, 0f), 2000f, 330f, Loadouts.Ikki);
            sim.Spawn(1, new Vector2(800f, 0f), 2000f, 330f);
            Unlock(sim, bruno, BrunoTalents.FreeTaxi);

            var p1 = PlacePortal(sim, bruno, new Vector2(80f, 0f));
            Assert.IsTrue(sim.Apply(ally, Order.Interact(p1.Position)));
            for (int i = 0; i < TestTime.Ticks(1.2f); i++)
            {
                sim.Step();
                if (BrunoAllyPortalModifier.Of(ally)?.Phase == BrunoAllyPortalPhase.Hidden) break;
            }
            Assert.AreEqual(BrunoAllyPortalPhase.Hidden, BrunoAllyPortalModifier.Of(ally)?.Phase);

            // Place 3 more portals so p1 is evicted -> ally must be ejected immediately and get cooldown!
            PlacePortal(sim, bruno, new Vector2(200f, 0f));
            PlacePortal(sim, bruno, new Vector2(300f, 0f));
            PlacePortal(sim, bruno, new Vector2(400f, 0f));
            Assert.IsNull(BrunoAllyPortalModifier.Of(ally), "Evicting oldest portal must eject Free taxi ally cleanly");
            Assert.IsFalse(ally.IsHiddenFromMap);
            Assert.IsNotNull(BrunoAllyPortalCooldownModifier.Of(ally), "Ejected ally must have cooldown");

            // End round & start Round 2 -> Free taxi personal cooldown must NOT carry over!
            sim.EndRound(0);
            sim.StartRound();
            Assert.IsNull(BrunoAllyPortalCooldownModifier.Of(ally), "Free taxi cooldown must clear on round reset");
        }

        [Test]
        public void Audit_UnzipYourAss_MirrorStandRedirectsToHero_AndEAppliesThreeSeparateMarksWithGrace()
        {
            var sim = new Simulation();
            var brunoA = SpawnBruno(sim, 0, Vector2.Zero);
            var brunoB = SpawnBruno(sim, 1, new Vector2(320f, 0f));
            Unlock(sim, brunoA, BrunoTalents.UnzipYourAss);

            // Summon enemy Sticky Fingers (SharesOwnerHealth = true).
            var standCtrlB = BrunoStandController.Of(brunoB);
            var standB = standCtrlB.SummonOrCommandStand(sim, brunoB, new Vector2(220f, 0f), -Vector2.UnitX,
                BrunoStandAction.Idle, 0f, 2f);
            Assert.IsNotNull(standB);
            Assert.IsTrue(standB.SharesOwnerHealth);

            // Applying marks onto enemy Stand must land on enemy hero, not the decoy Stand!
            BrunoZipperMarkModifier.ApplyMarks(sim, brunoA, standB, 2);
            Assert.AreEqual(0, BrunoZipperMarkModifier.TotalStacks(standB), "Marks must not attach to temporary Stand decoy");
            Assert.AreEqual(2, BrunoZipperMarkModifier.TotalStacks(brunoB), "Marks on enemy Stand must redirect to enemy Bruno");

            // Bruno E1 attaches 3 body zippers; popping E2 from 800 u away (>= 600 u!) fires 3 rips 0.1 s apart,
            // applying 3 separate Unzip your ass marks that MUST NOT explode 1-by-1 — they wait 0.5 s after the 3rd mark!
            brunoB.modifiers.Clear();
            brunoB.Health = 2000f;
            brunoB.Position = new Vector2(180f, 0f);
            var e = BrunoE.Of(brunoA);
            int eIdx = AbilityIndex(brunoA, e);
            Assert.IsTrue(sim.Apply(brunoA, Order.Cast(eIdx, new Vector2(360f, 0f))));
            StepSeconds(sim, 0.45f);
            Assert.IsNotNull(BrunoBodyZipperModifier.Of(brunoB, brunoA), "Bruno E pass-through must attach 3 body zippers");
            Assert.AreEqual(0, BrunoZipperMarkModifier.TotalStacks(brunoB), "Unzip marks apply on E2 rip explosions, not E1 dash");

            // Move Bruno to 800 u away (>= 600 u detonate threshold, <= 1050 u E2 UnzipRange) and trigger E2!
            brunoA.Position = brunoB.Position + new Vector2(800f, 0f);
            Assert.IsTrue(sim.Apply(brunoA, Order.Cast(eIdx, brunoB.Position)), "E2 must cast from 800 u");

            // Rip #1 (+0.08 s): 1 mark applied, must NOT explode immediately at 800 u!
            StepSeconds(sim, 0.08f);
            Assert.AreEqual(1, BrunoZipperMarkModifier.TotalStacks(brunoB), "Rip #1 must apply 1 separate Unzip mark without instant pop");

            // Rip #2 (+0.10 s): 2 marks stacked, still must NOT explode!
            StepSeconds(sim, 0.10f);
            Assert.AreEqual(2, BrunoZipperMarkModifier.TotalStacks(brunoB), "Rip #2 must stack to 2 Unzip marks without instant pop");

            // Rip #3 (+0.12 s): 3 marks stacked, body zipper gone, still waiting 0.5 s grace!
            StepSeconds(sim, 0.12f);
            Assert.IsNull(BrunoBodyZipperModifier.Of(brunoB, brunoA));
            Assert.AreEqual(3, BrunoZipperMarkModifier.TotalStacks(brunoB), "Rip #3 must stack to 3 Unzip marks before grace expires");

            // Still < 0.5 s since rip #3 -> must STILL hold all 3 marks.
            float hpBeforeDet = brunoB.Health;
            StepSeconds(sim, 0.30f);
            Assert.AreEqual(3, BrunoZipperMarkModifier.TotalStacks(brunoB), "Marks must not detonate before 0.5 s quiet window");
            Assert.AreEqual(hpBeforeDet, brunoB.Health, 1e-3f);

            // Once >= 0.5 s passes with no new marks applied, all 3 marks detonate together!
            float expectedMarkDmg = sim.EstimateHitDamage(brunoA, brunoB,
                3 * BrunoTalents.UnzipMarkDamagePerStackAgiMult * brunoA.Agility, magical: true);
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(0, BrunoZipperMarkModifier.TotalStacks(brunoB), "All 3 E marks must detonate together after 0.5 s pause");
            Assert.AreEqual(hpBeforeDet - expectedMarkDmg, brunoB.Health, 1.5f, "Combined 3-mark detonation must deal 3 * 0.50 * AGI");

            // Repeated marks applied every 0.25 s while Bruno is already >= 600 u away accumulate cleanly until 0.5 s silence.
            brunoB.Health = 2000f;
            for (int k = 1; k <= 4; k++)
            {
                BrunoZipperMarkModifier.ApplyMarks(sim, brunoA, brunoB, 1);
                StepSeconds(sim, 0.25f);
                Assert.AreEqual(k, BrunoZipperMarkModifier.TotalStacks(brunoB), $"Mark #{k} must accumulate while applied every 0.25 s");
                Assert.AreEqual(2000f, brunoB.Health, 1e-3f, "No single-mark premature detonation during 0.25 s cadence");
            }
            StepSeconds(sim, 0.30f); // 0.25 + 0.30 = 0.55 s since 4th mark -> all 4 detonate together!
            float expectedFour = sim.EstimateHitDamage(brunoA, brunoB,
                4 * BrunoTalents.UnzipMarkDamagePerStackAgiMult * brunoA.Agility, magical: true);
            Assert.AreEqual(0, BrunoZipperMarkModifier.TotalStacks(brunoB));
            Assert.AreEqual(2000f - expectedFour, brunoB.Health, 1.5f);
        }

        [Test]
        public void Audit_RandomBullshitGo_NoTargetItemHudClickPreservesCursorPortal()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(920f, 0f), 2000f, 330f);
            Unlock(sim, bruno, BrunoTalents.RandomBullshitGo);
            var d = BrunoD.Of(bruno);

            // p1 is near (0, 0), p2 is far at (900, 0).
            var p1 = PlacePortal(sim, bruno, new Vector2(60f, 0f));
            bruno.Position = new Vector2(400f, 0f);
            var p2 = PlacePortal(sim, bruno, new Vector2(900f, 0f));
            bruno.Position = new Vector2(60f, 0f);

            Assert.IsTrue(sim.TryAddItem(bruno, ItemId.DustOfAppearance));
            EnterPortalUntilHidden(sim, bruno, p1);

            // Aim cursor at p2, then click Dust HUD slot (which sends Point = default (0,0))!
            Assert.IsTrue(sim.Apply(bruno, Order.Aim(p2.Position)));
            Assert.AreEqual(p2.Id, d.SelectedExitZipperId);
            Assert.IsTrue(sim.Apply(bruno, Order.UseItem(0, default)));

            Assert.IsTrue(sim.HasTrueSightAtPoint(p2.Position, bruno.Team), "NoTarget Dust from HUD must fire at cursor-selected portal p2, not snap back to (0,0)");
            Assert.IsNotNull(DustRevealModifier.Of(enemy), "Enemy standing near p2 must be revealed by Dust cast from p2");
        }

        [Test]
        public void Audit_BrunoQActive_BlocksConcurrentSkillCasts()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(600f, 0f), 3000f, 330f);
            var q = BrunoQ.Of(bruno);
            var w = BrunoW.Of(bruno);
            var e = BrunoE.Of(bruno);
            var d = BrunoD.Of(bruno);
            var r = BrunoR.Of(bruno);
            var g = BrunoCombo.Of(bruno);

            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, q), enemy.Position)));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(BrunoQPhase.Extending, q.Phase);

            Assert.IsFalse(w.CanCast(sim, bruno), "W must be blocked while Q hook is active");
            Assert.IsFalse(e.CanCast(sim, bruno), "E must be blocked while Q hook is active");
            Assert.IsFalse(d.CanCast(sim, bruno), "F must be blocked while Q hook is active");
            Assert.IsFalse(r.CanCast(sim, bruno), "R must be blocked while Q hook is active");
            Assert.IsFalse(g.CanCast(sim, bruno), "G must be blocked while Q hook is active");
        }

        // ── White talents & calibrated combat stats ──────────────────────────────

        [Test]
        public void WhiteTalents_CapoAgility_LeaderResolve_And_NoCooldownReductions()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);

            Assert.AreEqual(52f, bruno.Strength, 1e-3f);
            Assert.AreEqual(66f, bruno.Agility, 1e-3f);
            Assert.AreEqual(54f, bruno.Intelligence, 1e-3f);
            Assert.AreEqual(2000f, bruno.MaxHealth, 1e-3f);
            Assert.AreEqual(330f, bruno.CurrentMoveSpeed, 1e-3f);
            Assert.AreEqual(0f, bruno.BaseMagicResistance, 1e-3f);

            // Snapshot every base ability cooldown before unlocking all 8 White talents.
            var baseCooldowns = new float[bruno.Abilities.Count];
            for (int i = 0; i < bruno.Abilities.Count; i++)
                baseCooldowns[i] = bruno.Abilities[i].Cooldown;

            Unlock(sim, bruno, BrunoTalents.CapoAgility);
            Assert.AreEqual(66f + BrunoTalents.CapoAgilityBonus, bruno.Agility, 1e-3f);

            Unlock(sim, bruno, BrunoTalents.LeaderResolve);
            Assert.AreEqual(2000f + BrunoTalents.LeaderResolveMaxHealthBonus, bruno.MaxHealth, 1e-3f);
            Assert.AreEqual(330f + BrunoTalents.LeaderResolveMoveSpeedBonus, bruno.CurrentMoveSpeed, 1e-3f);

            var stand = BrunoStandController.Of(bruno).SummonOrCommandStand(sim, bruno, new Vector2(100f, 0f),
                Vector2.UnitX, BrunoStandAction.Idle, 0f, 2f);
            Assert.IsNotNull(stand);
            Assert.AreEqual(bruno.MaxHealth, stand.MaxHealth, 1e-3f, "Sticky Fingers must sync LeaderResolve MaxHP");

            // Unlock all remaining White talents -> NO ability cooldown may decrease.
            for (int node = 0; node < TalentCatalog.WhiteCount; node++)
                if (!bruno.HasTalent(node)) Unlock(sim, bruno, node);
            for (int i = 0; i < bruno.Abilities.Count; i++)
                Assert.AreEqual(baseCooldowns[i], bruno.Abilities[i].Cooldown, 1e-3f,
                    $"White talents must NOT alter cooldown of ability index {i}");

            // Reset restores base stats cleanly.
            sim.ResetTalents(bruno);
            Assert.AreEqual(66f, bruno.Agility, 1e-3f);
            Assert.AreEqual(2000f, bruno.MaxHealth, 1e-3f);
            Assert.AreEqual(330f, bruno.CurrentMoveSpeed, 1e-3f);
        }

        [Test]
        public void WhiteTalents_LongZipperArm_SwiftZipperGlide_And_CleanSplit()
        {
            // 1. LongZipperArm: Q reaches 1080 u (past base 950 u) with boosted hit multiplier.
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var q = BrunoQ.Of(bruno);
            var enemy = sim.Spawn(1, new Vector2(1080f, 0f), 4000f, 330f);

            Unlock(sim, bruno, BrunoTalents.LongZipperArm);
            Assert.AreEqual(q.CastRange + BrunoTalents.LongZipperQRangeBonus, q.EffectiveCastRange(bruno), 1e-3f);
            Assert.AreEqual(q.ProjectileSpeed + BrunoTalents.LongZipperQSpeedBonus, q.EffectiveProjectileSpeed(bruno), 1e-3f);
            Assert.AreEqual(q.HitDamageMultiplier + BrunoTalents.LongZipperQHitAgiBonus, q.EffectiveHitDamageMultiplier(bruno), 1e-3f);

            float expectedQ = sim.EstimateHitDamage(bruno, enemy,
                bruno.Agility * (q.EffectiveHitDamageMultiplier(bruno) + q.LaunchDamageMultiplier), magical: true);
            float hpBeforeQ = enemy.Health;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, q), enemy.Position)));
            StepSeconds(sim, 1.80f);
            Assert.AreEqual(hpBeforeQ - expectedQ, enemy.Health, 1.5f, "LongZipperArm Q must hit at 1080 u with boosted damage");

            // 2. SwiftZipperGlide: W track extends to 1300 u, dash speed 2500, kick damage +0.40x AGI.
            var w = BrunoW.Of(bruno);
            Unlock(sim, bruno, BrunoTalents.SwiftZipperGlide);
            Assert.AreEqual(w.TrackLength + BrunoTalents.SwiftGlideWTrackLengthBonus, w.EffectiveTrackLength(bruno), 1e-3f);
            Assert.AreEqual(w.DashSpeed + BrunoTalents.SwiftGlideWDashSpeedBonus, w.EffectiveDashSpeed(bruno), 1e-3f);
            Assert.AreEqual(w.KickDamageMultiplier + BrunoTalents.SwiftGlideWKickAgiBonus, w.EffectiveKickDamageMultiplier(bruno), 1e-3f);

            bruno.Position = Vector2.Zero;
            enemy.modifiers.Clear();
            enemy.Knockback = null;
            enemy.Position = new Vector2(260f, 0f);
            float expectedW = sim.EstimateHitDamage(bruno, enemy, bruno.Agility * w.EffectiveKickDamageMultiplier(bruno), magical: true);
            float hpBeforeW = enemy.Health;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, w), new Vector2(1200f, 0f))));
            StepSeconds(sim, 0.25f);
            Assert.AreEqual(w.EffectiveTrackLength(bruno), Vector2.Distance(w.TrackStart, w.TrackEnd), 5f,
                "SwiftZipperGlide track must span 1300 u");
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, q), enemy.Position)), "Q mid-ride triggers boosted W kick");
            StepSeconds(sim, 0.55f);
            Assert.AreEqual(hpBeforeW - expectedW, enemy.Health, 1.5f, "SwiftZipperGlide kick must deal boosted magical damage");

            // 3. CleanSplit: E dash distance 450 u, E2 rip +0.45x AGI, slow 2.2 s.
            var e = BrunoE.Of(bruno);
            Unlock(sim, bruno, BrunoTalents.CleanSplit);
            Assert.AreEqual(e.DashDistance + BrunoTalents.CleanSplitEDashDistanceBonus, e.EffectiveDashDistance(bruno), 1e-3f);
            Assert.AreEqual(e.RipDamageMultiplier + BrunoTalents.CleanSplitE2RipAgiBonus, e.EffectiveRipDamageMultiplier(bruno), 1e-3f);
            Assert.AreEqual(e.RipSlowDuration + BrunoTalents.CleanSplitE2SlowDurationBonus, e.EffectiveRipSlowDuration(bruno), 1e-3f);

            bruno.Position = Vector2.Zero;
            enemy.modifiers.Clear();
            enemy.Knockback = null;
            enemy.Position = new Vector2(220f, 0f);
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, e), new Vector2(500f, 0f))));
            StepSeconds(sim, 0.50f);
            Assert.Greater(bruno.Position.X, 415f, "CleanSplit E must dash ~450 u");
            Assert.IsNotNull(BrunoBodyZipperModifier.Of(enemy, bruno));

            float expectedRip = sim.EstimateHitDamage(bruno, enemy, bruno.Agility * e.EffectiveRipDamageMultiplier(bruno), magical: true);
            float hpBeforeRip = enemy.Health;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, e), enemy.Position)));
            StepSeconds(sim, 0.35f);
            Assert.AreEqual(hpBeforeRip - expectedRip, enemy.Health, 1.5f, "CleanSplit E2 must deal boosted rip damage across all 3 rifts");
            var slow = BrunoZipperRipSlowModifier.Of(enemy, bruno);
            Assert.IsNotNull(slow);
            Assert.Greater(slow.Remaining, 1.95f, "CleanSplit E2 must apply 2.2 s slow");
        }

        [Test]
        public void WhiteTalents_SteadfastBarrier_DeepPocket_And_RelentlessAri()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var barrier = BrunoStandBarrier.Of(bruno);
            var d = BrunoD.Of(bruno);
            var r = BrunoR.Of(bruno);
            var t = BrunoT.Of(bruno);
            var arr = BrunoTArrivederci.Of(bruno);

            // 1. SteadfastBarrier: barrier 25% -> 35% MaxHP, regen 6% -> 9%/s.
            Assert.AreEqual(500f, barrier.MaxBarrier(bruno), 1e-2f);
            Unlock(sim, bruno, BrunoTalents.SteadfastBarrier);
            Assert.AreEqual(700f, barrier.MaxBarrier(bruno), 1e-2f);
            Assert.AreEqual(9.0f, barrier.EffectiveRegenPercentPerSec(bruno), 1e-4f);

            // 2. DeepPocket: 4 max portals & 4 cast charges, 2400 link range, +0.35x F->W / F->E / AreYouPrepared finisher, eviction on reset.
            Assert.AreEqual(3, d.EffectiveMaxCharges(bruno));
            Assert.AreEqual(3, d.Charges);
            Unlock(sim, bruno, BrunoTalents.DeepPocket);
            Assert.AreEqual(4, d.EffectiveMaxZippers(bruno));
            Assert.AreEqual(4, d.EffectiveMaxCharges(bruno));
            Assert.AreEqual(4, d.Charges, "Unlocking DeepPocket must immediately grant +1 F charge (3 -> 4)");
            Assert.AreEqual((4, 4), d.SlotCounter(bruno));
            Assert.AreEqual(2400f, d.EffectiveLinkMaxRange(bruno), 1e-2f);
            Assert.AreEqual(d.UppercutDamageMultiplier + BrunoTalents.DeepPocketExitDamageAgiBonus, d.EffectiveUppercutDamageMultiplier(bruno), 1e-3f);
            Assert.AreEqual(d.GrabDamageMultiplier + BrunoTalents.DeepPocketExitDamageAgiBonus, d.EffectiveGrabDamageMultiplier(bruno), 1e-3f);
            Assert.AreEqual(BrunoTalents.AreYouPreparedFinisherAgiMult + BrunoTalents.DeepPocketExitDamageAgiBonus,
                d.EffectiveAreYouPreparedFinisherMultiplier(bruno), 1e-3f);

            PlacePortal(sim, bruno, new Vector2(0f, 0f));
            Assert.AreEqual(3, d.Charges);
            bruno.Position = new Vector2(2260f, 0f);
            PlacePortal(sim, bruno, new Vector2(2300f, 0f));
            Assert.AreEqual(2, d.Charges);
            Assert.IsTrue(d.ArePortalsLinked(bruno), "DeepPocket must link portals 2300 u apart (<= 2400 u)");
            bruno.Position = new Vector2(200f, 0f);
            PlacePortal(sim, bruno, new Vector2(200f, 0f));
            Assert.AreEqual(1, d.Charges);
            bruno.Position = new Vector2(400f, 0f);
            PlacePortal(sim, bruno, new Vector2(400f, 0f));
            Assert.AreEqual(0, d.Charges, "Placing 4 portals with DeepPocket spends all 4 charges");
            Assert.AreEqual(4, d.PortalCount, "DeepPocket must allow 4 simultaneous portals");

            // 3. RelentlessAri: R +15% damage, T & Arrivederci +150 radius & +0.40x AGI slam/finisher.
            Unlock(sim, bruno, BrunoTalents.RelentlessAri);
            Assert.AreEqual(r.BarrageHitDamageMultiplier * BrunoTalents.RelentlessAriRDamageMultiplier,
                r.EffectiveBarrageHitDamageMultiplier(bruno), 1e-4f);
            Assert.AreEqual(r.FinisherDamageMultiplier * BrunoTalents.RelentlessAriRDamageMultiplier,
                r.EffectiveFinisherDamageMultiplier(bruno), 1e-4f);
            Assert.AreEqual(t.CastRadius + BrunoTalents.RelentlessAriTSearchRadiusBonus, t.EffectiveCastRadius(bruno), 1e-2f);
            Assert.AreEqual(arr.CastRadius + BrunoTalents.RelentlessAriTSearchRadiusBonus, arr.EffectiveCastRadius(bruno), 1e-2f);

            var enemy = sim.Spawn(1, bruno.Position + new Vector2(660f, 0f), 3000f, 330f);
            sim.ApplyKnockback(enemy, bruno, Vector2.UnitX, 20f, 1.0f, height: 300f);
            sim.Step();
            Assert.IsTrue(t.CanCast(sim, bruno), "RelentlessAri must allow Bruno T onto airborne enemy at 660 u (<= 700 u)");
            float expectedT = sim.EstimateHitDamage(bruno, enemy, bruno.Agility * t.EffectiveSlamDamageMultiplier(bruno), magical: true);
            float hpBeforeT = enemy.Health;
            Assert.IsTrue(sim.Apply(bruno, Order.Cast(AbilityIndex(bruno, t), enemy.Position)));
            StepSeconds(sim, 1.20f);
            Assert.AreEqual(hpBeforeT - expectedT, enemy.Health, 1.5f, "RelentlessAri T must deal boosted slam damage");

            // Talent reset evicts excess 4th portal and trims max charges back to 3.
            d.Charges = 4;
            d.ChargeRestoreRemaining = 0f;
            sim.ResetTalents(bruno);
            Assert.AreEqual(3, d.PortalCount, "Resetting DeepPocket must trim active portals back to 3");
            Assert.AreEqual(3, d.EffectiveMaxCharges(bruno));
            Assert.AreEqual(3, d.Charges, "Resetting DeepPocket must clamp F charges back to 3");
        }

        [Test]
        public void Audit_BrunoCombo_CooldownIs240s_AndDamageRespectsMagicResistance()
        {
            float RunFullComboDamage(float enemyMagicResist)
            {
                var sim = new Simulation();
                var bruno = SpawnBruno(sim, 0, Vector2.Zero);
                var enemy = sim.Spawn(1, new Vector2(300f, 0f), 5000f, 330f, Loadouts.MetalBat);
                enemy.BaseMagicResistance = enemyMagicResist;
                var combo = BrunoCombo.Of(bruno);
                Assert.AreEqual(240f, combo.Cooldown, 1e-3f, "Bruno G combo cooldown must be calibrated to 240 s");
                int gIdx = Loadouts.Slots(Loadouts.Bruno)[7];
                Assert.IsTrue(sim.Apply(bruno, Order.Cast(gIdx, enemy.Position)));
                StepSeconds(sim, 12.0f);
                Assert.AreEqual(BrunoComboStage.None, combo.Stage);
                return 5000f - enemy.Health;
            }

            float dmgNoMr = RunFullComboDamage(0f);
            float dmgHalfMr = RunFullComboDamage(0.50f);
            Assert.Greater(dmgNoMr, 650f, "Calibrated G combo at 66 AGI must deal ~726 raw damage (11.0x AGI)");
            Assert.AreEqual(dmgNoMr * 0.50f, dmgHalfMr, 4.0f, "Bruno G combo must deal magical damage reduced by MR");
        }

        [Test]
        public void MergeAudit_Red2BlocksMegaTeleportItems_AllowsMegaPigFromPortal_AndDeathRecapAttributesBrunoModifiers()
        {
            // 1. Red 2 (Random bullshit go) blocks MegaBlinkShroom & MegaShadowGuard while hidden, but casts MegaPigShroom from cursor portal.
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(1000f, 0f), 2000f, 330f, Loadouts.Ikki);
            Unlock(sim, bruno, BrunoTalents.RandomBullshitGo);
            var d = BrunoD.Of(bruno);

            var p1 = PlacePortal(sim, bruno, new Vector2(60f, 0f));
            bruno.Position = new Vector2(400f, 0f);
            var p2 = PlacePortal(sim, bruno, new Vector2(900f, 0f));
            bruno.Position = new Vector2(60f, 0f);

            Assert.IsTrue(sim.TryAddItem(bruno, ItemId.MegaBlinkShroom));
            Assert.IsTrue(sim.TryAddItem(bruno, ItemId.MegaShadowGuard));
            Assert.IsTrue(sim.TryAddItem(bruno, ItemId.MegaPigShroom));
            EnterPortalUntilHidden(sim, bruno, p1);

            Assert.IsFalse(d.CanCastItemWhileHidden(sim, bruno, ItemId.MegaBlinkShroom));
            Assert.IsFalse(d.CanCastItemWhileHidden(sim, bruno, ItemId.MegaShadowGuard));
            Assert.IsTrue(d.CanCastItemWhileHidden(sim, bruno, ItemId.MegaPigShroom));
            Assert.IsFalse(sim.Apply(bruno, Order.UseItem(0, p2.Position)));
            Assert.IsFalse(sim.Apply(bruno, Order.UseItem(1, p2.Position)));

            Assert.IsTrue(sim.Apply(bruno, Order.Aim(p2.Position)));
            Assert.IsTrue(sim.Apply(bruno, Order.UseItem(2, new Vector2(1200f, 0f))));
            Assert.AreEqual(1, sim.Projectiles.Count, "MegaPigShroom cast from portal must spawn projectile");
            Assert.Less(Vector2.Distance(sim.Projectiles[0].Position, p2.Position), 60f,
                "MegaPigShroom must launch from cursor-selected portal p2");

            // 2. BrunoE staggered rifts + UnzipYourAss mark detonation attribute to Bruno's abilities in DeathRecap, not Unknown.
            var sim2 = new Simulation();
            var b2 = SpawnBruno(sim2, 0, Vector2.Zero);
            var victim = sim2.Spawn(1, new Vector2(180f, 0f), 190f, 330f, Loadouts.Ikki);
            Unlock(sim2, b2, BrunoTalents.UnzipYourAss);
            var b2E = BrunoE.Of(b2);
            var b2D = BrunoD.Of(b2);
            int eIdx = AbilityIndex(b2, b2E);
            int dIdx = AbilityIndex(b2, b2D);

            // Attach body zippers via BrunoE pass-through, move >600 u away so E2 rifts + UnzipYourAss marks kill victim!
            Assert.IsTrue(sim2.Apply(b2, Order.Cast(eIdx, new Vector2(360f, 0f))));
            StepSeconds(sim2, 0.45f);
            Assert.IsNotNull(BrunoBodyZipperModifier.Of(victim, b2));
            victim.Position = new Vector2(1100f, 0f);
            StepSeconds(sim2, 3.5f);
            Assert.IsFalse(victim.IsAlive);
            Assert.IsTrue(victim.DeathRecap.HasData);
            bool sawBrunoE = false;
            bool sawBrunoMarks = false;
            for (int i = 0; i < victim.DeathRecap.Entries.Count; i++)
            {
                var entry = victim.DeathRecap.Entries[i];
                if (entry.SourceKind == DeathRecapSourceKind.HeroAbility && entry.SourceIndex == eIdx) sawBrunoE = true;
                if (entry.SourceKind == DeathRecapSourceKind.HeroAbility && entry.SourceIndex == dIdx) sawBrunoMarks = true;
                Assert.AreNotEqual(DeathRecapSourceKind.Unknown, entry.SourceKind, "Bruno modifier damage must not appear as Unknown in DeathRecap");
            }
            Assert.IsTrue(sawBrunoE, "DeathRecap must attribute BrunoE / E2 staggered rifts to BrunoE");
            Assert.IsTrue(sawBrunoMarks, "DeathRecap must attribute UnzipYourAss mark detonation to BrunoD");
        }

        [Test]
        public void MergeAudit_SharedHealthStandHit_RecordsDeathRecapOnBruno_AndRinFieldInteractsCleanlyWithBrunoQAndF()
        {
            var sim = new Simulation();
            var bruno = SpawnBruno(sim, 0, Vector2.Zero);
            var enemy = sim.Spawn(1, new Vector2(320f, 0f), 2000f, 330f, Loadouts.Ikki);

            // 1. Killing Bruno via Sticky Fingers (SharesOwnerHealth) must populate Bruno's DeathRecap!
            var stand = BrunoStandController.Of(bruno).SummonOrCommandStand(sim, bruno, new Vector2(120f, 0f),
                Vector2.UnitX, BrunoStandAction.Idle, 0f, 5f);
            Assert.IsNotNull(stand);
            bruno.Health = 100f;
            sim.SyncSharedCompanionHealth(bruno);
            sim.ApplyDamage(enemy, stand, 500f);
            Assert.IsFalse(bruno.IsAlive);
            Assert.IsTrue(bruno.DeathRecap.HasData, "Fatal hit onto Sticky Fingers must record DeathRecap on Bruno");
            Assert.AreEqual(enemy.Id, bruno.DeathRecap.KillerHeroId);

            // 2. Upgraded Rin Bounded Field blocks BrunoQ projectile cleanly (BrunoQ retracts, never stuck Extending).
            var sim2 = new Simulation();
            var b2 = SpawnBruno(sim2, 0, new Vector2(-600f, 0f));
            var e2 = sim2.Spawn(1, new Vector2(0f, 0f), 2000f, 330f, Loadouts.Ikki);
            var rin2 = sim2.SpawnMaster(e2, Loadouts.Rin);
            rin2.MasterUpgraded = true;
            var rinField = RinBoundedField.Of(rin2);
            Assert.IsTrue(sim2.Apply(rin2, Order.Cast(4, e2.Position).WithMaster()));
            StepSeconds(sim2, 0.55f);
            Assert.IsTrue(rinField.FieldActive, "Rin F bounded field must deploy");

            var q2 = BrunoQ.Of(b2);
            Assert.IsTrue(sim2.Apply(b2, Order.Cast(AbilityIndex(b2, q2), e2.Position)));
            StepSeconds(sim2, 0.90f);
            Assert.AreEqual(BrunoQPhase.None, q2.Phase, "Blocked BrunoQ projectile must retract cleanly back to None");
            Assert.AreEqual(2000f, e2.Health, 1e-3f, "Upgraded Rin field must block exterior LVL 1 BrunoQ projectile");
        }
    }
}

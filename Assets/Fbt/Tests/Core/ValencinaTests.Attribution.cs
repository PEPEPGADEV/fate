using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using static Fbt.Core.Tests.TestTime;

namespace Fbt.Core.Tests
{
    /// <summary>Delayed enemy strikes against her precognition, and what a stun or a death leaves of her chains.</summary>
    public sealed partial class ValencinaTests
    {
        Unit Spawn(string loadout, float x) => sim.Spawn(1, new Vector2(x, 0f), 5000f, 350f, loadout);

        [Test]
        public void LiShuwenR_HasNoLevel_AndIsNotEvaded()
        {
            var li = Spawn(Loadouts.LiShuwen, 300f);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, v.Id, v.Position)));
            Until(() => v.Health < v.MaxHealth);
            Assert.AreEqual(29, d.Eye, "One cast costs the eye once.");
            float first = v.Health;
            Run(1.5);
            Assert.Less(v.Health, first, "The later strikes land too.");
            Assert.AreEqual(29, d.Eye);
        }

        [Test]
        public void LiShuwenR_HasNoLevel_AndIsNotReadByE()
        {
            var li = Spawn(Loadouts.LiShuwen, 300f);
            Assert.IsTrue(sim.Apply(li, Order.CastOn(3, v.Id, v.Position)));
            Until(() => li.LastExecuteTick >= 0);
            Press(E);
            Run(1.5);
            Assert.Less(v.Health, v.MaxHealth);
        }

        // Hit 1 and 2 are LVL 2, hit 3 is LVL 3: above the read even when it is the first contact.
        [TestCase(false, true)]
        [TestCase(true, false)]
        public void LeiHengE_IsReadByTheLevelOfTheHitThatLands(bool onlyThird, bool read)
        {
            var lei = Spawn(Loadouts.LeiHeng, 260f);
            if (onlyThird) v.Position = new Vector2(0f, 3000f);
            Assert.IsTrue(sim.Apply(lei, Order.Cast(5, Vector2.Zero)));
            var e = LeiHengE.Of(lei);
            if (onlyThird)
            {
                Until(() => e.Stage == LeiHengEStage.Hit3Coil);
                v.Position = lei.Position + Simulation.SafeForward(lei) * 150f;
            }
            else Until(() => e.Stage == LeiHengEStage.None && lei.CastRemaining <= 0.1f);
            Press(E);
            Run(0.6);
            if (read) Assert.AreEqual(v.MaxHealth, v.Health);
            else Assert.Less(v.Health, v.MaxHealth);
        }

        [Test]
        public void LeiHengRLanding_IsNotAWeakPoke()
        {
            var lei = Spawn(Loadouts.LeiHeng, 500f);
            Assert.IsTrue(sim.Apply(lei, Order.Cast(6, Vector2.Zero)));
            Run(2);
            Assert.Less(v.Health, v.MaxHealth);
        }

        [TestCase(Q, false)]
        [TestCase(W, false)]
        [TestCase(F, false)]
        [TestCase(D, false)]
        [TestCase(R, true)]
        public void AStun_DropsTheOpenFollowUp_ExceptOfR(int skill, bool keeps)
        {
            OpenChain(skill);
            sim.ApplyModifier<StunModifier>(v, enemy, 0.2f);
            sim.Step();
            Assert.AreEqual(keeps, ChainOpen(skill));
            Assert.AreEqual(keeps, d.Rhythm != ValencinaRhythmChain.None);
        }

        [Test]
        public void DeathInAGoldenPass_LeavesNoStrikeFlags()
        {
            var pass = Coniglio.Recast;
            pass.Golden = true;
            sim.ApplyDamage(enemy, v, 100000f);
            Assert.IsFalse(v.IsAlive);
            Assert.IsFalse(pass.Golden);
        }

        [Test]
        public void RoundReset_InsideCervoWithABurntEye_RaisesNoOverheat()
        {
            Press(D);
            sim.Step();
            d.Eye = 0;
            int before = sim.Events.Count;
            d.OnRoundReset(sim, v);
            Assert.IsFalse(d.Overheated);
            Assert.AreEqual(before, sim.Events.Count, "No overheat cue.");
        }

        // A counter stance stuns him out of the skill; a read does not, but the reader is neither launched nor marked.
        [TestCase(false)]
        [TestCase(true)]
        public void ZenitsuR_NeitherLaunchesNorMarks_ACounterOrHerRead(bool herself)
        {
            enemy.Position = new Vector2(0f, 4000f);
            v.Position = herself ? Vector2.Zero : new Vector2(0f, -4000f);
            var zen = Spawn(Loadouts.Zenitsu, 500f);
            Unit target = v;
            if (!herself)
            {
                target = sim.Spawn(0, Vector2.Zero, 5000f, 350f, Loadouts.LiShuwen);
                sim.AddTalentCurrency(target, TalentTier.Red, 1);
                sim.UnlockTalent(target, LiShuwenTalents.GrandmasterFlow);
            }
            Assert.IsTrue(sim.Apply(zen, Order.Cast(7, target.Position)));
            Run(3);
            Assert.IsTrue(sim.Apply(target, Order.Cast(herself ? E : 4, zen.Position)));
            if (zen.Casting != null) sim.Apply(zen, Order.Cast(7, target.Position));
            Run(0.4);
            Assert.AreEqual(target.MaxHealth, target.Health, "The hit was answered.");
            Assert.Less(ZenitsuR.Of(zen).LastAirTick, 0);
            Assert.IsFalse(ZenitsuD.Of(zen).HasMark(target.Id));
        }

        /// <summary>Synthetic LVL 1 enemy G Combo hit for testing every regular-skill defense against combos.</summary>
        sealed class ComboPoke : Ability
        {
            public int Level = 1;
            public float Damage = 100f;
            public override bool IsCombo => true;
            public override int BaseCombatLevel => Level;
            public override bool HasCombatLevel => true;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                foreach (var u in sim.Units)
                {
                    if (!sim.CanHitEnemy(caster, u)) continue;
                    sim.ApplyDamage(caster, u, Damage);
                }
            }
        }

        /// <summary>Synthetic LVL 1 enemy G Combo dash for testing IClashEvader / Contrappunto / Foresight against combos.</summary>
        sealed class ComboRush : Ability
        {
            public DashEnd? Ended;
            public int Level = 1;
            public override bool IsCombo => true;
            public override int BaseCombatLevel => Level;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target) =>
                sim.StartDash(caster, this, caster.Position + new Vector2(-500f, 0f), 1400f,
                    new DashParams { Duration = 500f / 1400f, HitRadius = 110f, ForwardRadius = -1f, CollisionRadius = 100f, Level = Level });

            protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target) => sim.ApplyDamage(caster, target, 100f);
            protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason) => Ended = reason;
        }

        /// <summary>Two-hit LVL 1 skill with a follow-up stun on the same tick.</summary>
        sealed class DoublePoke : Ability
        {
            public int Level = 1;
            public float HitDamage = 100f;
            public float Stun = 1f;
            public override int BaseCombatLevel => Level;
            public override bool HasCombatLevel => true;

            protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
            {
                foreach (var u in sim.Units)
                {
                    if (!sim.CanHitEnemy(caster, u)) continue;
                    sim.ApplyDamage(caster, u, HitDamage);
                    sim.ApplyDamage(caster, u, HitDamage);
                    if (Stun > 0f) sim.ApplyModifier<StunModifier>(u, caster, Stun);
                }
            }
        }

        static int IndexOf<T>(Unit unit) where T : Ability
        {
            for (int i = 0; i < unit.Abilities.Count; i++)
                if (unit.Abilities[i] is T) return i;
            return -1;
        }

        [Test]
        public void RegularSkills_CannotEvadeReadSlipCounterOrOutlast_EnemyGCombos()
        {
            // 1) Real VespaCombo vs ValencinaE (even with read tier bumped to 5).
            {
                SetUp();
                enemy.Position = new Vector2(0f, 4000f);
                var vespa = Spawn(Loadouts.Vespa, 300f);
                int gIdx = IndexOf<VespaCombo>(vespa);
                Assert.GreaterOrEqual(gIdx, 0);
                SetReadLevel(Read, 5);
                typeof(ValencinaE).GetProperty(nameof(ValencinaE.Window)).SetValue(Read, 2f);
                Press(E);
                sim.Step();
                Assert.IsTrue(sim.Apply(vespa, Order.Cast(gIdx, v.Position)));
                bool captured = false;
                for (int i = 0; i < Ticks(1.5); i++)
                {
                    sim.Step();
                    if (VespaCombo.Of(vespa).VictimId == v.Id) { captured = true; break; }
                }
                Assert.IsTrue(captured, "Valencina E must never read or block Vespa G Combo.");
                Assert.AreEqual(0f, Read.SlashRemaining, "E must not gain a read empowerment from an enemy G Combo.");
                Assert.AreEqual(0, d.Future, "E must not gain AF from an enemy G Combo.");
            }

            // 2) Real LeiHengCombo vs D Foresight and unbreakable R.
            {
                SetUp();
                enemy.Position = new Vector2(0f, 4000f);
                var lei = Spawn(Loadouts.LeiHeng, 320f);
                int gIdx = IndexOf<LeiHengCombo>(lei);
                Assert.GreaterOrEqual(gIdx, 0);
                Press(D, lei.Position);
                sim.Step();
                Press(D, lei.Position);
                Assert.IsTrue(d.Foreseeing);
                Assert.IsTrue(sim.Apply(lei, Order.Cast(gIdx, v.Position)));
                bool captured = false;
                for (int i = 0; i < Ticks(1.5); i++)
                {
                    sim.Step();
                    if (LeiHengCombo.Of(lei).VictimId == v.Id) { captured = true; break; }
                }
                Assert.IsTrue(captured, "D Foresight must never slip past Lei Heng G Combo.");
                Assert.AreEqual(0, d.Slips);
            }

            {
                SetUp();
                enemy.Position = new Vector2(0f, 4000f);
                var lei = Spawn(Loadouts.LeiHeng, 320f);
                int gIdx = IndexOf<LeiHengCombo>(lei);
                Assert.IsTrue(sim.Apply(lei, Order.Cast(gIdx, v.Position)));
                Press(R, lei.Position);
                bool captured = false;
                for (int i = 0; i < Ticks(1.5); i++)
                {
                    sim.Step();
                    if (LeiHengCombo.Of(lei).VictimId == v.Id) { captured = true; break; }
                }
                Assert.IsTrue(captured, "Non-combo unbreakable R must not stay unbreakable against Lei Heng G Combo.");
            }

            // 3) Synthetic LVL 1 enemy G Combo: passive graze, E read, D Foresight, active Counter, and Contrappunto all fail.
            {
                // Passive graze must not reduce LVL 1 enemy combo.
                SetUp();
                enemy.AddAbility(new ComboPoke { Level = 1, Damage = 100f });
                int cpIdx = enemy.Abilities.Count - 1;
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(cpIdx, v.Position)));
                sim.Step();
                Assert.AreEqual(1900f, v.Health, 0.01f, "Passive graze must never reduce an enemy G Combo.");
                Assert.AreEqual(29, d.Eye, "Enemy G Combo deals normal taken-hit eye loss, not graze eye loss.");

                // E read must not intercept LVL 1 enemy combo.
                SetUp();
                enemy.AddAbility(new ComboPoke { Level = 1, Damage = 100f });
                cpIdx = enemy.Abilities.Count - 1;
                Press(E);
                sim.Step();
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(cpIdx, v.Position)));
                sim.Step();
                Assert.AreEqual(1900f, v.Health, 0.01f, "E must never read an enemy G Combo.");
                Assert.AreEqual(0f, Read.SlashRemaining);

                // D Foresight must not slip LVL 1 enemy combo.
                SetUp();
                enemy.AddAbility(new ComboPoke { Level = 1, Damage = 100f });
                cpIdx = enemy.Abilities.Count - 1;
                LungeForeseeing();
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(cpIdx, v.Position)));
                sim.Step();
                Assert.AreEqual(1900f, v.Health, 0.01f, "Foresight must never slip an enemy G Combo.");
                Assert.AreEqual(0, d.Slips);

                // Active Counter frames (Q windup) must not counter/tie LVL 1 enemy combo.
                SetUp();
                enemy.AddAbility(new ComboPoke { Level = 1, Damage = 100f });
                cpIdx = enemy.Abilities.Count - 1;
                Press(Q);
                Until(() => v.Casting != null && v.CastRemaining <= d.CounterBefore - 0.02f);
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(cpIdx, v.Position)));
                sim.Step();
                Assert.AreEqual(1900f, v.Health, 0.01f, "Active Counter must never negate an enemy G Combo.");
                Assert.AreEqual(0, d.Future);

                // Contrappunto dash clash must not evade/read LVL 1 enemy combo dash.
                SetUp();
                Learn(sim, v, ValencinaTalents.Contrappunto);
                OpenChain(Q);
                enemy.Position = v.Position + new Vector2(450f, 0f);
                enemy.AddAbility(new ComboRush { Level = 1 });
                int crIdx = enemy.Abilities.Count - 1;
                PressGolden(E, enemy.Position);
                Until(() => v.Dash != null);
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(crIdx, v.Position)));
                Run(0.3);
                Assert.AreEqual(0f, Read.SlashRemaining, "Contrappunto must never read an enemy G Combo dash.");
            }
        }

        [Test]
        public void MasterSkills_AndReactionCharms_AreNeverIntercepted_AndNeverBurnEye()
        {
            // 1) Master Push Seal (SealRecoveryBurst, slot 2).
            {
                SetUp();
                var rin = sim.SpawnMaster(enemy, Loadouts.Rin);
                enemy.Position = new Vector2(150f, 0f);
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(2, Vector2.Zero).WithMaster()));
                sim.Step();
                Assert.IsTrue(v.IsStunned, "Master push seal must stun Valencina.");
                Assert.IsNotNull(v.Knockback, "Master push seal must knock back Valencina.");
                Assert.AreEqual(30, d.Eye, "Master push seal must never burn Eye.");
            }

            // 2) Master Rin Bounded Field boundary detonation (slot 4).
            {
                SetUp();
                var rin = sim.SpawnMaster(enemy, Loadouts.Rin);
                enemy.BaseIntelligence = 60f;
                enemy.Position = Vector2.Zero;
                var field = RinBoundedField.Of(rin);
                v.Position = new Vector2(field.FieldRadius - 80f, 0f);
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(4, Vector2.Zero).WithMaster()));
                Run(field.CastTime + 0.05);
                Assert.IsTrue(field.FieldActive);
                // Walk/dash straight into the crystal rim to detonate it.
                Press(W, new Vector2(field.FieldRadius + 500f, 0f));
                Until(() => v.Health < v.MaxHealth, 1.5);
                Assert.AreEqual(30, d.Eye, "Master Rin field detonation must never burn Eye.");
                Assert.AreEqual(0f, Read.SlashRemaining);
            }

            // 3) Master Ilyasviel HeraclesCharge roar/charge (slot 8, upgraded).
            {
                SetUp();
                var ilya = sim.SpawnMaster(enemy, Loadouts.Ilyasviel);
                ilya.MasterUpgraded = true;
                enemy.BaseStrength = 60f;
                enemy.Position = new Vector2(180f, 0f);
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(8, v.Position).WithMaster()));
                var hc = HeraclesCharge.Of(ilya);
                Run(hc.HoldTime + HeraclesCharge.RoarTime + 0.15);
                Assert.Less(v.Health, v.MaxHealth, "Heracles roar/charge must damage Valencina.");
                Assert.AreEqual(30, d.Eye, "Master Ilyasviel Heracles must never burn Eye.");
                Assert.AreEqual(0f, Read.SlashRemaining);
            }

            // 4) Master Shiro Sword Barrage (slot 4).
            {
                SetUp();
                var shiro = sim.SpawnMaster(enemy, Loadouts.Shiro);
                enemy.BaseIntelligence = 60f;
                enemy.Position = new Vector2(300f, 0f);
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(4, v.Position).WithMaster()));
                Until(() => v.Health < v.MaxHealth, 1.5);
                Assert.AreEqual(30, d.Eye, "Master Shiro barrage must never burn Eye.");
                Assert.AreEqual(0f, Read.SlashRemaining);
            }

            // 5) Reaction Charm: TohsakaTokiomi.
            {
                SetUp();
                enemy.Position = new Vector2(120f, 0f);
                Assert.IsTrue(sim.TryAddItem(enemy, ItemId.TohsakaTokiomi));
                Assert.IsTrue(sim.Apply(enemy, Order.UseItem(enemy.FindItemSlot(ItemId.TohsakaTokiomi))));
                v.BaseAgility = 300f; // > 200 raw damage on Q to trigger charm
                Press(Q, enemy.Position);
                Until(() => v.IsStunned, 0.8);
                Assert.AreEqual(30, d.Eye, "TohsakaTokiomi Reaction Charm must never burn Eye.");
                Assert.AreEqual(0f, Read.SlashRemaining);
            }

            // 6) Reaction Charm: Bat with Black Market Guard micro-stun.
            {
                SetUp();
                enemy.Position = new Vector2(120f, 0f);
                sim.ApplyModifier<BlackMarketGuardModifier>(enemy, enemy, 60f);
                Assert.IsTrue(enemy.HasBlackMarketGuard);
                Assert.IsTrue(sim.TryAddItem(enemy, ItemId.Bat));
                Assert.IsTrue(sim.Apply(enemy, Order.UseItem(enemy.FindItemSlot(ItemId.Bat))));
                v.BaseAgility = 300f;
                Press(Q, enemy.Position);
                Until(() => v.IsStunned, 0.8);
                Assert.AreEqual(30, d.Eye, "Bat Guard Reaction Charm must never burn Eye.");
                Assert.AreEqual(0f, Read.SlashRemaining);
            }
        }

        [Test]
        public void BlocksSameTickAbilityFollowUp_GrazeKeepsSecondHitAtHalf_AndDoesNotBlockUnrelatedSameTickDamage()
        {
            // 1) Grazing Hit 1 of a 2-hit LVL 1 strike still deals 50% on Hit 2 (100 total, not 50), while dropping same-cast stun.
            enemy.AddAbility(new DoublePoke { Level = 1, HitDamage = 100f, Stun = 1f });
            int dpIdx = enemy.Abilities.Count - 1;
            Assert.IsTrue(sim.Apply(enemy, Order.Cast(dpIdx, v.Position)));
            sim.Step();
            Assert.AreEqual(1900f, v.Health, 0.01f, "Both hits of a grazed 2-hit strike must deal 50% (50 + 50 = 100), not 50 + 0.");
            Assert.IsFalse(v.IsStunned, "Same-cast follow-up stun must still be blocked by graze.");
            Assert.AreEqual(28, d.Eye, "One grazed cast costs GrazeEye once.");

            // 2) Evading/grazing a poke on tick T must NOT block same-tick BasicAttack, DoT, Item, or Combo from that attacker.
            foreach (int pokeLevel in new[] { 0, 1 })
            {
                SetUp();
                var combo = enemy.AddAbility(new ComboPoke { Level = 1, Damage = 40f });
                int comboIdx = enemy.Abilities.Count - 1;
                poke.Level = pokeLevel;
                poke.Damage = 100f;
                Assert.IsTrue(sim.Apply(enemy, Order.Cast(0, v.Position)));
                float afterPoke = v.Health;

                // Same tick: BasicAttack
                var prevSource = sim.activeDamageSource;
                sim.activeDamageSource = DamageSourceKind.BasicAttack;
                float basicDealt;
                try { basicDealt = sim.ApplyDamage(enemy, v, 30f); }
                finally { sim.activeDamageSource = prevSource; }
                Assert.AreEqual(30f, basicDealt, 0.01f, $"Same-tick BasicAttack must not be blocked (poke LVL {pokeLevel}).");

                // Same tick: DoT
                sim.activeDamageSource = DamageSourceKind.DamageOverTime;
                float dotDealt;
                try { dotDealt = sim.ApplyDamage(enemy, v, 25f); }
                finally { sim.activeDamageSource = prevSource; }
                Assert.AreEqual(25f, dotDealt, 0.01f, $"Same-tick DoT must not be blocked (poke LVL {pokeLevel}).");

                // Same tick: Item
                float itemDealt;
                using (sim.BeginItemDamageScope(ItemId.PigBrick))
                    itemDealt = sim.ApplyDamage(enemy, v, 20f);
                Assert.AreEqual(20f, itemDealt, 0.01f, $"Same-tick Item must not be blocked (poke LVL {pokeLevel}).");

                // Same tick: Combo
                float comboBefore = v.Health;
                using (sim.Acting(enemy, comboIdx))
                    combo.Execute(sim, enemy, CastTarget.At(v.Position));
                Assert.AreEqual(40f, comboBefore - v.Health, 0.01f, $"Same-tick enemy Combo must not be blocked (poke LVL {pokeLevel}).");
                Assert.Less(v.Health, afterPoke);
            }
        }

        [Test]
        public void DecodeCue_Reload_DecodesCleanly()
        {
            Assert.AreEqual(ValencinaCue.Reload, ValencinaD.DecodeCue((int)ValencinaCue.Reload, out bool g, out bool s));
            Assert.IsFalse(g || s);
            d.Reload(sim, v);
            var cue = sim.Events.Last(e => e.Kind == SimEventKind.AbilityCue && e.UnitId == v.Id);
            Assert.AreEqual(ValencinaCue.Reload, ValencinaD.DecodeCue(cue.SecondaryId, out _, out _));
        }

        [Test]
        public void TremorBurstCue_EmitsPerPart_WithUniqueKeysAndDecodes()
        {
            // No Tremor and no Burn: Scorch burst does not emit a false burst cue
            d.StartBursts(sim, v, enemy, d, parts: 1, maxStun: d.BurstMaxStun, scorch: true);
            Assert.IsFalse(sim.Events.Any(e => e.Kind == SimEventKind.AbilityCue && e.UnitId == v.Id
                && ValencinaD.TryDecodeBurstCue(e.SecondaryId, out _, out _)),
                "Target with neither Tremor nor Burn must not emit TremorBurst cue.");

            // Double Tremor Burst with Scorch: collect across ticks because EventRetentionTicks prunes older events
            var seen = new HashSet<uint>();
            var burstEvents = new List<SimEvent>();
            void Collect()
            {
                foreach (var ev in sim.Events)
                {
                    if (ev.Kind == SimEventKind.AbilityCue && ev.UnitId == v.Id
                        && ValencinaD.TryDecodeBurstCue(ev.SecondaryId, out _, out _) && seen.Add(ev.Id))
                        burstEvents.Add(ev);
                }
            }

            StatusEffects.AddTremor(sim, v, enemy, 6, d.Tremor);
            d.StartBursts(sim, v, enemy, d, parts: 2, maxStun: d.BurstMaxStun, scorch: true);
            Collect();
            for (int t = 0; t < 75; t++)
            {
                sim.Step();
                Collect();
            }

            Assert.AreEqual(2, burstEvents.Count, "Double Tremor Burst must emit one cue per detonated part.");
            Assert.AreNotEqual(burstEvents[0].SecondaryId & 0xFFFF, burstEvents[1].SecondaryId & 0xFFFF,
                "Split burst parts must have distinct low-16-bit keys for PredictedEventFilter.");
            foreach (var ev in burstEvents)
            {
                Assert.AreEqual(ValencinaCue.TremorBurst, ValencinaD.DecodeCue(ev.SecondaryId, out bool g, out bool s));
                Assert.IsFalse(g);
                Assert.IsTrue(s);
                Assert.IsTrue(ValencinaD.TryDecodeBurstCue(ev.SecondaryId, out int tid, out bool sc));
                Assert.AreEqual(enemy.Id, tid);
                Assert.IsTrue(sc);
            }

            // E Read Slash also emits TremorBurst cue
            burstEvents.Clear();
            d.StrikeReadSlash(sim, v, enemy);
            Collect();
            Assert.AreEqual(1, burstEvents.Count, "Read Slash must emit TremorBurst cue.");
            Assert.IsTrue(ValencinaD.TryDecodeBurstCue(burstEvents[0].SecondaryId, out int readTid, out _));
            Assert.AreEqual(enemy.Id, readTid);
        }
    }
}
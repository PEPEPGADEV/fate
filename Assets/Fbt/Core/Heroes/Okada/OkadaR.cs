using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum OkadaRStage : byte
    {
        None = 0,
        DomainActive = 1,
    }

    public struct OkadaDomainThreadEntry
    {
        public int UnitId;
        public byte Hits;
        public float GraceRemaining;
    }

    /// <summary>
    /// Okada T — Domain of Silence («Домен тишины»).
    /// Non-targeted AoE domain (550 u radius, LVL 2): Okada opens an ink-and-steel slash zone and vanishes into
    /// stealth (+70 MS, -45% incoming damage) while spatial slashes repeatedly carve enemies inside the radius.
    /// If Okada stays inside the domain and is not stunned until it completes (or recasts T with Red 13 Hitokiri of Tosa),
    /// he emerges behind the nearest enemy inside the domain with a Strong Dispel and detonates all slashes in a massive
    /// Pure-damage AoE finisher + 0.65 s stun.
    /// If Okada is stunned, steps outside the domain radius, or casts G (<see cref="OkadaCombo"/>), the domain ends immediately without the finisher.
    /// </summary>
    public sealed class OkadaR : Ability, ISlotHighlightAbility
    {
        public const string Name = "okada_ult";

        public float DomainRadius { get; private set; } = 380f;
        public float DomainDuration { get; private set; } = 1.80f;
        public float ManslayerDomainDuration { get; private set; } = 1.50f;
        public float StrikeInterval { get; private set; } = 0.22f;
        public float ManslayerStrikeInterval { get; private set; } = 0.15f;
        public float StrikeAgiMult { get; private set; } = 0.55f;
        public float LastStrikeAgiMult { get; private set; } = 3.60f;
        public float FinisherStun { get; private set; } = 0.65f;
        public float DamageReductionPercent { get; private set; } = 45f;

        // Snapshot-serialized domain state
        public OkadaRStage Stage { get; private set; }
        public Vector2 DomainCenter { get; private set; }
        public float DomainRemaining { get; private set; }
        public float DomainTotalDuration { get; private set; } = 1.80f;
        public float StepTimer { get; private set; }
        public int StrikesDone { get; private set; }
        public bool Berserkered { get; private set; }
        readonly List<OkadaDomainThreadEntry> bloodThreads = new List<OkadaDomainThreadEntry>(8);

        public bool IsActive => Stage == OkadaRStage.DomainActive;
        public float DomainElapsed => IsActive ? MathF.Max(0f, DomainTotalDuration - DomainRemaining) : 0f;
        public int BloodThreadCount => bloodThreads.Count;
        public OkadaDomainThreadEntry GetBloodThread(int index) => bloodThreads[index];
        public int CombatLevel { get; private set; } = 2;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Pure;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.FlurryCounter;
        public override bool RequiresUnitTarget => false;
        public override float RangeHint => DomainRadius;
        public override bool HasCombatLevel => true;
        internal override bool HasSnapshotState => true;

        public static OkadaR FromData() => new OkadaR
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 2f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            DomainRadius = HeroData.Value(Name, "domain_radius"),
            DomainDuration = HeroData.Value(Name, "domain_duration"),
            ManslayerDomainDuration = HeroData.Value(Name, "manslayer_domain_duration"),
            StrikeInterval = HeroData.Value(Name, "strike_interval"),
            ManslayerStrikeInterval = HeroData.Value(Name, "manslayer_strike_interval"),
            StrikeAgiMult = HeroData.Value(Name, "strike_agi_mult"),
            LastStrikeAgiMult = HeroData.Value(Name, "last_strike_agi_mult"),
            FinisherStun = HeroData.Value(Name, "finisher_stun"),
            DamageReductionPercent = HeroData.Value(Name, "dmg_reduct"),
        };

        public static OkadaR Of(Unit u) => u?.FindAbility<OkadaR>();

        public float EffectiveDomainRadius(Unit caster) =>
            DomainRadius + (OkadaTalents.HasSilenceBorder(caster) ? OkadaTalents.SilenceBorderBonusRadius : 0f);

        public override float RangeHintFor(Unit caster) => EffectiveDomainRadius(caster);

        public float EffectiveDamageReduction(Unit caster) => DamageReductionPercent;

        public float EffectiveStrikeAgiMult(Unit caster) => StrikeAgiMult;

        public float EffectiveLastAgiMult(Unit caster) => LastStrikeAgiMult;

        public override int EffectiveCombatLevel(Unit caster) =>
            Simulation.BoostCombatLevel(caster, BaseCombatLevel);

        public bool IsSlotHighlighted(Simulation sim, Unit caster) => IsActive;

        public bool CanEarlyEmerge(Unit caster) =>
            IsActive && OkadaTalents.HasSkyOnThatDay(caster)
            && DomainElapsed >= OkadaTalents.SkyDomainEarlyRecastMinElapsed
            && caster != null && caster.IsAlive && !caster.IsStunned && !caster.IsSilenced
            && !caster.HasModifierActionBlocker;

        public override string SlotBadgeText(Unit caster) =>
            CanEarlyEmerge(caster) ? "ВЫХ!" : null;

        internal override bool CanInterceptCast(Simulation sim, Unit caster) => CanEarlyEmerge(caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (!CanEarlyEmerge(caster)) return false;

            handled = true;
            float progress = DomainTotalDuration > 1e-4f ? Math.Clamp(DomainElapsed / DomainTotalDuration, 0f, 1f) : 1f;
            float scale = OkadaTalents.SkyDomainMinFinisherScale + (1f - OkadaTalents.SkyDomainMinFinisherScale) * progress;
            EmergeAndDetonate(sim, caster, target.Point, scale);
            return true;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (IsActive && DomainTotalDuration > 1e-4f)
            {
                remainingSeconds = DomainRemaining;
                return Math.Clamp(DomainRemaining / DomainTotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            Stage == OkadaRStage.None;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (Stage != OkadaRStage.None || !caster.IsAlive || caster.IsStunned) return;

            bool manslayer = OkadaCommon.HasManslayer(caster);
            float dur = manslayer ? ManslayerDomainDuration : DomainDuration;

            Stage = OkadaRStage.DomainActive;
            DomainCenter = caster.Position;
            DomainRemaining = dur;
            DomainTotalDuration = dur;
            StepTimer = 0.08f;
            StrikesDone = 0;
            Berserkered = manslayer;
            bloodThreads.Clear();

            var prot = sim.ApplyModifier<OkadaUltProtectModifier>(caster, caster, dur + 0.15f, isDirect: true);
            if (prot != null)
            {
                prot.DamageReduction = EffectiveDamageReduction(caster);
                prot.TotalDuration = dur;
            }

            EmitCue(sim, caster, OkadaCues.RStart, DomainCenter);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (Stage != OkadaRStage.DomainActive) return;

            if (!caster.IsAlive || caster.IsStunned)
            {
                BreakDomain(sim, caster);
                return;
            }

            // Leaving the domain radius ends stealth & domain immediately without the emerge finisher.
            float radius = EffectiveDomainRadius(caster);
            float leaveLim = radius + 35f;
            if (Vector2.DistanceSquared(caster.Position, DomainCenter) > leaveLim * leaveLim)
            {
                BreakDomain(sim, caster);
                return;
            }

            DomainRemaining -= dt;
            StepTimer -= dt;
            StepBloodThreads(sim, caster, radius, dt);

            float interval = Berserkered ? ManslayerStrikeInterval : StrikeInterval;
            while (StepTimer <= 0f && DomainRemaining > 0.05f)
            {
                StepTimer += interval;
                FireDomainSlashWave(sim, caster, radius);
            }

            if (DomainRemaining <= 0f)
                EmergeAndDetonate(sim, caster, null, 1f);
        }

        void StepBloodThreads(Simulation sim, Unit caster, float radius, float dt)
        {
            if (bloodThreads.Count == 0) return;
            for (int i = bloodThreads.Count - 1; i >= 0; i--)
            {
                var entry = bloodThreads[i];
                var u = sim.GetUnit(entry.UnitId);
                if (u == null || !u.IsAlive)
                {
                    bloodThreads.RemoveAt(i);
                    continue;
                }
                float reach = radius + u.HullRadius;
                bool inside = Vector2.DistanceSquared(DomainCenter, u.Position) <= reach * reach;
                if (!inside && sim.GetSharedHealthPartner(u) is Unit partner && partner.IsAlive)
                {
                    float partnerReach = radius + partner.HullRadius;
                    inside = Vector2.DistanceSquared(DomainCenter, partner.Position) <= partnerReach * partnerReach;
                }
                if (inside)
                {
                    if (entry.Hits >= OkadaTalents.SkyBloodThreadMinHits)
                        entry.GraceRemaining = OkadaTalents.SkyBloodThreadGraceDuration;
                }
                else if (entry.GraceRemaining > 0f)
                {
                    entry.GraceRemaining = MathF.Max(0f, entry.GraceRemaining - dt);
                }
                bloodThreads[i] = entry;
            }
        }

        void RecordBloodThreadHit(Simulation sim, Unit enemy)
        {
            var host = OkadaCommon.ResolveHeroOrUnit(sim, enemy);
            if (host == null || host.Kind != UnitKind.Hero) return;
            for (int i = 0; i < bloodThreads.Count; i++)
            {
                if (bloodThreads[i].UnitId == host.Id)
                {
                    var e = bloodThreads[i];
                    if (e.Hits < 255) e.Hits++;
                    if (e.Hits >= OkadaTalents.SkyBloodThreadMinHits)
                        e.GraceRemaining = OkadaTalents.SkyBloodThreadGraceDuration;
                    bloodThreads[i] = e;
                    return;
                }
            }
            if (bloodThreads.Count < 8)
            {
                bloodThreads.Add(new OkadaDomainThreadEntry
                {
                    UnitId = host.Id,
                    Hits = 1,
                    GraceRemaining = 0f,
                });
            }
        }

        bool IsFinisherEligible(Simulation sim, Unit enemy, Vector2 center, float radius, bool hasSky)
        {
            float reach = radius + enemy.HullRadius;
            float dSq = Vector2.DistanceSquared(center, enemy.Position);
            if (dSq <= reach * reach) return true;
            if (!hasSky) return false;
            var host = OkadaCommon.ResolveHeroOrUnit(sim, enemy);
            if (host == null || host.Kind != UnitKind.Hero) return false;
            float extReach = radius + OkadaTalents.SkyBloodThreadExtraRange + enemy.HullRadius;
            if (dSq > extReach * extReach) return false;
            for (int i = 0; i < bloodThreads.Count; i++)
            {
                var e = bloodThreads[i];
                if (e.UnitId == host.Id && e.Hits >= OkadaTalents.SkyBloodThreadMinHits && e.GraceRemaining > 1e-4f)
                    return true;
            }
            return false;
        }

        void FireDomainSlashWave(Simulation sim, Unit caster, float radius)
        {
            StrikesDone++;
            int lvl = EffectiveCombatLevel(caster);
            float baseRaw = caster.Agility * EffectiveStrikeAgiMult(caster);
            bool hitAny = false;

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                float reach = radius + enemy.HullRadius;
                if (Vector2.DistanceSquared(DomainCenter, enemy.Position) > reach * reach) continue;

                hitAny = true;
                EmitCue(sim, caster, OkadaCues.RStrike, enemy.Position);
                if (!sim.IsAuthority) continue;

                Vector2 dir = OkadaCommon.SafeDir(enemy.Position - DomainCenter, caster.Facing);
                float raw = baseRaw;
                var def = sim.ResolveDefense(enemy, lvl, dir, DomainCenter, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;
                float dealt = sim.ApplyDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                {
                    if (OkadaTalents.HasSilenceBorder(caster) && !enemy.IsComboProtected)
                    {
                        var slow = sim.ApplyModifier<OkadaDomainSlowModifier>(enemy, caster, OkadaTalents.SilenceBorderSlowDuration, isDirect: false);
                        if (slow != null)
                        {
                            slow.SlowPercent = OkadaTalents.SilenceBorderSlowPercent;
                            slow.TotalDuration = OkadaTalents.SilenceBorderSlowDuration;
                        }
                    }
                    RecordBloodThreadHit(sim, enemy);
                    OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
                }
            }

            // Even if nobody is in range yet, keep carving eerie spatial slashes inside the domain!
            if (!hitAny)
            {
                float ang = StrikesDone * 2.39996f;
                float r = radius * (0.28f + 0.45f * ((StrikesDone * 37) % 100) / 100f);
                var slashPos = DomainCenter + new Vector2(MathF.Cos(ang) * r, MathF.Sin(ang) * r);
                EmitCue(sim, caster, OkadaCues.RStrike, slashPos);
            }
        }

        void EmergeAndDetonate(Simulation sim, Unit caster, Vector2? cursorAim, float finisherScale)
        {
            float radius = EffectiveDomainRadius(caster);
            Vector2 center = DomainCenter;
            int lvl = EffectiveCombatLevel(caster);
            bool hasSky = OkadaTalents.HasSkyOnThatDay(caster);

            // Emerge behind the nearest enemy hero (or Stand if only Stand is inside) within the domain!
            Unit emergeTarget = null;
            float bestSq = float.MaxValue;
            bool bestIsHero = false;
            Vector2 refPos = cursorAim ?? caster.Position;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!OkadaCommon.IsHeroOrSharedStand(u) || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                if (!IsFinisherEligible(sim, u, center, radius, hasSky)) continue;
                float dSq = Vector2.DistanceSquared(refPos, u.Position);
                bool isHero = u.Kind == UnitKind.Hero;
                if (emergeTarget == null || (isHero && !bestIsHero) || (isHero == bestIsHero && dSq < bestSq))
                {
                    bestSq = dSq;
                    emergeTarget = u;
                    bestIsHero = isHero;
                }
            }

            // Snapshot eligible finisher targets before clearing bloodThreads
            Stage = OkadaRStage.None;
            DomainRemaining = 0f;
            StepTimer = 0f;
            OkadaCommon.RemoveModifiers<OkadaUltProtectModifier>(caster);

            if (!caster.IsAlive)
            {
                bloodThreads.Clear();
                return;
            }

            if (emergeTarget != null && !caster.IsTeleportLocked)
            {
                Vector2 enemyFwd = OkadaCommon.SafeDir(emergeTarget.Facing, OkadaCommon.SafeDir(emergeTarget.Position - caster.Position, caster.Facing));
                Vector2 behind = sim.FindClearSpace(caster, sim.ClampBlink(caster.Position, emergeTarget.Position - enemyFwd * 130f));
                caster.SnapPosition(behind, sim.Tick);
                Simulation.Face(caster, OkadaCommon.SafeDir(emergeTarget.Position - behind, enemyFwd), instant: true);
                sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: behind);
            }

            EmitCue(sim, caster, OkadaCues.RLastStrikeHit, center);

            // Red 12 (PhantomIaido): anchored decoys inside the domain lunge into the emerge point, then leave a fresh decoy!
            if (OkadaTalents.HasPhantomIaido(caster))
            {
                var okW = OkadaW.Of(caster);
                okW?.TriggerDomainDecoysLunge(sim, caster, center, radius, emergeTarget?.Position ?? center);
                okW?.PlantDecoy(sim, caster, caster.Position, caster.Facing, Berserkered || OkadaCommon.HasManslayer(caster));
            }

            if (!sim.IsAuthority)
            {
                bloodThreads.Clear();
                return;
            }

            sim.Dispel(caster, strong: true, buffs: false, debuffs: true);

            float baseRaw = caster.Agility * EffectiveLastAgiMult(caster) * Math.Clamp(finisherScale, 0.25f, 1.5f);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                if (!IsFinisherEligible(sim, enemy, center, radius, hasSky)) continue;

                Vector2 dir = OkadaCommon.SafeDir(enemy.Position - center, caster.Facing);
                float raw = baseRaw;
                var def = sim.ResolveDefense(enemy, lvl, dir, center, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                {
                    if (!enemy.IsComboProtected && FinisherStun > 0f)
                        sim.ApplyModifier<StunModifier>(enemy, caster, FinisherStun, isDirect: false);
                    OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
                }
            }
            bloodThreads.Clear();
        }

        void BreakDomain(Simulation sim, Unit caster, bool emitBrokenCue = true)
        {
            if (Stage == OkadaRStage.None) return;
            Stage = OkadaRStage.None;
            DomainRemaining = 0f;
            StepTimer = 0f;
            bloodThreads.Clear();
            OkadaCommon.RemoveModifiers<OkadaUltProtectModifier>(caster);
            if (emitBrokenCue && sim != null && caster != null)
                EmitCue(sim, caster, OkadaCues.RBroken, DomainCenter);
        }

        internal override void OnOwnerOtherCastStart(Simulation sim, Unit caster, Ability other)
        {
            if (Stage == OkadaRStage.DomainActive && other is OkadaCombo)
                BreakDomain(sim, caster, emitBrokenCue: false);
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            if (Stage == OkadaRStage.DomainActive)
                BreakDomain(sim, caster);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => BreakDomain(sim, caster);

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            Stage = OkadaRStage.None;
            DomainRemaining = 0f;
            StepTimer = 0f;
            bloodThreads.Clear();
            OkadaCommon.RemoveModifiers<OkadaUltProtectModifier>(caster);
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Stage);
            if (Stage == OkadaRStage.None) return;
            w.Write(DomainCenter.X); w.Write(DomainCenter.Y);
            w.Write(DomainRemaining);
            w.Write(DomainTotalDuration);
            w.Write(StepTimer);
            w.Write(StrikesDone);
            w.Write(Berserkered);
            byte count = (byte)Math.Min(bloodThreads.Count, 8);
            w.Write(count);
            for (int i = 0; i < count; i++)
            {
                w.Write(bloodThreads[i].UnitId);
                w.Write(bloodThreads[i].Hits);
                w.Write(bloodThreads[i].GraceRemaining);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte rawStage = r.ReadByte();
            if (rawStage > (byte)OkadaRStage.DomainActive) throw new InvalidDataException("Bad OkadaR stage.");
            Stage = (OkadaRStage)rawStage;
            bloodThreads.Clear();
            if (Stage == OkadaRStage.None)
            {
                DomainRemaining = 0f;
                StepTimer = 0f;
                return;
            }
            DomainCenter = new Vector2(r.ReadSingle(), r.ReadSingle());
            DomainRemaining = r.ReadSingle();
            DomainTotalDuration = r.ReadSingle();
            StepTimer = r.ReadSingle();
            StrikesDone = r.ReadInt32();
            Berserkered = r.ReadBoolean();
            byte count = r.ReadByte();
            if (count > 8) throw new InvalidDataException("Bad OkadaR thread count.");
            for (int i = 0; i < count; i++)
            {
                int uid = r.ReadInt32();
                byte hits = r.ReadByte();
                float grace = r.ReadSingle();
                if (!(grace >= 0f && grace <= 10f)) throw new InvalidDataException("Bad OkadaR thread grace.");
                bloodThreads.Add(new OkadaDomainThreadEntry { UnitId = uid, Hits = hits, GraceRemaining = grace });
            }
            if (!(DomainRemaining >= -0.1f && DomainRemaining <= 15f)
                || !(DomainTotalDuration > 0f && DomainTotalDuration <= 15f)
                || !(StepTimer >= -0.5f && StepTimer <= 5f)
                || StrikesDone < 0 || StrikesDone > 100)
                throw new InvalidDataException("Bad OkadaR domain state.");
        }

        internal override void ResetSnapshotState()
        {
            Stage = OkadaRStage.None;
            DomainCenter = Vector2.Zero;
            DomainRemaining = 0f;
            DomainTotalDuration = DomainDuration;
            StepTimer = 0f;
            StrikesDone = 0;
            Berserkered = false;
            bloodThreads.Clear();
        }
    }
}

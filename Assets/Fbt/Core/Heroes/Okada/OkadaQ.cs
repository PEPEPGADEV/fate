using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Okada Q — Shimatsuken: Reduced Earth («Симацукэн: Сжатая земля»).
    /// Non-targeted point blink-dash: Okada blinks behind the chosen point and dashes rapidly back through it.
    /// If the dash hits an enemy, Okada slices cleanly through them, deals magical damage, and brakes early just past
    /// them (in front of the enemy relative to Okada's cast direction).
    /// Under Manslayer, two flanking clones pierce the same point simultaneously.
    /// With Yellow 9 (<see cref="OkadaTalents.CompressedStep"/>): recasting Q mid-dash brakes in place with a 250 u
    /// circle slash, Q hits Root for 0.60 s, and passing through charging F Pincers snaps F immediately.
    /// </summary>
    public sealed class OkadaQ : Ability, ISlotHighlightAbility
    {
        public const string Name = "okada_reduced_earth";
        const float CloneLifetime = 0.34f;

        public float CastRange { get; private set; } = 700f;
        public float BlinkOvershoot { get; private set; } = 460f;
        public float DashSpeed { get; private set; } = 2750f;
        public float StopAfterHit { get; private set; } = 360f;
        public float StrikeWidth { get; private set; } = 190f;
        public float CollisionRadius { get; private set; } = 110f;
        public float AgiMultiplier { get; private set; } = 2.60f;
        public float ClonesDamagePercent { get; private set; } = 30f;
        public float CloneSideOffset { get; private set; } = 240f;
        public float SaDebuffDuration { get; private set; } = 0.65f;

        // Snapshot-serialized runtime state
        public Vector2 BlinkStartOrigin { get; private set; }
        public Vector2 DashDirection { get; private set; } = Vector2.UnitX;
        public bool DashActive { get; private set; }
        public bool DashManslayer { get; private set; }
        public bool BrakeArmed { get; private set; }
        public float BrakeRemainingDist { get; private set; }
        public Vector2 LastDashPos { get; private set; }
        public float DashDamageMult { get; private set; } = 1f;
        bool cdReducedThisCast;

        public bool ClonesActive { get; private set; }
        public bool ClonesStruck { get; private set; }
        public float ClonesRemaining { get; private set; }
        public Vector2 CloneLeftStart { get; private set; }
        public Vector2 CloneLeftEnd { get; private set; }
        public Vector2 CloneRightStart { get; private set; }
        public Vector2 CloneRightEnd { get; private set; }
        public float ClonesDamageRatio { get; private set; }
        public bool ClonesManslayer { get; private set; }

        readonly HashSet<int> hitIds = new HashSet<int>();

        public int CombatLevel { get; private set; } = 1;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DashSlash;
        public override bool RequiresUnitTarget => false;
        public override float RangeHint => CastRange;
        public override bool HasCombatLevel => true;
        internal override bool HasSnapshotState => true;

        public static OkadaQ FromData() => new OkadaQ
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 1f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            CastRange = HeroData.Value(Name, "cast_range"),
            BlinkOvershoot = HeroData.Value(Name, "blink_overshoot"),
            DashSpeed = HeroData.Value(Name, "dash_speed"),
            StopAfterHit = HeroData.Value(Name, "stop_after_hit"),
            StrikeWidth = HeroData.Value(Name, "strike_width"),
            CollisionRadius = HeroData.Value(Name, "collision_radius"),
            AgiMultiplier = HeroData.Value(Name, "agi_mult"),
            ClonesDamagePercent = HeroData.Value(Name, "clones_damage_pct"),
            CloneSideOffset = HeroData.Value(Name, "clone_side_offset"),
            SaDebuffDuration = HeroData.Value(Name, "sa_debuff_duration"),
        };

        public static OkadaQ Of(Unit u) => u?.FindAbility<OkadaQ>();

        public float EffectiveCastRange(Unit caster) =>
            CastRange + (OkadaTalents.HasCompressedStride(caster) ? OkadaTalents.CompressedStrideBonusQRange : 0f);

        public override float RangeHintFor(Unit caster) => EffectiveCastRange(caster);

        public float EffectiveAgiMultiplier(Unit caster) => AgiMultiplier;

        void TryReduceWECooldowns(Unit caster, Unit hitTarget)
        {
            if (cdReducedThisCast || !OkadaCommon.IsHeroOrSharedStand(hitTarget)) return;
            if (!OkadaTalents.HasCompressedStride(caster)) return;
            cdReducedThisCast = true;
            OkadaCommon.ReduceBasicCooldowns(caster, OkadaTalents.CompressedStrideWECooldownReduction,
                includeQ: false, includeW: true, includeE: true, includeF: false);
        }

        public override int EffectiveCombatLevel(Unit caster) =>
            Simulation.BoostCombatLevel(caster, BaseCombatLevel);

        public bool IsSlotHighlighted(Simulation sim, Unit caster) =>
            DashActive && OkadaTalents.HasCompressedStep(caster);

        public override string SlotBadgeText(Unit caster) =>
            DashActive && OkadaTalents.HasCompressedStep(caster) ? "СТОП" : null;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !caster.IsTeleportLocked && !caster.IsRooted;

        bool CanBrakeRecast(Unit caster) =>
            DashActive && caster != null && caster.Dash != null
            && OkadaTalents.HasCompressedStep(caster)
            && caster.IsAlive && !caster.IsStunned && !caster.IsSilenced
            && !caster.HasModifierActionBlocker && !caster.IsComboAnchored;

        internal override bool CanInterceptCast(Simulation sim, Unit caster) => CanBrakeRecast(caster);

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (!CanBrakeRecast(caster)) return false;

            handled = true;
            Vector2 prevPos = LastDashPos;
            float dmgMult = DashDamageMult > 0.1f ? DashDamageMult : 1f;

            DashActive = false;
            BrakeArmed = false;
            BrakeRemainingDist = 0f;
            if (caster.Dash != null)
                sim.EndDash(caster, DashEnd.Interrupted);
            caster.Position = sim.FindClearSpace(caster, caster.Position);
            Simulation.Face(caster, OkadaCommon.SafeDir(target.Point - caster.Position, caster.Facing), instant: true);

            EmitCue(sim, caster, OkadaCues.QBrakeSlash, caster.Position);
            OkadaF.Of(caster)?.TrySnapFromDash(sim, caster, prevPos, caster.Position, OkadaTalents.CompressedStepBrakeSlashRadius);

            if (sim.IsAuthority)
            {
                int lvl = EffectiveCombatLevel(caster);
                float raw = caster.Agility * OkadaTalents.CompressedStepBrakeSlashAgiMult * dmgMult;
                float rad = OkadaTalents.CompressedStepBrakeSlashRadius;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var enemy = sim.Units[i];
                    if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                    float reach = rad + enemy.HullRadius;
                    if (Vector2.DistanceSquared(caster.Position, enemy.Position) > reach * reach) continue;

                    Vector2 hitDir = OkadaCommon.SafeDir(enemy.Position - caster.Position, caster.Facing);
                    var def = sim.ResolveDefense(enemy, lvl, hitDir, caster.Position, canParry: false, out _,
                        blockedDamage: raw, attackerAbility: this, attacker: caster);
                    if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                    float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                    if (dealt > 0f)
                    {
                        if (!enemy.IsComboProtected && !Simulation.IsProtectedByActiveDash(caster, enemy, lvl)
                            && !sim.IsSkillControlIntercepted(caster, enemy, this))
                            sim.ApplyModifier<RootModifier>(enemy, caster, OkadaTalents.CompressedStepQRootDuration, isDirect: false);
                        EmitCue(sim, caster, OkadaCues.QHit, enemy.Position);
                        TryReduceWECooldowns(caster, enemy);
                        OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
                    }
                }
            }
            return true;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (caster.IsTeleportLocked || caster.IsRooted) return;

            Vector2 origin = caster.Position;
            Vector2 delta = target.Point - origin;
            float maxRange = EffectiveCastRange(caster);
            float dist = Math.Clamp(delta.Length(), 120f, maxRange);
            Vector2 approachDir = OkadaCommon.SafeDir(delta, caster.Facing);
            Vector2 focusPoint = origin + approachDir * dist;

            // Blink behind the targeted point, then dash straight back all the way to the cast origin (if whiffed).
            Vector2 behindDesired = focusPoint + approachDir * BlinkOvershoot;
            Vector2 behindPos = sim.FindClearSpace(caster, sim.ClampBlink(origin, behindDesired));
            Vector2 strikeDir = -approachDir;
            float distBackToOrigin = MathF.Max(BlinkOvershoot + 120f, Vector2.Distance(behindPos, origin));
            Vector2 dashEnd = behindPos + strikeDir * distBackToOrigin;

            BlinkStartOrigin = origin;
            DashDirection = strikeDir;
            DashActive = true;
            DashManslayer = OkadaCommon.HasManslayer(caster);
            BrakeArmed = false;
            BrakeRemainingDist = 0f;
            LastDashPos = behindPos;
            DashDamageMult = OkadaCommon.ConsumeSheathDamageMultiplier(caster);
            cdReducedThisCast = false;
            hitIds.Clear();

            caster.SnapPosition(behindPos, sim.Tick);
            Simulation.Face(caster, strikeDir, instant: true);
            sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: behindPos);
            EmitCue(sim, caster, OkadaCues.QBlink, behindPos);

            int lvl = Simulation.BoostCombatLevel(caster, BaseCombatLevel, out int clampDelta);
            var dp = DashParams.Default(StrikeWidth * 0.5f);
            dp.Level = lvl;
            dp.LevelClampDelta = (sbyte)clampDelta;
            dp.NoUnitHits = false;
            dp.CollisionRadius = CollisionRadius;
            dp.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            dp.Duration = distBackToOrigin / MathF.Max(1f, DashSpeed) + Simulation.TickDt;
            sim.StartDash(caster, this, dashEnd, DashSpeed, dp);
            EmitCue(sim, caster, OkadaCues.QPierce, behindPos);

            // Red 12 (PhantomIaido): blinking away with Q plants a persistent W-style iaido decoy at the cast origin!
            if (OkadaTalents.HasPhantomIaido(caster))
                OkadaW.Of(caster)?.PlantDecoy(sim, caster, origin, approachDir, DashManslayer);

            bool manslayer = DashManslayer;
            if (manslayer)
            {
                Vector2 right = OkadaCommon.RightOf(strikeDir);
                CloneLeftStart = behindPos + right * CloneSideOffset;
                CloneRightStart = behindPos - right * CloneSideOffset;
                CloneLeftEnd = focusPoint + strikeDir * 140f;
                CloneRightEnd = focusPoint + strikeDir * 140f;
                ClonesActive = true;
                ClonesStruck = false;
                ClonesRemaining = CloneLifetime;
                ClonesManslayer = true;
                ClonesDamageRatio = ClonesDamagePercent / 100f;
            }
        }

        protected internal override float EstimateDashHitDamage(Simulation sim, Unit caster, DashState dash, Unit target)
        {
            if (sim == null || caster == null || target == null) return 0f;
            float raw = caster.Agility * EffectiveAgiMultiplier(caster) * (DashDamageMult > 0.1f ? DashDamageMult : 1f);
            return sim.EstimateHitDamage(caster, target, raw, magical: true);
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!DashActive || target == null || !sim.IsAuthority) return;
            if (!hitIds.Add(target.Id)) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: false)) return;

            float raw = caster.Agility * EffectiveAgiMultiplier(caster) * (DashDamageMult > 0.1f ? DashDamageMult : 1f);
            float dealt = sim.ApplyMagicalDamage(caster, target, raw, isDirect: false);
            if (dealt > 0f)
            {
                if (OkadaTalents.HasCompressedStep(caster) && !target.IsComboProtected
                    && !sim.IsSkillControlIntercepted(caster, target, this))
                    sim.ApplyModifier<RootModifier>(target, caster, OkadaTalents.CompressedStepQRootDuration, isDirect: false);
                EmitCue(sim, caster, OkadaCues.QHit, target.Position);
                TryReduceWECooldowns(caster, target);
                OkadaCommon.TryConsumeDeathblowProc(sim, caster, target, this);

                // Slice cleanly through the enemy and travel noticeably further past them (StopAfterHit = 360 u).
                // Extend the active dash if the enemy was closer to BlinkStartOrigin than StopAfterHit.
                if (!BrakeArmed)
                {
                    BrakeArmed = true;
                    float projAlong = Vector2.Dot(target.Position - caster.Position, DashDirection);
                    float needed = MathF.Max(StopAfterHit, projAlong + StopAfterHit);
                    BrakeRemainingDist = needed;
                    if (caster.Dash != null)
                    {
                        float remainingDash = Vector2.Distance(caster.Position, caster.Dash.Destination);
                        if (remainingDash < needed)
                        {
                            float extraDur = needed / MathF.Max(1f, DashSpeed) + Simulation.TickDt;
                            caster.Dash.RefreshLinear(caster.Position + DashDirection * needed, caster.Dash.Elapsed + extraDur);
                        }
                    }
                }
            }
        }

        protected internal override void OnDashFinish(Simulation sim, Unit caster, DashState dash, DashEnd reason)
        {
            DashActive = false;
            BrakeArmed = false;
            BrakeRemainingDist = 0f;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (DashActive)
            {
                if (caster.Dash == null)
                {
                    DashActive = false;
                    BrakeArmed = false;
                }
                else
                {
                    Vector2 prevPos = LastDashPos;
                    float moved = Vector2.Distance(caster.Position, prevPos);
                    LastDashPos = caster.Position;
                    if (OkadaTalents.HasCompressedStep(caster))
                        OkadaF.Of(caster)?.TrySnapFromDash(sim, caster, prevPos, caster.Position, StrikeWidth * 0.5f);
                    if (BrakeArmed)
                    {
                        BrakeRemainingDist -= moved;
                        if (BrakeRemainingDist <= 0f)
                        {
                            DashActive = false;
                            BrakeArmed = false;
                            BrakeRemainingDist = 0f;
                            if (caster.Dash != null)
                                sim.EndDash(caster, DashEnd.Completed);
                            caster.Position = sim.FindClearSpace(caster, caster.Position);
                        }
                    }
                }
            }

            if (ClonesActive)
            {
                ClonesRemaining -= dt;
                if (!ClonesStruck && ClonesRemaining <= CloneLifetime - 0.12f)
                {
                    ClonesStruck = true;
                    if (sim.IsAuthority && caster.IsAlive)
                    {
                        int cloneLvl = EffectiveCombatLevel(caster);
                        float cloneBase = caster.Agility * EffectiveAgiMultiplier(caster) * ClonesDamageRatio * (DashDamageMult > 0.1f ? DashDamageMult : 1f);
                        DealLinePierce(sim, caster, CloneLeftStart, CloneLeftEnd, cloneBase, cloneLvl);
                        DealLinePierce(sim, caster, CloneRightStart, CloneRightEnd, cloneBase, cloneLvl);
                    }
                }
                if (ClonesRemaining <= 0f)
                {
                    ClonesActive = false;
                    ClonesRemaining = 0f;
                }
            }
        }

        void DealLinePierce(Simulation sim, Unit caster, Vector2 start, Vector2 end, float baseRaw, int lvl)
        {
            Vector2 dir = OkadaCommon.SafeDir(end - start, caster.Facing);
            bool hasCompressed = OkadaTalents.HasCompressedStep(caster);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                if (!OkadaCommon.IsPointInLine(enemy.Position, start, end, StrikeWidth * 0.45f, enemy.HullRadius)) continue;

                float raw = baseRaw;
                var def = sim.ResolveDefense(enemy, lvl, dir, start, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                {
                    if (hasCompressed && !enemy.IsComboProtected && !Simulation.IsProtectedByActiveDash(caster, enemy, lvl)
                        && !sim.IsSkillControlIntercepted(caster, enemy, this))
                        sim.ApplyModifier<RootModifier>(enemy, caster, OkadaTalents.CompressedStepQRootDuration, isDirect: false);
                    EmitCue(sim, caster, OkadaCues.QHit, enemy.Position);
                    TryReduceWECooldowns(caster, enemy);
                    OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
                }
            }
        }

        internal override void OnOwnerStunned(Simulation sim, Unit caster, bool subTick)
        {
            DashActive = false;
            BrakeArmed = false;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            CancelActive(sim, caster);
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            DashActive = false;
            BrakeArmed = false;
            BrakeRemainingDist = 0f;
            DashDamageMult = 1f;
            cdReducedThisCast = false;
            ClonesActive = false;
            ClonesStruck = false;
            ClonesRemaining = 0f;
            hitIds.Clear();
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(BlinkStartOrigin.X); w.Write(BlinkStartOrigin.Y);
            w.Write(DashDirection.X); w.Write(DashDirection.Y);
            w.Write(DashActive);
            w.Write(DashManslayer);
            w.Write(BrakeArmed);
            w.Write(BrakeRemainingDist);
            w.Write(LastDashPos.X); w.Write(LastDashPos.Y);
            w.Write(DashDamageMult);
            w.Write(cdReducedThisCast);

            w.Write(ClonesActive);
            if (ClonesActive)
            {
                w.Write(ClonesStruck);
                w.Write(ClonesRemaining);
                w.Write(CloneLeftStart.X); w.Write(CloneLeftStart.Y);
                w.Write(CloneLeftEnd.X); w.Write(CloneLeftEnd.Y);
                w.Write(CloneRightStart.X); w.Write(CloneRightStart.Y);
                w.Write(CloneRightEnd.X); w.Write(CloneRightEnd.Y);
                w.Write(ClonesDamageRatio);
                w.Write(ClonesManslayer);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            BlinkStartOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
            DashDirection = OkadaCommon.ReadFiniteDir(r);
            DashActive = r.ReadBoolean();
            DashManslayer = r.ReadBoolean();
            BrakeArmed = r.ReadBoolean();
            BrakeRemainingDist = r.ReadSingle();
            LastDashPos = new Vector2(r.ReadSingle(), r.ReadSingle());
            DashDamageMult = r.ReadSingle();
            cdReducedThisCast = r.ReadBoolean();
            if (!(DashDamageMult >= 0.1f && DashDamageMult <= 5f))
                throw new InvalidDataException("Bad OkadaQ dash multiplier.");

            ClonesActive = r.ReadBoolean();
            if (ClonesActive)
            {
                ClonesStruck = r.ReadBoolean();
                ClonesRemaining = r.ReadSingle();
                CloneLeftStart = new Vector2(r.ReadSingle(), r.ReadSingle());
                CloneLeftEnd = new Vector2(r.ReadSingle(), r.ReadSingle());
                CloneRightStart = new Vector2(r.ReadSingle(), r.ReadSingle());
                CloneRightEnd = new Vector2(r.ReadSingle(), r.ReadSingle());
                ClonesDamageRatio = r.ReadSingle();
                ClonesManslayer = r.ReadBoolean();
                if (!(ClonesRemaining >= 0f && ClonesRemaining <= 10f)
                    || !(ClonesDamageRatio >= 0f && ClonesDamageRatio <= 10f))
                    throw new InvalidDataException("Bad OkadaQ clone state.");
            }
            else
            {
                ClonesStruck = false;
                ClonesRemaining = 0f;
            }
        }

        internal override void ResetSnapshotState()
        {
            DashActive = false;
            BrakeArmed = false;
            BrakeRemainingDist = 0f;
            DashDamageMult = 1f;
            cdReducedThisCast = false;
            ClonesActive = false;
            ClonesStruck = false;
            ClonesRemaining = 0f;
            hitIds.Clear();
        }
    }
}

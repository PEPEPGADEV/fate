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
    /// Under Manslayer (or Red 12 Sword Genius), two flanking clones pierce the same point simultaneously.
    /// With Yellow 11 (Money-maker Dream), strikes also Root hit enemies for 0.65 s.
    /// </summary>
    public sealed class OkadaQ : Ability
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
            CastRange + (OkadaTalents.HasReducedStep(caster) ? OkadaTalents.ReducedStepBonusQRange : 0f);

        public override float RangeHintFor(Unit caster) => EffectiveCastRange(caster);

        public float EffectiveAgiMultiplier(Unit caster) =>
            AgiMultiplier + (OkadaTalents.HasReducedStep(caster) ? OkadaTalents.ReducedStepBonusQAgiMult : 0f);

        public override int EffectiveCombatLevel(Unit caster)
        {
            int lvl = BaseCombatLevel;
            if (OkadaTalents.HasSwordGenius(caster) && OkadaCommon.HasManslayer(caster)) lvl++;
            return Simulation.BoostCombatLevel(caster, lvl);
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            !caster.IsTeleportLocked && !caster.IsRooted;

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
            hitIds.Clear();

            caster.SnapPosition(behindPos, sim.Tick);
            Simulation.Face(caster, strikeDir, instant: true);
            sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: behindPos);
            EmitCue(sim, caster, OkadaCues.QBlink, behindPos);

            int lvl = EffectiveCombatLevel(caster);
            var dp = DashParams.Default(StrikeWidth * 0.5f);
            dp.Level = lvl;
            dp.NoUnitHits = false;
            dp.CollisionRadius = CollisionRadius;
            dp.TerrainMode = DashTerrainMode.PassThroughAndSettle;
            dp.Duration = distBackToOrigin / MathF.Max(1f, DashSpeed) + Simulation.TickDt;
            sim.StartDash(caster, this, dashEnd, DashSpeed, dp);
            EmitCue(sim, caster, OkadaCues.QPierce, behindPos);

            bool manslayer = DashManslayer;
            bool swordGenius = OkadaTalents.HasSwordGenius(caster);
            if (manslayer || swordGenius)
            {
                Vector2 right = OkadaCommon.RightOf(strikeDir);
                CloneLeftStart = behindPos + right * CloneSideOffset;
                CloneRightStart = behindPos - right * CloneSideOffset;
                CloneLeftEnd = focusPoint + strikeDir * 140f;
                CloneRightEnd = focusPoint + strikeDir * 140f;
                ClonesActive = true;
                ClonesStruck = false;
                ClonesRemaining = CloneLifetime;
                ClonesManslayer = manslayer;
                float pct = swordGenius ? OkadaTalents.SwordGeniusQECloneDamagePct : ClonesDamagePercent;
                float ratio = pct / 100f;
                if (swordGenius && manslayer) ratio *= 1f + OkadaTalents.SwordGeniusManslayerCloneBonusFraction;
                ClonesDamageRatio = ratio;
            }
        }

        protected internal override void OnDashHit(Simulation sim, Unit caster, Unit target)
        {
            if (!DashActive || target == null || !sim.IsAuthority) return;
            if (!hitIds.Add(target.Id)) return;
            if (!sim.CanHitEnemy(caster, target, isDirect: false)) return;

            int lvl = EffectiveCombatLevel(caster);
            float baseRaw = caster.Agility * EffectiveAgiMultiplier(caster);
            float raw = OkadaCommon.ApplyPreyBonus(caster, target, baseRaw);
            var def = sim.ResolveDefense(target, lvl, DashDirection, caster.Position, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return;

            float dealt = sim.ApplyMagicalDamage(caster, target, raw, isDirect: false);
            if (dealt > 0f)
            {
                if (OkadaTalents.HasMoneyMakerDream(caster) && !target.IsComboProtected)
                    sim.ApplyModifier<RootModifier>(target, caster, SaDebuffDuration, isDirect: false);
                EmitCue(sim, caster, OkadaCues.QHit, target.Position);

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
                    float moved = Vector2.Distance(caster.Position, LastDashPos);
                    LastDashPos = caster.Position;
                    if (BrakeArmed)
                    {
                        BrakeRemainingDist -= moved;
                        if (BrakeRemainingDist <= 0f)
                        {
                            DashActive = false;
                            BrakeArmed = false;
                            BrakeRemainingDist = 0f;
                            caster.Dash = null;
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
                    EmitCue(sim, caster, OkadaCues.QClonePierceLeft, CloneLeftStart);
                    EmitCue(sim, caster, OkadaCues.QClonePierceRight, CloneRightStart);
                    if (sim.IsAuthority && caster.IsAlive)
                    {
                        int cloneLvl = EffectiveCombatLevel(caster);
                        float cloneBase = caster.Agility * EffectiveAgiMultiplier(caster) * ClonesDamageRatio;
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
            bool hasSa4 = OkadaTalents.HasMoneyMakerDream(caster);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                if (!OkadaCommon.IsPointInLine(enemy.Position, start, end, StrikeWidth * 0.45f, enemy.HullRadius)) continue;

                float raw = OkadaCommon.ApplyPreyBonus(caster, enemy, baseRaw);
                var def = sim.ResolveDefense(enemy, lvl, dir, start, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f && hasSa4 && !enemy.IsComboProtected)
                    sim.ApplyModifier<RootModifier>(enemy, caster, SaDebuffDuration, isDirect: false);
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
            ClonesActive = false;
            ClonesStruck = false;
            ClonesRemaining = 0f;
            hitIds.Clear();
        }
    }
}

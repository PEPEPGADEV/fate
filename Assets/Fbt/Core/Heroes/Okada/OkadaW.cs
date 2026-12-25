using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>Snapshot-synced stationary iaido decoy planted by Okada W (and Q/E/T under Red 12 PhantomIaido).</summary>
    public struct OkadaIaidoDecoy
    {
        public Vector2 Position;
        public Vector2 Facing;
        public float Remaining;
        public float TotalDuration;
        public float ArmRemaining;
        public bool Manslayer;
        public float ChainDelayRemaining;
        public Vector2 ChainTargetPos;
    }

    /// <summary>Snapshot-synced visual &amp; timing record of a synchronized iaido clone lunge for View rendering.</summary>
    public struct OkadaSyncCloneDash
    {
        public Vector2 Start;
        public Vector2 End;
        public float Remaining;
        public float TotalDuration;
        public bool Manslayer;
    }

    /// <summary>
    /// Okada W — Moon Feint &amp; Iaido Decoy («Лунный финт»).
    /// Base kit: sweeps a wide crescent slash toward the cursor while backstepping away, leaving a stationary
    /// spectral iaido decoy clone at the cast origin for 2.6 s (1:1 visual match with E Iaido Stance).
    /// Recast W while decoy is alive: blinks back to the decoy and lunges forward with a piercing counter-slash.
    /// Proximity trap: if an enemy steps within 280 u of an armed decoy, it springs automatically, slicing and rooting for 0.65 s.
    /// Red 12 (<see cref="OkadaTalents.PhantomIaido"/>): W gains 2 charges, holds up to 3 persistent 6.0 s iaido decoys
    /// (also planted by Q, E, and T), Alt+W swaps Okada with the clone nearest the cursor on a 1.5 s CD (leaving a clone behind),
    /// and E/trap/T trigger synchronized cross-iaido lunges across clones with anti-oneshot repeat scaling.
    /// </summary>
    public sealed class OkadaW : Ability, ISlotHighlightAbility, IChargeAbility
    {
        public const string Name = "okada_flashblade";
        const float SyncDashVisualDuration = 0.20f;

        public float Distance { get; private set; } = 460f;
        public float Speed { get; private set; } = 1950f;
        public float SlashRadius { get; private set; } = 340f;
        public float AgiMultiplier { get; private set; } = 2.60f;
        public float CloneAgiMultiplier { get; private set; } = 2.00f;
        public float MaxChargeBonusPercent { get; private set; } = 75f;
        public float CloneDuration { get; private set; } = 2.60f;
        public float CloneTriggerRadius { get; private set; } = 280f;
        public float CloneArmDelay { get; private set; } = 0.22f;
        public float CloneRootDuration { get; private set; } = 0.65f;

        // Snapshot-serialized multi-decoy, charge, swap, and synchronized lunge state
        ChargePool charges = new ChargePool(1, 12.5f);
        readonly List<OkadaIaidoDecoy> decoys = new List<OkadaIaidoDecoy>(OkadaTalents.PhantomIaidoMaxDecoys);
        readonly List<OkadaSyncCloneDash> syncDashes = new List<OkadaSyncCloneDash>(OkadaTalents.PhantomIaidoMaxDecoys);

        // Authority-only anti-oneshot diminishing returns per enemy hero within PhantomIaidoRepeatWindow
        readonly Dictionary<int, long> lastCloneHitTickByEnemy = new Dictionary<int, long>(8);

        public float SwapCooldownRemaining { get; private set; }
        public Vector2 LastSwapOrigin { get; private set; }
        public float LastTriggeredCharge { get; private set; }

        public int DecoyCount => decoys.Count;
        public OkadaIaidoDecoy GetDecoy(int index) => decoys[index];
        public int SyncDashCount => syncDashes.Count;
        public OkadaSyncCloneDash GetSyncDash(int index) => syncDashes[index];
        public int Charges => charges.Charges;

        // Convenience properties for single-decoy base behavior and tests
        public bool DecoyActive => decoys.Count > 0;
        public Vector2 DecoyPos => decoys.Count > 0 ? decoys[0].Position : Vector2.Zero;
        public Vector2 DecoyFacing => decoys.Count > 0 ? decoys[0].Facing : Vector2.UnitX;
        public float DecoyRemaining => decoys.Count > 0 ? decoys[0].Remaining : 0f;
        public bool DecoyManslayer => decoys.Count > 0 && decoys[0].Manslayer;
        public float DecoyChargeFraction => decoys.Count > 0 ? ComputeChargeFraction(decoys[0]) : 0f;

        public float ComputeChargeFraction(in OkadaIaidoDecoy d) => ComputeChargeFraction(null, d);

        public float ComputeChargeFraction(Unit caster, in OkadaIaidoDecoy d)
        {
            if (d.TotalDuration <= 1e-4f) return 0f;
            float baseCharge = OkadaTalents.HasPhantomGlint(caster) ? OkadaTalents.PhantomGlintBaseCharge : 0f;
            float elapsed = MathF.Max(0f, d.TotalDuration - d.Remaining);
            if (OkadaTalents.HasSheathPoise(caster))
                elapsed *= OkadaTalents.SheathPoiseChargeRateMult;
            float fullTime = MathF.Min(d.TotalDuration, OkadaTalents.PhantomIaidoChargeFullTime);
            return Math.Clamp(baseCharge + elapsed / MathF.Max(1e-4f, fullTime), 0f, 1f);
        }

        public float ChargeDamageMultiplier(float chargeFrac) =>
            1f + Math.Clamp(chargeFrac, 0f, 1f) * (MathF.Max(0f, MaxChargeBonusPercent) / 100f);

        public int CombatLevel { get; private set; } = 1;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DashSlash;
        public override float RangeHint => SlashRadius;
        public override bool HasCombatLevel => true;
        internal override bool HasSnapshotState => true;

        public static OkadaW FromData()
        {
            var w = new OkadaW
            {
                CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 1f),
                CastTime = HeroData.Value(Name, "custom_cast_time"),
                Cooldown = HeroData.Value(Name, "custom_cooldown"),
                Distance = HeroData.Value(Name, "distance"),
                Speed = HeroData.Value(Name, "speed"),
                SlashRadius = HeroData.Value(Name, "radius"),
                AgiMultiplier = HeroData.Value(Name, "agi_mult"),
                CloneAgiMultiplier = HeroData.Value(Name, "clone_agi_mult"),
                MaxChargeBonusPercent = Kv1.Float(Kv1.Block(HeroData.Ability(Name), "AbilityValues"), "max_charge_bonus_pct", 75f),
                CloneDuration = HeroData.Value(Name, "clone_duration"),
                CloneTriggerRadius = HeroData.Value(Name, "clone_trigger_radius"),
                CloneArmDelay = HeroData.Value(Name, "clone_arm_delay"),
                CloneRootDuration = HeroData.Value(Name, "clone_root_duration"),
            };
            w.charges = new ChargePool(1, w.Cooldown);
            return w;
        }

        public static OkadaW Of(Unit u) => u?.FindAbility<OkadaW>();

        public int MaxChargesFor(Unit caster) =>
            OkadaTalents.HasPhantomIaido(caster) ? OkadaTalents.PhantomIaidoWCharges : 1;

        public int MaxDecoysFor(Unit caster) =>
            OkadaTalents.HasPhantomIaido(caster) ? OkadaTalents.PhantomIaidoMaxDecoys : 1;

        public float EffectiveDecoyDuration(Unit caster) =>
            (OkadaTalents.HasPhantomIaido(caster) ? OkadaTalents.PhantomIaidoDecoyDuration : CloneDuration)
            + (OkadaTalents.HasPhantomGlint(caster) ? OkadaTalents.PhantomGlintBonusDuration : 0f);

        public float EffectiveChargeRestoreTime(Unit caster) =>
            MathF.Max(1f, Cooldown) * (caster?.CooldownMultiplier ?? 1f);

        public float EffectiveSwapCooldown(Unit caster) =>
            OkadaTalents.PhantomIaidoSwapCooldown * (caster?.CooldownMultiplier ?? 1f);

        public float EffectiveDistance(Unit caster) => Distance;

        public float EffectiveSlashRadius(Unit caster) => SlashRadius;

        internal void ReduceCooldownBy(Unit caster, float seconds)
        {
            if (seconds <= 0f) return;
            if (CooldownRemaining > 0f)
                CooldownRemaining = MathF.Max(0f, CooldownRemaining - seconds);
            if (OkadaTalents.HasPhantomIaido(caster))
                charges.Step(MaxChargesFor(caster), 1, EffectiveChargeRestoreTime(caster), seconds, wtf: false);
        }

        public float EffectiveAgiMultiplier(Unit caster) => AgiMultiplier;

        public override float RangeHintFor(Unit caster) => EffectiveSlashRadius(caster);

        public override bool AllowsOptionalUnitTarget(Unit caster) =>
            OkadaTalents.HasPhantomIaido(caster) && decoys.Count > 0;

        public override bool AllowsPointTarget(Unit caster) => true;

        public override bool AllowsSelfTarget(Unit caster) =>
            OkadaTalents.HasPhantomIaido(caster) && decoys.Count > 0;

        public override bool PreservesCursorPointOnSelfCast(Unit caster) =>
            OkadaTalents.HasPhantomIaido(caster);

        public override bool CanBypassCooldownForSelfCast(Unit caster) =>
            OkadaTalents.HasPhantomIaido(caster) && decoys.Count > 0
            && SwapCooldownRemaining <= Simulation.Epsilon;

        protected internal override bool CanTarget(Simulation sim, Unit caster, CastTarget target) =>
            target.Unit == null || (caster != null && target.Unit == caster && OkadaTalents.HasPhantomIaido(caster));

        public override (int current, int max) SlotCounter(Unit caster) =>
            charges.SlotCounter(MaxChargesFor(caster));

        public override (float remaining, float total) ChargeCooldown =>
            charges.ChargeCooldown(1);

        public bool IsSlotHighlighted(Simulation sim, Unit caster) => DecoyActive;

        public override string SlotBadgeText(Unit caster)
        {
            if (OkadaTalents.HasPhantomIaido(caster))
                return decoys.Count > 0 ? $"{decoys.Count}/{OkadaTalents.PhantomIaidoMaxDecoys}" : null;
            return DecoyActive ? $"×{ChargeDamageMultiplier(ComputeChargeFraction(caster, decoys[0])):0.#}" : null;
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (OkadaTalents.HasPhantomIaido(caster))
            {
                if (SwapCooldownRemaining > 1e-4f)
                {
                    float tot = EffectiveSwapCooldown(caster);
                    remainingSeconds = SwapCooldownRemaining;
                    return tot > 1e-4f ? Math.Clamp(SwapCooldownRemaining / tot, 0f, 1f) : 0f;
                }
                remainingSeconds = 0f;
                return -1f;
            }
            if (DecoyActive && decoys[0].TotalDuration > 1e-4f)
            {
                remainingSeconds = decoys[0].Remaining;
                return Math.Clamp(decoys[0].Remaining / decoys[0].TotalDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        public override bool IsReadyFor(Unit caster)
        {
            if (OkadaTalents.HasPhantomIaido(caster))
                return (CooldownRemaining <= Simulation.Epsilon && charges.Charges > 0)
                    || (decoys.Count > 0 && SwapCooldownRemaining <= Simulation.Epsilon);
            return base.IsReadyFor(caster);
        }

        public override bool IsReadyFor(Simulation sim, Unit caster) => IsReadyFor(caster);

        protected internal override bool CanCast(Simulation sim, Unit caster)
        {
            if (OkadaTalents.HasPhantomIaido(caster))
                return (charges.Charges > 0 && !caster.IsRooted)
                    || (decoys.Count > 0 && SwapCooldownRemaining <= Simulation.Epsilon && !caster.IsTeleportLocked && !caster.IsStunned);
            return DecoyActive ? !caster.IsStunned : !caster.IsRooted;
        }

        public override float CastTimeFor(Unit caster) =>
            !OkadaTalents.HasPhantomIaido(caster) && DecoyActive ? 0f : base.CastTimeFor(caster);

        internal override bool CancelsDashOnCast(Unit caster) => true;

        /// <summary>
        /// Returns the decoy index that pressing W at <paramref name="cursorPoint"/> would immediately swap to under
        /// <see cref="OkadaTalents.PhantomIaido"/>, or -1 if W would cast a normal Moon Feint instead.
        /// Swaps when cursor hovers within <see cref="OkadaTalents.PhantomIaidoCursorSwapRadius"/> of any clone OR when W has 0 charges left.
        /// </summary>
        public int ResolvePhantomSwapDecoyIndex(Unit caster, Vector2 cursorPoint, bool forceSelfCast = false)
        {
            if (!OkadaTalents.HasPhantomIaido(caster) || decoys.Count == 0 || SwapCooldownRemaining > Simulation.Epsilon)
                return -1;

            int bestIdx = -1;
            float bestSq = float.MaxValue;
            for (int i = 0; i < decoys.Count; i++)
            {
                float dSq = Vector2.DistanceSquared(decoys[i].Position, cursorPoint);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    bestIdx = i;
                }
            }
            if (bestIdx < 0) return -1;
            if (forceSelfCast || charges.Charges <= 0)
                return bestIdx;
            float snap = OkadaTalents.PhantomIaidoCursorSwapRadius;
            return bestSq <= snap * snap ? bestIdx : -1;
        }

        internal override bool CanInterceptCast(Simulation sim, Unit caster) =>
            OkadaTalents.HasPhantomIaido(caster) && decoys.Count > 0 && SwapCooldownRemaining <= Simulation.Epsilon;

        protected internal override bool TryInterceptCast(Simulation sim, Unit caster, CastTarget target, out bool handled)
        {
            handled = false;
            if (caster == null || !OkadaTalents.HasPhantomIaido(caster))
                return false;

            bool isAltSelfCast = target.Unit == caster;
            int swapIdx = ResolvePhantomSwapDecoyIndex(caster, target.Point, forceSelfCast: isAltSelfCast);
            if (isAltSelfCast)
            {
                // Always consume Alt+W self-cast attempts cleanly so an on-cooldown or empty Alt+W never wastes a W charge.
                handled = true;
                if (swapIdx >= 0 && caster.IsAlive && !caster.IsStunned && !caster.IsSilenced
                    && !caster.HasModifierActionBlocker && !caster.IsTeleportLocked)
                    ExecutePhantomSwap(sim, caster, swapIdx, target.Point);
                return true;
            }

            if (swapIdx >= 0)
            {
                if (!caster.IsAlive || caster.IsStunned || caster.IsSilenced
                    || caster.HasModifierActionBlocker || caster.IsTeleportLocked)
                    return false;
                handled = true;
                ExecutePhantomSwap(sim, caster, swapIdx, target.Point);
                return true;
            }

            return false;
        }

        internal void OnPhantomIaidoUnlocked(Unit caster)
        {
            float cd = CooldownRemaining;
            charges.SyncTalents(OkadaTalents.PhantomIaidoWCharges, 1, EffectiveChargeRestoreTime(caster), ref cd, grantBonusCharges: 1);
            CooldownRemaining = cd;
        }

        public float RefillCharges(Unit caster) =>
            charges.Refill(MaxChargesFor(caster), 1, EffectiveChargeRestoreTime(caster));

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            if (OkadaTalents.HasPhantomIaido(caster))
            {
                charges.SpendCharge(OkadaTalents.PhantomIaidoWCharges, EffectiveChargeRestoreTime(caster), sim.Wtf);
                CooldownRemaining = sim.Wtf ? 0f : OkadaTalents.PhantomIaidoWCastGap;
                return;
            }
            // Base kit: keep W recast unlocked while the decoy stands; full CD starts once recast/trap/expiry finishes.
            if (DecoyActive)
            {
                CooldownRemaining = 0f;
                return;
            }
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        internal void PlantDecoy(Simulation sim, Unit caster, Vector2 pos, Vector2 facing, bool manslayer, float armDelay = -1f)
        {
            if (sim == null || caster == null) return;
            int maxDecoys = MaxDecoysFor(caster);
            while (decoys.Count >= maxDecoys)
                decoys.RemoveAt(0);

            float dur = EffectiveDecoyDuration(caster);
            decoys.Add(new OkadaIaidoDecoy
            {
                Position = pos,
                Facing = OkadaCommon.SafeDir(facing, caster.Facing),
                Remaining = dur,
                TotalDuration = dur,
                ArmRemaining = armDelay >= 0f ? armDelay : CloneArmDelay,
                Manslayer = manslayer,
                ChainDelayRemaining = 0f,
                ChainTargetPos = Vector2.Zero,
            });
            EmitCue(sim, caster, OkadaCues.WCloneStart, pos);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            bool phantomIaido = OkadaTalents.HasPhantomIaido(caster);
            if (!phantomIaido && DecoyActive)
            {
                ExecuteBaseDecoySwapStrike(sim, caster, target.Point);
                return;
            }
            if (caster.IsRooted) return;

            Vector2 origin = caster.Position;
            Vector2 dir = OkadaCommon.SafeDir(target.Point - origin, caster.Facing);
            Simulation.Face(caster, dir, instant: true);

            bool manslayer = OkadaCommon.HasManslayer(caster);

            // 1. Wide front crescent sweep toward cursor
            float sheathMult = OkadaCommon.ConsumeSheathDamageMultiplier(caster);
            EmitCue(sim, caster, OkadaCues.WSlash, origin);
            if (sim.IsAuthority)
                DealArcSlash(sim, caster, origin, dir, EffectiveSlashRadius(caster), caster.Agility * EffectiveAgiMultiplier(caster) * sheathMult);

            // 2. Plant stationary iaido decoy at origin (matches E Iaido Stance 1:1)
            PlantDecoy(sim, caster, origin, dir, manslayer);

            // 3. Agile evasive backstep away from the slash direction (pure evasive movement, Level 0 — never falsely clashes attacks)
            float backDist = EffectiveDistance(caster);
            Vector2 backDest = origin - dir * backDist;
            float backSpeed = manslayer ? Speed * 1.25f : Speed;
            var dp = new DashParams
            {
                Duration = backDist / MathF.Max(1f, backSpeed) + Simulation.TickDt,
                HitRadius = 0f,
                ForwardRadius = -1f,
                CollisionRadius = 0f,
                Level = 0,
                NoUnitHits = true,
                KeepFacing = true,
                TerrainMode = manslayer ? DashTerrainMode.PassThroughAndSettle : DashTerrainMode.Stop,
            };
            sim.StartDash(caster, this, backDest, backSpeed, dp);
            if (!phantomIaido)
                CooldownRemaining = 0f;
        }

        void ExecuteBaseDecoySwapStrike(Simulation sim, Unit caster, Vector2 aimPoint)
        {
            if (decoys.Count == 0) return;
            var d = decoys[0];
            Vector2 prevPos = caster.Position;
            Vector2 decoyAt = d.Position;
            float chargeFrac = ComputeChargeFraction(caster, d);

            decoys.Clear();
            LastTriggeredCharge = chargeFrac;
            if (caster.Dash != null)
                sim.EndDash(caster, DashEnd.Interrupted);
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);

            Vector2 strikeDir = OkadaCommon.SafeDir(aimPoint - decoyAt, d.Facing);
            if (!caster.IsTeleportLocked)
            {
                LastSwapOrigin = prevPos;
                Vector2 landed = sim.FindClearSpace(caster, sim.ClampBlink(prevPos, decoyAt));
                caster.SnapPosition(landed, sim.Tick);
                Simulation.Face(caster, strikeDir, instant: true);
                sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: landed);
                EmitCue(sim, caster, OkadaCues.WSwap, landed);
            }
            else
            {
                LastSwapOrigin = decoyAt;
                EmitCue(sim, caster, OkadaCues.WCloneSlash, decoyAt);
            }

            if (!sim.IsAuthority) return;

            ApplySwapHasteIfUnlocked(sim, caster);
            float sheathMult = OkadaCommon.ConsumeSheathDamageMultiplier(caster);
            TrySliceProjectilesOnCharge(sim, caster, decoyAt, decoyAt + strikeDir * 480f, 155f * 0.5f, chargeFrac);
            float mult = CloneAgiMultiplier * ChargeDamageMultiplier(chargeFrac) * sheathMult;
            DealLineCounter(sim, caster, decoyAt, strikeDir, 480f, 155f, caster.Agility * mult, applyRepeatScaling: false);
        }

        static void ApplySwapHasteIfUnlocked(Simulation sim, Unit caster)
        {
            if (sim == null || !sim.IsAuthority || caster == null || !caster.IsAlive || !OkadaTalents.HasPhantomGlint(caster))
                return;
            var mod = sim.ApplyModifier<OkadaSwapHasteModifier>(caster, caster, OkadaTalents.PhantomGlintSwapHasteDuration, isDirect: true);
            if (mod != null)
            {
                mod.HastePercent = OkadaTalents.PhantomGlintSwapHastePercent;
                mod.TotalDuration = OkadaTalents.PhantomGlintSwapHasteDuration;
            }
        }

        /// <summary>
        /// Red 12 (PhantomIaido): swaps Okada with the selected iaido decoy (cursor hover, 0-charge W, or Alt+W),
        /// leaving a decoy with the SAME charge &amp; remaining lifetime at Okada's old spot, and executes the charged line slash.
        /// </summary>
        void ExecutePhantomSwap(Simulation sim, Unit caster, int bestIdx, Vector2 cursorPoint)
        {
            if (bestIdx < 0 || bestIdx >= decoys.Count) return;

            var chosen = decoys[bestIdx];
            Vector2 prevPos = caster.Position;
            Vector2 decoyAt = chosen.Position;
            float chargeFrac = ComputeChargeFraction(caster, chosen);

            // Aim the counter-slash toward cursor (or toward nearest enemy hero if cursor was right on top of the decoy).
            Vector2 strikeDir;
            if (Vector2.DistanceSquared(cursorPoint, decoyAt) > 45f * 45f)
            {
                strikeDir = OkadaCommon.SafeDir(cursorPoint - decoyAt, chosen.Facing);
            }
            else
            {
                Unit nearestEnemy = FindNearestEnemyHero(sim, caster, decoyAt, 560f);
                strikeDir = nearestEnemy != null
                    ? OkadaCommon.SafeDir(nearestEnemy.Position - decoyAt, chosen.Facing)
                    : chosen.Facing;
            }

            chosen.Position = prevPos;
            chosen.Facing = OkadaCommon.SafeDir(decoyAt - prevPos, chosen.Facing);
            chosen.ArmRemaining = MathF.Max(chosen.ArmRemaining, 0.16f);
            chosen.ChainDelayRemaining = 0f;
            decoys[bestIdx] = chosen;

            LastTriggeredCharge = chargeFrac;
            LastSwapOrigin = prevPos;
            SwapCooldownRemaining = sim.Wtf ? 0f : EffectiveSwapCooldown(caster);
            if (caster.Dash != null)
                sim.EndDash(caster, DashEnd.Interrupted);

            Vector2 landed = sim.FindClearSpace(caster, sim.ClampBlink(prevPos, decoyAt));
            caster.SnapPosition(landed, sim.Tick);
            Simulation.Face(caster, strikeDir, instant: true);
            sim.EmitEvent(caster.Id, SimEventKind.Blink, caster.abilities.IndexOf(this), position: landed);
            EmitCue(sim, caster, OkadaCues.WSwap, landed);

            if (!sim.IsAuthority) return;

            ApplySwapHasteIfUnlocked(sim, caster);
            float sheathMult = OkadaCommon.ConsumeSheathDamageMultiplier(caster);
            TrySliceProjectilesOnCharge(sim, caster, landed, landed + strikeDir * 480f, 155f * 0.5f, chargeFrac);
            float mult = CloneAgiMultiplier * ChargeDamageMultiplier(chargeFrac) * sheathMult;
            DealLineCounter(sim, caster, landed, strikeDir, 480f, 155f, caster.Agility * mult, applyRepeatScaling: true);
        }

        static Unit FindNearestEnemyHero(Simulation sim, Unit caster, Vector2 origin, float maxRadius)
        {
            Unit best = null;
            float bestSq = maxRadius * maxRadius;
            bool bestIsHero = false;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!OkadaCommon.IsHeroOrSharedStand(u) || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                float dSq = Vector2.DistanceSquared(origin, u.Position);
                if (dSq > maxRadius * maxRadius) continue;
                bool isHero = u.Kind == UnitKind.Hero;
                if (best == null || (isHero && !bestIsHero) || (isHero == bestIsHero && dSq < bestSq))
                {
                    bestSq = dSq;
                    best = u;
                    bestIsHero = isHero;
                }
            }
            return best;
        }

        /// <summary>
        /// Red 12 (PhantomIaido): triggered by E iaido lunge — all active W decoys simultaneously unsheathe
        /// and lunge toward <paramref name="aimPoint"/> with their accumulated charge.
        /// </summary>
        internal void TriggerAllDecoysSyncLunge(Simulation sim, Unit caster, Vector2 aimPoint, bool fromCounter)
        {
            if (sim == null || caster == null || !OkadaTalents.HasPhantomIaido(caster) || decoys.Count == 0)
                return;

            for (int i = decoys.Count - 1; i >= 0; i--)
            {
                var d = decoys[i];
                decoys.RemoveAt(i);
                FireSingleCloneSyncLunge(sim, caster, d, aimPoint, applyRoot: !fromCounter);
            }
        }

        /// <summary>
        /// Red 12 (PhantomIaido): triggered on T Domain emerge — all decoys inside the domain simultaneously
        /// lunge straight through <paramref name="focusPoint"/>.
        /// </summary>
        internal void TriggerDomainDecoysLunge(Simulation sim, Unit caster, Vector2 domainCenter, float domainRadius, Vector2 focusPoint)
        {
            if (sim == null || caster == null || !OkadaTalents.HasPhantomIaido(caster) || decoys.Count == 0)
                return;

            float limSq = (domainRadius + 40f) * (domainRadius + 40f);
            for (int i = decoys.Count - 1; i >= 0; i--)
            {
                var d = decoys[i];
                if (Vector2.DistanceSquared(d.Position, domainCenter) > limSq) continue;
                decoys.RemoveAt(i);
                FireSingleCloneSyncLunge(sim, caster, d, focusPoint, applyRoot: false);
            }
        }

        void FireSingleCloneSyncLunge(Simulation sim, Unit caster, in OkadaIaidoDecoy d, Vector2 targetPoint, bool applyRoot)
        {
            Vector2 dir = OkadaCommon.SafeDir(targetPoint - d.Position, d.Facing);
            float rawDist = Vector2.Distance(d.Position, targetPoint) + 140f;
            float lungeLen = Math.Clamp(rawDist, 240f, OkadaTalents.PhantomIaidoSyncLungeRange);
            Vector2 end = d.Position + dir * lungeLen;
            float chargeFrac = ComputeChargeFraction(caster, d);
            bool red = d.Manslayer || OkadaCommon.HasManslayer(caster);

            if (syncDashes.Count >= OkadaTalents.PhantomIaidoMaxDecoys)
                syncDashes.RemoveAt(0);
            syncDashes.Add(new OkadaSyncCloneDash
            {
                Start = d.Position,
                End = end,
                Remaining = SyncDashVisualDuration,
                TotalDuration = SyncDashVisualDuration,
                Manslayer = red,
            });
            LastTriggeredCharge = chargeFrac;
            EmitCue(sim, caster, OkadaCues.WCloneSyncLunge, d.Position);

            if (!sim.IsAuthority || !caster.IsAlive) return;

            TrySliceProjectilesOnCharge(sim, caster, d.Position, end, 155f * 0.5f, chargeFrac);
            float mult = CloneAgiMultiplier * ChargeDamageMultiplier(chargeFrac);
            DealLineCounter(sim, caster, d.Position, dir, lungeLen, 155f, caster.Agility * mult,
                applyRepeatScaling: true, applyRoot: applyRoot);
        }

        void TrySliceProjectilesOnCharge(Simulation sim, Unit caster, Vector2 start, Vector2 end, float halfWidth, float chargeFrac)
        {
            if (!OkadaTalents.HasSheathPoise(caster) || chargeFrac < OkadaTalents.SheathPoiseSliceMinCharge)
                return;
            int maxLvl = chargeFrac >= OkadaTalents.SheathPoiseFullChargeThreshold ? 2 : 1;
            OkadaCommon.SliceEnemyProjectilesAlongSegment(sim, caster, start, end, halfWidth, maxLvl, this);
        }

        void TriggerProximityTrap(Simulation sim, Unit caster, int decoyIndex, Unit intruder)
        {
            var d = decoys[decoyIndex];
            decoys.RemoveAt(decoyIndex);

            Vector2 pos = d.Position;
            Vector2 dir = OkadaCommon.SafeDir(intruder.Position - pos, d.Facing);
            float chargeFrac = ComputeChargeFraction(caster, d);
            bool phantomIaido = OkadaTalents.HasPhantomIaido(caster);

            LastTriggeredCharge = chargeFrac;
            if (!phantomIaido)
                CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            EmitCue(sim, caster, OkadaCues.WCloneSlash, pos);

            // Red 12: nearby armed decoys lock onto the caught intruder and lunge 0.18 s later!
            if (phantomIaido && decoys.Count > 0)
            {
                float chainSq = OkadaTalents.PhantomIaidoChainRange * OkadaTalents.PhantomIaidoChainRange;
                for (int i = 0; i < decoys.Count; i++)
                {
                    var other = decoys[i];
                    if (other.ChainDelayRemaining > 0f || other.ArmRemaining > 1e-4f) continue;
                    if (Vector2.DistanceSquared(other.Position, intruder.Position) <= chainSq)
                    {
                        other.ChainDelayRemaining = OkadaTalents.PhantomIaidoChainDelay;
                        other.ChainTargetPos = intruder.Position;
                        other.Facing = OkadaCommon.SafeDir(intruder.Position - other.Position, other.Facing);
                        decoys[i] = other;
                    }
                }
            }

            if (!sim.IsAuthority) return;

            float mult = CloneAgiMultiplier * ChargeDamageMultiplier(chargeFrac);
            DealTrapAoE(sim, caster, pos, dir, CloneTriggerRadius + 50f, caster.Agility * mult, applyRepeatScaling: phantomIaido);
        }

        float ComputeCloneRepeatScale(Simulation sim, Unit enemy, bool applyRepeatScaling)
        {
            if (!applyRepeatScaling || sim == null || enemy == null) return 1f;
            int key = OkadaCommon.ResolveSharedHealthKey(sim, enemy);
            long windowTicks = Math.Max(1L, (long)MathF.Round(OkadaTalents.PhantomIaidoRepeatWindow / Simulation.TickDt));
            if (lastCloneHitTickByEnemy.TryGetValue(key, out long prevTick) && sim.Tick - prevTick <= windowTicks)
            {
                lastCloneHitTickByEnemy[key] = sim.Tick;
                return OkadaTalents.PhantomIaidoRepeatDamageScale;
            }
            lastCloneHitTickByEnemy[key] = sim.Tick;
            return 1f;
        }

        void DealArcSlash(Simulation sim, Unit caster, Vector2 origin, Vector2 dir, float radius, float baseRaw)
        {
            int lvl = EffectiveCombatLevel(caster);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                float reach = radius + enemy.HullRadius;
                Vector2 to = enemy.Position - origin;
                float dSq = to.LengthSquared();
                if (dSq > reach * reach) continue;
                if (dSq > 400f && Vector2.Dot(Vector2.Normalize(to), dir) < -0.15f) continue;

                var def = sim.ResolveDefense(enemy, lvl, dir, origin, canParry: false, out _, blockedDamage: baseRaw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, enemy, baseRaw, isDirect: false);
                if (dealt > 0f)
                    OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
            }
        }

        void DealLineCounter(Simulation sim, Unit caster, Vector2 origin, Vector2 dir, float len, float width, float baseRaw,
            bool applyRepeatScaling, bool applyRoot = true)
        {
            int lvl = EffectiveCombatLevel(caster);
            Vector2 end = origin + dir * len;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                if (!OkadaCommon.IsPointInLine(enemy.Position, origin, end, width * 0.5f, enemy.HullRadius)) continue;

                float raw = baseRaw * ComputeCloneRepeatScale(sim, enemy, applyRepeatScaling);
                var def = sim.ResolveDefense(enemy, lvl, dir, origin, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                {
                    if (applyRoot && !enemy.IsComboProtected && !Simulation.IsProtectedByActiveDash(caster, enemy, lvl)
                        && !sim.IsSkillControlIntercepted(caster, enemy, this))
                        sim.ApplyModifier<RootModifier>(enemy, caster, CloneRootDuration, isDirect: false);
                    OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
                }
            }
        }

        void DealTrapAoE(Simulation sim, Unit caster, Vector2 center, Vector2 dir, float radius, float baseRaw, bool applyRepeatScaling)
        {
            int lvl = EffectiveCombatLevel(caster);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                float reach = radius + enemy.HullRadius;
                if (Vector2.DistanceSquared(center, enemy.Position) > reach * reach) continue;

                float raw = baseRaw * ComputeCloneRepeatScale(sim, enemy, applyRepeatScaling);
                var def = sim.ResolveDefense(enemy, lvl, dir, center, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                {
                    if (!enemy.IsComboProtected && !Simulation.IsProtectedByActiveDash(caster, enemy, lvl)
                        && !sim.IsSkillControlIntercepted(caster, enemy, this))
                        sim.ApplyModifier<RootModifier>(enemy, caster, CloneRootDuration, isDirect: false);
                    OkadaCommon.TryConsumeDeathblowProc(sim, caster, enemy, this);
                }
            }
        }

        internal override void StepWhileDead(Simulation sim, Unit caster, float dt)
        {
            if (SwapCooldownRemaining > 0f)
                SwapCooldownRemaining = MathF.Max(0f, SwapCooldownRemaining - dt);
            charges.Step(MaxChargesFor(caster), 1, EffectiveChargeRestoreTime(caster), dt, sim.Wtf);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (SwapCooldownRemaining > 0f)
                SwapCooldownRemaining = MathF.Max(0f, SwapCooldownRemaining - cdDt);

            charges.Step(MaxChargesFor(caster), 1, EffectiveChargeRestoreTime(caster), cdDt, sim.Wtf);

            for (int i = syncDashes.Count - 1; i >= 0; i--)
            {
                var sd = syncDashes[i];
                sd.Remaining -= dt;
                if (sd.Remaining <= 0f) syncDashes.RemoveAt(i);
                else syncDashes[i] = sd;
            }

            if (decoys.Count == 0) return;

            bool phantomIaido = OkadaTalents.HasPhantomIaido(caster);
            var okR = phantomIaido ? OkadaR.Of(caster) : null;
            bool domainActive = okR != null && okR.IsActive;
            float domainRadSq = 0f;
            Vector2 domainCenter = Vector2.Zero;
            if (domainActive)
            {
                float r = okR.EffectiveDomainRadius(caster) + 25f;
                domainRadSq = r * r;
                domainCenter = okR.DomainCenter;
            }

            float trigSq = CloneTriggerRadius * CloneTriggerRadius;
            for (int i = decoys.Count - 1; i >= 0; i--)
            {
                var d = decoys[i];
                if (d.ArmRemaining > 0f)
                    d.ArmRemaining = MathF.Max(0f, d.ArmRemaining - dt);

                // Synchronized follow-up lunge triggered by another decoy catching an intruder
                if (d.ChainDelayRemaining > 0f)
                {
                    d.ChainDelayRemaining -= dt;
                    if (d.ChainDelayRemaining <= 0f)
                    {
                        decoys.RemoveAt(i);
                        using (sim.Acting(caster, this))
                            FireSingleCloneSyncLunge(sim, caster, d, d.ChainTargetPos, applyRoot: true);
                        continue;
                    }
                    decoys[i] = d;
                    continue;
                }

                // Pause expiry for decoys anchored inside active T Domain of Silence!
                bool anchoredInDomain = domainActive && Vector2.DistanceSquared(d.Position, domainCenter) <= domainRadSq;
                if (!anchoredInDomain)
                    d.Remaining -= dt;

                if (d.Remaining <= 0f)
                {
                    decoys.RemoveAt(i);
                    if (!phantomIaido && decoys.Count == 0 && CooldownRemaining <= 0f)
                        CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                    continue;
                }

                decoys[i] = d;

                if (sim.IsAuthority && d.ArmRemaining <= 1e-4f && caster.IsAlive)
                {
                    Unit intruder = null;
                    float bestSq = float.MaxValue;
                    bool bestIsHero = false;
                    for (int uIdx = 0; uIdx < sim.Units.Count; uIdx++)
                    {
                        var u = sim.Units[uIdx];
                        if (!OkadaCommon.IsHeroOrSharedStand(u) || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                        float dSq = Vector2.DistanceSquared(d.Position, u.Position);
                        if (dSq > trigSq) continue;
                        bool isHero = u.Kind == UnitKind.Hero;
                        if (intruder == null || (isHero && !bestIsHero) || (isHero == bestIsHero && dSq < bestSq))
                        {
                            bestSq = dSq;
                            intruder = u;
                            bestIsHero = isHero;
                        }
                    }
                    if (intruder != null)
                    {
                        using (sim.Acting(caster, this))
                            TriggerProximityTrap(sim, caster, i, intruder);
                    }
                }
            }
        }

        void ClearDecoys()
        {
            decoys.Clear();
            syncDashes.Clear();
            lastCloneHitTickByEnemy.Clear();
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearDecoys();

        internal override void CancelActive(Simulation sim, Unit caster) => ClearDecoys();

        internal override void WriteState(BinaryWriter w)
        {
            charges.WriteState(w);
            w.Write(SwapCooldownRemaining);
            w.Write(LastSwapOrigin.X); w.Write(LastSwapOrigin.Y);

            w.Write((byte)Math.Min(decoys.Count, OkadaTalents.PhantomIaidoMaxDecoys));
            for (int i = 0; i < decoys.Count && i < OkadaTalents.PhantomIaidoMaxDecoys; i++)
            {
                var d = decoys[i];
                w.Write(d.Position.X); w.Write(d.Position.Y);
                w.Write(d.Facing.X); w.Write(d.Facing.Y);
                w.Write(d.Remaining);
                w.Write(d.TotalDuration);
                w.Write(d.ArmRemaining);
                w.Write(d.Manslayer);
                w.Write(d.ChainDelayRemaining);
                if (d.ChainDelayRemaining > 0f)
                {
                    w.Write(d.ChainTargetPos.X); w.Write(d.ChainTargetPos.Y);
                }
            }

            w.Write((byte)Math.Min(syncDashes.Count, OkadaTalents.PhantomIaidoMaxDecoys));
            for (int i = 0; i < syncDashes.Count && i < OkadaTalents.PhantomIaidoMaxDecoys; i++)
            {
                var sd = syncDashes[i];
                w.Write(sd.Start.X); w.Write(sd.Start.Y);
                w.Write(sd.End.X); w.Write(sd.End.Y);
                w.Write(sd.Remaining);
                w.Write(sd.TotalDuration);
                w.Write(sd.Manslayer);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            charges.ReadState(r, OkadaTalents.PhantomIaidoWCharges, "OkadaW");
            SwapCooldownRemaining = r.ReadSingle();
            LastSwapOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
            if (!(SwapCooldownRemaining >= 0f && SwapCooldownRemaining <= 30f))
                throw new InvalidDataException("Bad OkadaW swap cooldown.");

            byte dCount = r.ReadByte();
            if (dCount > OkadaTalents.PhantomIaidoMaxDecoys)
                throw new InvalidDataException("Bad OkadaW decoy count.");
            decoys.Clear();
            for (int i = 0; i < dCount; i++)
            {
                var pos = new Vector2(r.ReadSingle(), r.ReadSingle());
                var fac = OkadaCommon.ReadFiniteDir(r);
                float rem = r.ReadSingle();
                float tot = r.ReadSingle();
                float arm = r.ReadSingle();
                bool ms = r.ReadBoolean();
                float chainRem = r.ReadSingle();
                Vector2 chainPos = chainRem > 0f ? new Vector2(r.ReadSingle(), r.ReadSingle()) : Vector2.Zero;
                if (!(rem >= 0f && rem <= 20f) || !(tot > 0f && tot <= 20f)
                    || !(arm >= 0f && arm <= 5f) || !(chainRem >= 0f && chainRem <= 5f))
                    throw new InvalidDataException("Bad OkadaW decoy state.");
                decoys.Add(new OkadaIaidoDecoy
                {
                    Position = pos,
                    Facing = fac,
                    Remaining = rem,
                    TotalDuration = tot,
                    ArmRemaining = arm,
                    Manslayer = ms,
                    ChainDelayRemaining = chainRem,
                    ChainTargetPos = chainPos,
                });
            }

            byte sCount = r.ReadByte();
            if (sCount > OkadaTalents.PhantomIaidoMaxDecoys)
                throw new InvalidDataException("Bad OkadaW sync dash count.");
            syncDashes.Clear();
            for (int i = 0; i < sCount; i++)
            {
                var st = new Vector2(r.ReadSingle(), r.ReadSingle());
                var en = new Vector2(r.ReadSingle(), r.ReadSingle());
                float rem = r.ReadSingle();
                float tot = r.ReadSingle();
                bool ms = r.ReadBoolean();
                if (!(rem >= 0f && rem <= 5f) || !(tot > 0f && tot <= 5f))
                    throw new InvalidDataException("Bad OkadaW sync dash state.");
                syncDashes.Add(new OkadaSyncCloneDash
                {
                    Start = st,
                    End = en,
                    Remaining = rem,
                    TotalDuration = tot,
                    Manslayer = ms,
                });
            }
        }

        internal override void ResetSnapshotState()
        {
            ClearDecoys();
            charges.Reset(1, Cooldown);
            SwapCooldownRemaining = 0f;
            LastSwapOrigin = Vector2.Zero;
        }
    }
}

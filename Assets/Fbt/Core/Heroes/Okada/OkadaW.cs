using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Okada W — Moon Feint &amp; Iaido Decoy («Лунный финт»).
    /// First cast: sweeps a wide crescent slash toward the cursor while backstepping away, leaving a stationary
    /// spectral iaido decoy clone at the cast origin for 2.6 s (1:1 visual match with E Iaido Stance).
    /// Recast W while decoy is alive: blinks back to the decoy and lunges forward with a piercing counter-slash.
    /// Proximity trap: if an enemy steps within 280 u of an armed decoy, it springs automatically, slicing and rooting for 0.65 s.
    /// </summary>
    public sealed class OkadaW : Ability, ISlotHighlightAbility
    {
        public const string Name = "okada_flashblade";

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

        // Snapshot-serialized decoy state
        public bool DecoyActive { get; private set; }
        public Vector2 DecoyPos { get; private set; }
        public Vector2 DecoyFacing { get; private set; } = Vector2.UnitX;
        public float DecoyRemaining { get; private set; }
        public float DecoyArmRemaining { get; private set; }
        public bool DecoyManslayer { get; private set; }
        public Vector2 LastSwapOrigin { get; private set; }
        public float LastTriggeredCharge { get; private set; }
        public bool RefundTriggered { get; private set; }

        public float DecoyChargeFraction =>
            DecoyActive && CloneDuration > 1e-4f
                ? Math.Clamp((CloneDuration - DecoyRemaining) / CloneDuration, 0f, 1f)
                : 0f;

        public float ChargeDamageMultiplier(float chargeFrac) =>
            1f + Math.Clamp(chargeFrac, 0f, 1f) * (MathF.Max(0f, MaxChargeBonusPercent) / 100f);

        public int CombatLevel { get; private set; } = 1;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.DashSlash;
        public override float RangeHint => SlashRadius;
        public override bool HasCombatLevel => true;
        internal override bool HasSnapshotState => true;

        public static OkadaW FromData() => new OkadaW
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

        public static OkadaW Of(Unit u) => u?.FindAbility<OkadaW>();

        public float EffectiveDistance(Unit caster) =>
            Distance + (OkadaTalents.HasSwiftFlash(caster) ? OkadaTalents.SwiftFlashBonusWDistance : 0f);

        public float EffectiveSlashRadius(Unit caster) =>
            SlashRadius + (OkadaTalents.HasSwiftFlash(caster) ? OkadaTalents.SwiftFlashBonusWRadius : 0f);

        public float EffectiveAgiMultiplier(Unit caster) =>
            AgiMultiplier + (OkadaTalents.HasFalconSwordplay(caster) ? OkadaTalents.FalconBonusWAgiMult : 0f);

        public override float RangeHintFor(Unit caster) => EffectiveSlashRadius(caster);

        public bool IsSlotHighlighted(Simulation sim, Unit caster) => DecoyActive;

        public override string SlotBadgeText(Unit caster) =>
            DecoyActive ? $"×{ChargeDamageMultiplier(DecoyChargeFraction):0.#}" : null;

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            if (DecoyActive && CloneDuration > 1e-4f)
            {
                remainingSeconds = DecoyRemaining;
                return Math.Clamp(DecoyRemaining / CloneDuration, 0f, 1f);
            }
            remainingSeconds = 0f;
            return -1f;
        }

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            DecoyActive ? !caster.IsStunned : !caster.IsRooted;

        public override float CastTimeFor(Unit caster) => DecoyActive ? 0f : base.CastTimeFor(caster);
        internal override bool CancelsDashOnCast(Unit caster) => true;

        protected internal override void ApplyCompleteCooldown(Simulation sim, Unit caster)
        {
            // Keep W recast unlocked while the decoy stands; full CD starts once recast/trap/expiry finishes.
            if (DecoyActive)
            {
                CooldownRemaining = 0f;
                return;
            }
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (DecoyActive)
            {
                ExecuteDecoySwapStrike(sim, caster, target.Point);
                return;
            }
            if (caster.IsRooted) return;

            Vector2 origin = caster.Position;
            Vector2 dir = OkadaCommon.SafeDir(target.Point - origin, caster.Facing);
            Simulation.Face(caster, dir, instant: true);
            RefundTriggered = false;

            bool manslayer = OkadaCommon.HasManslayer(caster);

            // 1. Wide front crescent sweep toward cursor
            EmitCue(sim, caster, OkadaCues.WSlash, origin);
            if (sim.IsAuthority)
                DealArcSlash(sim, caster, origin, dir, EffectiveSlashRadius(caster), caster.Agility * EffectiveAgiMultiplier(caster), manslayer);

            // 2. Plant single stationary iaido decoy at origin (matches E Iaido Stance 1:1)
            DecoyActive = true;
            DecoyPos = origin;
            DecoyFacing = dir;
            DecoyRemaining = CloneDuration;
            DecoyArmRemaining = CloneArmDelay;
            DecoyManslayer = manslayer;
            EmitCue(sim, caster, OkadaCues.WCloneStart, origin);

            // 3. Agile evasive backstep away from the slash direction
            float backDist = EffectiveDistance(caster);
            Vector2 backDest = origin - dir * backDist;
            float backSpeed = manslayer ? Speed * 1.25f : Speed;
            var dp = DashParams.Default(80f);
            dp.Level = EffectiveCombatLevel(caster);
            dp.NoUnitHits = true;
            dp.KeepFacing = true;
            dp.TerrainMode = manslayer ? DashTerrainMode.PassThroughAndSettle : DashTerrainMode.Stop;
            dp.Duration = backDist / MathF.Max(1f, backSpeed) + Simulation.TickDt;
            sim.StartDash(caster, this, backDest, backSpeed, dp);
            CooldownRemaining = 0f;
        }

        void ExecuteDecoySwapStrike(Simulation sim, Unit caster, Vector2 aimPoint)
        {
            Vector2 prevPos = caster.Position;
            Vector2 decoyAt = DecoyPos;
            bool empowered = DecoyManslayer || OkadaCommon.HasManslayer(caster);
            float chargeFrac = DecoyChargeFraction;

            ClearDecoy();
            LastTriggeredCharge = chargeFrac;
            caster.Dash = null;
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);

            Vector2 strikeDir = OkadaCommon.SafeDir(aimPoint - decoyAt, DecoyFacing);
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

            float mult = (CloneAgiMultiplier + (OkadaTalents.HasFalconSwordplay(caster) ? OkadaTalents.FalconBonusWAgiMult * 0.5f : 0f))
                * ChargeDamageMultiplier(chargeFrac);
            float baseRaw = caster.Agility * mult;
            DealLineCounter(sim, caster, decoyAt, strikeDir, 480f, 155f, baseRaw, empowered);
        }

        void TriggerProximityTrap(Simulation sim, Unit caster, Unit intruder)
        {
            Vector2 pos = DecoyPos;
            bool empowered = DecoyManslayer || OkadaCommon.HasManslayer(caster);
            Vector2 dir = OkadaCommon.SafeDir(intruder.Position - pos, DecoyFacing);
            float chargeFrac = DecoyChargeFraction;

            ClearDecoy();
            LastTriggeredCharge = chargeFrac;
            CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
            EmitCue(sim, caster, OkadaCues.WCloneSlash, pos);

            if (!sim.IsAuthority) return;

            float mult = CloneAgiMultiplier * ChargeDamageMultiplier(chargeFrac);
            float baseRaw = caster.Agility * mult;
            DealTrapAoE(sim, caster, pos, dir, CloneTriggerRadius + 50f, baseRaw, empowered);
        }

        void DealArcSlash(Simulation sim, Unit caster, Vector2 origin, Vector2 dir, float radius, float baseRaw, bool empowered)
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

                float raw = OkadaCommon.ApplyPreyBonus(caster, enemy, baseRaw);
                var def = sim.ResolveDefense(enemy, lvl, dir, origin, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                    TryApplySwordGeniusRefund(caster, enemy, empowered);
            }
        }

        void DealLineCounter(Simulation sim, Unit caster, Vector2 origin, Vector2 dir, float len, float width, float baseRaw, bool empowered)
        {
            int lvl = EffectiveCombatLevel(caster);
            Vector2 end = origin + dir * len;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                if (!OkadaCommon.IsPointInLine(enemy.Position, origin, end, width * 0.5f, enemy.HullRadius)) continue;

                float raw = OkadaCommon.ApplyPreyBonus(caster, enemy, baseRaw);
                var def = sim.ResolveDefense(enemy, lvl, dir, origin, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                {
                    if (!enemy.IsComboProtected)
                        sim.ApplyModifier<RootModifier>(enemy, caster, CloneRootDuration, isDirect: false);
                    TryApplySwordGeniusRefund(caster, enemy, empowered);
                }
            }
        }

        void DealTrapAoE(Simulation sim, Unit caster, Vector2 center, Vector2 dir, float radius, float baseRaw, bool empowered)
        {
            int lvl = EffectiveCombatLevel(caster);
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                float reach = radius + enemy.HullRadius;
                if (Vector2.DistanceSquared(center, enemy.Position) > reach * reach) continue;

                float raw = OkadaCommon.ApplyPreyBonus(caster, enemy, baseRaw);
                var def = sim.ResolveDefense(enemy, lvl, dir, center, canParry: false, out _, blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f)
                {
                    if (!enemy.IsComboProtected)
                        sim.ApplyModifier<RootModifier>(enemy, caster, CloneRootDuration, isDirect: false);
                    TryApplySwordGeniusRefund(caster, enemy, empowered);
                }
            }
        }

        void TryApplySwordGeniusRefund(Unit caster, Unit hitEnemy, bool empowered)
        {
            if (RefundTriggered || !empowered || hitEnemy.Kind != UnitKind.Hero) return;
            if (!OkadaTalents.HasSwordGenius(caster)) return;
            RefundTriggered = true;
            var q = OkadaQ.Of(caster);
            if (q != null && q.CooldownRemaining > 0f)
                q.CooldownRemaining = MathF.Max(0f, q.CooldownRemaining - OkadaTalents.SwordGeniusWRefundSeconds);
            var e = OkadaE.Of(caster);
            if (e != null && e.CooldownRemaining > 0f)
                e.CooldownRemaining = MathF.Max(0f, e.CooldownRemaining - OkadaTalents.SwordGeniusWRefundSeconds);
            var f = OkadaF.Of(caster);
            if (f != null && f.CooldownRemaining > 0f)
                f.CooldownRemaining = MathF.Max(0f, f.CooldownRemaining - OkadaTalents.SwordGeniusWRefundSeconds);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (!DecoyActive) return;

            if (DecoyArmRemaining > 0f)
                DecoyArmRemaining = MathF.Max(0f, DecoyArmRemaining - dt);

            DecoyRemaining -= dt;
            if (DecoyRemaining <= 0f)
            {
                ClearDecoy();
                if (CooldownRemaining <= 0f)
                    CooldownRemaining = sim.Wtf ? 0f : EffectiveCooldown(caster);
                return;
            }

            if (sim.IsAuthority && DecoyArmRemaining <= 1e-4f && caster.IsAlive)
            {
                float trigSq = CloneTriggerRadius * CloneTriggerRadius;
                for (int i = 0; i < sim.Units.Count; i++)
                {
                    var u = sim.Units[i];
                    if (u.Kind != UnitKind.Hero || !sim.CanHitEnemy(caster, u, isDirect: false)) continue;
                    if (Vector2.DistanceSquared(DecoyPos, u.Position) <= trigSq)
                    {
                        using (sim.Acting(caster, this))
                            TriggerProximityTrap(sim, caster, u);
                        return;
                    }
                }
            }
        }

        void ClearDecoy()
        {
            DecoyActive = false;
            DecoyRemaining = 0f;
            DecoyArmRemaining = 0f;
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ClearDecoy();

        internal override void CancelActive(Simulation sim, Unit caster) => ClearDecoy();

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(DecoyActive);
            w.Write(LastSwapOrigin.X); w.Write(LastSwapOrigin.Y);
            w.Write(RefundTriggered);
            if (DecoyActive)
            {
                w.Write(DecoyPos.X); w.Write(DecoyPos.Y);
                w.Write(DecoyFacing.X); w.Write(DecoyFacing.Y);
                w.Write(DecoyRemaining);
                w.Write(DecoyArmRemaining);
                w.Write(DecoyManslayer);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            DecoyActive = r.ReadBoolean();
            LastSwapOrigin = new Vector2(r.ReadSingle(), r.ReadSingle());
            RefundTriggered = r.ReadBoolean();
            if (DecoyActive)
            {
                DecoyPos = new Vector2(r.ReadSingle(), r.ReadSingle());
                DecoyFacing = OkadaCommon.ReadFiniteDir(r);
                DecoyRemaining = r.ReadSingle();
                DecoyArmRemaining = r.ReadSingle();
                DecoyManslayer = r.ReadBoolean();
                if (!(DecoyRemaining >= 0f && DecoyRemaining <= 15f)
                    || !(DecoyArmRemaining >= 0f && DecoyArmRemaining <= 5f))
                    throw new InvalidDataException("Bad OkadaW decoy state.");
            }
            else
            {
                ClearDecoy();
            }
        }

        internal override void ResetSnapshotState()
        {
            ClearDecoy();
            LastSwapOrigin = Vector2.Zero;
            RefundTriggered = false;
        }
    }
}

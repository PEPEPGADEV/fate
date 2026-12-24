using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public enum OkadaFCloneStage : byte
    {
        None = 0,
        Charging = 1,
        Dashing = 2,
    }

    /// <summary>
    /// Okada F — Hitokiri Pincers («Клещи Хитокири»).
    /// Point-targeted AoE phantom trap (650 u range, 320 u radius, LVL 2):
    /// Summons 2 opposing spectral Okada clones around the chosen point (3 in a triangle under Manslayer / Sword Genius).
    /// After a 0.36 s telegraph with glowing tension lines, the phantoms slice simultaneously through the center,
    /// pulling caught enemies inward, dealing heavy magical damage, and stunning for 0.50 s.
    /// With Yellow 10 (Contractor), casting F also grants Okada 2 s of Manslayer.
    /// </summary>
    public sealed class OkadaF : Ability
    {
        public const string Name = "okada_mark";

        public float Range { get; private set; } = 650f;
        public float Radius { get; private set; } = 320f;
        public float AgiMultiplier { get; private set; } = 3.80f;
        public float ClonesDelay { get; private set; } = 0.36f;
        public float ClonesDashTime { get; private set; } = 0.16f;
        public float ClonesSideOffset { get; private set; } = 340f;
        public float PullDistance { get; private set; } = 180f;
        public float StunDuration { get; private set; } = 0.50f;

        // Snapshot-serialized pincer phantom state (read by OkadaCloneRig & OkadaLoadoutView)
        public OkadaFCloneStage CloneStage { get; private set; }
        public float CloneTimer { get; private set; }
        public byte PhantomCount { get; private set; }
        public Vector2 Center { get; private set; }
        public Vector2 Phantom0Start { get; private set; }
        public Vector2 Phantom1Start { get; private set; }
        public Vector2 Phantom2Start { get; private set; }
        public bool CloneManslayer { get; private set; }

        public int CombatLevel { get; private set; } = 2;
        public override int BaseCombatLevel => CombatLevel;
        public override DamageKind DamageKind => DamageKind.Magical;
        internal override AbilityMimicKind MimicKind => AbilityMimicKind.CrossCleaver;
        public override float RangeHint => Range;
        public override bool HasCombatLevel => true;
        internal override bool HasSnapshotState => true;

        public static OkadaF FromData() => new OkadaF
        {
            CombatLevel = (int)Kv1.Float(HeroData.Ability(Name), "CombatLevel", 2f),
            CastTime = HeroData.Value(Name, "custom_cast_time"),
            Cooldown = HeroData.Value(Name, "custom_cooldown"),
            Range = HeroData.Value(Name, "range"),
            Radius = HeroData.Value(Name, "radius"),
            AgiMultiplier = HeroData.Value(Name, "agi_mult"),
            ClonesDelay = HeroData.Value(Name, "clones_delay"),
            ClonesDashTime = HeroData.Value(Name, "clones_dash_time"),
            ClonesSideOffset = HeroData.Value(Name, "clones_side_offset"),
            PullDistance = HeroData.Value(Name, "pull_distance"),
            StunDuration = HeroData.Value(Name, "stun_duration"),
        };

        public static OkadaF Of(Unit u) => u?.FindAbility<OkadaF>();

        public float EffectiveRange(Unit caster) =>
            Range + (OkadaTalents.HasThroatMark(caster) ? OkadaTalents.ThroatMarkBonusFRange : 0f);

        public float EffectiveRadius(Unit caster) =>
            Radius + (OkadaTalents.HasThroatMark(caster) ? OkadaTalents.ThroatMarkBonusFRadius : 0f);

        public override float RangeHintFor(Unit caster) => EffectiveRange(caster);

        public override float EffectiveCooldown(Unit caster) =>
            MathF.Max(4f, Cooldown - (OkadaTalents.HasThroatMark(caster) ? OkadaTalents.ThroatMarkFCooldownReduction : 0f));

        public float EffectiveAgiMultiplier(Unit caster) =>
            AgiMultiplier + (OkadaTalents.HasFalconSwordplay(caster) ? OkadaTalents.FalconBonusEAgiMult : 0f);

        public float EffectiveStunDuration(Unit caster) =>
            StunDuration + (OkadaTalents.HasThroatMark(caster) ? OkadaTalents.ThroatMarkBonusFStun : 0f);

        public override int EffectiveCombatLevel(Unit caster)
        {
            int lvl = BaseCombatLevel;
            if (OkadaTalents.HasSwordGenius(caster) && OkadaCommon.HasManslayer(caster)) lvl++;
            return Simulation.BoostCombatLevel(caster, lvl);
        }

        public Vector2 GetPhantomStart(int idx) => idx switch
        {
            0 => Phantom0Start,
            1 => Phantom1Start,
            _ => Phantom2Start,
        };

        public Vector2 GetPhantomEnd(int idx)
        {
            Vector2 s = GetPhantomStart(idx);
            Vector2 dir = OkadaCommon.SafeDir(Center - s, Vector2.UnitX);
            return Center + dir * 220f;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            Vector2 origin = caster.Position;
            Vector2 delta = target.Point - origin;
            float maxRange = EffectiveRange(caster);
            float dist = Math.Clamp(delta.Length(), 40f, maxRange);
            Vector2 dir = OkadaCommon.SafeDir(delta, caster.Facing);
            Vector2 center = origin + dir * dist;

            Simulation.Face(caster, dir, instant: true);

            if (OkadaTalents.HasContractor(caster))
                OkadaD.Of(caster)?.GrantManslayer(sim, caster, OkadaTalents.ContractorFMarkManslayerDuration);

            bool manslayer = OkadaCommon.HasManslayer(caster);
            bool swordGenius = OkadaTalents.HasSwordGenius(caster);
            bool triangle = manslayer || swordGenius;

            float offset = MathF.Max(ClonesSideOffset, EffectiveRadius(caster) + 20f);
            Vector2 right = OkadaCommon.RightOf(dir);

            Center = center;
            CloneManslayer = manslayer;
            CloneStage = OkadaFCloneStage.Charging;
            CloneTimer = ClonesDelay;

            if (triangle)
            {
                PhantomCount = 3;
                float baseAng = MathF.Atan2(dir.Y, dir.X) + MathF.PI;
                Phantom0Start = center + new Vector2(MathF.Cos(baseAng), MathF.Sin(baseAng)) * offset;
                float a1 = baseAng + (2f * MathF.PI / 3f);
                float a2 = baseAng - (2f * MathF.PI / 3f);
                Phantom1Start = center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * offset;
                Phantom2Start = center + new Vector2(MathF.Cos(a2), MathF.Sin(a2)) * offset;
            }
            else
            {
                PhantomCount = 2;
                Phantom0Start = center + right * offset;
                Phantom1Start = center - right * offset;
                Phantom2Start = center;
            }

            EmitCue(sim, caster, OkadaCues.FCloneSpawn, center);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (CloneStage == OkadaFCloneStage.None) return;
            CloneTimer -= dt;

            if (CloneStage == OkadaFCloneStage.Charging && CloneTimer <= 0f)
            {
                CloneStage = OkadaFCloneStage.Dashing;
                CloneTimer = ClonesDashTime;
                EmitCue(sim, caster, OkadaCues.FCloneDash, Center);
                return;
            }

            if (CloneStage == OkadaFCloneStage.Dashing && CloneTimer <= 0f)
            {
                CloneStage = OkadaFCloneStage.None;
                CloneTimer = 0f;
                EmitCue(sim, caster, OkadaCues.FCloneHit, Center);
                if (sim.IsAuthority && caster.IsAlive)
                    DetonatePincers(sim, caster);
            }
        }

        void DetonatePincers(Simulation sim, Unit caster)
        {
            float rad = EffectiveRadius(caster);
            int lvl = EffectiveCombatLevel(caster);
            float mult = EffectiveAgiMultiplier(caster);
            if (PhantomCount >= 3)
                mult *= OkadaTalents.HasSwordGenius(caster) && CloneManslayer ? 1.32f : 1.18f;
            float baseRaw = caster.Agility * mult;
            float stun = EffectiveStunDuration(caster);

            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy, isDirect: false)) continue;
                float reach = rad + enemy.HullRadius;
                Vector2 toCenter = Center - enemy.Position;
                float dSq = toCenter.LengthSquared();
                if (dSq > reach * reach) continue;

                Vector2 attackDir = dSq > 1e-4f ? Vector2.Normalize(toCenter) : caster.Facing;
                float raw = OkadaCommon.ApplyPreyBonus(caster, enemy, baseRaw);
                var def = sim.ResolveDefense(enemy, lvl, attackDir, Center, canParry: true, out _,
                    blockedDamage: raw, attackerAbility: this, attacker: caster);
                if (def == DefenseResult.Blocked || def == DefenseResult.Parried) continue;

                float dealt = sim.ApplyMagicalDamage(caster, enemy, raw, isDirect: false);
                if (dealt > 0f && !enemy.IsComboProtected)
                {
                    float dist = MathF.Sqrt(dSq);
                    if (dist > 36f && PullDistance > 0f && !enemy.IsAnchored)
                    {
                        float pull = MathF.Min(PullDistance, dist - 24f);
                        Vector2 pulledPos = sim.FindClearSpace(enemy, enemy.Position + attackDir * pull);
                        enemy.SnapPosition(pulledPos, sim.Tick);
                    }
                    if (stun > 0f)
                        sim.ApplyModifier<StunModifier>(enemy, caster, stun, isDirect: false);
                }
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster)
        {
            CloneStage = OkadaFCloneStage.None;
            CloneTimer = 0f;
            PhantomCount = 0;
        }

        internal override void CancelActive(Simulation sim, Unit caster)
        {
            CloneStage = OkadaFCloneStage.None;
            CloneTimer = 0f;
            PhantomCount = 0;
        }

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)CloneStage);
            if (CloneStage == OkadaFCloneStage.None) return;
            w.Write(CloneTimer);
            w.Write(PhantomCount);
            w.Write(Center.X); w.Write(Center.Y);
            w.Write(Phantom0Start.X); w.Write(Phantom0Start.Y);
            w.Write(Phantom1Start.X); w.Write(Phantom1Start.Y);
            w.Write(Phantom2Start.X); w.Write(Phantom2Start.Y);
            w.Write(CloneManslayer);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte rawStage = r.ReadByte();
            if (rawStage > (byte)OkadaFCloneStage.Dashing) throw new InvalidDataException("Bad OkadaF stage.");
            CloneStage = (OkadaFCloneStage)rawStage;
            if (CloneStage == OkadaFCloneStage.None)
            {
                CloneTimer = 0f;
                PhantomCount = 0;
                return;
            }
            CloneTimer = r.ReadSingle();
            PhantomCount = r.ReadByte();
            Center = new Vector2(r.ReadSingle(), r.ReadSingle());
            Phantom0Start = new Vector2(r.ReadSingle(), r.ReadSingle());
            Phantom1Start = new Vector2(r.ReadSingle(), r.ReadSingle());
            Phantom2Start = new Vector2(r.ReadSingle(), r.ReadSingle());
            CloneManslayer = r.ReadBoolean();
            if (!(CloneTimer >= -1f && CloneTimer <= 10f)
                || PhantomCount > 3
                || !float.IsFinite(Center.X) || !float.IsFinite(Center.Y)
                || !float.IsFinite(Phantom0Start.X) || !float.IsFinite(Phantom0Start.Y)
                || !float.IsFinite(Phantom1Start.X) || !float.IsFinite(Phantom1Start.Y)
                || !float.IsFinite(Phantom2Start.X) || !float.IsFinite(Phantom2Start.Y))
                throw new InvalidDataException("Bad OkadaF state.");
        }
    }
}

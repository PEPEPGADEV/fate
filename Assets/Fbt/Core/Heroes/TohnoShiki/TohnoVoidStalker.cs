using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Self-contained Strashilka stalking / weeping-angel creep / jumpscare entity AI for <see cref="TohnoVoidTrial"/>.
    /// </summary>
    internal sealed class TohnoVoidStalker
    {
        public const float FirstMinDelay = 11.0f;
        public const float FirstMaxDelay = 16.5f;
        public const float CooldownMin = 15.0f;
        public const float CooldownMax = 21.0f;
        public const float StalkDuration = 7.4f;
        public const float GraceSeconds = 0.90f;
        public const float CreepSpeed = 250f;
        public const float CreepMaxRadius = 1120f;
        public const float JumpscareDuration = 0.85f;
        public const float ProximityTriggerRadius = 350f;
        public const float EscapeRadius = 1280f;
        public const float StareTriggerSeconds = 1.40f;
        public const int NanayaStackPenalty = 4;
        public const int MaxEncounters = 3;

        float cooldown;
        byte encounters;
        ushort seq;

        public VoidStrashilkaPhase Phase { get; internal set; }
        public Vector2 Position { get; internal set; }
        public Vector2 Facing { get; internal set; } = Vector2.UnitX;
        public float FloorY { get; internal set; }
        public float Elapsed { get; internal set; }
        public float StareTimer { get; internal set; }

        public float StareProgress01 => Phase == VoidStrashilkaPhase.Stalking
            ? Math.Clamp(StareTimer / StareTriggerSeconds, 0f, 1f)
            : (Phase == VoidStrashilkaPhase.Jumpscare ? 1f : 0f);

        public void BeginTrial(Simulation sim, Unit caster)
        {
            Reset();
            cooldown = FirstMinDelay + sim.Roll(caster, 1601) * (FirstMaxDelay - FirstMinDelay);
        }

        public void Reset()
        {
            Phase = VoidStrashilkaPhase.Inactive;
            Position = Vector2.Zero;
            Facing = Vector2.UnitX;
            FloorY = 0f;
            Elapsed = 0f;
            StareTimer = 0f;
            cooldown = 0f;
            encounters = 0;
            seq = 0;
        }

        public void Step(Simulation sim, Unit caster, TohnoShikiD ownerD, bool usesMansion, bool isCrouching, bool isSprinting, float dt)
        {
            bool checkNavHeight = sim.Nav != null && sim.Nav.IsLoaded;
            float casterY = checkNavHeight ? sim.Nav.GroundHeight(caster.Position.X, caster.Position.Y) : 0f;

            if (Phase == VoidStrashilkaPhase.Jumpscare)
            {
                Elapsed += dt;
                if (Elapsed >= JumpscareDuration)
                {
                    Phase = VoidStrashilkaPhase.Inactive;
                    Elapsed = 0f;
                    StareTimer = 0f;
                    if (sim.IsAuthority)
                    {
                        seq++;
                        cooldown = CooldownMin + sim.Roll(caster, 1620 + seq) * (CooldownMax - CooldownMin);
                    }
                }
                return;
            }

            if (Phase == VoidStrashilkaPhase.Stalking)
            {
                Elapsed += dt * (isCrouching ? 1.45f : 1.0f);
                Vector2 toCaster = caster.Position - Position;
                float dist = toCaster.Length();
                if (dist > 1e-3f) Facing = toCaster / dist;

                if (!sim.IsAuthority) return;

                bool sameFloor = !checkNavHeight || MathF.Abs(casterY - FloorY) <= TohnoVoidTrial.PhantomFloorTolerance;
                if (!sameFloor || dist >= EscapeRadius || Elapsed >= StalkDuration)
                {
                    Phase = VoidStrashilkaPhase.Inactive;
                    Elapsed = 0f;
                    StareTimer = 0f;
                    seq++;
                    cooldown = CooldownMin + sim.Roll(caster, 1620 + seq) * (CooldownMax - CooldownMin);
                    return;
                }

                Vector2 dirToStrash = dist > 1e-3f ? -Facing : Vector2.UnitX;
                float lookDot = caster.Facing.LengthSquared() > 1e-4f
                    ? Vector2.Dot(Vector2.Normalize(caster.Facing), dirToStrash)
                    : 0f;
                bool lookingAt = lookDot >= 0.72f;
                bool eyesOn = TohnoShikiCombo.IsActive(caster);
                if (lookingAt && (eyesOn || dist <= TohnoVoidTrial.VoidGlassesOnVisionRadius + 140f))
                    StareTimer += dt * (eyesOn ? 1.0f : 0.65f);
                else
                    StareTimer = MathF.Max(0f, StareTimer - dt * (isCrouching ? 1.25f : 0.72f));

                // Weeping-angel creep: surges silently closer whenever Shiki is NOT watching!
                if (Elapsed >= GraceSeconds && lookDot < 0.50f && dist > 250f && dist <= CreepMaxRadius)
                {
                    float creepRate = CreepSpeed * (isSprinting ? 1.32f : (isCrouching ? 0.58f : 1.0f));
                    Vector2 nextPos = Position + Facing * (creepRate * dt);
                    bool canStep = !usesMansion || !checkNavHeight
                        || (sim.Nav.IsWalkablePoint(nextPos.X, nextPos.Y)
                            && sim.Nav.ZoneId(nextPos.X, nextPos.Y) == MapNavGrid.ZoneMansion
                            && MathF.Abs(sim.Nav.GroundHeight(nextPos.X, nextPos.Y) - FloorY) <= TohnoVoidTrial.PhantomFloorTolerance);
                    if (canStep)
                    {
                        Position = nextPos;
                        dist = Vector2.Distance(caster.Position, Position);
                    }
                }

                bool proximityHit = Elapsed >= GraceSeconds && dist <= ProximityTriggerRadius;
                if (proximityHit || StareTimer >= StareTriggerSeconds)
                {
                    Phase = VoidStrashilkaPhase.Jumpscare;
                    Elapsed = 0f;
                    StareTimer = StareTriggerSeconds;
                    ownerD?.ModifyNanayaStacks(caster, NanayaStackPenalty);
                    var combo = TohnoShikiCombo.Of(caster);
                    if (combo != null)
                        combo.PutGlassesOn(sim, caster, startCooldown: false, customCooldown: TohnoShikiCombo.VoidGlassesCooldown);
                    ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidStrashilkaJumpscare, Position);
                }
                return;
            }

            if (!sim.IsAuthority || encounters >= MaxEncounters) return;
            cooldown -= dt * (isSprinting ? 1.35f : (isCrouching ? 0.72f : 1.0f));
            if (cooldown <= 0f && !TrySpawn(sim, caster, casterY, ownerD, usesMansion))
                cooldown = 3.0f;
        }

        public bool TrySpawn(Simulation sim, Unit caster, float casterY, TohnoShikiD ownerD, bool usesMansion)
        {
            if (sim == null || caster == null) return false;
            seq++;
            int salt = 1650 + seq * 11;

            Vector2 fwd = caster.Facing.LengthSquared() > 1e-4f ? Vector2.Normalize(caster.Facing) : Vector2.UnitX;
            float baseAng = MathF.Atan2(fwd.Y, fwd.X);
            // Prefer eerie blindspot/rear doorway ambushes (±135..180 deg, then flanks) so the house goes dead silent
            // behind Shiki's neck before he whips around and sees it watching him.
            ReadOnlySpan<float> angleOffsets = stackalloc float[] { MathF.PI, MathF.PI * 0.80f, -MathF.PI * 0.80f, MathF.PI * 0.58f, -MathF.PI * 0.58f, 0.35f, -0.35f, 0.14f };
            ReadOnlySpan<float> dists = stackalloc float[] { 620f, 760f, 540f, 880f };

            bool found = false;
            Vector2 bestPos = Vector2.Zero;
            float bestFloor = casterY;
            var nav = sim.Nav;
            bool hasNav = nav != null && nav.IsLoaded;

            for (int dIdx = 0; dIdx < dists.Length && !found; dIdx++)
            {
                float r = dists[dIdx];
                // Keep rear-blindspot angles strongly prioritized (try rear indices 0..4 first, slight roll among rear pair).
                int rearJitter = sim.Roll(caster, salt + dIdx) < 0.5f ? 0 : 1;
                for (int aIdx = 0; aIdx < angleOffsets.Length; aIdx++)
                {
                    int idx = aIdx < 3 ? (aIdx == 0 ? 0 : ((aIdx - 1 + rearJitter) % 2) + 1) : aIdx;
                    float ang = baseAng + angleOffsets[idx];
                    Vector2 cand = caster.Position + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * r;
                    if (usesMansion && hasNav)
                    {
                        if (!nav.IsWalkablePoint(cand.X, cand.Y) || nav.ZoneId(cand.X, cand.Y) != MapNavGrid.ZoneMansion) continue;
                        if (!nav.LineFreeForPath(caster.Position, cand)) continue;
                        float candY = nav.GroundHeight(cand.X, cand.Y);
                        if (MathF.Abs(candY - casterY) > TohnoVoidTrial.PhantomFloorTolerance) continue;
                        bestPos = cand;
                        bestFloor = candY;
                        found = true;
                        break;
                    }
                    else
                    {
                        var center = MapNavGrid.VoidArenaCenter;
                        float maxR = MapNavGrid.VoidArenaWalkRadius - 190f;
                        cand = TohnoVoidMansionData.ClampInsideCircle(cand, center, maxR);
                        if (Vector2.Distance(caster.Position, cand) >= 480f)
                        {
                            bestPos = cand;
                            bestFloor = 0f;
                            found = true;
                            break;
                        }
                    }
                }
            }

            if (!found) return false;

            Vector2 toCaster = caster.Position - bestPos;
            Phase = VoidStrashilkaPhase.Stalking;
            Position = bestPos;
            Facing = toCaster.LengthSquared() > 1e-4f ? Vector2.Normalize(toCaster) : Vector2.UnitX;
            FloorY = bestFloor;
            Elapsed = 0f;
            StareTimer = 0f;
            encounters++;
            ownerD?.EmitSchizoCue(sim, caster, TohnoShikiD.CueVoidStrashilkaAppear, bestPos);
            return true;
        }

        public void Write(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(cooldown);
            w.Write(encounters);
            w.Write(seq);
            if (Phase != VoidStrashilkaPhase.Inactive)
            {
                w.Write(Position.X);
                w.Write(Position.Y);
                w.Write(Facing.X);
                w.Write(Facing.Y);
                w.Write(FloorY);
                w.Write(Elapsed);
                w.Write(StareTimer);
            }
        }

        public void Read(BinaryReader r)
        {
            byte sPhaseRaw = r.ReadByte();
            float sCd = r.ReadSingle();
            byte sEnc = r.ReadByte();
            ushort sSeq = r.ReadUInt16();
            if (sPhaseRaw > (byte)VoidStrashilkaPhase.Jumpscare || !float.IsFinite(sCd) || sCd < -5f || sCd > 120f)
                throw new InvalidDataException("Bad TohnoVoidStalker state.");
            Phase = (VoidStrashilkaPhase)sPhaseRaw;
            cooldown = sCd;
            encounters = sEnc;
            seq = sSeq;
            if (Phase != VoidStrashilkaPhase.Inactive)
            {
                float sx = r.ReadSingle(), sy = r.ReadSingle();
                float sfx = r.ReadSingle(), sfy = r.ReadSingle();
                float sfl = r.ReadSingle(), sel = r.ReadSingle(), sst = r.ReadSingle();
                if (!float.IsFinite(sx) || !float.IsFinite(sy) || !float.IsFinite(sfx) || !float.IsFinite(sfy)
                    || !float.IsFinite(sfl) || !float.IsFinite(sel) || sel < 0f || sel > 60f
                    || !float.IsFinite(sst) || sst < 0f || sst > 30f)
                    throw new InvalidDataException("Bad TohnoVoidStalker pose.");
                Position = new Vector2(sx, sy);
                Facing = new Vector2(sfx, sfy);
                FloorY = sfl;
                Elapsed = sel;
                StareTimer = sst;
            }
            else
            {
                Position = Vector2.Zero;
                Facing = Vector2.UnitX;
                FloorY = 0f;
                Elapsed = 0f;
                StareTimer = 0f;
            }
        }
    }
}

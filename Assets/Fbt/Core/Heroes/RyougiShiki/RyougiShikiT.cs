using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public struct RyougiShikiFallingKnife
    {
        public int Id;
        public Vector2 StartPos;
        public Vector2 TargetPos;
        public float Elapsed;
        public float Duration;
        public bool Locked;
    }

    /// <summary>
    /// Ryougi Shiki T (<c>ryougi_shiki_t</c>): tosses a knife straight up above herself without interrupting movement.
    /// After <see cref="FallDelay"/> seconds it plunges directly onto Ryougi's position, planting on the ground and
    /// immediately triggering <see cref="RyougiShikiD"/> pickup (circular slash + <see cref="RyougiShikiW"/> refresh)
    /// if she is still there, or remaining on the ground if she dashed away during the final lock window.
    /// </summary>
    public sealed class RyougiShikiT : Ability
    {
        public const string Name = "ryougi_shiki_t";
        const int HardMaxFalling = 6;

        public float FallDelay { get; set; } = 1.10f;
        public float LockWindow { get; set; } = 0.16f;
        public float PeakHeight { get; set; } = 460f;

        readonly List<RyougiShikiFallingKnife> fallingKnives = new List<RyougiShikiFallingKnife>(2);
        int nextFallId;

        public IReadOnlyList<RyougiShikiFallingKnife> FallingKnives => fallingKnives;

        public static RyougiShikiT Of(Unit unit) => unit?.FindAbility<RyougiShikiT>();

        public static RyougiShikiT FromData()
        {
            var kv = HeroData.Ability(Name);
            var v = Kv1.Block(kv, "AbilityValues");
            return new RyougiShikiT
            {
                CastTime = Math.Max(0f, Kv1.Float(v, "custom_cast_time", 0.0f)),
                Cooldown = Math.Max(0.5f, Kv1.Float(v, "custom_cooldown", 10.0f)),
                FallDelay = Math.Max(0.20f, Kv1.Float(v, "fall_delay", 1.10f)),
                LockWindow = Math.Clamp(Kv1.Float(v, "lock_window", 0.16f), 0f, 0.50f),
                PeakHeight = Math.Max(120f, Kv1.Float(v, "peak_height", 460f)),
            };
        }

        public override DamageKind DamageKind => DamageKind.None;
        public override bool AimOnHudClick => false;
        internal override bool PreservesMoveOnCast => true;
        internal override bool AllowsMovementDuringCast => true;
        public override bool SuppressesDefaultCastClip(Unit caster) => true;

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            while (fallingKnives.Count >= HardMaxFalling)
                fallingKnives.RemoveAt(0);
            int id = ++nextFallId;
            if (id <= 0) { nextFallId = 1; id = 1; }

            fallingKnives.Add(new RyougiShikiFallingKnife
            {
                Id = id,
                StartPos = caster.Position,
                TargetPos = caster.Position,
                Elapsed = 0f,
                Duration = FallDelay,
                Locked = false,
            });
            EmitCue(sim, caster, RyougiShikiCues.TToss, caster.Position);
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            if (fallingKnives.Count == 0 || !(dt > 0f)) return;

            for (int i = fallingKnives.Count - 1; i >= 0; i--)
            {
                var f = fallingKnives[i];
                f.Elapsed += dt;

                if (!f.Locked && caster.IsAlive && !caster.IsHiddenFromMap)
                {
                    f.TargetPos = caster.Position;
                    if (f.Duration - f.Elapsed <= LockWindow)
                    {
                        f.Locked = true;
                        if (sim.Nav != null && sim.Nav.IsLoaded)
                            f.TargetPos = sim.SettleOnNav(f.TargetPos);
                    }
                }

                if (f.Elapsed >= f.Duration)
                {
                    var landPos = f.TargetPos;
                    fallingKnives.RemoveAt(i);
                    EmitCue(sim, caster, RyougiShikiCues.TLand, landPos);

                    var passive = RyougiShikiD.Of(caster);
                    if (passive != null)
                    {
                        float angle = MathF.Atan2(caster.Facing.Y, caster.Facing.X);
                        passive.SpawnKnife(sim, caster, landPos, angle, armDelay: 0f);
                        passive.TryPickupKnivesAt(sim, caster, caster.Position, ignoreArmDelay: true);
                    }
                }
                else
                {
                    fallingKnives[i] = f;
                }
            }
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => fallingKnives.Clear();
        internal override void CancelActive(Simulation sim, Unit caster) => fallingKnives.Clear();

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            fallingKnives.Clear();
            nextFallId = 0;
        }

        internal override bool HasSnapshotState => fallingKnives.Count > 0 || nextFallId != 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write(nextFallId);
            int count = Math.Min(fallingKnives.Count, HardMaxFalling);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var f = fallingKnives[i];
                w.Write(f.Id);
                w.Write(f.StartPos.X);
                w.Write(f.StartPos.Y);
                w.Write(f.TargetPos.X);
                w.Write(f.TargetPos.Y);
                w.Write(f.Elapsed);
                w.Write(f.Duration);
                w.Write(f.Locked);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            fallingKnives.Clear();
            nextFallId = r.ReadInt32();
            byte count = r.ReadByte();
            if (nextFallId < 0 || count > HardMaxFalling)
                throw new InvalidDataException($"Corrupt RyougiShikiT state: nextId={nextFallId}, count={count}");
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                float sx = r.ReadSingle();
                float sy = r.ReadSingle();
                float tx = r.ReadSingle();
                float ty = r.ReadSingle();
                float el = r.ReadSingle();
                float dur = r.ReadSingle();
                bool locked = r.ReadBoolean();
                if (id <= 0 || !float.IsFinite(sx) || !float.IsFinite(sy)
                    || !float.IsFinite(tx) || !float.IsFinite(ty)
                    || !float.IsFinite(el) || el < 0f
                    || !float.IsFinite(dur) || dur <= 0f)
                    throw new InvalidDataException("Corrupt RyougiShikiT falling knife entry.");
                fallingKnives.Add(new RyougiShikiFallingKnife
                {
                    Id = id,
                    StartPos = new Vector2(sx, sy),
                    TargetPos = new Vector2(tx, ty),
                    Elapsed = el,
                    Duration = dur,
                    Locked = locked,
                });
            }
        }

        internal override void ResetSnapshotState()
        {
            fallingKnives.Clear();
            nextFallId = 0;
        }
    }
}

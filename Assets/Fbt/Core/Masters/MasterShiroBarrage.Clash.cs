using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    public sealed partial class ShiroSwordBarrage
    {
        protected internal override bool OnProjectileLostClash(Simulation sim, Unit source, Projectile losing, Projectile winningProjectile, Unit winningDasher, float contactT)
        {
            if (source == null || !ShiroEvolution.HasStage(source, 7)) return false;
            if (losing == null || losing.Params.Level <= 0 || latchedSwords.Count >= MaxLatchedSwords) return false;
            if (winningDasher != null && (winningDasher.IsComboProtected || winningDasher.IsComboAnchored)) return false;

            int attackId = winningDasher?.Dash != null ? winningDasher.Dash.Clock.Id
                : winningProjectile != null ? winningProjectile.Clock.Id : -1;
            if (attackId < 0) return false;

            float t = Math.Clamp(contactT, 0f, 1f);
            Vector2 losingAt = Vector2.Lerp(losing.From, losing.Position, t);
            Vector2 winningAt = winningDasher?.Dash != null
                ? Simulation.DashPositionAt(winningDasher, t, out _)
                : Vector2.Lerp(winningProjectile.From, winningProjectile.Position, t);

            Vector2 swordDir = losing.Direction.LengthSquared() > 1e-4f
                ? Vector2.Normalize(losing.Direction)
                : MasterCore.SafeDirection(losingAt, winningAt, Vector2.UnitX);

            // Anchor the sword tip right on the real front surface along its flight lane — never teleporting sideways across the target.
            float surfaceR = winningDasher != null ? 30f : Math.Clamp(winningProjectile.EffectiveCollisionRadius * 0.80f, 30f, 54f);
            float maxLat = winningDasher != null ? 22f : Math.Clamp(winningProjectile.EffectiveCollisionRadius * 0.65f, 20f, 44f);
            int existing = CountLatchedOnAttack(attackId);
            var tipOffset = ComputeClashTipOffset(losingAt, winningAt, swordDir, surfaceR, maxLat);
            float pushAngle = MathF.Atan2(swordDir.Y, swordDir.X);

            latchedSwords.Add(new ShiroLatchedSword
            {
                AttackId = attackId, TargetUnitId = winningDasher?.Id ?? -1, ProjectileId = winningProjectile?.Id ?? -1,
                OffsetX = tipOffset.X, OffsetY = tipOffset.Y, PushAngle = pushAngle, FromHoming = losing.Params.TargetUnitId >= 0,
            });
            ApplyLatchedSlowToAttack(sim, attackId, existing + 1);
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, source.abilities.IndexOf(this), position: winningAt + tipOffset, secondaryId: CueSwordClashLatch);
            return true;
        }

        static Vector2 ComputeClashTipOffset(Vector2 swordPos, Vector2 targetPos, Vector2 swordDir, float surfaceR, float maxLateral)
        {
            var right = new Vector2(-swordDir.Y, swordDir.X);
            float lateral = Math.Clamp(Vector2.Dot(swordPos - targetPos, right), -maxLateral, maxLateral);
            float back = MathF.Max(surfaceR * 0.78f, MathF.Sqrt(MathF.Max(0f, surfaceR * surfaceR - lateral * lateral)));
            return right * lateral - swordDir * back;
        }

        static Vector2 ComputeCarryTipOffset(Vector2 swordPos, Vector2 targetPos, Vector2 swordDir)
        {
            var right = new Vector2(-swordDir.Y, swordDir.X);
            float lateral = Math.Clamp(Vector2.Dot(swordPos - targetPos, right), -22f, 22f);
            float back = MathF.Sqrt(MathF.Max(0f, 25f * 25f - lateral * lateral));
            return right * lateral - swordDir * back;
        }

        int CountLatchedOnAttack(int attackId)
        {
            int c = 0;
            for (int i = 0; i < latchedSwords.Count; i++) if (latchedSwords[i].AttackId == attackId) c++;
            return c;
        }

        void ApplyLatchedSlowToAttack(Simulation sim, int attackId, int swordCount)
        {
            float scale = swordCount <= 0 ? 1f : MathF.Max(0.05f, 1f - (ClashSlowPerSwordPct / 100f) * swordCount);
            for (int i = 0; i < sim.Units.Count; i++)
                if (sim.Units[i].Dash is DashState d && d.Clock.Id == attackId) { d.Clock.Multiplier = scale; return; }
            for (int i = 0; i < sim.Projectiles.Count; i++)
                if (sim.Projectiles[i].Clock.Id == attackId) { sim.Projectiles[i].Clock.Multiplier = scale; return; }
        }

        static void BurnSlowedAttackMomentum(Simulation sim, int attackId, float dt)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || !(u.Dash is DashState d) || d.Clock.Id != attackId || d.PendingEnd != null) continue;
                float slowedFrac = MathF.Max(0f, 1f - d.Clock.Multiplier);
                float burnedDt = dt * u.TimeScaleFor(TimeChannel.Dash) * slowedFrac;
                if (burnedDt <= 0f) return;
                // Keep real-time duration progression and burn blocked travel distance so slowed dashes spend their momentum instead of stretching 20x.
                d.Elapsed += burnedDt;
                if (d.Waypoints == null && d.TargetUnitId < 0)
                {
                    var toDest = d.Destination - u.Position;
                    float remDist = toDest.Length();
                    float burnedDist = d.Speed * burnedDt;
                    if (remDist <= burnedDist + 1f)
                    {
                        d.Destination = u.Position;
                        d.Arrived = true;
                        d.Moved = true;
                    }
                    else
                    {
                        d.Destination -= (toDest / remDist) * burnedDist;
                    }
                }
                else if (d.Elapsed >= d.Params.Duration - 1e-4f)
                {
                    d.Moved = true;
                }
                return;
            }
            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                var p = sim.Projectiles[i];
                if (p.Clock.Id != attackId || p.PendingEnd != null) continue;
                var src = sim.GetUnit(p.SourceId);
                float slowedFrac = MathF.Max(0f, 1f - p.Clock.Multiplier);
                float burnedDt = dt * (src?.TimeScaleFor(TimeChannel.Projectile) ?? 1f) * slowedFrac;
                if (burnedDt <= 0f) return;
                p.Elapsed += burnedDt;
                p.Traveled = MathF.Min(p.Distance, p.Traveled + p.CurrentSpeed * burnedDt);
                return;
            }
        }

        static Vector2 ClampBrakingPush(Vector2 pushDir, Vector2 attackDir) =>
            attackDir.LengthSquared() > 1e-4f && Vector2.Dot(pushDir, attackDir) is float fwd && fwd > 0f
                ? pushDir - attackDir * fwd : pushDir;

        void PushAttackAlongSword(Simulation sim, int attackId, Vector2 pushDir, float dt, float weight)
        {
            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                var p = sim.Projectiles[i];
                if (p.Clock.Id != attackId || p.PendingEnd != null) continue;
                var dir = ClampBrakingPush(pushDir, p.Direction);
                if (dir.LengthSquared() > 1e-4f) p.Position += dir * (ClashPushSpeedProjectile * weight * dt);
                return;
            }
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var u = sim.Units[i];
                if (!u.IsAlive || u.Dash == null || u.Dash.Clock.Id != attackId || u.Dash.PendingEnd != null || u.Dash.Arrived) continue;
                if (u.IsAnchored || u.IsComboProtected) return;
                var toDest = u.Dash.Destination - u.Position;
                var dashDir = toDest.LengthSquared() > 1f ? Vector2.Normalize(toDest) : Vector2.Zero;
                var dir = ClampBrakingPush(pushDir, dashDir);
                float len = dir.Length();
                if (len <= 1e-4f) return;
                float step = ClashPushSpeedDash * weight * len * dt;
                var next = Simulation.SlideStep(sim.Nav, u.Position, dir / len, step);
                var moved = next - u.Position;
                u.Position = next;
                // Shift the full remaining trajectory with the knockback so braking pushback never extends the dash distance.
                u.Dash.Destination += moved;
                if (u.Dash.Waypoints != null)
                    for (int w = 0; w < u.Dash.Waypoints.Length; w++) u.Dash.Waypoints[w] += moved;
                return;
            }
        }

        void StepLatchedSwords(Simulation sim, float dt)
        {
            if (latchedSwords.Count == 0) return;
            Span<int> expiredAttacks = stackalloc int[MaxLatchedSwords];
            int expiredCount = 0;
            for (int i = latchedSwords.Count - 1; i >= 0; i--)
            {
                var ls = latchedSwords[i];
                if (ls.AttackId >= 0)
                {
                    ls.Elapsed += dt;
                    bool alive = IsAttackIdAlive(sim, ls.AttackId) && ls.Elapsed < MaxClashLatchDuration;
                    if (!alive)
                    {
                        AddUniqueAttackId(expiredAttacks, ref expiredCount, ls.AttackId);
                        latchedSwords.RemoveAt(i);
                    }
                    else
                    {
                        latchedSwords[i] = ls;
                    }
                }
                else
                {
                    bool alive = sim.GetUnit(ls.TargetUnitId) is Unit tu && tu.IsAlive && tu.Knockback != null;
                    if (!alive) latchedSwords.RemoveAt(i);
                }
            }
            for (int i = 0; i < expiredCount; i++)
                ApplyLatchedSlowToAttack(sim, expiredAttacks[i], CountLatchedOnAttack(expiredAttacks[i]));

            Span<int> activeAttacks = stackalloc int[MaxLatchedSwords];
            int activeCount = 0;
            for (int i = 0; i < latchedSwords.Count; i++)
                if (latchedSwords[i].AttackId >= 0)
                    AddUniqueAttackId(activeAttacks, ref activeCount, latchedSwords[i].AttackId);

            for (int i = 0; i < activeCount; i++)
                ApplyLatchedSlowToAttack(sim, activeAttacks[i], CountLatchedOnAttack(activeAttacks[i]));

            if (dt > 0f)
            {
                for (int i = 0; i < latchedSwords.Count; i++)
                {
                    var ls = latchedSwords[i];
                    if (ls.AttackId < 0) continue; // regular F carry-sword rides target.Knockback
                    int count = CountLatchedOnAttack(ls.AttackId);
                    float weight = count <= 1 ? 1f : MathF.Min(2.4f, 1f + (count - 1) * 0.55f) / count;
                    PushAttackAlongSword(sim, ls.AttackId, new Vector2(MathF.Cos(ls.PushAngle), MathF.Sin(ls.PushAngle)), dt, weight);
                }
                for (int i = 0; i < activeCount; i++)
                    BurnSlowedAttackMomentum(sim, activeAttacks[i], dt);
            }
        }

        static void AddUniqueAttackId(Span<int> buf, ref int count, int id)
        {
            for (int i = 0; i < count; i++) if (buf[i] == id) return;
            if (count < buf.Length) buf[count++] = id;
        }

        protected internal override float EstimateProjectileHitDamage(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var hero = sim.GetMasterTargetHero(source);
            if (hero == null || target == null) return 0f;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            var attackerHero = attacker.Kind == UnitKind.Hero ? attacker : sim.GetMasterTargetHero(attacker) ?? hero;
            return sim.EstimateHitDamage(attackerHero, target, hero.Intelligence * (IsSwordProjectile(projectile.Params) ? SwordIntMultiplier : PipeIntMultiplier), magical: true);
        }

        protected internal override void OnProjectileHit(Simulation sim, Unit source, Projectile projectile, Unit target)
        {
            var hero = sim.GetMasterTargetHero(source);
            if (hero == null) return;
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            var attackerHero = attacker.Kind == UnitKind.Hero ? attacker : sim.GetMasterTargetHero(attacker) ?? hero;

            bool isSword = IsSwordProjectile(projectile.Params);
            float mult = isSword ? SwordIntMultiplier : PipeIntMultiplier;
            float stun = isSword ? SwordMicroStun : PipeStunDuration;
            var prevSource = sim.activeDamageSource;
            sim.activeDamageSource = DamageSourceKind.Master;
            try { sim.ApplyMagicalDamage(attackerHero, target, hero.Intelligence * mult, isDirect: projectile.Params.DirectOnly); }
            finally { sim.activeDamageSource = prevSource; }
            if (target.IsAlive && target.IsTargetable && stun > 0f)
                sim.ApplyModifier<StunModifier>(target, attackerHero, stun, isDirect: projectile.Params.DirectOnly);

            var dir = projectile.Direction.LengthSquared() > 1e-4f
                ? Vector2.Normalize(projectile.Direction)
                : MasterCore.SafeDirection(projectile.From, target.Position, Vector2.UnitX);
            Vector2 hitCuePos = target.Position - dir * 22f;

            // Linear F and non-tracking orbit swords catch the struck enemy on the tip and carry them along the flight vector.
            if (isSword && projectile.Params.TargetUnitId < 0 && target.IsAlive && target.IsTargetable && SwordCarryDistance > 0f && SwordCarryDuration > 0f)
            {
                sim.ApplyKnockback(target, attackerHero, dir, SwordCarryDistance, SwordCarryDuration, isDirect: projectile.Params.DirectOnly);
                if (target.Knockback != null && latchedSwords.Count < MaxLatchedSwords)
                {
                    var tipOffset = ComputeCarryTipOffset(projectile.From, target.Position, dir);
                    hitCuePos = target.Position + tipOffset;
                    float pushAngle = MathF.Atan2(dir.Y, dir.X);
                    latchedSwords.Add(new ShiroLatchedSword { AttackId = -1, TargetUnitId = target.Id, ProjectileId = -1, OffsetX = tipOffset.X, OffsetY = tipOffset.Y, PushAngle = pushAngle, FromHoming = false });
                }
            }

            int hitCue = isSword ? (projectile.Params.TargetUnitId >= 0 ? CueHomingSwordHit : CueSwordHit) : CuePipeHit;
            sim.EmitEvent(source.Id, SimEventKind.AbilityCue, source.abilities.IndexOf(this), position: hitCuePos, secondaryId: hitCue);
        }

        internal override bool HasSnapshotState =>
            SelectedRoute != ShiroRoute.None || FateUseAvalon || HfUseAzoth
            || ActiveMode != ShiroCastMode.Point || AimPoint != default || AimTargetUnitId != -1
            || PendingHomingTargetId != -1 || PendingHomingTimer != 0f || PendingHomingTotal != 0
            || PendingHomingFired != 0 || PendingHomingSeq != 0 || PendingHomingBaseAngle != 0f
            || orbitSpawnCooldown != 0f || materializingSeq != 0
            || latchedSwords.Count > 0 || orbitInterceptors.Count > 0 || materializingSwords.Count > 0;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)SelectedRoute);
            w.Write(FateUseAvalon);
            w.Write(HfUseAzoth);
            w.Write((byte)ActiveMode);
            w.Write(AimPoint.X); w.Write(AimPoint.Y); w.Write(AimTargetUnitId);
            w.Write(PendingHomingTargetId); w.Write(PendingHomingTimer);
            w.Write(PendingHomingTotal); w.Write(PendingHomingFired); w.Write(PendingHomingSeq); w.Write(PendingHomingBaseAngle);
            w.Write(orbitSpawnCooldown); w.Write(materializingSeq);
            w.Write((byte)latchedSwords.Count);
            for (int i = 0; i < latchedSwords.Count; i++)
            {
                var s = latchedSwords[i];
                w.Write(s.AttackId); w.Write(s.TargetUnitId); w.Write(s.ProjectileId);
                w.Write(s.OffsetX); w.Write(s.OffsetY); w.Write(s.PushAngle); w.Write(s.Elapsed); w.Write(s.FromHoming);
            }
            w.Write((byte)orbitInterceptors.Count);
            for (int i = 0; i < orbitInterceptors.Count; i++)
            {
                w.Write(orbitInterceptors[i].ProjectileId);
                w.Write(orbitInterceptors[i].TargetAttackId);
                w.Write(orbitInterceptors[i].AimLane);
            }
            w.Write((byte)materializingSwords.Count);
            for (int i = 0; i < materializingSwords.Count; i++)
            {
                var m = materializingSwords[i];
                w.Write(m.Position.X); w.Write(m.Position.Y); w.Write(m.Direction.X); w.Write(m.Direction.Y);
                w.Write(m.HeroOffset.X); w.Write(m.HeroOffset.Y); w.Write(m.Elapsed); w.Write(m.Duration);
                w.Write(m.TargetAttackId); w.Write(m.AnchorUnitId); w.Write(m.Level); w.Write(m.IsPipe); w.Write(m.SeqId); w.Write(m.AimLane);
            }
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            byte route = r.ReadByte();
            bool useAvalon = r.ReadBoolean();
            bool useAzoth = r.ReadBoolean();
            byte mode = r.ReadByte();
            var aim = new Vector2(r.ReadSingle(), r.ReadSingle());
            int aimTarget = r.ReadInt32(), homTarget = r.ReadInt32();
            float homTimer = r.ReadSingle();
            byte homTotal = r.ReadByte(), homFired = r.ReadByte(), homSeq = r.ReadByte();
            float homAngle = r.ReadSingle(), spawnCd = r.ReadSingle();
            byte matSeq = r.ReadByte(), latchCount = r.ReadByte();
            if (route > (byte)ShiroRoute.HeavensFeel || mode > (byte)ShiroCastMode.EnemyHoming || !Simulation.IsFinite(aim)
                || (aimTarget != -1 && sim.GetUnit(aimTarget) == null) || (homTarget != -1 && sim.GetUnit(homTarget) == null)
                || !float.IsFinite(homTimer) || homFired > homTotal || homTotal > 8
                || !float.IsFinite(homAngle) || !float.IsFinite(spawnCd) || spawnCd < 0f || spawnCd > 10f
                || latchCount > MaxLatchedSwords)
                throw new InvalidDataException("Bad Shiro barrage state.");

            latchedSwords.Clear();
            for (int i = 0; i < latchCount; i++)
            {
                int atk = r.ReadInt32(), tid = r.ReadInt32(), pid = r.ReadInt32();
                float ox = r.ReadSingle(), oy = r.ReadSingle(), pushAng = r.ReadSingle(), elapsed = r.ReadSingle();
                bool fromHoming = r.ReadBoolean();
                if (atk < -1 || (tid != -1 && sim.GetUnit(tid) == null) || !float.IsFinite(ox) || !float.IsFinite(oy) || MathF.Abs(ox) > 250f || MathF.Abs(oy) > 250f || !float.IsFinite(pushAng) || !float.IsFinite(elapsed) || elapsed < 0f || elapsed > 10f)
                    throw new InvalidDataException("Bad Shiro latched sword.");
                latchedSwords.Add(new ShiroLatchedSword { AttackId = atk, TargetUnitId = tid, ProjectileId = pid, OffsetX = ox, OffsetY = oy, PushAngle = pushAng, Elapsed = elapsed, FromHoming = fromHoming });
            }
            byte icCount = r.ReadByte();
            if (icCount > 32) throw new InvalidDataException("Bad Shiro intercept count.");
            orbitInterceptors.Clear();
            for (int i = 0; i < icCount; i++)
            {
                int pid = r.ReadInt32(), atk = r.ReadInt32();
                sbyte lane = r.ReadSByte();
                if (pid < 0 || atk < 0 || Math.Abs(lane) > 60) throw new InvalidDataException("Bad Shiro intercept entry.");
                orbitInterceptors.Add(new ShiroOrbitInterceptor { ProjectileId = pid, TargetAttackId = atk, AimLane = lane });
            }
            byte matCount = r.ReadByte();
            if (matCount > MaxMaterializingSwords) throw new InvalidDataException("Bad Shiro materializing count.");
            materializingSwords.Clear();
            for (int i = 0; i < matCount; i++)
            {
                var pos = new Vector2(r.ReadSingle(), r.ReadSingle());
                var dir = new Vector2(r.ReadSingle(), r.ReadSingle());
                var hoff = new Vector2(r.ReadSingle(), r.ReadSingle());
                float el = r.ReadSingle(), dur = r.ReadSingle();
                int tatk = r.ReadInt32();
                int aid = r.ReadInt32();
                byte lvl = r.ReadByte();
                bool isPipe = r.ReadBoolean();
                byte sid = r.ReadByte();
                sbyte lane = r.ReadSByte();
                if (!Simulation.IsFinite(pos) || !Simulation.IsFinite(dir) || !Simulation.IsFinite(hoff)
                    || !float.IsFinite(el) || el < 0f || !float.IsFinite(dur) || dur <= 0f || dur > 5f
                    || (aid != -1 && sim.GetUnit(aid) == null) || Math.Abs(lane) > 60)
                    throw new InvalidDataException("Bad Shiro materializing sword.");
                materializingSwords.Add(new ShiroMaterializingSword { Position = pos, Direction = dir, HeroOffset = hoff, Elapsed = el, Duration = dur, TargetAttackId = tatk, AnchorUnitId = aid, Level = lvl, IsPipe = isPipe, SeqId = sid, AimLane = lane });
            }

            SelectedRoute = (ShiroRoute)route;
            FateUseAvalon = useAvalon;
            HfUseAzoth = useAzoth;
            ActiveMode = (ShiroCastMode)mode; AimPoint = aim; AimTargetUnitId = aimTarget;
            PendingHomingTargetId = homTarget; PendingHomingTimer = homTimer;
            PendingHomingTotal = homTotal; PendingHomingFired = homFired; PendingHomingSeq = homSeq; PendingHomingBaseAngle = homAngle;
            orbitSpawnCooldown = spawnCd; materializingSeq = matSeq;
            orbitMayBeActive = true;
        }

        internal override void ResetSnapshotState()
        {
            SelectedRoute = ShiroRoute.None;
            FateUseAvalon = false;
            HfUseAzoth = false;
            ActiveMode = ShiroCastMode.Point; AimPoint = default; AimTargetUnitId = -1;
            PendingHomingTargetId = -1; PendingHomingTimer = 0f; PendingHomingTotal = PendingHomingFired = 0;
            PendingHomingSeq = 0; PendingHomingBaseAngle = 0f; orbitSpawnCooldown = 0f; materializingSeq = 0;
            latchedSwords.Clear(); orbitInterceptors.Clear(); materializingSwords.Clear();
            orbitMayBeActive = true;
        }
    }
}

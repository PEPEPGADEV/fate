using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>What Lancelot holds. Network values: append only.</summary>
    public enum LancelotWeapon : byte { None, Club, Trophy, Automatic, Rifle }

    /// <summary>The three buttons of a held weapon, each usable once.</summary>
    [Flags]
    public enum LancelotButton : byte { None = 0, Hit = 1, Move = 2, Throw = 4 }

    /// <summary>What kind of weapon a trophy is: it decides how E and R work.</summary>
    public enum LancelotTrophyKind : byte { Sword, Knife, Heavy, Line, Crush, Gun, Double }

    /// <summary>The one feature the owner of a trophy adds to its E or R (KV "Perk" of the signature move).</summary>
    public enum LancelotPerk : byte
    {
        None,
        /// <summary>E leaves a shadow at the start; the second press returns to it.</summary>
        Return,
        /// <summary>R flies twice as fast.</summary>
        Lightning,
        /// <summary>Enemies do not see him during E.</summary>
        Vanish,
        /// <summary>R hits harder in the back.</summary>
        Backstab,
        /// <summary>A press on the beat repeats the blow of E.</summary>
        Beat,
        /// <summary>E throws up.</summary>
        Launch,
        /// <summary>R stays in the enemy; the second press flies to it.</summary>
        ReelIn,
        /// <summary>R pulls the enemy closer.</summary>
        Yank,
        /// <summary>R bounces into a second enemy.</summary>
        Bounce,
        /// <summary>A hit of E brings D closer.</summary>
        Reload,
        /// <summary>The second blow of E pushes away.</summary>
        Shove,
        /// <summary>E holds the enemy until the second blow.</summary>
        Hold,
        /// <summary>E goes through walls.</summary>
        Ghost,
        /// <summary>The second blow of E slows.</summary>
        Slow,
        /// <summary>R explodes.</summary>
        Explode,
    }

    /// <summary>One-shot presentation cues (<see cref="SimEventKind.AbilityCue"/>). Ids are scoped to the ability that emits them.</summary>
    public static class LancelotCues
    {
        /// <summary>The effect starts at the caster (swing, launch, stance).</summary>
        public const int Start = 1;
        /// <summary>An enemy was struck at the cue position.</summary>
        public const int Hit = 2;
        /// <summary>A leap landed.</summary>
        public const int Land = 3;
        /// <summary>A thrown enemy met a wall.</summary>
        public const int WallHit = 4;
        /// <summary>A weapon appeared in hand (D: street prop).</summary>
        public const int WeaponTaken = 5;
        /// <summary>The held weapon burned out unused.</summary>
        public const int WeaponExpired = 6;
        /// <summary>W caught a skill: the trophy is in hand.</summary>
        public const int Caught = 7;
        /// <summary>W stopped an attack that gives no weapon.</summary>
        public const int Stopped = 8;
        /// <summary>W ended with nothing caught.</summary>
        public const int Whiff = 9;
        /// <summary>One turn with the weapon before a full-circle throw.</summary>
        public const int Spin = 10;
        /// <summary>A lightning rip opened on a marked enemy.</summary>
        public const int Rip = 11;
        /// <summary>A bomb went off at the cue position.</summary>
        public const int Blast = 12;
        /// <summary>The second press of a move, or the second half of one (he comes out at the cue position).</summary>
        public const int Second = 13;
        /// <summary>A series of blows began around the cue position.</summary>
        public const int Series = 14;
        /// <summary>Nobody pressed the second time.</summary>
        public const int Faded = 15;
        /// <summary>The trophy that hung on the back cables came into his hand.</summary>
        public const int Drawn = 16;
        /// <summary>One bullet left the barrel; the cue lies on its way.</summary>
        public const int Shot = 17;
        /// <summary>Q, E and R of one weapon have all landed.</summary>
        public const int Mastered = 18;
        /// <summary>A landed blow made another skill ready.</summary>
        public const int Unleashed = 19;
        /// <summary>The enemy on the cables is thrown away; the cue lies where they come down.</summary>
        public const int Thrown = 20;
    }

    /// <summary>Which street prop the club is, so that the same thing is drawn in hand and in flight. No effect on the fight.</summary>
    public readonly struct LancelotProp : IEquatable<LancelotProp>
    {
        public static readonly LancelotProp None = new LancelotProp(-1, default, false);

        public readonly int Id;
        public readonly MapPropKind Kind;
        public readonly bool SnowThemed;

        public LancelotProp(int id, MapPropKind kind, bool snowThemed)
        {
            Id = id;
            Kind = kind;
            SnowThemed = snowThemed;
        }

        public bool IsNone => Id < 0;
        public bool Equals(LancelotProp other) => Id == other.Id && Kind == other.Kind && SnowThemed == other.SnowThemed;

        internal void Write(BinaryWriter w)
        {
            w.Write(Id);
            w.Write((byte)Kind);
            w.Write(SnowThemed);
        }

        internal static LancelotProp Read(BinaryReader r)
        {
            var prop = new LancelotProp(r.ReadInt32(), (MapPropKind)r.ReadByte(), r.ReadBoolean());
            if (prop.Id < -1 || prop.Kind > MapPropKind.Manhole) throw new InvalidDataException("Bad Lancelot prop.");
            return prop;
        }
    }

    static class LancelotCommon
    {
        internal static float Value(string ability, string key) => HeroData.Value(ability, key);

        internal static int Level(string ability) =>
            Math.Clamp((int)Kv1.Float(HeroData.Ability(ability), "CombatLevel", 1f), 1, 5);

        internal static Vector2 FaceAim(Unit caster, Vector2 point)
        {
            var dir = Simulation.SafeDirection(caster.Position, point, caster.Facing, out _);
            Simulation.Face(caster, dir, instant: true);
            return dir;
        }

        internal static Vector2 Rotated(Vector2 direction, float degrees)
        {
            float rad = degrees * (MathF.PI / 180f), cos = MathF.Cos(rad), sin = MathF.Sin(rad);
            return new Vector2(direction.X * cos - direction.Y * sin, direction.X * sin + direction.Y * cos);
        }

        internal static bool InArc(Vector2 origin, Vector2 dir, Vector2 point, float hull, float reach, float angle)
        {
            const float pointBlank = Simulation.HullRadius * 2.2f;
            var offset = point - origin;
            float dist = offset.Length();
            if (dist > reach + hull) return false;
            return angle >= 360f || dist <= pointBlank
                || Vector2.Dot(dir, offset) >= dist * MathF.Cos(angle * MathF.PI / 360f) - 1e-6f;
        }

        /// <summary>The nearest enemy in a frontal arc, or null.</summary>
        internal static Unit Nearest(Simulation sim, Unit caster, Vector2 dir, float reach, float angle)
        {
            Unit nearest = null;
            float best = float.PositiveInfinity;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (enemy.Kind == UnitKind.Ward || !sim.CanHitEnemy(caster, enemy)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                if (!InArc(caster.Position, dir, seen, enemy.HullRadius, reach, angle)) continue;
                float d = Vector2.DistanceSquared(caster.Position, seen);
                if (d >= best) continue;
                best = d;
                nearest = enemy;
            }
            return nearest;
        }

        /// <summary>The nearest enemy he sees within <paramref name="range"/> of a point with nothing in between, or null.</summary>
        internal static Unit NearestSeen(Simulation sim, Unit source, Vector2 from, float range, int exceptId = -1, int exceptPartnerId = -1)
        {
            Unit nearest = null;
            float best = range * range;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (enemy.Id == exceptId || enemy.Id == exceptPartnerId || enemy.Kind == UnitKind.Ward || !sim.CanHitEnemy(source, enemy, isDirect: true) || !sim.IsVisibleTo(enemy, source)) continue;
                var seen = sim.SeenPosition(source, enemy);
                float distance = Vector2.DistanceSquared(from, seen);
                if (distance > best || (sim.Nav != null && sim.Nav.IsLoaded && !sim.Nav.TraceDashSegment(from, seen, out _))) continue;
                best = distance;
                nearest = enemy;
            }
            return nearest;
        }

        /// <summary>
        /// Strikes everyone around a point. They are pushed along <paramref name="push"/>, or away from the point without it.
        /// A projectile's direct victims are left out through <paramref name="skip"/>.
        /// </summary>
        internal static void StrikeCircle(Simulation sim, Unit caster, Ability ability, int level, Vector2 center, float radius, float mult,
            float knockback = 0f, float knockbackDuration = 0f, Vector2? push = null, float slowPercent = 0f, float slowDuration = 0f, Projectile skip = null)
        {
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy) || (skip != null && skip.hitTimes.ContainsKey(enemy.Id))) continue;
                var seen = sim.SeenPosition(caster, enemy);
                float reach = radius + enemy.HullRadius;
                if (Vector2.DistanceSquared(center, seen) > reach * reach) continue;
                var dir = push ?? Simulation.SafeDirection(center, seen, Simulation.SafeForward(caster), out _);
                if (!Strike(sim, caster, ability, enemy, level, dir, mult, out bool canDisplace, center)) continue;
                ability.EmitCue(sim, caster, LancelotCues.Hit, enemy.Position);
                if (canDisplace && knockback > 0f) sim.ApplyKnockback(enemy, caster, dir, knockback, knockbackDuration, source: ability);
                Slow(sim, caster, enemy, slowPercent, slowDuration);
            }
        }

        /// <summary>Hits every enemy in a frontal arc and pushes the ones that can be moved. True when a hero or a Master was struck.</summary>
        internal static bool StrikeArc(Simulation sim, Unit caster, Ability ability, int level, Vector2 dir, float reach, float angle, float mult,
            float knockback, float knockbackDuration, float height = 0f, float stun = 0f)
        {
            bool struck = false;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var enemy = sim.Units[i];
                if (!sim.CanHitEnemy(caster, enemy)) continue;
                var seen = sim.SeenPosition(caster, enemy);
                if (!InArc(caster.Position, dir, seen, enemy.HullRadius, reach, angle)) continue;
                var push = angle >= 360f ? Simulation.SafeDirection(caster.Position, seen, dir, out _) : dir;
                if (!Strike(sim, caster, ability, enemy, level, push, mult, out bool canDisplace)) continue;
                struck |= LancelotMadness.Feeds(enemy);
                ability.EmitCue(sim, caster, LancelotCues.Hit, enemy.Position);
                if (!canDisplace) continue;
                if (knockback > 0f) sim.ApplyKnockback(enemy, caster, push, knockback, knockbackDuration, height, source: ability);
                if (stun > 0f) sim.ApplyModifier<StunModifier>(enemy, caster, stun);
            }
            return struck;
        }

        /// <summary>Drives an enemy ahead of a running dash, a little further than the dash itself goes.</summary>
        internal static void DriveAhead(Simulation sim, Unit caster, Ability ability, Unit target, float pushAhead, float speed)
        {
            var dir = Simulation.SafeForward(caster);
            float left = caster.Dash != null ? MathF.Max(0f, Vector2.Dot(caster.Dash.Destination - caster.Position, dir)) : 0f;
            float ahead = MathF.Max(0f, Vector2.Dot(target.Position - caster.Position, dir));
            float push = MathF.Max(40f, left + pushAhead - ahead);
            sim.ApplyKnockback(target, caster, dir, push, push / speed, source: ability);
        }

        internal static void Slow(Simulation sim, Unit caster, Unit enemy, float percent, float duration)
        {
            if (percent <= 0f || !enemy.IsAlive) return;
            var slow = sim.ApplyModifier<LancelotSlowModifier>(enemy, caster, duration);
            if (slow != null) slow.Percent = percent;
        }

        /// <summary>Resolves the target's defense, then deals <paramref name="mult"/> × STR magical damage. True when the hit landed.</summary>
        internal static bool Strike(Simulation sim, Unit caster, Ability ability, Unit enemy, int level, Vector2 dir, float mult, out bool canDisplace, Vector2? from = null)
        {
            canDisplace = false;
            int lvl = Simulation.BoostCombatLevel(caster, level, out int clampDelta);
            float raw = caster.Strength * mult;
            var def = sim.ResolveDefense(enemy, lvl, dir, from ?? caster.Position, canParry: false, out _, sim.SeenPosition(caster, enemy),
                blockedDamage: sim.EstimateHitDamage(caster, enemy, raw, magical: true),
                attackerAbility: ability, attacker: caster, attackLevelClampDelta: clampDelta);
            if (def == DefenseResult.Blocked || def == DefenseResult.Parried) return false;
            return Damage(sim, caster, enemy, mult, out canDisplace, ability);
        }

        /// <summary>Damage of a hit whose defense is already resolved (dashes and projectiles). <paramref name="ability"/> null = the one acting now.</summary>
        internal static bool Damage(Simulation sim, Unit caster, Unit enemy, float mult, out bool canDisplace, Ability ability = null)
        {
            float preHp = enemy.Health;
            float dealt = sim.ApplyMagicalDamage(caster, enemy, caster.Strength * mult);
            canDisplace = false;
            if (sim.WasHitCountered(caster, enemy, dealt)) return false;
            canDisplace = sim.CanDisplaceAfterHit(caster, enemy, preHp, dealt);
            LancelotTalents.OnLanded(sim, caster, ability, enemy);
            return true;
        }

        /// <summary>Damage of a flying weapon: a parried one belongs to whoever sent it back.</summary>
        internal static bool ProjectileDamage(Simulation sim, Unit source, Projectile projectile, Unit target, float mult, out bool canDisplace)
        {
            var attacker = sim.EffectiveProjectileAttacker(projectile, source);
            float preHp = target.Health;
            float dealt = sim.ApplyMagicalDamage(attacker, target, source.Strength * mult);
            canDisplace = false;
            if (sim.WasHitCountered(attacker, target, dealt)) return false;
            canDisplace = sim.CanDisplaceAfterHit(attacker, target, preHp, dealt);
            if (!projectile.Parried) LancelotTalents.OnLanded(sim, source, null, target);
            return true;
        }

        internal static float EstimateProjectile(Simulation sim, Unit source, Projectile projectile, Unit target, float mult) =>
            sim.EstimateHitDamage(sim.EffectiveProjectileAttacker(projectile, source), target, source.Strength * mult, magical: true);

        /// <summary>The mark this Lancelot has on somebody now, or null.</summary>
        internal static T MarkOf<T>(Unit caster) where T : Modifier
        {
            var sim = caster?.ownerSim;
            if (sim == null) return null;
            for (int i = 0; i < sim.Units.Count; i++)
            {
                var mods = sim.Units[i].modifiers;
                for (int m = 0; m < mods.Count; m++)
                    if (mods[m] is T mark && mark.Caster == caster) return mark;
            }
            return null;
        }

        /// <summary>The mark this Lancelot has on <paramref name="enemy"/>, or null.</summary>
        internal static T MarkOf<T>(Unit caster, Unit enemy) where T : Modifier
        {
            for (int i = 0; i < enemy.modifiers.Count; i++)
                if (enemy.modifiers[i] is T mark && mark.Caster == caster) return mark;
            return null;
        }

        internal static DashParams Dash(Unit caster, int level, float radius, float distance, float speed)
        {
            var p = DashParams.Default(radius);
            p.Level = Simulation.BoostCombatLevel(caster, level, out int clampDelta);
            p.LevelClampDelta = (sbyte)clampDelta;
            p.FrontOnly = true;
            p.Duration = distance / speed + 0.1f;
            return p;
        }
    }
}

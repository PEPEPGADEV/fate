using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lancelot D, Knight of Owner: takes the street prop nearest to the cursor and holds it as a club.
    /// Owns the weapon in hand for the whole kit: kind, stolen owner, spent buttons, and the time left before it burns out.
    /// </summary>
    // shortcut: the rule "never the same kind twice in a row" and the drawn guns arrive with the automatic and the rifle (stage 2).
    public sealed class LancelotD : Ability
    {
        public const string Name = "lancelot_knight_of_owner";

        public float PropRadius { get; private set; }
        public float WeaponDuration { get; private set; }
        /// <summary>Everyone sees the weapon burning out during its last seconds.</summary>
        public float WeaponWarning { get; private set; }
        public float ButtonGap { get; private set; }
        public float MoveLockout { get; private set; }
        public float FullCircleRefund { get; private set; }

        public LancelotWeapon Weapon { get; private set; }
        /// <summary>A small prop (bin, tire, crate, cone, manhole): no pole vault.</summary>
        public bool IsLight { get; private set; }
        /// <summary>The street prop the club is, or <see cref="LancelotProp.None"/>.</summary>
        public LancelotProp Prop { get; private set; } = LancelotProp.None;
        public LancelotButton Used { get; private set; }
        public float WeaponRemaining { get; private set; }
        public float GapRemaining { get; private set; }
        /// <summary>The unit whose weapon the trophy copies, or -1.</summary>
        public int TrophyOwnerId { get; private set; } = -1;
        byte trophyLoadout;
        /// <summary>A trophy caught while his hands were full hangs on the back cables and comes to hand when they are empty.</summary>
        public int ReserveOwnerId { get; private set; } = -1;
        byte reserveLoadout;
        public bool HasReserve => ReserveOwnerId >= 0;
        public string ReserveLoadout => Loadouts.FromWireId(reserveLoadout);
        LancelotPropStats[] props;
        public LancelotHurl Hurl { get; internal set; }
        /// <summary>Turns of the full-circle throw and the walk of the club sweep already made with this weapon: a cancelled cast never gives them twice.</summary>
        internal int SpinsDone { get; set; }
        internal float SweepStepped { get; set; }
        public string TrophyLoadout => Loadouts.FromWireId(trophyLoadout);

        public bool IsWeaponFading => Weapon != LancelotWeapon.None && WeaponRemaining <= WeaponWarning;

        public static LancelotD Of(Unit unit) => unit?.FindAbility<LancelotD>();

        /// <summary>The signature move of the trophy in hand, which also names its kind and feature; null for anything else.</summary>
        public static LancelotTechnique TrophyOf(Unit unit) =>
            Of(unit) is LancelotD d && d.Weapon == LancelotWeapon.Trophy ? LancelotQ.Of(unit)?.TechniqueFor(d.TrophyLoadout) : null;
        public static LancelotTrophyKind KindOf(Unit unit) => TrophyOf(unit)?.TrophyKind ?? LancelotTrophyKind.Sword;
        public static LancelotPerk PerkOf(Unit unit) => TrophyOf(unit)?.Perk ?? LancelotPerk.None;

        /// <summary>How a street prop fights.</summary>
        public LancelotPropStats StatsOf(MapPropKind kind) => props[(int)kind] ?? props[(int)MapPropKind.StreetLamp];
        /// <summary>The same for the club in hand.</summary>
        public LancelotPropStats ClubStats => StatsOf(Prop.IsNone ? MapPropKind.StreetLamp : Prop.Kind);

        public static LancelotD FromData() => new LancelotD
        {
            CastTime = LancelotCommon.Value(Name, "custom_cast_time"),
            Cooldown = LancelotCommon.Value(Name, "custom_cooldown"),
            PropRadius = LancelotCommon.Value(Name, "prop_radius"),
            WeaponDuration = LancelotCommon.Value(Name, "weapon_duration"),
            WeaponWarning = LancelotCommon.Value(Name, "weapon_warning"),
            ButtonGap = LancelotCommon.Value(Name, "button_gap"),
            MoveLockout = LancelotCommon.Value(Name, "move_lockout"),
            FullCircleRefund = LancelotCommon.Value(Name, "full_circle_refund"),
            props = LancelotPropStats.LoadAll(),
        };

        public override float RangeHint => PropRadius;
        public override bool AimOnHudClick => true;
        internal override bool AllowsMovementDuringCast => true;
        public override bool EnablesProceduralMapClutter(Unit caster) => true;

        public static bool IsTakeable(MapPropKind kind) => kind != MapPropKind.Car;


        /// <summary>The prop D would take now: inside <see cref="PropRadius"/> of the caster, nearest to <paramref name="aim"/>.</summary>
        public bool TryFindProp(Simulation sim, Unit caster, Vector2 aim, out int propId, out MapPropKind kind, out Vector2 position)
        {
            propId = -1;
            kind = default;
            position = default;
            if (sim == null || caster == null) return false;
            float best = float.PositiveInfinity;
            var dynamic = sim.DynamicProps;
            for (int i = 0; i < dynamic.Count; i++)
                if (sim.IsMapPropAvailable(dynamic[i].Id))
                    Consider(dynamic[i].Id, dynamic[i].Kind, dynamic[i].Position, dynamic[i].Radius, ref propId, ref kind, ref position);
            if (sim.Nav != null && sim.Nav.PropCount > 0)
                foreach (int i in sim.Nav.QueryPropsInRadius(caster.Position, PropRadius))
                {
                    var prop = sim.Nav.Props[i];
                    if (sim.IsMapPropAtOrigin(prop.Id) && sim.IsMapPropAvailable(prop.Id))
                        Consider(prop.Id, prop.Kind, prop.Position, prop.Radius, ref propId, ref kind, ref position);
                }
            return propId >= 0;

            void Consider(int id, MapPropKind k, Vector2 pos, float radius, ref int bestId, ref MapPropKind bestKind, ref Vector2 bestPos)
            {
                float reach = PropRadius + radius;
                if (!IsTakeable(k) || Vector2.DistanceSquared(caster.Position, pos) > reach * reach) return;
                float d = Vector2.DistanceSquared(aim, pos);
                if (d > best || (d == best && id > bestId)) return;
                best = d;
                bestId = id;
                bestKind = k;
                bestPos = pos;
            }
        }

        /// <summary>With a weapon in hand D throws a prop instead of taking it: a weapon is never swapped away by accident.</summary>
        protected internal override Ability ActiveForm(Simulation sim, Unit caster) => Weapon == LancelotWeapon.None || Hurl == null ? this : Hurl;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            TryFindProp(sim, caster, caster.Position, out _, out _, out _);

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            // Somebody else took the last prop during the cast: nothing was gained, so nothing is spent.
            if (!TryFindProp(sim, caster, target.Point, out int propId, out var kind, out var position))
            {
                CooldownRemaining = 0f;
                return;
            }
            var prop = new LancelotProp(propId, kind, sim.FindDynamicProp(propId)?.IsSnowThemed == true);
            sim.BreakMapProp(propId);
            Hold(LancelotWeapon.Club, StatsOf(kind).IsLight, -1, 0, prop);
            EmitCue(sim, caster, LancelotCues.WeaponTaken, position);
        }

        /// <summary>W: the weapon of the caught enemy goes into the empty hand, or onto the back cables when the hand is full.</summary>
        internal void TakeTrophy(Unit owner)
        {
            if (Weapon == LancelotWeapon.None)
            {
                Hold(LancelotWeapon.Trophy, light: false, owner.Id, Loadouts.WireIdOf(owner.Loadout), LancelotProp.None);
                return;
            }
            ReserveOwnerId = owner.Id;
            reserveLoadout = Loadouts.WireIdOf(owner.Loadout);
        }

        void DropReserve()
        {
            ReserveOwnerId = -1;
            reserveLoadout = 0;
        }

        void Hold(LancelotWeapon weapon, bool light, int ownerId, byte ownerLoadout, LancelotProp prop)
        {
            Weapon = weapon;
            IsLight = light;
            Prop = prop;
            Used = LancelotButton.None;
            WeaponRemaining = WeaponDuration;
            GapRemaining = 0f;
            SpinsDone = 0;
            SweepStepped = 0f;
            TrophyOwnerId = ownerId;
            trophyLoadout = ownerLoadout;
        }

        /// <summary>Everything stolen is gone: the weapon in hand and the one on his back.</summary>
        internal void DropAll()
        {
            Drop();
            DropReserve();
        }

        internal void Drop()
        {
            Weapon = LancelotWeapon.None;
            IsLight = false;
            Prop = LancelotProp.None;
            Used = LancelotButton.None;
            WeaponRemaining = 0f;
            GapRemaining = 0f;
            SpinsDone = 0;
            SweepStepped = 0f;
            TrophyOwnerId = -1;
            trophyLoadout = 0;
        }

        /// <summary>Buttons this weapon has.</summary>
        LancelotButton Available => Weapon == LancelotWeapon.None ? LancelotButton.None
            : IsLight ? LancelotButton.Hit | LancelotButton.Throw
            : LancelotButton.Hit | LancelotButton.Move | LancelotButton.Throw;

        public bool IsSpent(LancelotButton button) => (Used & button) != 0;

        public bool CanUse(LancelotButton button) => (Available & button) != 0 && !IsSpent(button);

        internal int UsedBeforeThrow =>
            (IsSpent(LancelotButton.Hit) ? 1 : 0) + (IsSpent(LancelotButton.Move) ? 1 : 0);

        internal void Spend(LancelotButton button)
        {
            Used |= button;
            GapRemaining = ButtonGap;
            if ((Used & Available) == Available) RefundFullCircle();
        }

        void RefundFullCircle() => CooldownRemaining = MathF.Max(0f, CooldownRemaining - FullCircleRefund);

        /// <summary>After any E no other E is ready sooner than <see cref="MoveLockout"/>.</summary>
        internal void LockMoves(Unit caster, Ability used)
        {
            for (int i = 0; i < caster.abilities.Count; i++)
                if (caster.abilities[i] != used && caster.abilities[i] is ILancelotMove)
                    caster.abilities[i].CooldownRemaining = MathF.Max(caster.abilities[i].CooldownRemaining, MoveLockout * caster.CooldownMultiplier);
        }

        internal override bool DelaysCast(Unit caster, Ability cast) =>
            GapRemaining > 1e-4f && cast is LancelotWeaponAbility && !(cast is LancelotTwoPress move && move.AwaitsSecondPress(caster));

        /// <summary>A started move always finishes with its weapon, even when the timer runs out under it.</summary>
        bool IsWeaponBusy(Unit caster)
        {
            if (caster.Casting is LancelotWeaponAbility) return true;
            for (int i = 0; i < caster.abilities.Count; i++)
                if (caster.abilities[i] is LancelotWeaponAbility move && (move.IsRunning || caster.Dash?.AbilityIndex == i)) return true;
            return false;
        }

        internal override void StepAbility(Simulation sim, Unit caster, float dt, float cdDt)
        {
            GapRemaining = MathF.Max(0f, GapRemaining - dt);
            if (Weapon == LancelotWeapon.None)
            {
                if (!HasReserve || IsWeaponBusy(caster)) return;
                Hold(LancelotWeapon.Trophy, light: false, ReserveOwnerId, reserveLoadout, LancelotProp.None);
                GapRemaining = ButtonGap;
                DropReserve();
                EmitCue(sim, caster, LancelotCues.Drawn);
                return;
            }
            WeaponRemaining = MathF.Max(0f, WeaponRemaining - dt);
            if (WeaponRemaining > 1e-4f || IsWeaponBusy(caster)) return;
            Drop();
            EmitCue(sim, caster, LancelotCues.WeaponExpired);
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            remainingSeconds = WeaponRemaining;
            return Weapon == LancelotWeapon.None ? -1f : Math.Clamp(WeaponRemaining / WeaponDuration, 0f, 1f);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override void OnRoundReset(Simulation sim, Unit caster) => ResetSnapshotState();

        internal override bool HasSnapshotState => Weapon != LancelotWeapon.None || GapRemaining > 0f || HasReserve;

        internal override void WriteState(BinaryWriter w)
        {
            w.Write((byte)Weapon);
            w.Write(IsLight);
            w.Write((byte)Used);
            w.Write(WeaponRemaining);
            w.Write(GapRemaining);
            w.Write(TrophyOwnerId);
            w.Write(trophyLoadout);
            w.Write((byte)SpinsDone);
            w.Write(SweepStepped);
            Prop.Write(w);
            w.Write(ReserveOwnerId);
            w.Write(reserveLoadout);
        }

        internal override void ReadState(BinaryReader r, Simulation sim, Unit caster)
        {
            var weapon = (LancelotWeapon)r.ReadByte();
            bool light = r.ReadBoolean();
            var used = (LancelotButton)r.ReadByte();
            float remaining = r.ReadSingle();
            float gap = r.ReadSingle();
            int ownerId = r.ReadInt32();
            byte loadout = r.ReadByte();
            int spins = r.ReadByte();
            float stepped = r.ReadSingle();
            var prop = LancelotProp.Read(r);
            int reserveId = r.ReadInt32();
            byte reserve = r.ReadByte();
            if (weapon > LancelotWeapon.Trophy || (byte)used > 7
                || !(remaining >= 0f && remaining <= 60f) || !(gap >= 0f && gap <= 10f) || ownerId < -1 || reserveId < -1
                || spins > LancelotR.SpinCount || !(stepped >= 0f && stepped <= 1000f))
                throw new InvalidDataException("Bad LancelotD weapon state.");
            Weapon = weapon;
            IsLight = light;
            Used = used;
            WeaponRemaining = remaining;
            GapRemaining = gap;
            TrophyOwnerId = ownerId;
            trophyLoadout = loadout;
            SpinsDone = spins;
            SweepStepped = stepped;
            Prop = prop;
            ReserveOwnerId = reserveId;
            reserveLoadout = reserve;
        }

        internal override void ResetSnapshotState()
        {
            Drop();
            DropReserve();
        }
    }
}

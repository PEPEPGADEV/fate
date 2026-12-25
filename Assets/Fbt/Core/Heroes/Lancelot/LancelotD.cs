using System;
using System.IO;
using System.Numerics;

namespace Fbt.Core
{
    /// <summary>
    /// Lancelot D, Knight of Owner: takes the street prop nearest to the cursor and holds it as a club.
    /// Owns the weapon in hand for the whole kit: kind, stolen owner, spent buttons, and the time left before it burns out.
    /// </summary>
    public sealed partial class LancelotD : Ability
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
        // A trophy put away for a gun keeps the buttons it has lost.
        LancelotButton reserveUsed;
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
        public override float RangeHintFor(Unit caster) => PropRadiusFor(caster);
        public override bool AimOnHudClick => true;
        internal override bool AllowsMovementDuringCast => true;
        public override bool EnablesProceduralMapClutter(Unit caster) => true;

        public static bool IsTakeable(MapPropKind kind) => kind != MapPropKind.Car;


        /// <summary>The prop D would take now: inside <see cref="PropRadiusFor"/> of the caster, nearest to <paramref name="aim"/>.</summary>
        public bool TryFindProp(Simulation sim, Unit caster, Vector2 aim, out int propId, out MapPropKind kind, out Vector2 position)
        {
            propId = -1;
            kind = default;
            position = default;
            if (sim == null || caster == null) return false;
            float best = float.PositiveInfinity, radius = PropRadiusFor(caster);
            var dynamic = sim.DynamicProps;
            for (int i = 0; i < dynamic.Count; i++)
                if (sim.IsMapPropAvailable(dynamic[i].Id))
                    Consider(dynamic[i].Id, dynamic[i].Kind, dynamic[i].Position, dynamic[i].Radius, ref propId, ref kind, ref position);
            if (sim.Nav != null && sim.Nav.PropCount > 0)
                foreach (int i in sim.Nav.QueryPropsInRadius(caster.Position, radius))
                {
                    var prop = sim.Nav.Props[i];
                    if (sim.IsMapPropAtOrigin(prop.Id) && sim.IsMapPropAvailable(prop.Id))
                        Consider(prop.Id, prop.Kind, prop.Position, prop.Radius, ref propId, ref kind, ref position);
                }
            return propId >= 0;

            void Consider(int id, MapPropKind k, Vector2 pos, float size, ref int bestId, ref MapPropKind bestKind, ref Vector2 bestPos)
            {
                float reach = radius + size;
                if (!IsTakeable(k) || Vector2.DistanceSquared(caster.Position, pos) > reach * reach) return;
                float d = Vector2.DistanceSquared(aim, pos);
                if (d > best || (d == best && id > bestId)) return;
                best = d;
                bestId = id;
                bestKind = k;
                bestPos = pos;
            }
        }

        /// <summary>With a weapon in hand D is a throw: a club makes way for the next prop, a stolen weapon or a gun stays in hand.</summary>
        protected internal override Ability ActiveForm(Simulation sim, Unit caster) => Weapon == LancelotWeapon.None || Hurl == null ? this : Hurl;

        protected internal override bool CanCast(Simulation sim, Unit caster) =>
            WaitsOnBack(caster) || CanTakeStolen(caster) || TryFindProp(sim, caster, caster.Position, out _, out _, out _);

        /// <summary>The next prop comes into his hand with fresh buttons; the one that was there is returned.</summary>
        internal LancelotProp SwapClub(Unit caster, LancelotProp next)
        {
            var old = Prop;
            Hold(caster, LancelotWeapon.Club, StatsOf(next.Kind).IsLight, -1, 0, next);
            return old;
        }

        protected internal override void Execute(Simulation sim, Unit caster, CastTarget target)
        {
            if (WaitsOnBack(caster))
            {
                DrawReserve(sim, caster);
                return;
            }
            if (TakesStolen(sim, caster, target.Point))
            {
                Hold(caster, LancelotWeapon.Trophy, light: false, StolenOwnerId, stolenLoadout, LancelotProp.None);
                EmitCue(sim, caster, LancelotCues.Drawn);
                return;
            }
            // Somebody else took the last prop during the cast: nothing was gained, so nothing is spent.
            if (!TryFindProp(sim, caster, target.Point, out int propId, out var kind, out var position))
            {
                CooldownRemaining = 0f;
                return;
            }
            var prop = new LancelotProp(propId, kind, sim.FindDynamicProp(propId)?.IsSnowThemed == true);
            sim.BreakMapProp(propId);
            Hold(caster, LancelotWeapon.Club, StatsOf(kind).IsLight, -1, 0, prop);
            EmitCue(sim, caster, LancelotCues.WeaponTaken, position);
        }

        /// <summary>W: the weapon of the caught enemy goes into the empty hand, or onto the back cables when the hand is full or he fights bare («Чёрный зверь»).</summary>
        internal void TakeTrophy(Unit caster, Unit owner)
        {
            bool repeats = LancelotTalents.Has(caster, LancelotTalents.KnightThief);
            StolenOwnerId = owner.Id;
            stolenLoadout = Loadouts.WireIdOf(owner.Loadout);
            if (Weapon == LancelotWeapon.None && !IsBeast(caster))
            {
                Hold(caster, LancelotWeapon.Trophy, light: false, owner.Id, stolenLoadout, LancelotProp.None);
                HasRepeat = repeats;
                return;
            }
            ReserveOwnerId = owner.Id;
            reserveLoadout = stolenLoadout;
            reserveUsed = LancelotButton.None;
            reserveLanded = 0;
            reserveRepeat = repeats;
            if (Weapon == LancelotWeapon.None) ReserveWait = LancelotTalents.BeastReserveWait;
        }

        /// <summary>T: the gun comes with fresh buttons. A club is dropped, a trophy goes onto the back cables when they are free.</summary>
        internal void DrawGun(Unit caster, LancelotWeapon gun)
        {
            if (Weapon == LancelotWeapon.Trophy && !HasReserve)
            {
                ReserveOwnerId = TrophyOwnerId;
                reserveLoadout = trophyLoadout;
                reserveUsed = Used;
                reserveLanded = landed;
                reserveRepeat = HasRepeat;
            }
            Hold(caster, gun, light: false, -1, 0, LancelotProp.None);
        }

        void DropReserve()
        {
            ReserveOwnerId = -1;
            reserveLoadout = 0;
            reserveUsed = LancelotButton.None;
            reserveLanded = 0;
            reserveRepeat = false;
            ReserveWait = 0f;
        }

        void DrawReserve(Simulation sim, Unit caster)
        {
            Hold(caster, LancelotWeapon.Trophy, light: false, ReserveOwnerId, reserveLoadout, LancelotProp.None);
            Used = reserveUsed;
            landed = reserveLanded;
            HasRepeat = reserveRepeat;
            GapRemaining = ButtonGap;
            DropReserve();
            EmitCue(sim, caster, LancelotCues.Drawn);
        }

        void Hold(Unit caster, LancelotWeapon weapon, bool light, int ownerId, byte ownerLoadout, LancelotProp prop)
        {
            Weapon = weapon;
            IsLight = light;
            Prop = prop;
            Used = LancelotButton.None;
            WeaponRemaining = WeaponDurationFor(caster);
            GapRemaining = 0f;
            landed = 0;
            HasRepeat = false;
            BeastResets = 0;
            RepeatPause = 0f;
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
            landed = 0;
            HasRepeat = false;
            RepeatPause = 0f;
            if (HasReserve) ReserveWait = LancelotTalents.BeastReserveWait;
        }

        /// <summary>Buttons this weapon has.</summary>
        LancelotButton Available => Weapon == LancelotWeapon.None ? LancelotButton.None
            : IsLight ? LancelotButton.Hit | LancelotButton.Throw
            : LancelotButton.Hit | LancelotButton.Move | LancelotButton.Throw;

        public bool IsSpent(LancelotButton button) => (Used & button) != 0;

        public bool CanUse(LancelotButton button) => (Available & button) != 0 && !IsUsedUp(button);

        /// <summary>Buttons of the weapon in hand that still work.</summary>
        public int ButtonsLeft =>
            (CanUse(LancelotButton.Hit) ? 1 : 0) + (CanUse(LancelotButton.Move) ? 1 : 0) + (CanUse(LancelotButton.Throw) ? 1 : 0);

        internal int UsedBeforeThrow =>
            (IsSpent(LancelotButton.Hit) ? 1 : 0) + (IsSpent(LancelotButton.Move) ? 1 : 0);

        internal void Spend(LancelotButton button)
        {
            GapRemaining = ButtonGap;
            if (IsSpent(button))
            {
                // The second stolen Q: the button itself has already been counted.
                HasRepeat = false;
                return;
            }
            Used |= button;
            if (button == LancelotButton.Hit && HasRepeat) RepeatPause = LancelotTalents.ThiefRepeatPause;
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

        internal override bool DelaysCast(Unit caster, Ability cast) => cast is LancelotArmory ? IsWeaponBusy(caster)
            : GapRemaining > 1e-4f && cast is LancelotWeaponAbility && !(cast is LancelotTwoPress move && move.AwaitsSecondPress(caster));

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
                // A D already in his hands decides itself what it takes.
                if (!HasReserve || IsWeaponBusy(caster) || caster.Casting == this) return;
                if (WaitsOnBack(caster))
                {
                    if (ReserveWait - dt > 1e-4f)
                    {
                        ReserveWait -= dt;
                        return;
                    }
                    if (IsBareBusy(sim, caster)) return;
                }
                DrawReserve(sim, caster);
                return;
            }
            StepRepeat(caster, dt);
            WeaponRemaining = MathF.Max(0f, WeaponRemaining - dt);
            if (WeaponRemaining > 1e-4f || IsWeaponBusy(caster)) return;
            Drop();
            EmitCue(sim, caster, LancelotCues.WeaponExpired);
        }

        public override float ActiveWindowFraction(Simulation sim, Unit caster, out float remainingSeconds)
        {
            bool waits = WaitsOnBack(caster);
            remainingSeconds = waits ? ReserveWait : WeaponRemaining;
            return waits ? Math.Clamp(ReserveWait / LancelotTalents.BeastReserveWait, 0f, 1f)
                : Weapon == LancelotWeapon.None ? -1f : Math.Clamp(WeaponRemaining / WeaponDurationFor(caster), 0f, 1f);
        }

        internal override void OnOwnerKilled(Simulation sim, Unit caster) => ForgetWeapons();

        internal override void OnRoundReset(Simulation sim, Unit caster)
        {
            ForgetWeapons();
            Mastery = 0;
        }

        internal override bool HasSnapshotState => Weapon != LancelotWeapon.None || GapRemaining > 0f || HasReserve || HasTalentState;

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
            w.Write((byte)reserveUsed);
            WriteTalents(w);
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
            var reserveSpent = (LancelotButton)r.ReadByte();
            if (weapon > LancelotWeapon.Rifle || (byte)used > 7 || (byte)reserveSpent > 7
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
            reserveUsed = reserveSpent;
            ReadTalents(r);
        }

        internal override void ResetSnapshotState() => ResetTalents();
    }
}

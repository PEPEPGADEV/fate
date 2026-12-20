using System;
using System.IO;

namespace Fbt.Core
{
    /// <summary>
    /// Reusable multi-charge ability state machine supporting cooldown scaling, WTF mode,
    /// dead-unit charge ticking, talent cap transitions, Upgraded Zelretch refund accounting,
    /// and binary snapshot serialization.
    /// </summary>
    internal struct ChargePool
    {
        public int Charges;
        public float RestoreRemaining;
        public float LastRestoreTotal;

        public ChargePool(int initialCharges, float initialRestoreTotal = 0f)
        {
            Charges = initialCharges;
            RestoreRemaining = 0f;
            LastRestoreTotal = initialRestoreTotal;
        }

        public readonly bool IsReady(int maxCharges, float abilityCooldown) =>
            maxCharges > 1 ? Charges > 0 : abilityCooldown <= 1e-4f;

        public readonly (int current, int max) SlotCounter(int maxCharges) =>
            maxCharges > 1 ? (Math.Clamp(Charges, 0, maxCharges), maxCharges) : (0, 0);

        public readonly (float remaining, float total) ChargeCooldown(int baseMaxCharges) =>
            RestoreRemaining > 1e-4f && LastRestoreTotal > 1e-4f
                ? (RestoreRemaining, LastRestoreTotal)
                : (0f, 0f);

        public bool SpendCharge(int maxCharges, float restoreTotal, bool wtf)
        {
            LastRestoreTotal = restoreTotal;
            if (maxCharges <= 1) return false;
            if (wtf)
            {
                Charges = maxCharges;
                RestoreRemaining = 0f;
                return true;
            }
            if (Charges > 0) Charges--;
            if (Charges < maxCharges && RestoreRemaining <= 1e-4f)
                RestoreRemaining = restoreTotal;
            return true;
        }

        public void RestoreOne(int maxCharges)
        {
            if (Charges >= maxCharges)
            {
                Charges = maxCharges;
                RestoreRemaining = 0f;
                return;
            }
            Charges++;
            if (Charges >= maxCharges) RestoreRemaining = 0f;
        }

        public void SyncTalents(int maxCharges, int baseMaxCharges, float restoreTotal, ref float abilityCooldown, int grantBonusCharges)
        {
            LastRestoreTotal = restoreTotal;
            if (maxCharges <= 1)
            {
                if (Charges <= 0 && RestoreRemaining > 0f)
                    abilityCooldown = Math.Max(abilityCooldown, RestoreRemaining);
                if (abilityCooldown > restoreTotal) abilityCooldown = restoreTotal;
                Charges = baseMaxCharges;
                RestoreRemaining = 0f;
                return;
            }

            if (grantBonusCharges > 0)
            {
                if (abilityCooldown > 0f)
                {
                    RestoreRemaining = Math.Min(restoreTotal, abilityCooldown);
                    abilityCooldown = 0f;
                    Charges = Math.Min(maxCharges, grantBonusCharges);
                }
                else
                {
                    Charges = Math.Min(maxCharges, Charges + grantBonusCharges);
                }
            }
            else if (Charges > maxCharges)
            {
                Charges = maxCharges;
            }

            if (Charges >= maxCharges) RestoreRemaining = 0f;
            else if (RestoreRemaining <= 0f) RestoreRemaining = restoreTotal;
            else if (RestoreRemaining > restoreTotal) RestoreRemaining = restoreTotal;
        }

        /// <summary>Refills all missing charges and returns total refunded cooldown seconds (for Upgraded Zelretch).</summary>
        public float Refill(int maxCharges, int baseMaxCharges, float restoreTotal)
        {
            LastRestoreTotal = restoreTotal;
            if (maxCharges <= 1)
            {
                Charges = baseMaxCharges;
                RestoreRemaining = 0f;
                return 0f;
            }
            int missing = Math.Max(0, maxCharges - Charges);
            float restored = missing > 0
                ? (RestoreRemaining > 1e-4f ? RestoreRemaining : restoreTotal) + Math.Max(0, missing - 1) * restoreTotal
                : 0f;
            Charges = maxCharges;
            RestoreRemaining = 0f;
            return restored;
        }

        /// <summary>Advances charge restoration by <paramref name="cdDt"/>. Returns true if at least one charge was restored or capped.</summary>
        public bool Step(int maxCharges, int baseMaxCharges, float restoreTotal, float cdDt, bool wtf)
        {
            LastRestoreTotal = restoreTotal;
            if (maxCharges <= 1)
            {
                Charges = baseMaxCharges;
                RestoreRemaining = 0f;
                return false;
            }
            if (wtf || Charges >= maxCharges)
            {
                Charges = maxCharges;
                RestoreRemaining = 0f;
                return true;
            }
            if (RestoreRemaining <= 0f) RestoreRemaining = restoreTotal;
            RestoreRemaining -= cdDt;
            bool gained = false;
            while (Charges < maxCharges && RestoreRemaining <= 1e-4f)
            {
                Charges++;
                gained = true;
                if (Charges < maxCharges) RestoreRemaining += restoreTotal;
                else RestoreRemaining = 0f;
            }
            return gained;
        }

        public void Reset(int baseMaxCharges, float restoreTotal = 0f)
        {
            Charges = baseMaxCharges;
            RestoreRemaining = 0f;
            if (restoreTotal > 0f) LastRestoreTotal = restoreTotal;
        }

        public readonly bool HasNonDefaultState(int baseMaxCharges) =>
            Charges != baseMaxCharges || RestoreRemaining > 0f;

        public readonly void WriteState(BinaryWriter w)
        {
            w.Write((byte)Math.Clamp(Charges, 0, byte.MaxValue));
            w.Write(RestoreRemaining);
        }

        public void ReadState(BinaryReader r, int maxAllowedCharges, string label)
        {
            byte ch = r.ReadByte();
            float rem = r.ReadSingle();
            if (ch > maxAllowedCharges || !(rem >= 0f) || float.IsInfinity(rem))
                throw new InvalidDataException($"Bad {label} charge state.");
            Charges = ch;
            RestoreRemaining = rem;
        }
    }
}

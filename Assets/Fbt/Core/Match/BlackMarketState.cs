using System;
using System.Collections.Generic;
using System.IO;

namespace Fbt.Core
{
    public enum BlackMarketTier : byte
    {
        Green = 0,
        Blue = 1,
        Purple = 2,
        Red = 3,
    }

    public readonly struct BlackMarketTierInfo
    {
        public readonly BlackMarketTier Tier;
        public readonly int ChancePercent;
        public readonly float PriceScale;
        public readonly IReadOnlyList<ItemId> Items;

        public BlackMarketTierInfo(BlackMarketTier tier, int chancePercent, float priceScale, ItemId[] items)
        {
            Tier = tier;
            ChancePercent = chancePercent;
            PriceScale = priceScale;
            Items = Array.AsReadOnly(items);
        }
    }

    public struct BlackMarketLot
    {
        public ItemId Item;
        public BlackMarketTier Tier;
        public int StartPrice;
        public int Price;
        public int LeaderUnitId;
        public bool Sold;
    }

    /// <summary>
    /// Kiritsugu's Crazy Black Market auction state (game_mode/black_market.lua): 30 s per-round auction,
    /// up to 8 lots rolled across 4 rarity tiers, 250-gold bid steps, immediate refund on outbid, and
    /// settlement on close. Serialized inside <see cref="RoundState"/>.
    /// </summary>
    public sealed class BlackMarketState
    {
        public const float AuctionDuration = 30f;
        public const int BidStep = 250;
        public const int MaxLots = 8;

        static readonly BlackMarketTierInfo[] Tiers =
        {
            new BlackMarketTierInfo(BlackMarketTier.Red, 10, 1f, new[] { ItemId.Strashilka }),
            new BlackMarketTierInfo(BlackMarketTier.Purple, 25, 1f, new[] { ItemId.FatePig, ItemId.DanteClock, ItemId.BlackMarketGuard, ItemId.BlinkDagger, ItemId.Contract, ItemId.Squash }),
            new BlackMarketTierInfo(BlackMarketTier.Blue, 50, 0.75f, new[] { ItemId.GuardCharm, ItemId.VanishStep, ItemId.Kaleidoscope, ItemId.TohsakaTokiomi, ItemId.Bat, ItemId.Kawarimi, ItemId.DoomShroom, ItemId.CraftBeer }),
            new BlackMarketTierInfo(BlackMarketTier.Green, 100, 0.5f, new[] { ItemId.PigBrick, ItemId.PigBrickPoint, ItemId.WardObserver, ItemId.WardSentry }),
        };

        public static IReadOnlyList<BlackMarketTierInfo> TierDefinitions => Tiers;

        readonly List<BlackMarketLot> lots = new List<BlackMarketLot>(MaxLots);
        readonly List<ItemId> scratchPool = new List<ItemId>(8);

        public int AuctionId { get; internal set; }
        public bool Open { get; internal set; }
        public bool Frozen { get; set; }
        public float Remaining { get; internal set; }
        public IReadOnlyList<BlackMarketLot> Lots => lots;
        internal uint RngState = 0x6D2B79F5u;

        public static bool IsLotItem(ItemId item)
        {
            for (int t = 0; t < Tiers.Length; t++)
                for (int i = 0; i < Tiers[t].Items.Count; i++)
                    if (Tiers[t].Items[i] == item) return true;
            return false;
        }

        internal int NextInt(int minInclusive, int maxInclusive)
        {
            uint x = RngState == 0 ? 0x6D2B79F5u : RngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            RngState = x;
            int span = Math.Max(1, maxInclusive - minInclusive + 1);
            return minInclusive + (int)(x % (uint)span);
        }

        internal void Reset()
        {
            AuctionId = 0;
            Open = false;
            Frozen = false;
            Remaining = 0f;
            lots.Clear();
            RngState = 0x6D2B79F5u;
        }

        internal void RollNewAuction()
        {
            lots.Clear();
            for (int t = 0; t < Tiers.Length && lots.Count < MaxLots; t++)
            {
                var tier = Tiers[t];
                scratchPool.Clear();
                for (int i = 0; i < tier.Items.Count; i++)
                    if (tier.ChancePercent >= 100 || NextInt(1, 100) <= tier.ChancePercent)
                        scratchPool.Add(tier.Items[i]);

                while (scratchPool.Count > 0 && lots.Count < MaxLots)
                {
                    int pick = NextInt(0, scratchPool.Count - 1);
                    var item = scratchPool[pick];
                    scratchPool.RemoveAt(pick);
                    int start = (int)MathF.Floor(ItemCatalog.Cost(item) * tier.PriceScale);
                    lots.Add(new BlackMarketLot
                    {
                        Item = item,
                        Tier = tier.Tier,
                        StartPrice = start,
                        Price = start,
                        LeaderUnitId = -1,
                        Sold = false,
                    });
                }
            }
            AuctionId++;
            Open = true;
            Remaining = AuctionDuration;
        }

        internal void SetLot(int index, BlackMarketLot lot) => lots[index] = lot;

        internal void Write(BinaryWriter w)
        {
            bool hasData = AuctionId > 0 || Open || Frozen || lots.Count > 0;
            w.Write(hasData);
            if (!hasData) return;
            byte flags = 0;
            if (Open) flags |= 1 << 0;
            if (Frozen) flags |= 1 << 1;
            w.Write(flags);
            w.Write((ushort)Math.Clamp(AuctionId, 0, ushort.MaxValue));
            w.Write(Remaining);
            w.Write(RngState);
            w.Write((byte)lots.Count);
            for (int i = 0; i < lots.Count; i++)
            {
                var lot = lots[i];
                w.Write((byte)lot.Item);
                w.Write((byte)((byte)lot.Tier | (lot.Sold ? 0x80 : 0)));
                w.Write(lot.StartPrice);
                w.Write(lot.Price);
                w.Write((short)lot.LeaderUnitId);
            }
        }

        internal void Read(BinaryReader r)
        {
            if (!r.ReadBoolean())
            {
                Reset();
                return;
            }
            byte flags = r.ReadByte();
            Open = (flags & (1 << 0)) != 0;
            Frozen = (flags & (1 << 1)) != 0;
            AuctionId = r.ReadUInt16();
            Remaining = r.ReadSingle();
            RngState = r.ReadUInt32();
            int count = r.ReadByte();
            if (count > MaxLots || !(Remaining >= 0f && Remaining <= AuctionDuration + 1f) || float.IsNaN(Remaining))
                throw new InvalidDataException("Bad black market state.");
            lots.Clear();
            for (int i = 0; i < count; i++)
            {
                byte itemByte = r.ReadByte();
                byte tierAndSold = r.ReadByte();
                int start = r.ReadInt32();
                int price = r.ReadInt32();
                int leader = r.ReadInt16();
                byte tierByte = (byte)(tierAndSold & 0x7F);
                bool sold = (tierAndSold & 0x80) != 0;
                if (itemByte == 0 || itemByte > (byte)ItemCatalog.MaxItemId || tierByte > (byte)BlackMarketTier.Red
                    || start < 0 || price < 0 || price > 10_000_000 || leader < -1)
                    throw new InvalidDataException("Bad black market lot.");
                lots.Add(new BlackMarketLot
                {
                    Item = (ItemId)itemByte,
                    Tier = (BlackMarketTier)tierByte,
                    StartPrice = start,
                    Price = price,
                    LeaderUnitId = leader,
                    Sold = sold,
                });
            }
        }
    }
}

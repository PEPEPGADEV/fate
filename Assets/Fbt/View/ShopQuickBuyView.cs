using System;
using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;
using UnityEngine.UIElements;

namespace Fbt.View
{
    internal enum ShopPinKind : byte
    {
        None = 0,
        BaseItem = 1,
        HeroRelic = 2,
        MasterSeal = 3,
        MasterRefresh = 4,
    }

    internal readonly struct ShopPinEntry : IEquatable<ShopPinEntry>
    {
        public static readonly ShopPinEntry Empty = default;
        public static readonly ShopPinEntry HeroRelic = new ShopPinEntry(ShopPinKind.HeroRelic, ItemId.None);
        public static readonly ShopPinEntry MasterSeal = new ShopPinEntry(ShopPinKind.MasterSeal, ItemId.None);
        public static readonly ShopPinEntry MasterRefresh = new ShopPinEntry(ShopPinKind.MasterRefresh, ItemId.None);

        public readonly ShopPinKind Kind;
        public readonly ItemId Item;

        ShopPinEntry(ShopPinKind kind, ItemId item)
        {
            Kind = kind;
            Item = item;
        }

        public bool IsEmpty => Kind == ShopPinKind.None;

        public static ShopPinEntry FromBaseItem(ItemId item) =>
            ItemCatalog.IsBaseShopItem(item) ? new ShopPinEntry(ShopPinKind.BaseItem, item) : Empty;

        public bool Equals(ShopPinEntry other) => Kind == other.Kind && Item == other.Item;
        public override bool Equals(object obj) => obj is ShopPinEntry other && Equals(other);
        public override int GetHashCode() => ((int)Kind << 16) ^ (int)Item;
        public static bool operator ==(ShopPinEntry a, ShopPinEntry b) => a.Equals(b);
        public static bool operator !=(ShopPinEntry a, ShopPinEntry b) => !a.Equals(b);

        public string Serialize() => Kind switch
        {
            ShopPinKind.BaseItem => "Item:" + Item,
            ShopPinKind.HeroRelic => "Relic",
            ShopPinKind.MasterSeal => "MasterSeal",
            ShopPinKind.MasterRefresh => "MasterRefresh",
            _ => "",
        };

        public static bool TryParse(string token, out ShopPinEntry entry)
        {
            entry = Empty;
            if (string.IsNullOrWhiteSpace(token)) return false;
            string s = token.Trim();
            if (string.Equals(s, "Relic", StringComparison.OrdinalIgnoreCase))
            {
                entry = HeroRelic;
                return true;
            }
            if (string.Equals(s, "MasterSeal", StringComparison.OrdinalIgnoreCase))
            {
                entry = MasterSeal;
                return true;
            }
            if (string.Equals(s, "MasterRefresh", StringComparison.OrdinalIgnoreCase))
            {
                entry = MasterRefresh;
                return true;
            }
            if (s.StartsWith("Item:", StringComparison.OrdinalIgnoreCase))
            {
                string itemName = s.Substring(5).Trim();
                if (Enum.TryParse(itemName, ignoreCase: true, out ItemId parsed) && ItemCatalog.IsBaseShopItem(parsed))
                {
                    entry = FromBaseItem(parsed);
                    return true;
                }
            }
            return false;
        }

        public static string SerializeSlots(ShopPinEntry[] slots)
        {
            if (slots == null || slots.Length == 0) return "";
            var parts = new string[slots.Length];
            for (int i = 0; i < slots.Length; i++)
                parts[i] = slots[i].Serialize();
            return string.Join(",", parts);
        }

        public static void DeserializeSlots(string raw, ShopPinEntry[] dst)
        {
            if (dst == null || dst.Length == 0) return;
            for (int i = 0; i < dst.Length; i++) dst[i] = Empty;

            if (raw == null)
            {
                if (dst.Length > 0) dst[0] = FromBaseItem(ItemId.WardObserver);
                if (dst.Length > 1) dst[1] = FromBaseItem(ItemId.TeterivBeer);
                return;
            }

            if (raw.Length == 0) return;
            string[] tokens = raw.Split(',');
            int count = Math.Min(tokens.Length, dst.Length);
            for (int i = 0; i < count; i++)
            {
                if (TryParse(tokens[i], out var parsed))
                    dst[i] = parsed;
            }
        }
    }

    internal enum ShopEntryState : byte
    {
        Empty = 0,
        CanBuy = 1,
        LockedBase = 2,
        OutOfStock = 3,
        Unaffordable = 4,
        NoRoom = 5,
        ServiceIdle = 6,
        Owned = 7,
        Unavailable = 8,
    }

    internal struct ShopEntryStatus
    {
        public ShopEntryState State;
        public int Cost;
        public bool IsRemotePrice;
        public bool HasStock;
        public int Stock;
        public int MaxStock;
        public int RestockSec;
        public float Progress01;
        public string FailReason;
    }

    /// <summary>
    /// Pure state model for Dota-style Quickbuy queue (per-match, popped on purchase/acquisition)
    /// and persistent Sticky pinned shop slots (saved across matches via <see cref="GameSettings"/>).
    /// </summary>
    internal sealed class ShopQuickBuyModel
    {
        public const int VisibleQuickBuySlots = 3;
        public const int MaxQuickBuyQueue = 6;
        public const int StickySlotCount = GameSettings.ShopPinnedSlotCount;
        const float PendingSpendDuration = 0.35f;
        const float ExpectedAcquireDuration = 1.5f;

        readonly ShopPinEntry[] stickySlots = new ShopPinEntry[StickySlotCount];
        readonly List<ShopPinEntry> quickBuyQueue = new List<ShopPinEntry>(MaxQuickBuyQueue);
        readonly Action<string> persistRaw;

        readonly int[] prevOwnedPacks = new int[(int)ItemCatalog.MaxItemId + 1];
        readonly int[] expectedAcquiredPacks = new int[(int)ItemCatalog.MaxItemId + 1];
        readonly float[] expectedAcquiredUntil = new float[(int)ItemCatalog.MaxItemId + 1];
        readonly int[] curOwnedPacksScratch = new int[(int)ItemCatalog.MaxItemId + 1];

        int lastObservedHeroId = -1;
        int lastObservedGold = -1;
        int pendingSpendGold;
        float pendingSpendExpiresAt;
        int stickyVersion = 1;
        int queueVersion = 1;

        public ShopQuickBuyModel(string initialPinnedRaw, Action<string> persistRaw)
        {
            this.persistRaw = persistRaw;
            ShopPinEntry.DeserializeSlots(initialPinnedRaw, stickySlots);
        }

        public int StickyVersion => stickyVersion;
        public int QueueVersion => queueVersion;
        public int QuickBuyCount => quickBuyQueue.Count;
        public int PendingSpendGold => pendingSpendGold;

        public ShopPinEntry GetSticky(int slot) =>
            slot >= 0 && slot < stickySlots.Length ? stickySlots[slot] : ShopPinEntry.Empty;

        public ShopPinEntry GetQuickBuy(int index) =>
            index >= 0 && index < quickBuyQueue.Count ? quickBuyQueue[index] : ShopPinEntry.Empty;

        public int FindStickyIndex(ShopPinEntry entry)
        {
            if (entry.IsEmpty) return -1;
            for (int i = 0; i < stickySlots.Length; i++)
                if (stickySlots[i] == entry) return i;
            return -1;
        }

        public bool IsStickyPinned(ShopPinEntry entry) => FindStickyIndex(entry) >= 0;

        public bool SetStickySlot(int slot, ShopPinEntry entry)
        {
            if (slot < 0 || slot >= stickySlots.Length) return false;
            if (stickySlots[slot] == entry) return false;

            if (!entry.IsEmpty)
            {
                int existing = FindStickyIndex(entry);
                if (existing >= 0 && existing != slot)
                {
                    var displaced = stickySlots[slot];
                    stickySlots[slot] = entry;
                    stickySlots[existing] = displaced;
                    CommitStickyChange();
                    return true;
                }
            }

            stickySlots[slot] = entry;
            CommitStickyChange();
            return true;
        }

        public bool SwapStickySlots(int a, int b)
        {
            if (a < 0 || a >= stickySlots.Length || b < 0 || b >= stickySlots.Length || a == b) return false;
            if (stickySlots[a] == stickySlots[b]) return false;
            var tmp = stickySlots[a];
            stickySlots[a] = stickySlots[b];
            stickySlots[b] = tmp;
            CommitStickyChange();
            return true;
        }

        public bool ClearStickySlot(int slot)
        {
            if (slot < 0 || slot >= stickySlots.Length || stickySlots[slot].IsEmpty) return false;
            stickySlots[slot] = ShopPinEntry.Empty;
            CommitStickyChange();
            return true;
        }

        public bool ToggleStickyPin(ShopPinEntry entry, out bool pinnedNow, out bool slotsFull)
        {
            pinnedNow = false;
            slotsFull = false;
            if (entry.IsEmpty) return false;

            int existing = FindStickyIndex(entry);
            if (existing >= 0)
            {
                stickySlots[existing] = ShopPinEntry.Empty;
                CommitStickyChange();
                return true;
            }

            for (int i = 0; i < stickySlots.Length; i++)
            {
                if (stickySlots[i].IsEmpty)
                {
                    stickySlots[i] = entry;
                    pinnedNow = true;
                    CommitStickyChange();
                    return true;
                }
            }

            slotsFull = true;
            return false;
        }

        public void ReloadStickyFromRaw(string raw)
        {
            var next = new ShopPinEntry[StickySlotCount];
            ShopPinEntry.DeserializeSlots(raw, next);
            bool diff = false;
            for (int i = 0; i < StickySlotCount; i++)
            {
                if (stickySlots[i] != next[i])
                {
                    stickySlots[i] = next[i];
                    diff = true;
                }
            }
            if (diff) stickyVersion++;
        }

        void CommitStickyChange()
        {
            stickyVersion++;
            persistRaw?.Invoke(ShopPinEntry.SerializeSlots(stickySlots));
        }

        public bool EnqueueQuickBuy(ShopPinEntry entry, Simulation world, Unit hero, out string rejectReason)
        {
            rejectReason = null;
            if (entry.IsEmpty) return false;

            if (entry.Kind == ShopPinKind.HeroRelic)
            {
                if (hero != null)
                {
                    var relicId = ItemCatalog.RelicForHero(hero.Loadout);
                    if (relicId == ItemId.None)
                    {
                        rejectReason = "У этого героя нет реликвии";
                        return false;
                    }
                    if (hero.HasItem(relicId))
                    {
                        rejectReason = "Реликвия уже получена";
                        return false;
                    }
                }
                for (int i = 0; i < quickBuyQueue.Count; i++)
                {
                    if (quickBuyQueue[i].Kind == ShopPinKind.HeroRelic)
                    {
                        rejectReason = "Реликвия уже в очереди покупки";
                        return false;
                    }
                }
            }
            else if ((entry.Kind == ShopPinKind.MasterSeal || entry.Kind == ShopPinKind.MasterRefresh)
                && world != null && hero != null && world.GetMaster(hero) == null)
            {
                rejectReason = "Нет активного Мастера";
                return false;
            }

            if (quickBuyQueue.Count >= MaxQuickBuyQueue)
            {
                rejectReason = $"Очередь покупки заполнена (макс. {MaxQuickBuyQueue})";
                return false;
            }

            quickBuyQueue.Add(entry);
            queueVersion++;
            return true;
        }

        public bool RemoveQuickBuyAt(int index)
        {
            if (index < 0 || index >= quickBuyQueue.Count) return false;
            quickBuyQueue.RemoveAt(index);
            queueVersion++;
            return true;
        }

        public bool ClearQuickBuy()
        {
            if (quickBuyQueue.Count == 0) return false;
            quickBuyQueue.Clear();
            Array.Clear(expectedAcquiredPacks, 0, expectedAcquiredPacks.Length);
            queueVersion++;
            return true;
        }

        public void ResetForMatch()
        {
            if (quickBuyQueue.Count > 0)
            {
                quickBuyQueue.Clear();
                queueVersion++;
            }
            pendingSpendGold = 0;
            pendingSpendExpiresAt = 0f;
            lastObservedHeroId = -1;
            lastObservedGold = -1;
            Array.Clear(prevOwnedPacks, 0, prevOwnedPacks.Length);
            Array.Clear(expectedAcquiredPacks, 0, expectedAcquiredPacks.Length);
            Array.Clear(expectedAcquiredUntil, 0, expectedAcquiredUntil.Length);
        }

        public int EffectiveGold(Unit hero, float now)
        {
            if (hero == null) return 0;
            int pending = now < pendingSpendExpiresAt ? pendingSpendGold : 0;
            return Math.Max(0, hero.Gold - pending);
        }

        public void ObserveHero(Simulation world, Unit hero, float now, bool matchReset)
        {
            if (matchReset || world == null || hero == null)
            {
                ResetForMatch();
                return;
            }

            if (hero.Id != lastObservedHeroId)
            {
                lastObservedHeroId = hero.Id;
                lastObservedGold = hero.Gold;
                pendingSpendGold = 0;
                pendingSpendExpiresAt = 0f;
                Array.Clear(expectedAcquiredPacks, 0, expectedAcquiredPacks.Length);
                SnapshotOwnedBasePacks(hero, prevOwnedPacks);
                PruneOwnedOrInvalidRelic(hero);
                return;
            }

            if (hero.Gold != lastObservedGold)
            {
                lastObservedGold = hero.Gold;
                pendingSpendGold = 0;
                pendingSpendExpiresAt = 0f;
            }
            else if (pendingSpendGold > 0 && now >= pendingSpendExpiresAt)
            {
                pendingSpendGold = 0;
            }

            SnapshotOwnedBasePacks(hero, curOwnedPacksScratch);
            for (int i = 0; i < ItemCatalog.BaseShopItems.Length; i++)
            {
                int idx = (int)ItemCatalog.BaseShopItems[i];
                int prev = prevOwnedPacks[idx];
                int cur = curOwnedPacksScratch[idx];
                prevOwnedPacks[idx] = cur;

                if (expectedAcquiredPacks[idx] > 0 && now >= expectedAcquiredUntil[idx])
                    expectedAcquiredPacks[idx] = 0;

                int gained = cur - prev;
                if (gained <= 0) continue;

                int expected = expectedAcquiredPacks[idx];
                if (expected > 0)
                {
                    int absorbed = Math.Min(gained, expected);
                    expectedAcquiredPacks[idx] = expected - absorbed;
                    gained -= absorbed;
                }

                if (gained > 0 && quickBuyQueue.Count > 0)
                    RemoveQueuedBaseItem(ItemCatalog.BaseShopItems[i], gained);
            }

            PruneOwnedOrInvalidRelic(hero);
        }

        void PruneOwnedOrInvalidRelic(Unit hero)
        {
            if (quickBuyQueue.Count == 0 || hero == null) return;
            var relicId = ItemCatalog.RelicForHero(hero.Loadout);
            bool removeRelic = relicId == ItemId.None || hero.HasItem(relicId);
            if (!removeRelic) return;
            for (int i = quickBuyQueue.Count - 1; i >= 0; i--)
            {
                if (quickBuyQueue[i].Kind == ShopPinKind.HeroRelic)
                {
                    quickBuyQueue.RemoveAt(i);
                    queueVersion++;
                }
            }
        }

        void RemoveQueuedBaseItem(ItemId itemId, int maxToRemove)
        {
            int removed = 0;
            for (int i = 0; i < quickBuyQueue.Count && removed < maxToRemove;)
            {
                if (quickBuyQueue[i].Kind == ShopPinKind.BaseItem && quickBuyQueue[i].Item == itemId)
                {
                    quickBuyQueue.RemoveAt(i);
                    removed++;
                }
                else
                {
                    i++;
                }
            }
            if (removed > 0) queueVersion++;
        }

        static void SnapshotOwnedBasePacks(Unit hero, int[] dst)
        {
            Array.Clear(dst, 0, dst.Length);
            if (hero == null) return;
            for (int s = 0; s < ItemCatalog.TotalSlotCount; s++)
            {
                var slot = hero.Inventory[s];
                if (slot.IsEmpty || slot.Projected || !ItemCatalog.IsBaseShopItem(slot.Id)) continue;
                int idx = (int)slot.Id;
                if (idx <= 0 || idx >= dst.Length) continue;
                if (ItemCatalog.IsStackable(slot.Id))
                {
                    int pack = Math.Max(1, (int)ItemCatalog.InitialCharges(slot.Id));
                    dst[idx] += (slot.Charges + pack - 1) / pack;
                }
                else
                {
                    dst[idx]++;
                }
            }
        }

        public bool TryBuyQuickBuyIndex(int index, Simulation world, Unit hero, float now, out ShopPinEntry bought, out string failReason)
        {
            bought = ShopPinEntry.Empty;
            failReason = null;
            if (world == null || hero == null || index < 0 || index >= quickBuyQueue.Count) return false;

            var entry = quickBuyQueue[index];
            EvaluateEntry(world, hero, entry, EffectiveGold(hero, now), out var status);
            if (status.State != ShopEntryState.CanBuy)
            {
                failReason = status.FailReason;
                return false;
            }

            quickBuyQueue.RemoveAt(index);
            queueVersion++;
            RecordPendingPurchase(entry, status.Cost, now);
            bought = entry;
            return true;
        }

        public bool TryBuyFirstQuickBuy(Simulation world, Unit hero, float now, out ShopPinEntry bought, out string failReason)
        {
            bought = ShopPinEntry.Empty;
            failReason = null;
            if (world == null || hero == null) return false;
            if (quickBuyQueue.Count == 0)
            {
                failReason = "Очередь быстрой покупки пуста";
                return false;
            }

            int gold = EffectiveGold(hero, now);
            string firstFail = null;
            for (int i = 0; i < quickBuyQueue.Count; i++)
            {
                var entry = quickBuyQueue[i];
                EvaluateEntry(world, hero, entry, gold, out var status);
                if (status.State == ShopEntryState.CanBuy)
                {
                    quickBuyQueue.RemoveAt(i);
                    queueVersion++;
                    RecordPendingPurchase(entry, status.Cost, now);
                    bought = entry;
                    return true;
                }
                if (firstFail == null) firstFail = status.FailReason;
            }

            failReason = firstFail;
            return false;
        }

        public bool TryBuyStickySlot(int slot, Simulation world, Unit hero, float now, out ShopPinEntry bought, out string failReason)
        {
            bought = ShopPinEntry.Empty;
            failReason = null;
            if (world == null || hero == null || slot < 0 || slot >= stickySlots.Length) return false;
            var entry = stickySlots[slot];
            if (entry.IsEmpty)
            {
                failReason = $"Закреплённый слот {slot + 1} пуст";
                return false;
            }

            EvaluateEntry(world, hero, entry, EffectiveGold(hero, now), out var status);
            if (status.State != ShopEntryState.CanBuy)
            {
                failReason = status.FailReason;
                return false;
            }

            RecordPendingPurchase(entry, status.Cost, now);
            bought = entry;
            return true;
        }

        void RecordPendingPurchase(ShopPinEntry entry, int cost, float now)
        {
            if (cost > 0)
            {
                pendingSpendGold = now < pendingSpendExpiresAt ? pendingSpendGold + cost : cost;
                pendingSpendExpiresAt = now + PendingSpendDuration;
            }
            if (entry.Kind == ShopPinKind.BaseItem)
            {
                int idx = (int)entry.Item;
                if (idx > 0 && idx < expectedAcquiredPacks.Length)
                {
                    int prev = now < expectedAcquiredUntil[idx] ? expectedAcquiredPacks[idx] : 0;
                    expectedAcquiredPacks[idx] = prev + 1;
                    expectedAcquiredUntil[idx] = now + ExpectedAcquireDuration;
                }
            }
        }

        public static void EvaluateEntry(Simulation world, Unit hero, ShopPinEntry entry, int effectiveGold, out ShopEntryStatus status)
        {
            status = default;
            if (entry.IsEmpty || world == null || hero == null)
            {
                status.State = ShopEntryState.Empty;
                return;
            }

            bool inOwnBase = world.IsInOwnBase(hero);
            bool inBaseShop = world.IsInBaseShop(hero);
            bool inVoid = world.IsInVoidTrial(hero);

            switch (entry.Kind)
            {
                case ShopPinKind.BaseItem:
                {
                    var id = entry.Item;
                    int cost = world.GetBaseShopItemCost(hero, id);
                    bool remotePrice = !inBaseShop && !world.Rounds.UniversalShop && ItemCatalog.IsBuyableAnywhere(id);
                    status.Cost = cost;
                    status.IsRemotePrice = remotePrice;
                    status.Progress01 = cost > 0 ? Mathf.Clamp01(effectiveGold / (float)cost) : 1f;

                    bool inStock = true;
                    if (ItemCatalog.HasShopStock(id))
                    {
                        status.HasStock = true;
                        status.Stock = world.GetShopItemStock(hero.Team, id, out status.MaxStock, out float restockRem);
                        status.RestockSec = status.Stock < status.MaxStock ? Mathf.Max(1, Mathf.CeilToInt(restockRem)) : 0;
                        inStock = status.Stock > 0;
                    }

                    bool locationAllowed = inBaseShop || world.Rounds.UniversalShop || ItemCatalog.IsBuyableAnywhere(id);
                    bool hasRoom = world.CanReceiveItem(hero, id, projected: false, allowStash: inOwnBase);

                    if (inVoid)
                    {
                        status.State = ShopEntryState.Unavailable;
                        status.FailReason = "Недоступно в испытании";
                    }
                    else if (!locationAllowed)
                    {
                        status.State = ShopEntryState.LockedBase;
                        status.FailReason = "Покупка доступна только на базе";
                    }
                    else if (!inStock)
                    {
                        status.State = ShopEntryState.OutOfStock;
                        status.FailReason = status.RestockSec > 0
                            ? $"Нет в наличии (+1 через {status.RestockSec} с)"
                            : "Нет в наличии";
                    }
                    else if (effectiveGold < cost)
                    {
                        status.State = ShopEntryState.Unaffordable;
                        status.FailReason = $"Не хватает {Math.Max(1, cost - effectiveGold):N0} з.";
                    }
                    else if (!hasRoom)
                    {
                        status.State = ShopEntryState.NoRoom;
                        status.FailReason = inOwnBase ? "Инвентарь и тайник заполнены" : "Нет свободного слота в инвентаре";
                    }
                    else
                    {
                        status.State = ShopEntryState.CanBuy;
                    }
                    return;
                }

                case ShopPinKind.HeroRelic:
                {
                    var relicId = ItemCatalog.RelicForHero(hero.Loadout);
                    if (relicId == ItemId.None)
                    {
                        status.State = ShopEntryState.Unavailable;
                        status.FailReason = "У этого героя нет реликвии";
                        return;
                    }
                    int cost = world.GetHeroRelicCost(hero);
                    status.Cost = cost;
                    status.Progress01 = cost > 0 ? Mathf.Clamp01(effectiveGold / (float)cost) : 1f;
                    if (hero.HasItem(relicId))
                    {
                        status.State = ShopEntryState.Owned;
                        status.Progress01 = 1f;
                        status.FailReason = "Реликвия уже получена";
                        return;
                    }
                    bool hasRoom = world.CanReceiveItem(hero, relicId, projected: false, allowStash: inOwnBase);
                    if (inVoid)
                    {
                        status.State = ShopEntryState.Unavailable;
                        status.FailReason = "Недоступно в испытании";
                    }
                    else if (!inBaseShop && !world.Rounds.UniversalShop)
                    {
                        status.State = ShopEntryState.LockedBase;
                        status.FailReason = "Реликвия покупается только на базе";
                    }
                    else if (effectiveGold < cost)
                    {
                        status.State = ShopEntryState.Unaffordable;
                        status.FailReason = $"Не хватает {Math.Max(1, cost - effectiveGold):N0} з.";
                    }
                    else if (!hasRoom)
                    {
                        status.State = ShopEntryState.NoRoom;
                        status.FailReason = inOwnBase ? "Инвентарь и тайник заполнены" : "Нет свободного слота в инвентаре";
                    }
                    else
                    {
                        status.State = ShopEntryState.CanBuy;
                    }
                    return;
                }

                case ShopPinKind.MasterSeal:
                {
                    var master = world.GetMaster(hero);
                    if (master == null)
                    {
                        status.State = ShopEntryState.Unavailable;
                        status.FailReason = "Нет Мастера";
                        return;
                    }
                    int cost = world.GetMasterSealShopCost(hero);
                    status.Cost = cost;
                    status.Progress01 = cost > 0 ? Mathf.Clamp01(effectiveGold / (float)cost) : 1f;
                    if (inVoid)
                    {
                        status.State = ShopEntryState.Unavailable;
                        status.FailReason = "Недоступно в испытании";
                    }
                    else if (!inBaseShop && !world.Rounds.UniversalShop)
                    {
                        status.State = ShopEntryState.LockedBase;
                        status.FailReason = "Доступно только на базе";
                    }
                    else if (!hero.IsAlive)
                    {
                        status.State = ShopEntryState.ServiceIdle;
                        status.FailReason = "Недоступно, пока герой мёртв";
                    }
                    else if (master.MasterMana >= master.MasterMaxMana)
                    {
                        status.State = ShopEntryState.ServiceIdle;
                        status.FailReason = "Печати Мастера на максимуме";
                    }
                    else if (effectiveGold < cost)
                    {
                        status.State = ShopEntryState.Unaffordable;
                        status.FailReason = $"Не хватает {Math.Max(1, cost - effectiveGold):N0} з.";
                    }
                    else
                    {
                        status.State = ShopEntryState.CanBuy;
                    }
                    return;
                }

                case ShopPinKind.MasterRefresh:
                {
                    var master = world.GetMaster(hero);
                    if (master == null)
                    {
                        status.State = ShopEntryState.Unavailable;
                        status.FailReason = "Нет Мастера";
                        return;
                    }
                    int cost = world.GetMasterRefreshSealsCost(hero);
                    status.Cost = cost;
                    status.Progress01 = cost > 0 ? Mathf.Clamp01(effectiveGold / (float)cost) : 1f;
                    bool anyOnCd = false;
                    for (int a = 0; a < master.Abilities.Count; a++)
                    {
                        if (master.Abilities[a] is MasterAbilityBase seal && seal.IsCommonSeal && seal.CooldownRemaining > 0f)
                        {
                            anyOnCd = true;
                            break;
                        }
                    }
                    if (inVoid)
                    {
                        status.State = ShopEntryState.Unavailable;
                        status.FailReason = "Недоступно в испытании";
                    }
                    else if (!inBaseShop && !world.Rounds.UniversalShop)
                    {
                        status.State = ShopEntryState.LockedBase;
                        status.FailReason = "Доступно только на базе";
                    }
                    else if (!hero.IsAlive)
                    {
                        status.State = ShopEntryState.ServiceIdle;
                        status.FailReason = "Недоступно, пока герой мёртв";
                    }
                    else if (!anyOnCd)
                    {
                        status.State = ShopEntryState.ServiceIdle;
                        status.FailReason = "Все базовые печати уже готовы";
                    }
                    else if (effectiveGold < cost)
                    {
                        status.State = ShopEntryState.Unaffordable;
                        status.FailReason = $"Не хватает {Math.Max(1, cost - effectiveGold):N0} з.";
                    }
                    else
                    {
                        status.State = ShopEntryState.CanBuy;
                    }
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Dota-style HUD Quickbuy Queue + Persistent Sticky Pinned Items strip above the economy dock,
    /// supporting 1-click purchase, Shift+LMB quickbuy, Ctrl+LMB/pin-button/drag-and-drop pinning,
    /// Alt+LMB gold announcements, and hotkeys (<see cref="ActionBinding.QuickBuy"/> / <see cref="ActionBinding.StickyBuy"/>).
    /// </summary>
    internal sealed class ShopQuickBuyView
    {
        sealed class SlotUi
        {
            public VisualElement Root;
            public VisualElement ProgressTrack;
            public VisualElement ProgressFill;
            public Label PlusLabel;
            public Label KeyLabel;
            public Label BadgeLabel;
            public Label TimerLabel;
            public Label MoreLabel;
            public ShopPinEntry ShownEntry;
            public Texture2D ShownIcon;
            public int ShownStateSig = int.MinValue;
            public int ShownProgressPct = -1;
            public int ShownMoreCount = -1;
        }

        readonly VisualElement hudRoot;
        readonly VisualElement barRoot;
        readonly VisualElement queueCol;
        readonly VisualElement stickyCol;
        readonly VisualElement divider;
        readonly Button clearBtn;
        readonly Button hideBtn;
        readonly VisualElement dragGhost;
        readonly Label dragHint;

        readonly SlotUi[] quickBuySlots = new SlotUi[ShopQuickBuyModel.VisibleQuickBuySlots];
        readonly SlotUi[] stickySlots = new SlotUi[ShopQuickBuyModel.StickySlotCount];
        readonly ShopQuickBuyModel model;

        readonly GameNet net;
        readonly Action<ShopPinEntry, VisualElement, int> openEntryTooltip;
        readonly Action hideTooltip;
        readonly Action<string> showToast;
        readonly Action ensureShopOpen;
        readonly Action onPinStateChanged;

        Simulation currentWorld;
        Unit currentHero;
        bool currentReadOnly;
        int shownClearBtnVisible = -1;
        string lastLoadedSettingsRaw;
        string cachedQuickBuyKey = "";
        readonly string[] cachedStickyKeys = new string[ShopQuickBuyModel.StickySlotCount];
        int shownKeySlotSig = int.MinValue;

        // Shop-card & sticky-slot drag state (reuses HeroPanel's item-drag-ghost & item-drag-hint).
        VisualElement dragCapturer;
        int dragPointerId = -1;
        ShopPinEntry dragEntry;
        int dragSourceStickySlot = -1; // >= 0 when dragging from an existing Sticky slot
        bool dragActive;
        Vector2 dragStartPanel;
        int dropStickyHot = -1;
        bool dropQueueHot;
        Action dragClickFallback;

        public ShopQuickBuyView(
            VisualElement hudRoot,
            VisualElement dragGhost,
            Label dragHint,
            GameNet net,
            Action<ShopPinEntry, VisualElement, int> openEntryTooltip,
            Action hideTooltip,
            Action<string> showToast,
            Action ensureShopOpen,
            Action onPinStateChanged)
        {
            this.hudRoot = hudRoot;
            this.dragGhost = dragGhost;
            this.dragHint = dragHint;
            this.net = net;
            this.openEntryTooltip = openEntryTooltip;
            this.hideTooltip = hideTooltip;
            this.showToast = showToast;
            this.ensureShopOpen = ensureShopOpen;
            this.onPinStateChanged = onPinStateChanged;

            lastLoadedSettingsRaw = GameSettings.Current.ShopPinnedItemsRaw;
            model = new ShopQuickBuyModel(lastLoadedSettingsRaw, raw =>
            {
                lastLoadedSettingsRaw = raw;
                GameSettings.Current.ShopPinnedItemsRaw = raw;
            });

            barRoot = hudRoot?.Q("shop-quickbuy-bar");
            if (barRoot == null) return;

            ChamferFrame.Attach(barRoot, cut: 5f, border: HudTheme.FrameEdge, accent: Color.clear, shadow: 4f, sheen: 0.06f);
            barRoot.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());

            queueCol = barRoot.Q("qb-queue-col");
            stickyCol = barRoot.Q("qb-sticky-col");
            divider = barRoot.Q("qb-divider");
            clearBtn = barRoot.Q<Button>("qb-clear-btn");
            hideBtn = barRoot.Q<Button>("qb-hide-btn");

            if (clearBtn != null)
            {
                clearBtn.clicked += () =>
                {
                    if (model.ClearQuickBuy())
                    {
                        GameAudioManager.PlayUiClick();
                        hideTooltip?.Invoke();
                    }
                };
            }

            if (hideBtn != null)
            {
                hideBtn.clicked += () =>
                {
                    GameAudioManager.PlayUiClick();
                    GameSettings.Current.ShopQuickBuyCollapsed = true;
                    hideTooltip?.Invoke();
                    onPinStateChanged?.Invoke();
                };
            }

            var qbRow = barRoot.Q("qb-slots-row");
            for (int i = 0; i < quickBuySlots.Length; i++)
            {
                var slot = CreateSlotUi(isSticky: false, index: i);
                quickBuySlots[i] = slot;
                qbRow?.Add(slot.Root);
            }

            var stickyRow = barRoot.Q("qb-sticky-row");
            for (int i = 0; i < stickySlots.Length; i++)
            {
                var slot = CreateSlotUi(isSticky: true, index: i);
                stickySlots[i] = slot;
                stickyRow?.Add(slot.Root);
            }

            RefreshKeyLabels();
        }

        public bool IsDraggingShopEntry => dragActive;
        public int StickyVersion => model.StickyVersion;
        public bool IsStickyPinned(ShopPinEntry entry) => model.IsStickyPinned(entry);
        public bool ContainsElement(VisualElement el) => barRoot != null && el != null && barRoot.Contains(el);

        public static bool IsBarEnabledInSettings
        {
            get
            {
                var s = GameSettings.Current;
                return !s.ShopQuickBuyCollapsed && (s.ShowShopQuickBuy || s.ShowShopPinned);
            }
        }

        public void ToggleBarVisibility()
        {
            var s = GameSettings.Current;
            GameAudioManager.PlayUiClick();
            if (IsBarEnabledInSettings)
            {
                s.ShopQuickBuyCollapsed = true;
                CancelDrag();
                hideTooltip?.Invoke();
            }
            else
            {
                if (!s.ShowShopQuickBuy && !s.ShowShopPinned)
                {
                    s.ShowShopQuickBuy = true;
                    s.ShowShopPinned = true;
                }
                s.ShopQuickBuyCollapsed = false;
            }
            onPinStateChanged?.Invoke();
        }

        public void RefreshKeyLabels()
        {
            var settings = GameSettings.Current;
            cachedQuickBuyKey = settings.GetActionBind(ActionBinding.QuickBuy).FormatShort() ?? "";
            for (int i = 0; i < cachedStickyKeys.Length; i++)
                cachedStickyKeys[i] = settings.GetActionBind(GameSettings.GetStickyBuyAction(i)).FormatShort() ?? "";
            shownKeySlotSig = int.MinValue;
            for (int i = 0; i < stickySlots.Length; i++)
            {
                if (stickySlots[i] != null && stickySlots[i].ShownEntry.IsEmpty)
                    stickySlots[i].ShownStateSig = int.MinValue;
            }
        }

        public void EnqueueFromShop(ShopPinEntry entry)
        {
            if (currentReadOnly) return;
            if (model.EnqueueQuickBuy(entry, currentWorld, currentHero, out string reject))
            {
                var s = GameSettings.Current;
                if (!s.ShowShopQuickBuy) s.ShowShopQuickBuy = true;
                if (s.ShopQuickBuyCollapsed) s.ShopQuickBuyCollapsed = false;
                GameAudioManager.PlayUiClick();
                onPinStateChanged?.Invoke();
            }
            else if (!string.IsNullOrEmpty(reject))
            {
                showToast?.Invoke(reject);
            }
        }

        public void TogglePinFromShop(ShopPinEntry entry)
        {
            if (currentReadOnly) return;
            if (model.ToggleStickyPin(entry, out bool pinnedNow, out bool slotsFull))
            {
                if (pinnedNow)
                {
                    var s = GameSettings.Current;
                    if (!s.ShowShopPinned) s.ShowShopPinned = true;
                    if (s.ShopQuickBuyCollapsed) s.ShopQuickBuyCollapsed = false;
                }
                GameAudioManager.PlayUiClick();
                onPinStateChanged?.Invoke();
            }
            else if (slotsFull)
            {
                showToast?.Invoke("Все 3 слота закреплены · перетащите на нужный слот или снимите ПКМ");
            }
        }

        public void TryQuickBuyHotkey()
        {
            if (currentReadOnly || currentWorld == null || currentHero == null) return;
            if (model.TryBuyFirstQuickBuy(currentWorld, currentHero, Time.unscaledTime, out var entry, out string fail))
            {
                GameAudioManager.PlayUiClick();
                SendBuyRequest(entry);
            }
            else if (!string.IsNullOrEmpty(fail))
            {
                showToast?.Invoke(fail);
            }
        }

        public void TryStickyBuyHotkey(int slot)
        {
            if (currentReadOnly || currentWorld == null || currentHero == null) return;
            if (model.TryBuyStickySlot(slot, currentWorld, currentHero, Time.unscaledTime, out var entry, out string fail))
            {
                GameAudioManager.PlayUiClick();
                SendBuyRequest(entry);
            }
            else if (!string.IsNullOrEmpty(fail))
            {
                showToast?.Invoke(fail);
            }
        }

        public void ResetForMatch()
        {
            CancelDrag();
            model.ResetForMatch();
        }

        /// <summary>
        /// Attaches shop-card drag-to-pin / drag-to-quickbuy (with click-to-buy fallback when not dragged)
        /// onto any Base Shop card, Master Service card, or Hero Relic offer.
        /// </summary>
        public void AttachShopSourceDrag(VisualElement card, ShopPinEntry entry, Action onShortLeftClick)
        {
            if (card == null) return;

            card.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || e.altKey || e.shiftKey || e.ctrlKey || currentReadOnly) return;
                BeginPotentialDrag(card, e.pointerId, e.position, entry, sourceStickySlot: -1, onShortLeftClick);
            });

            card.RegisterCallback<PointerMoveEvent>(e => OnDragPointerMove(card, e));
            card.RegisterCallback<PointerUpEvent>(e => OnDragPointerUp(card, e));
            card.RegisterCallback<PointerCaptureOutEvent>(_ =>
            {
                if (dragCapturer == card) ClearDragState();
            });
        }

        public void CancelDrag()
        {
            if (dragCapturer != null && dragPointerId >= 0 && dragCapturer.HasPointerCapture(dragPointerId))
                dragCapturer.ReleasePointer(dragPointerId);
            ClearDragState();
        }

        public void Update(Simulation world, Unit hero, bool readOnly, bool shopOpen, bool matchReset)
        {
            currentWorld = world;
            currentHero = hero;
            currentReadOnly = readOnly;

            if (barRoot == null) return;

            var settings = GameSettings.Current;
            string curRaw = settings.ShopPinnedItemsRaw;
            if (!string.Equals(curRaw, lastLoadedSettingsRaw, StringComparison.Ordinal))
            {
                lastLoadedSettingsRaw = curRaw;
                model.ReloadStickyFromRaw(curRaw);
                onPinStateChanged?.Invoke();
            }

            if (matchReset || world == null || hero == null)
            {
                CancelDrag();
                model.ObserveHero(null, null, Time.unscaledTime, matchReset: true);
                HudChrome.SetDisplay(barRoot, DisplayStyle.None);
                HudChrome.SetClass(hudRoot, "quickbuy-bar-shown", false);
                return;
            }

            if (readOnly)
            {
                CancelDrag();
                HudChrome.SetDisplay(barRoot, DisplayStyle.None);
                HudChrome.SetClass(hudRoot, "quickbuy-bar-shown", false);
                return;
            }

            float now = Time.unscaledTime;
            model.ObserveHero(world, hero, now, matchReset: false);

            bool expandedEdit = shopOpen || dragActive;
            bool allowQuickBuy = !settings.ShopQuickBuyCollapsed && settings.ShowShopQuickBuy;
            bool allowPinned = !settings.ShopQuickBuyCollapsed && settings.ShowShopPinned;

            bool hasAnySticky = false;
            int stickyFilledMask = 0;
            for (int i = 0; i < stickySlots.Length; i++)
            {
                if (!model.GetSticky(i).IsEmpty)
                {
                    hasAnySticky = true;
                    stickyFilledMask |= 1 << i;
                }
            }

            bool showQueueGroup = allowQuickBuy && (model.QuickBuyCount > 0 || expandedEdit);
            bool showStickyGroup = allowPinned && (hasAnySticky || expandedEdit);
            bool showBar = showQueueGroup || showStickyGroup;

            HudChrome.SetDisplay(barRoot, showBar ? DisplayStyle.Flex : DisplayStyle.None);
            HudChrome.SetClass(hudRoot, "quickbuy-bar-shown", showBar);
            if (!showBar) return;

            HudChrome.SetDisplay(queueCol, showQueueGroup ? DisplayStyle.Flex : DisplayStyle.None);
            HudChrome.SetDisplay(stickyCol, showStickyGroup ? DisplayStyle.Flex : DisplayStyle.None);
            HudChrome.SetDisplay(divider, showQueueGroup && showStickyGroup ? DisplayStyle.Flex : DisplayStyle.None);

            int showClear = showQueueGroup && model.QuickBuyCount > 0 ? 1 : 0;
            if (showClear != shownClearBtnVisible)
            {
                shownClearBtnVisible = showClear;
                HudChrome.SetDisplay(clearBtn, showClear != 0 ? DisplayStyle.Flex : DisplayStyle.None);
            }

            int effGold = model.EffectiveGold(hero, now);
            int overflow = Math.Max(0, model.QuickBuyCount - quickBuySlots.Length);
            int lastVisibleQb = -1;
            if (showQueueGroup)
            {
                for (int i = 0; i < quickBuySlots.Length; i++)
                {
                    var entry = model.GetQuickBuy(i);
                    bool slotVisible = expandedEdit || !entry.IsEmpty;
                    HudChrome.SetDisplay(quickBuySlots[i].Root, slotVisible ? DisplayStyle.Flex : DisplayStyle.None);
                    if (slotVisible)
                    {
                        lastVisibleQb = i;
                        int moreBadge = i == quickBuySlots.Length - 1 ? overflow : 0;
                        SyncSlotVisual(quickBuySlots[i], entry, stickySlotIndex: -1, world, hero, effGold, moreBadge);
                    }
                }
                for (int i = 0; i < quickBuySlots.Length; i++)
                    HudChrome.SetClass(quickBuySlots[i].Root, "last-visible", i == lastVisibleQb);
            }

            int lastVisibleSticky = -1;
            if (showStickyGroup)
            {
                for (int i = 0; i < stickySlots.Length; i++)
                {
                    var entry = model.GetSticky(i);
                    bool slotVisible = expandedEdit || !entry.IsEmpty;
                    HudChrome.SetDisplay(stickySlots[i].Root, slotVisible ? DisplayStyle.Flex : DisplayStyle.None);
                    if (slotVisible)
                    {
                        lastVisibleSticky = i;
                        SyncSlotVisual(stickySlots[i], entry, stickySlotIndex: i, world, hero, effGold, moreBadge: 0);
                    }
                }
                for (int i = 0; i < stickySlots.Length; i++)
                    HudChrome.SetClass(stickySlots[i].Root, "last-visible", i == lastVisibleSticky);
            }

            int keySig = ((model.QuickBuyCount > 0 ? 1 : 0) << 4) ^ stickyFilledMask;
            if (keySig != shownKeySlotSig)
            {
                shownKeySlotSig = keySig;
                bool hasQbKey = !string.IsNullOrEmpty(cachedQuickBuyKey);
                for (int i = 0; i < quickBuySlots.Length; i++)
                {
                    bool showK = i == 0 && model.QuickBuyCount > 0 && hasQbKey;
                    var kl = quickBuySlots[i].KeyLabel;
                    if (kl != null)
                    {
                        kl.text = showK ? cachedQuickBuyKey : "";
                        HudChrome.SetDisplay(kl, showK ? DisplayStyle.Flex : DisplayStyle.None);
                    }
                }
                for (int i = 0; i < stickySlots.Length; i++)
                {
                    string key = cachedStickyKeys[i];
                    bool showK = ((stickyFilledMask >> i) & 1) != 0 && !string.IsNullOrEmpty(key);
                    var kl = stickySlots[i].KeyLabel;
                    if (kl != null)
                    {
                        kl.text = showK ? key : "";
                        HudChrome.SetDisplay(kl, showK ? DisplayStyle.Flex : DisplayStyle.None);
                    }
                }
            }
        }

        SlotUi CreateSlotUi(bool isSticky, int index)
        {
            var root = new VisualElement();
            root.AddToClassList("qb-slot");
            if (isSticky) root.AddToClassList("sticky-slot");
            else root.AddToClassList("quickbuy-slot");

            var plus = new Label(isSticky ? "+" : "") { pickingMode = PickingMode.Ignore };
            plus.AddToClassList("qb-slot-plus");
            root.Add(plus);

            HudChrome.AttachSocketOverlay(root);

            var progressTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            progressTrack.AddToClassList("qb-slot-progress-track");
            var progressFill = new VisualElement { pickingMode = PickingMode.Ignore };
            progressFill.AddToClassList("qb-slot-progress-fill");
            progressTrack.Add(progressFill);
            root.Add(progressTrack);

            var timer = new Label { pickingMode = PickingMode.Ignore };
            timer.AddToClassList("qb-slot-timer");
            root.Add(timer);

            var keyLbl = new Label { pickingMode = PickingMode.Ignore };
            keyLbl.AddToClassList("qb-slot-key");
            root.Add(keyLbl);

            var badge = new Label { pickingMode = PickingMode.Ignore };
            badge.AddToClassList("qb-slot-badge");
            root.Add(badge);

            var more = new Label { pickingMode = PickingMode.Ignore };
            more.AddToClassList("qb-slot-more");
            root.Add(more);

            var ui = new SlotUi
            {
                Root = root,
                ProgressTrack = progressTrack,
                ProgressFill = progressFill,
                PlusLabel = plus,
                KeyLabel = keyLbl,
                BadgeLabel = badge,
                TimerLabel = timer,
                MoreLabel = more,
            };

            root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (currentReadOnly) return;
                var entry = isSticky ? model.GetSticky(index) : model.GetQuickBuy(index);

                if (HudChatAnnouncer.IsAltClick(e))
                {
                    if (!entry.IsEmpty)
                    {
                        e.StopPropagation();
                        AnnounceEntry(entry);
                    }
                    return;
                }

                if (e.button == 1)
                {
                    e.StopPropagation();
                    if (entry.IsEmpty) return;
                    if (isSticky)
                    {
                        if (model.ClearStickySlot(index))
                        {
                            GameAudioManager.PlayUiClick();
                            hideTooltip?.Invoke();
                            onPinStateChanged?.Invoke();
                        }
                    }
                    else
                    {
                        if (model.RemoveQuickBuyAt(index))
                        {
                            GameAudioManager.PlayUiClick();
                            hideTooltip?.Invoke();
                        }
                    }
                    return;
                }

                if (e.button != 0) return;
                e.StopPropagation();

                if (entry.IsEmpty)
                {
                    if (isSticky)
                    {
                        GameAudioManager.PlayUiClick();
                        ensureShopOpen?.Invoke();
                    }
                    return;
                }

                if (isSticky)
                {
                    BeginPotentialDrag(root, e.pointerId, e.position, entry, sourceStickySlot: index, () => ClickBuySticky(index));
                }
                else
                {
                    ClickBuyQuickBuy(index);
                }
            });

            if (isSticky)
            {
                root.RegisterCallback<PointerMoveEvent>(e => OnDragPointerMove(root, e));
                root.RegisterCallback<PointerUpEvent>(e => OnDragPointerUp(root, e));
                root.RegisterCallback<PointerCaptureOutEvent>(_ =>
                {
                    if (dragCapturer == root) ClearDragState();
                });
            }

            root.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (dragActive) return;
                var entry = isSticky ? model.GetSticky(index) : model.GetQuickBuy(index);
                if (!entry.IsEmpty)
                    openEntryTooltip?.Invoke(entry, root, isSticky ? index : -1);
            });
            root.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (!dragActive) hideTooltip?.Invoke();
            });

            return ui;
        }

        void ClickBuyQuickBuy(int index)
        {
            if (currentWorld == null || currentHero == null) return;
            if (model.TryBuyQuickBuyIndex(index, currentWorld, currentHero, Time.unscaledTime, out var entry, out string fail))
            {
                GameAudioManager.PlayUiClick();
                SendBuyRequest(entry);
                hideTooltip?.Invoke();
            }
            else if (!string.IsNullOrEmpty(fail))
            {
                showToast?.Invoke(fail);
            }
        }

        void ClickBuySticky(int slot)
        {
            if (currentWorld == null || currentHero == null) return;
            if (model.TryBuyStickySlot(slot, currentWorld, currentHero, Time.unscaledTime, out var entry, out string fail))
            {
                GameAudioManager.PlayUiClick();
                SendBuyRequest(entry);
            }
            else if (!string.IsNullOrEmpty(fail))
            {
                showToast?.Invoke(fail);
            }
        }

        void SendBuyRequest(ShopPinEntry entry)
        {
            if (net == null) return;
            switch (entry.Kind)
            {
                case ShopPinKind.BaseItem:
                    net.RequestBuyShopItem(entry.Item);
                    break;
                case ShopPinKind.HeroRelic:
                    net.RequestBuyRelic();
                    break;
                case ShopPinKind.MasterSeal:
                    net.RequestBuyMasterSeal();
                    break;
                case ShopPinKind.MasterRefresh:
                    net.RequestRefreshMasterSeals();
                    break;
            }
        }

        void AnnounceEntry(ShopPinEntry entry)
        {
            if (net == null || currentWorld == null || currentHero == null) return;
            switch (entry.Kind)
            {
                case ShopPinKind.BaseItem:
                    HudChatAnnouncer.AnnounceShopItem(net, currentWorld, currentHero, entry.Item);
                    break;
                case ShopPinKind.HeroRelic:
                    HudChatAnnouncer.AnnounceRelicOffer(net, currentWorld, currentHero);
                    break;
                case ShopPinKind.MasterSeal:
                    HudChatAnnouncer.AnnounceMasterService(net, currentWorld, currentHero, isRefresh: false);
                    break;
                case ShopPinKind.MasterRefresh:
                    HudChatAnnouncer.AnnounceMasterService(net, currentWorld, currentHero, isRefresh: true);
                    break;
            }
        }

        void SyncSlotVisual(SlotUi slot, ShopPinEntry entry, int stickySlotIndex, Simulation world, Unit hero, int effGold, int moreBadge)
        {
            bool isSticky = stickySlotIndex >= 0;
            var iconTex = ResolveEntryIcon(entry, hero);
            if (entry != slot.ShownEntry || iconTex != slot.ShownIcon)
            {
                slot.ShownEntry = entry;
                slot.ShownIcon = iconTex;
                slot.Root.style.backgroundImage = iconTex != null
                    ? new StyleBackground(iconTex)
                    : new StyleBackground(StyleKeyword.None);
            }

            if (moreBadge != slot.ShownMoreCount)
            {
                slot.ShownMoreCount = moreBadge;
                HudChrome.SetDisplay(slot.MoreLabel, moreBadge > 0 ? DisplayStyle.Flex : DisplayStyle.None);
                if (moreBadge > 0) slot.MoreLabel.text = $"+{moreBadge}";
            }

            if (entry.IsEmpty)
            {
                if (slot.ShownStateSig != 0)
                {
                    slot.ShownStateSig = 0;
                    slot.ShownProgressPct = -1;
                    HudChrome.SetClass(slot.Root, "filled", false);
                    HudChrome.SetClass(slot.Root, "empty-sticky", isSticky);
                    HudChrome.SetClass(slot.Root, "can-buy", false);
                    HudChrome.SetClass(slot.Root, "remote-price", false);
                    HudChrome.SetClass(slot.Root, "unaffordable", false);
                    HudChrome.SetClass(slot.Root, "locked-base", false);
                    HudChrome.SetClass(slot.Root, "out-of-stock", false);
                    HudChrome.SetClass(slot.Root, "no-room", false);
                    HudChrome.SetClass(slot.Root, "service-idle", false);
                    HudChrome.SetClass(slot.Root, "owned", false);
                    HudChrome.SetDisplay(slot.PlusLabel, isSticky ? DisplayStyle.Flex : DisplayStyle.None);
                    HudChrome.SetDisplay(slot.ProgressTrack, DisplayStyle.None);
                    HudChrome.SetDisplay(slot.BadgeLabel, DisplayStyle.None);
                    HudChrome.SetDisplay(slot.TimerLabel, DisplayStyle.None);
                    if (isSticky)
                    {
                        string stickyKey = stickySlotIndex < cachedStickyKeys.Length ? cachedStickyKeys[stickySlotIndex] : "";
                        string header = !string.IsNullOrEmpty(stickyKey)
                            ? $"Закреплённый слот {stickySlotIndex + 1} ({stickyKey})"
                            : $"Закреплённый слот {stickySlotIndex + 1}";
                        slot.Root.tooltip = $"{header} · Перетащите предмет из лавки, нажмите Ctrl+ЛКМ или значок булавки";
                    }
                    else
                    {
                        slot.Root.tooltip = "Быстрая покупка · Shift+ЛКМ или перетащите предмет из лавки";
                    }
                }
                return;
            }

            ShopQuickBuyModel.EvaluateEntry(world, hero, entry, effGold, out var st);
            bool showProgress = st.Cost > 0 && st.State != ShopEntryState.Owned && st.State != ShopEntryState.Unavailable
                && st.State != ShopEntryState.CanBuy && st.State != ShopEntryState.ServiceIdle;
            int progPct = showProgress ? Mathf.Clamp(Mathf.RoundToInt(st.Progress01 * 100f), 0, 100) : -1;

            int sig = ((int)st.State << 20)
                ^ ((st.IsRemotePrice ? 1 : 0) << 19)
                ^ ((st.HasStock ? 1 : 0) << 18)
                ^ ((st.Stock & 0x3F) << 10)
                ^ (st.RestockSec & 0x3FF);
            if (sig == 0) sig = 1;

            if (sig != slot.ShownStateSig)
            {
                slot.ShownStateSig = sig;
                slot.Root.tooltip = "";
                HudChrome.SetClass(slot.Root, "filled", true);
                HudChrome.SetClass(slot.Root, "empty-sticky", false);
                HudChrome.SetClass(slot.Root, "can-buy", st.State == ShopEntryState.CanBuy);
                HudChrome.SetClass(slot.Root, "remote-price", st.IsRemotePrice);
                HudChrome.SetClass(slot.Root, "unaffordable", st.State == ShopEntryState.Unaffordable);
                HudChrome.SetClass(slot.Root, "locked-base", st.State == ShopEntryState.LockedBase);
                HudChrome.SetClass(slot.Root, "out-of-stock", st.State == ShopEntryState.OutOfStock);
                HudChrome.SetClass(slot.Root, "no-room", st.State == ShopEntryState.NoRoom);
                HudChrome.SetClass(slot.Root, "service-idle", st.State == ShopEntryState.ServiceIdle || st.State == ShopEntryState.Unavailable);
                HudChrome.SetClass(slot.Root, "owned", st.State == ShopEntryState.Owned);
                HudChrome.SetDisplay(slot.PlusLabel, DisplayStyle.None);

                bool showOwnedCheck = st.State == ShopEntryState.Owned;
                if (showOwnedCheck)
                {
                    slot.BadgeLabel.text = "✓";
                    HudChrome.SetClass(slot.BadgeLabel, "empty", false);
                    HudChrome.SetClass(slot.BadgeLabel, "owned", true);
                    HudChrome.SetDisplay(slot.BadgeLabel, DisplayStyle.Flex);
                }
                else if (st.HasStock)
                {
                    slot.BadgeLabel.text = st.Stock.ToString();
                    HudChrome.SetClass(slot.BadgeLabel, "empty", st.Stock <= 0);
                    HudChrome.SetClass(slot.BadgeLabel, "owned", false);
                    HudChrome.SetDisplay(slot.BadgeLabel, DisplayStyle.Flex);
                }
                else
                {
                    HudChrome.SetDisplay(slot.BadgeLabel, DisplayStyle.None);
                }

                bool showTimer = st.State == ShopEntryState.OutOfStock && st.RestockSec > 0;
                HudChrome.SetDisplay(slot.TimerLabel, showTimer ? DisplayStyle.Flex : DisplayStyle.None);
                if (showTimer) slot.TimerLabel.text = $"{st.RestockSec}с";
            }

            if (progPct != slot.ShownProgressPct)
            {
                slot.ShownProgressPct = progPct;
                if (progPct >= 0)
                {
                    HudChrome.SetDisplay(slot.ProgressTrack, DisplayStyle.Flex);
                    slot.ProgressFill.style.width = Length.Percent(progPct);
                }
                else
                {
                    HudChrome.SetDisplay(slot.ProgressTrack, DisplayStyle.None);
                }
            }
        }

        static Texture2D ResolveEntryIcon(ShopPinEntry entry, Unit hero) => entry.Kind switch
        {
            ShopPinKind.BaseItem => ItemVisual.IconOf(entry.Item),
            ShopPinKind.HeroRelic => hero != null && ItemCatalog.RelicForHero(hero.Loadout) is var relic && relic != ItemId.None
                ? (ItemVisual.IconOf(relic) ?? ItemVisual.RelicTokenIcon)
                : ItemVisual.RelicTokenIcon,
            ShopPinKind.MasterSeal => HudAssets.LoadTexture("Hud/cmd_seal_4"),
            ShopPinKind.MasterRefresh => HudAssets.LoadTexture("Hud/master_resonator"),
            _ => null,
        };

        // --- Drag-and-Drop (Shop Card -> Sticky/Quickbuy, Sticky <-> Sticky, Sticky -> Off-bar unpin) ---

        void BeginPotentialDrag(VisualElement capturer, int pointerId, Vector2 panelPos, ShopPinEntry entry, int sourceStickySlot, Action clickFallback)
        {
            ClearDragState();
            dragCapturer = capturer;
            dragPointerId = pointerId;
            dragEntry = entry;
            dragSourceStickySlot = sourceStickySlot;
            dragActive = false;
            dragStartPanel = panelPos;
            dragClickFallback = clickFallback;
            capturer.CapturePointer(pointerId);
        }

        void OnDragPointerMove(VisualElement capturer, PointerMoveEvent e)
        {
            if (dragCapturer != capturer || dragEntry.IsEmpty) return;
            if ((e.pressedButtons & 1) == 0)
            {
                CancelDrag();
                return;
            }

            Vector2 cur = e.position;
            if (!dragActive && (cur - dragStartPanel).sqrMagnitude >= 36f)
            {
                dragActive = true;
                hideTooltip?.Invoke();
                if (dragGhost != null)
                {
                    var tex = ResolveEntryIcon(dragEntry, currentHero);
                    dragGhost.style.backgroundImage = tex != null
                        ? new StyleBackground(tex)
                        : new StyleBackground(StyleKeyword.None);
                    HudChrome.SetDisplay(dragGhost, DisplayStyle.Flex);
                }
                SetDropCandidateHighlights(active: true);
            }

            if (dragActive)
            {
                UpdateDragVisuals(cur);
                e.StopPropagation();
            }
        }

        void OnDragPointerUp(VisualElement capturer, PointerUpEvent e)
        {
            if (dragCapturer != capturer) return;
            if (e.button != 0)
            {
                CancelDrag();
                return;
            }

            e.StopPropagation();
            bool wasDragging = dragActive;
            var entry = dragEntry;
            int srcSticky = dragSourceStickySlot;
            var fallback = dragClickFallback;
            Vector2 pos = e.position;
            CancelDrag();

            if (!wasDragging)
            {
                fallback?.Invoke();
                return;
            }

            int stickyTarget = FindStickySlotAt(pos);
            bool overQueue = queueCol != null && queueCol.worldBound.Contains(pos);
            if (stickyTarget >= 0)
            {
                bool changed = srcSticky >= 0
                    ? model.SwapStickySlots(srcSticky, stickyTarget)
                    : model.SetStickySlot(stickyTarget, entry);
                if (changed)
                {
                    GameAudioManager.PlayUiClick();
                    onPinStateChanged?.Invoke();
                }
            }
            else if (overQueue)
            {
                EnqueueFromShop(entry);
            }
            else if (srcSticky >= 0 && barRoot != null && !barRoot.worldBound.Contains(pos))
            {
                if (model.ClearStickySlot(srcSticky))
                {
                    GameAudioManager.PlayUiClick();
                    onPinStateChanged?.Invoke();
                }
            }
        }

        void UpdateDragVisuals(Vector2 panelPos)
        {
            if (dragGhost != null && hudRoot != null)
            {
                var rb = hudRoot.worldBound;
                dragGhost.style.left = panelPos.x - rb.xMin - 24f;
                dragGhost.style.top = panelPos.y - rb.yMin - 17f;
            }

            int nextSticky = FindStickySlotAt(panelPos);
            bool nextQueue = nextSticky < 0 && queueCol != null && queueCol.worldBound.Contains(panelPos);

            if (nextSticky != dropStickyHot)
            {
                if (dropStickyHot >= 0 && dropStickyHot < stickySlots.Length)
                    HudChrome.SetClass(stickySlots[dropStickyHot]?.Root, "drop-hot", false);
                dropStickyHot = nextSticky;
                if (dropStickyHot >= 0 && dropStickyHot < stickySlots.Length)
                    HudChrome.SetClass(stickySlots[dropStickyHot]?.Root, "drop-hot", true);
            }

            if (nextQueue != dropQueueHot)
            {
                dropQueueHot = nextQueue;
                for (int i = 0; i < quickBuySlots.Length; i++)
                    HudChrome.SetClass(quickBuySlots[i]?.Root, "drop-hot", nextQueue);
            }

            if (dragHint != null)
            {
                if (nextSticky >= 0)
                {
                    dragHint.text = dragSourceStickySlot >= 0
                        ? $"Поменять со слотом {nextSticky + 1}"
                        : $"Закрепить (слот {nextSticky + 1})";
                    HudChrome.SetClass(dragHint, "valid", true);
                    HudChrome.SetClass(dragHint, "invalid", false);
                    HudChrome.SetDisplay(dragHint, DisplayStyle.Flex);
                }
                else if (nextQueue)
                {
                    dragHint.text = "В быструю покупку";
                    HudChrome.SetClass(dragHint, "valid", true);
                    HudChrome.SetClass(dragHint, "invalid", false);
                    HudChrome.SetDisplay(dragHint, DisplayStyle.Flex);
                }
                else if (dragSourceStickySlot >= 0 && barRoot != null && !barRoot.worldBound.Contains(panelPos))
                {
                    dragHint.text = "Отпустить, чтобы открепить";
                    HudChrome.SetClass(dragHint, "valid", false);
                    HudChrome.SetClass(dragHint, "invalid", true);
                    HudChrome.SetDisplay(dragHint, DisplayStyle.Flex);
                }
                else
                {
                    dragHint.text = "На слот закрепа / покупки";
                    HudChrome.SetClass(dragHint, "valid", false);
                    HudChrome.SetClass(dragHint, "invalid", false);
                    HudChrome.SetDisplay(dragHint, DisplayStyle.Flex);
                }
            }
        }

        void SetDropCandidateHighlights(bool active)
        {
            for (int i = 0; i < stickySlots.Length; i++)
                HudChrome.SetClass(stickySlots[i]?.Root, "drop-pin-candidate", active);
            for (int i = 0; i < quickBuySlots.Length; i++)
                HudChrome.SetClass(quickBuySlots[i]?.Root, "drop-qb-candidate", active);
        }

        int FindStickySlotAt(Vector2 panelPos)
        {
            for (int i = 0; i < stickySlots.Length; i++)
            {
                var r = stickySlots[i]?.Root;
                if (r != null && r.worldBound.Contains(panelPos)) return i;
            }
            return -1;
        }

        void ClearDragState()
        {
            bool wasActive = dragActive;
            dragCapturer = null;
            dragPointerId = -1;
            dragEntry = ShopPinEntry.Empty;
            dragSourceStickySlot = -1;
            dragActive = false;
            dragClickFallback = null;

            if (dropStickyHot >= 0 && dropStickyHot < stickySlots.Length)
                HudChrome.SetClass(stickySlots[dropStickyHot]?.Root, "drop-hot", false);
            dropStickyHot = -1;

            if (dropQueueHot)
            {
                dropQueueHot = false;
                for (int i = 0; i < quickBuySlots.Length; i++)
                    HudChrome.SetClass(quickBuySlots[i]?.Root, "drop-hot", false);
            }

            SetDropCandidateHighlights(active: false);

            if (wasActive)
            {
                HudChrome.SetDisplay(dragGhost, DisplayStyle.None);
                HudChrome.SetDisplay(dragHint, DisplayStyle.None);
            }
        }
    }
}

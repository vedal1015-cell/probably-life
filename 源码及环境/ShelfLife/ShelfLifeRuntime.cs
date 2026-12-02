using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using ProbablyStolen.ShelfLife.Core;

namespace ProbablyStolen.ShelfLife
{
    public static class ShelfLifeRuntime
    {
        private const string Prefix = "probably_life_";
        internal const string InitializedTag = Prefix + "initialized";
        private const string TotalTag = Prefix + "total_days";
        private const string RemainingTag = Prefix + "remaining_units";
        private const string LastDayTag = Prefix + "last_day";
        private const string CaloriesTag = Prefix + "base_calories";
        private const string StorageTag = Prefix + "storage";
        private static readonly HashSet<GameItem> Preparing = new HashSet<GameItem>();
        private static readonly HashSet<GameItem> UpdatingCalories = new HashSet<GameItem>();
        private static readonly ConditionalWeakTable<GameItem, WrappedAction> TargetActions =
            new ConditionalWeakTable<GameItem, WrappedAction>();
        public static ModLog Log;

        private static bool CanUseSave => PlayerStore.HasInstance && StoreStation.Instance != null;
        private static int Today => Math.Max(0, StoreStation.Instance.dayCounter);

        public static void PrepareAll()
        {
            if (!CanUseSave) return;
            foreach (GameItem item in PlayerStore.Instance.FindAllItem(false)) Prepare(item);
        }

        public static void Prepare(GameItem item, bool deferCalories = false)
        {
            if (item == null || !CanUseSave || !Preparing.Add(item)) return;
            try
            {
                if (!FoodProfiles.TryGetTotalDays(item, out int? totalDays))
                {
                    if (item.IsTag(InitializedTag)) RemoveFromItem(item);
                    return;
                }

                if (!item.IsTag(InitializedTag))
                {
                    item.ModifyTag(TotalTag, tag => tag.Enable().SetInt(totalDays ?? 0));
                    item.ModifyTag(RemainingTag, tag => tag.Enable().SetLong(totalDays.GetValueOrDefault() * 100L));
                    item.ModifyTag(LastDayTag, tag => tag.Enable().SetInt(Today));
                    item.ModifyTag(StorageTag, tag => tag.Enable().SetInt((int)StorageMode.Ambient));
                    item.ModifyTag(InitializedTag, tag => tag.Enable().SetInt(1));
                }

                // Factories apply size and genetic variants after DirectoryMaster.Item returns.
                if (!deferCalories && !item.IsTag(CaloriesTag) && item.IsTag(FoodItemHelper.CALORIE_VALUE_TAG))
                {
                    int calories = item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt();
                    item.ModifyTag(CaloriesTag, tag => tag.Enable().SetInt(calories));
                }

                // The original crate freshness condition must not stack another freshness price.
                item.itemFeatures.RemoveAll(feature => feature.category == "CATEGORY_FRESHNESS");
                Apply(item);
                WrapPourAction(item);
            }
            finally { Preparing.Remove(item); }
        }

        private static int? GetTotalDays(GameItem item)
        {
            int value = item.GetTagReadonly(TotalTag).GetInt();
            return value > 0 ? value : (int?)null;
        }

        private static Freshness GetActualFreshness(GameItem item)
        {
            return ShelfLifeRules.GetFreshness(GetTotalDays(item), item.GetTagReadonly(RemainingTag).valueLong);
        }

        private static void Apply(GameItem item)
        {
            Freshness freshness = GetActualFreshness(item);
            GameFeatures.SetFreshness(item, freshness);
            if (item.IsTag(CaloriesTag))
            {
                int baseline = item.GetTagReadonly(CaloriesTag).GetInt();
                int calories = (int)(baseline * ShelfLifeRules.CalorieMultiplier(freshness));
                if (item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt() != calories)
                    SetEffectiveCalories(item, calories);
            }
        }

        private static void SetEffectiveCalories(GameItem item, int calories)
        {
            UpdatingCalories.Add(item);
            try { FoodItemHelper.SetCalories(item, calories); }
            finally { UpdatingCalories.Remove(item); }
        }

        internal static void OnNativeCaloriesSet(GameItem item, int calories)
        {
            if (item == null || UpdatingCalories.Contains(item) || !item.IsTag(CaloriesTag)) return;
            item.ModifyTag(CaloriesTag, tag => tag.Enable().SetInt(calories));
            Apply(item);
        }

        // Called immediately before native refrigeration markers are cleared after the night cycle.
        public static void ProcessNight()
        {
            if (!CanUseSave) return;
            int targetDay = checked(Today + 1);
            foreach (GameItem item in PlayerStore.Instance.FindAllItem(true))
            {
                Prepare(item);
                if (!item.IsTag(InitializedTag)) continue;
                int lastDay = item.GetTagReadonly(LastDayTag).GetInt();
                if (lastDay >= targetDay) continue;
                StorageMode storage = StorageAdapter.GetOvernightMode(item);
                var state = new ShelfLifeState(GetTotalDays(item),
                    item.GetTagReadonly(RemainingTag).valueLong, Math.Max(0, lastDay));
                // Current cold markers describe only this night. Unknown skipped nights use ambient.
                state.AdvanceToDay(targetDay, day => day == targetDay ? storage : StorageMode.Ambient);
                item.ModifyTag(RemainingTag, tag => tag.Enable().SetLong(state.RemainingUnits));
                item.ModifyTag(LastDayTag, tag => tag.Enable().SetInt(state.LastProcessedDay));
                item.ModifyTag(StorageTag, tag => tag.Enable().SetInt((int)state.StorageLabel));
                Apply(item);
            }
        }

        public static void BeforeTooltip(RichTextBuilder builder, GameItem item) => Prepare(item);

        public static void AfterTooltip(RichTextBuilder builder, GameItem item)
        {
            if (item == null || !item.IsTag(InitializedTag)) return;
            int? total = GetTotalDays(item);
            string text = total.HasValue
                ? "保质期：" + ShelfLifeRules.GetDisplayedDays(item.GetTagReadonly(RemainingTag).valueLong) + "天"
                : "保质期：永久";
            builder.AddLine(text);
        }

        internal static void RemoveFromItem(GameItem item)
        {
            if (item.IsTag(CaloriesTag))
                SetEffectiveCalories(item, item.GetTagReadonly(CaloriesTag).GetInt());
            item.RemoveItemFeatureByID(GameFeatures.FeatureId);
            foreach (string tag in new[] { InitializedTag, TotalTag, RemainingTag, LastDayTag, CaloriesTag, StorageTag })
                item.DisableTag(tag);
            if (TargetActions.TryGetValue(item, out WrappedAction wrapped))
            {
                if (ReferenceEquals(item.onThisTargetItemFunc, wrapped.Action))
                    item.onThisTargetItemFunc = wrapped.Original;
                TargetActions.Remove(item);
            }
        }

        internal static void PrepareTree(GameItem item)
        {
            if (item == null) return;
            Prepare(item);
            foreach (GameItem child in item.FindAllChildItems()) Prepare(child);
        }

        internal static void CopyLife(GameItem source, GameItem target, bool copyPrintedLabel)
        {
            Prepare(source);
            Prepare(target);
            if (source == null || target == null || !source.IsTag(InitializedTag) || !target.IsTag(InitializedTag)) return;
            foreach (string key in new[] { TotalTag, LastDayTag, StorageTag })
            {
                int value = source.GetTagReadonly(key).GetInt();
                target.ModifyTag(key, tag => tag.Enable().SetInt(value));
            }
            long remaining = source.GetTagReadonly(RemainingTag).valueLong;
            target.ModifyTag(RemainingTag, tag => tag.Enable().SetLong(remaining));
            if (source.IsTag(CaloriesTag))
            {
                int baseline = source.GetTagReadonly(CaloriesTag).GetInt();
                target.ModifyTag(CaloriesTag, tag => tag.Enable().SetInt(baseline));
            }
            Apply(target);
            if (copyPrintedLabel)
            {
                ItemFeature original = source.FindItemFeatureByID(GameFeatures.FeatureId);
                ItemFeature result = target.FindItemFeatureByID(GameFeatures.FeatureId);
                result.fakeCondition = original.fakeCondition;
                result.SetExposed(original.IsExposed());
            }
            if (source.FindItemFeatureByID(MachineFridge.FROZEN_FEATURE_ID) != null)
                target.AddItemFeature(MachineFridge.CreateFrozenFeature());
            else if (source.FindItemFeatureByID(MachineFridge.CHILLED_FEATURE_ID) != null)
                target.AddItemFeature(MachineFridge.CreateChilledFeature());
        }

        internal sealed class LifeSnapshot
        {
            public int Total;
            public long Remaining;
            public int LastDay;
        }

        internal static LifeSnapshot CaptureLife(GameItem item)
        {
            Prepare(item);
            return item != null && item.IsTag(InitializedTag)
                ? new LifeSnapshot
                {
                    Total = item.GetTagReadonly(TotalTag).GetInt(),
                    Remaining = item.GetTagReadonly(RemainingTag).valueLong,
                    LastDay = item.GetTagReadonly(LastDayTag).GetInt()
                }
                : null;
        }

        internal static LifeSnapshot Earliest(LifeSnapshot first, LifeSnapshot second)
        {
            if (first == null) return second;
            if (second == null) return first;
            if (first.Total == 0) return second;
            if (second.Total == 0) return first;
            return first.Remaining <= second.Remaining ? first : second;
        }

        internal static void ReceiveLife(GameItem target, LifeSnapshot life)
        {
            Prepare(target);
            if (life == null || !target.IsTag(InitializedTag)) return;
            target.ModifyTag(TotalTag, tag => tag.Enable().SetInt(life.Total));
            target.ModifyTag(RemainingTag, tag => tag.Enable().SetLong(life.Remaining));
            target.ModifyTag(LastDayTag, tag => tag.Enable().SetInt(life.LastDay));
            Apply(target);
        }

        private sealed class WrappedAction
        {
            public Action<GameItem, GameItem> Original;
            public Action<GameItem, GameItem> Action;
        }

        private static void WrapPourAction(GameItem item)
        {
            Action<GameItem, GameItem> original = item.onThisTargetItemFunc;
            if (original == null) return;
            if (TargetActions.TryGetValue(item, out WrappedAction old) &&
                ReferenceEquals(original, old.Action)) return;
            Action<GameItem, GameItem> wrapper = (source, target) =>
            {
                bool container = target != null && target.IsTag(WaterHelper.LIQUID_CONTAINER_TAG);
                int before = container ? WaterHelper.GetCurrentCapacityUL(target) : 0;
                LifeSnapshot life = container ? Earliest(CaptureLife(source), CaptureLife(target)) : null;
                original(source, target);
                if (container && WaterHelper.GetCurrentCapacityUL(target) > before) ReceiveLife(target, life);
            };
            TargetActions.Remove(item);
            TargetActions.Add(item, new WrappedAction { Original = original, Action = wrapper });
            item.onThisTargetItemFunc = wrapper;
        }
    }

    [HarmonyPatch(typeof(DirectoryMaster), nameof(DirectoryMaster.Item), new[] { typeof(string), typeof(bool) })]
    internal static class ShelfLifeNewItemPatch
    {
        private static void Postfix(GameItem __result) => ShelfLifeRuntime.Prepare(__result, true);
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.GetSplitItem))]
    internal static class ShelfLifeSplitPatch
    {
        private static void Prefix(GameItem __instance) => ShelfLifeRuntime.Prepare(__instance);
        private static void Postfix(GameItem __instance, GameItem __result) =>
            ShelfLifeRuntime.CopyLife(__instance, __result, true);
    }

    // Native pricing is entered before a tooltip in several customer and storage flows.
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.GetCurrentValue))]
    internal static class ShelfLifeCurrentValuePatch
    {
        private static void Prefix(GameItem __instance) => ShelfLifeRuntime.PrepareTree(__instance);
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.GetRefreshedValue))]
    internal static class ShelfLifeRefreshedValuePatch
    {
        private static void Prefix(GameItem __instance) => ShelfLifeRuntime.PrepareTree(__instance);
    }

    [HarmonyPatch(typeof(GameItem), nameof(GameItem.GetNegociatedValue))]
    internal static class ShelfLifeNegotiatedValuePatch
    {
        private static void Prefix(GameItem __instance) => ShelfLifeRuntime.PrepareTree(__instance);
    }

    // Once emptied, the container no longer represents the previous food batch.
    [HarmonyPatch(typeof(WaterHelper), nameof(WaterHelper.EmptyContainer))]
    internal static class ShelfLifeEmptyContainerPatch
    {
        private static void Postfix(GameItem __0)
        {
            if (__0.IsTag(WaterHelper.LIQUID_CONTAINER_TAG) && WaterHelper.IsEmpty(__0) &&
                __0.IsTag(ShelfLifeRuntime.InitializedTag))
                ShelfLifeRuntime.RemoveFromItem(__0);
        }
    }

    [HarmonyPatch(typeof(WaterHelper), nameof(WaterHelper.TransferLiquid))]
    internal static class ShelfLifePourPatch
    {
        internal sealed class TransferState
        {
            public int BeforeVolume;
            public ShelfLifeRuntime.LifeSnapshot Earliest;
        }

        private static void Prefix(GameItem __0, GameItem __1, out TransferState __state)
        {
            __state = new TransferState
            {
                BeforeVolume = WaterHelper.GetCurrentCapacityUL(__1),
                Earliest = ShelfLifeRuntime.Earliest(ShelfLifeRuntime.CaptureLife(__0),
                    ShelfLifeRuntime.CaptureLife(__1))
            };
        }

        private static void Postfix(GameItem __0, GameItem __1, TransferState __state)
        {
            if (WaterHelper.GetCurrentCapacityUL(__1) > __state.BeforeVolume)
                ShelfLifeRuntime.ReceiveLife(__1, __state.Earliest);
            ShelfLifeRuntime.Prepare(__0); // Empty sources lose their old batch metadata.
        }
    }

    [HarmonyPatch(typeof(FoodItemHelper), nameof(FoodItemHelper.SetCalories))]
    internal static class ShelfLifeNativeCaloriesPatch
    {
        private static void Postfix(GameItem __0, int __1) => ShelfLifeRuntime.OnNativeCaloriesSet(__0, __1);
    }

}

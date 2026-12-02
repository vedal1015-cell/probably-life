using HarmonyLib;
using ProbablyStolen.ShelfLife.Core;

namespace ProbablyStolen.ShelfLife
{
    /// <summary>
    /// Extends the original refrigerator zones and powered nightly cycle to managed foods.
    /// No duplicate power draw or independent refrigerator simulation is introduced.
    /// </summary>
    public static class StorageAdapter
    {
        /// <summary>
        /// Read during HandleColdFeatureExpiry's prefix: the native cycle has set these markers,
        /// and the original expiry method is about to clear them. Frozen takes precedence.
        /// Merely leaving food in an unpowered refrigerator does not set a cold marker.
        /// </summary>
        public static StorageMode GetOvernightMode(GameItem item)
        {
            if (item == null) return StorageMode.Ambient;
            if (item.IsTag(MachineFridge.FROZEN_KEPT_FROZEN_TAG)) return StorageMode.Frozen;
            if (item.IsTag(MachineFridge.CHILLED_KEPT_COLD_TAG)) return StorageMode.Refrigerated;
            return StorageMode.Ambient;
        }

        internal static bool IsManagedFood(GameItem item)
        {
            return FoodProfiles.TryGetTotalDays(item, out _);
        }

        internal static bool MayAddManagedFood(GameItem item)
        {
            return item != null && GeneralHelper.IsItemOwned(item) &&
                   !item.HaveType("MACHINE") && !item.HaveType("STORAGE") && IsManagedFood(item);
        }

        internal static bool IsInsideFreezeZone(GameItem item)
        {
            GameInventory inventory = item?.parentInventory;
            GameItem owner = inventory?.GetParentItem();
            return owner != null && owner.IsTag(MachineFridge.FRIDGE_TAG) &&
                   object.ReferenceEquals(inventory, MachineFridge.GetFreezeZone(owner));
        }

        internal static void NormalizeOvernightMarkers()
        {
            if (PlayerStore.Instance == null) return;
            foreach (GameItem item in PlayerStore.Instance.FindAllItem(true))
            {
                if (!IsManagedFood(item) || !item.IsTag(MachineFridge.FROZEN_KEPT_FROZEN_TAG))
                    continue;

                // Native drinks are chilled in both zones before the freezing pass. For managed
                // foods, frozen supersedes chilled, so show only one storage label and retain
                // only the corresponding original frozen value bonus.
                item.DisableTag(MachineFridge.CHILLED_KEPT_COLD_TAG, false);
                item.RemoveItemFeatureByID(MachineFridge.CHILLED_FEATURE_ID);
            }
        }
    }

    [HarmonyPatch(typeof(MachineFridge), nameof(MachineFridge.MayZoneAcceptItem))]
    internal static class ShelfLifeFridgeAcceptancePatch
    {
        private static void Postfix(GameItem __0, ref bool __result)
        {
            if (!__result && StorageAdapter.MayAddManagedFood(__0)) __result = true;
        }
    }

    [HarmonyPatch(typeof(MachineFridge), nameof(MachineFridge.IsChillable))]
    internal static class ShelfLifeChillablePatch
    {
        private static void Postfix(GameItem __0, ref bool __result)
        {
            // The native nightly callback first tests both zones for chilling, then separately
            // freezes freeze-zone items. Do not newly chill a food that will be frozen next.
            // Existing native chillable items retain their original behavior and value bonus.
            if (!__result && StorageAdapter.IsManagedFood(__0) &&
                !StorageAdapter.IsInsideFreezeZone(__0)) __result = true;
        }
    }

    [HarmonyPatch(typeof(MachineFridge), nameof(MachineFridge.IsFreezable))]
    internal static class ShelfLifeFreezablePatch
    {
        private static void Postfix(GameItem __0, ref bool __result)
        {
            if (!__result && StorageAdapter.IsManagedFood(__0)) __result = true;
        }
    }

    [HarmonyPatch(typeof(MachineFridge), nameof(MachineFridge.HandleColdFeatureExpiry))]
    internal static class ShelfLifeNightStoragePatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix()
        {
            StorageAdapter.NormalizeOvernightMarkers();
            ShelfLifeRuntime.ProcessNight();
        }
    }
}

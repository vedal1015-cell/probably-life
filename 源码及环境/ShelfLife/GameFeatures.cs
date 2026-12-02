using System;
using System.Collections.Generic;
using HarmonyLib;
using ProbablyStolen.ShelfLife.Core;

namespace ProbablyStolen.ShelfLife
{
    /// <summary>Uses the game's condition, labeler, value and confrontation systems.</summary>
    public static class GameFeatures
    {
        public const string Category = "probably_life_freshness";
        public const string FeatureId = "probably_life_freshness";

        private static readonly Freshness[] Stages =
        {
            Freshness.Fresh, Freshness.Normal, Freshness.NearExpiry, Freshness.Expired
        };

        public static void EnsureRegistered()
        {
            if (!ItemConditionList.conditionLookup.ContainsKey(Category))
            {
                var conditions = new List<ItemCondition>();
                foreach (Freshness stage in Stages)
                    conditions.Add(CreateCondition(stage));
                ItemConditionList.conditionLookup.Add(Category, conditions);
            }

            // LabelerElement looks up this title and the condition list directly.
            ItemFeatureList.CategoryNames[Category] = "保质期";
        }

        /// <summary>
        /// Updates the real condition. Honest labels track natural ageing; altered labels survive.
        /// The native labeler changes only fakeCondition, and the native price uses that condition
        /// until an eligible customer exposes the mismatch.
        /// </summary>
        /// <param name="initial">Initialization hint; an existing saved label is always preserved.</param>
        public static void SetFreshness(GameItem item, Freshness stage, bool initial = false)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            EnsureRegistered();
            ItemCondition real = GetCondition(stage);
            ItemFeature feature = item.FindItemFeatureByID(FeatureId);

            if (feature == null)
            {
                feature = new ItemFeature(Category)
                {
                    identifier = FeatureId,
                    isExposable = true
                };
                feature.SetValueStage(ItemFeature.ValueStage.Final);
                feature.SetConditions(real, real);
                item.AddItemFeature(feature);
                return;
            }

            bool labelWasHonest = feature.realCondition != null && feature.fakeCondition != null &&
                                  feature.realCondition.identifier != null &&
                                  string.Equals(feature.realCondition.identifier,
                                      feature.fakeCondition.identifier, StringComparison.Ordinal);
            feature.category = Category;
            feature.useCondition = true;
            feature.isDisabled = false;
            feature.isExposable = true;
            feature.SetValueStage(ItemFeature.ValueStage.Final);
            feature.realCondition = real;
            if (feature.fakeCondition == null || labelWasHonest)
                feature.fakeCondition = real;
            else
            {
                // ES3 restores condition objects rather than references to the current registry.
                // Keep the chosen label ID while refreshing its display and balance definition.
                ItemCondition savedLabel = FindRegisteredCondition(feature.fakeCondition.identifier);
                if (savedLabel != null) feature.fakeCondition = savedLabel;
            }
        }

        public static bool IsShelfLifeFeature(ItemFeature feature)
        {
            return feature != null && feature.identifier == FeatureId && feature.category == Category;
        }

        private static ItemCondition GetCondition(Freshness stage)
        {
            string identifier = GetConditionId(stage);
            ItemCondition condition = FindRegisteredCondition(identifier);
            if (condition != null) return condition;
            throw new InvalidOperationException("Missing shelf-life condition: " + identifier);
        }

        private static ItemCondition FindRegisteredCondition(string identifier)
        {
            foreach (ItemCondition condition in ItemConditionList.conditionLookup[Category])
                if (condition.identifier == identifier) return condition;
            return null;
        }

        private static string GetConditionId(Freshness stage)
        {
            switch (stage)
            {
                case Freshness.Fresh: return "probably_life_fresh";
                case Freshness.Normal: return "probably_life_normal";
                case Freshness.NearExpiry: return "probably_life_near_expiry";
                case Freshness.Expired: return "probably_life_expired";
                default: throw new ArgumentOutOfRangeException(nameof(stage));
            }
        }

        private static ItemCondition CreateCondition(Freshness stage)
        {
            int modifier = (int)((ShelfLifeRules.PriceMultiplier(stage) - 1m) * 100m);
            return new ItemCondition
            {
                category = Category,
                identifier = GetConditionId(stage),
                display = ShelfLifeRules.GetLabel(stage),
                modValue = modifier,
                modValueDisplay = modifier
            };
        }
    }

    [HarmonyPatch(typeof(StoreClient), nameof(StoreClient.CanClientExposeThisFeature))]
    internal static class ShelfLifeCustomerRecognitionPatch
    {
        private static bool Prefix(StoreClient __instance, ItemFeature itemFeature, ref bool __result)
        {
            if (!GameFeatures.IsShelfLifeFeature(itemFeature)) return true;

            __result = !__instance.isAug && !itemFeature.isDisabled && itemFeature.isExposable &&
                       !itemFeature.IsExposed() && itemFeature.realCondition != null &&
                       itemFeature.fakeCondition != null && !itemFeature.IsFeatureMatch() &&
                       (__instance.clientFaction == StoreClient.FACTION_LOWER ||
                        (__instance.clientFaction == StoreClient.FACTION_UPPER &&
                         __instance.identifier == "privateChef"));
            return false;
        }
    }
}

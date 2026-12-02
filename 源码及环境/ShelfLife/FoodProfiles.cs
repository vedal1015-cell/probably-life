using System;
using System.Collections.Generic;

namespace ProbablyStolen.ShelfLife
{
    /// <summary>
    /// 食品饮料的总保质期。null 表示永久；false 表示该物品不应加入保质期系统。
    /// 物品 ID 和分类依据本机正式游戏程序集的只读元数据检查；天数是本 Mod 的平衡设定。
    /// </summary>
    internal static class FoodProfiles
    {
        // 水和酒类不加入本 Mod 的保质期系统；其他食品饮料保留原生类型。
        private static readonly Dictionary<string, int?> TotalDays =
            new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase)
            {
                // 奶、果汁、奶酪和冰淇淋。
                ["processed_milk"] = 7,
                ["processed_juice"] = 7,
                ["galaxy_blend"] = 7,
                ["processed_cheese"] = 5,
                ["beis_icecream"] = 3,

                // 原生加工肉带 CANNED_FOOD_TAG；干面、调味品及包装零食使用长保质期。
                ["processed_meat"] = 180,
                ["bottle_hot_sauce"] = 180,
                ["cup_noodle"] = 180,
                ["cat_bar"] = 90,
                ["li_eat_snackbar"] = 90,
                ["zerochew"] = 180, // 原生口服薄荷糖：最终分类 FOOD，已移除 MEDICAL。

                // 其他饮料。幸运饮料虽属于 WATER_RATION，但不是配给饮用水。
                ["liquid_luck"] = 180, // 原生 WATER_RATION 类的幸运饮料。
                ["soda_red"] = 180,
                ["energy_drink"] = 180,

                // 鲜肉和肉碎。烂肉效果由主适配处理，此处不改原生疾病或毒性标签。
                ["raw_meat"] = 4,
                ["small_raw_meat"] = 4,
                ["morsel"] = 4,
                ["small_morsel"] = 4,
                ["fat_meat"] = 4,
                ["meat_scrap"] = 3,

                // 水产成品；活鱼、鱼苗、受精卵、移植用鱼皮和饲料均不计入。
                ["tiny_fish_fillet"] = 3,
                ["fish_scrap"] = 2,
                ["small_fish_fillet"] = 3,
                ["fish_fillet"] = 3,
                ["large_fish_fillet"] = 3,
                ["small_eel_fillet"] = 3,
                ["eel_fillet"] = 3,
                ["caviar"] = 3,
                ["sturgeon_roe"] = 3,
                ["tilapia_roe"] = 3,
                ["gutter_tilapia_roe"] = 3,
                ["graft_tilapia_roe"] = 3,

                // 水耕和酿酒植物。同 ID 的大小、基因和外观变体共用总保质期。
                ["nutrifruit"] = 5,
                ["meal_cap"] = 3,
                ["dream_cap"] = 3, // 仅已转为 FOOD 的食用菇；化学原料梦菇排除。
                ["fillerweed"] = 5,
                ["wine_berry"] = 5,
            };

        private static readonly HashSet<string> ExcludedIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "empty_beer_bottle", "beerCase",
                "industrial_fish_feed", "gutterflow_pellet", // 有热量但供鱼食用的饲料。
                "tilapia_skin_graft", "rat", // 医用移植物和未分割动物。
                "tilapia", "gutter_tilapia", "graft_tilapia", "eel", "electric_eel", "sturgeon",
                "tilapia_fry", "gutter_tilapia_fry", "graft_tilapia_fry",
            };

        private static readonly HashSet<string> VanillaWaterAndAlcoholIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "bottled_water_premium", "bottled_water", "small_bottled_water", "mini_bottle",
                "large_bottled_water", "water_jug", "water_ration", "water_ration_small",
                "red_beer", "wine_bottle", "nudka"
            };

        public static bool TryGetTotalDays(GameItem item, out int? days)
        {
            days = null;
            if (item == null) return false;

            string id = item.identifier ?? string.Empty;
            // Exclude rather than assign permanent life: no freshness label, price or calorie modifier.
            if (VanillaWaterAndAlcoholIds.Contains(id) || item.HaveType("WATER") ||
                item.HaveType("ALCOHOL") || item.IsTag(WineHelper.WINE_CONTAINER_TAG)) return false;
            if (ExcludedIds.Contains(id) || IsSignOrInjector(id)) return false;
            if (item.IsTag("FISH_FERTILIZED_TAG") || item.IsTag("ANIMAL_ITEM_TAG") ||
                item.IsTag("INDUSTRIAL_FISH_FEED_TAG") || item.IsTag("GUTTERFLOW_PELLET_TAG"))
                return false;

            // Other liquid drinks must actually contain a beverage; empty or chemical containers stay native.
            if (item.IsTag(WaterHelper.LIQUID_CONTAINER_TAG))
            {
                if (WaterHelper.IsEmpty(item) || item.IsTag("CHEMICAL_PRODUCT_TAG")) return false;
                if (!item.HaveType("BREVAGE")) return false;
            }

            // 梦菇工厂也保存热量，但普通梦菇属于化学原料；原生食用变体会增加 FOOD。
            if (string.Equals(id, "dream_cap", StringComparison.OrdinalIgnoreCase) &&
                !item.HaveType("FOOD")) return false;

            if (TotalDays.TryGetValue(id, out days)) return true;

            bool food = item.HaveType("FOOD");
            bool beverage = item.HaveType("BREVAGE"); // 游戏原生拼写，不是 BEVERAGE。
            bool calories = item.IsTag(FoodItemHelper.CALORIE_VALUE_TAG);
            if (!food && !beverage && !calories) return false;

            // 部分化学原料带热量用于制作和饲喂；只有被原生明确标记为 FOOD 才是食品。
            if (item.IsTag("CHEMICAL_PRODUCT_TAG") ||
                (item.HaveType("CHEMICAL_SUPPLIES") && !food) ||
                (item.HaveType("MEDICAL") && !food && !beverage) ||
                (item.HaveType("TOOL") && !food && !beverage)) return false;

            // 其他 Mod 和日后新增原版物品：分类/标签优先，英文 ID 只帮助细分已确认的食品。
            if (item.IsTag(FoodItemHelper.CANNED_FOOD_TAG)) { days = 180; return true; }
            if (beverage && ContainsAny(id, "beer", "wine", "vodka", "nudka", "whisky", "whiskey",
                "brandy", "tequila", "spirit")) return false;
            if (ContainsAny(id, "fish", "fillet", "eel", "roe", "caviar", "shrimp", "seafood"))
            { days = 3; return true; }
            if (FoodItemHelper.IsMeatFood(item) || ContainsAny(id, "meat", "poultry", "chicken", "beef", "pork"))
            { days = 4; return true; }
            if (ContainsAny(id, "milk", "cheese", "cream", "yogurt", "dairy"))
            { days = 5; return true; }
            if (ContainsAny(id, "bread", "cake", "pastry", "bun", "bake"))
            { days = 3; return true; }
            if (ContainsAny(id, "canned", "dried", "pickle", "jerky", "noodle", "cracker", "biscuit"))
            { days = 90; return true; }
            if (beverage)
            { days = ContainsAny(id, "juice") ? 7 : 90; return true; }

            days = 5; // 无其他分类的食品/可食基因植物，按生鲜蔬果。
            return true;
        }

        private static bool IsSignOrInjector(string id)
        {
            return id.StartsWith("sign_", StringComparison.OrdinalIgnoreCase) ||
                   id.EndsWith("_sign", StringComparison.OrdinalIgnoreCase) ||
                   ContainsAny(id, "injector", "syringe");
        }

        private static bool ContainsAny(string value, params string[] parts)
        {
            foreach (string part in parts)
                if (value.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}

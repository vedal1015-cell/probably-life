using System.Reflection;
using ProbablyStolen.ShelfLife;
using ProbablyStolen.ShelfLife.Core;

internal static class Program
{
    private const string Total = "probably_life_total_days";
    private const string Remaining = "probably_life_remaining_units";
    private const string LastDay = "probably_life_last_day";
    private const string Baseline = "probably_life_base_calories";
    private const string Storage = "probably_life_storage";
    private static int assertions;

    private static int Main()
    {
        var tests = new (string Name, Action Run)[]
        {
            ("Prepare initializes saved item tags and native feature contract", PrepareInitializes),
            ("Four conditions use expected price modifiers and final value stage", FourConditions),
            ("Night decay reads native storage markers and deduplicates callbacks", NightStorageAndDeduplication),
            ("Frozen normalization keeps a single native temperature feature", FrozenNormalization),
            ("Saved tags and altered labels survive a snapshot round trip", PersistedTagsAndLabels),
            ("Altered labels preserve real calorie reduction without compounding", AlteredLabelsAndCalories),
            ("Factory deferral and native calorie callback preserve size and genetic changes", FactoryAndNativeCalories),
            ("Profiles exclude non-food and admit native edible variants", ProfileContracts),
            ("Empty managed-drink bottles lose batch metadata and refill starts a new batch", EmptyBottleLifecycle),
            ("Water and alcohol receive no shelf-life labels, days or price modifiers", ExcludedWaterAndAlcohol),
            ("Old water and alcohol mod state migrates without changing native state", ExcludedStateMigration),
            ("Milk, juice, soda and energy drinks retain shelf life", ManagedBeverageProfiles),
            ("Split copies remaining life, label, exposure and cold feature", SplitCopiesLife),
            ("Drink mixing receives the earliest finite batch life", DrinkMixing),
            ("Native pour action is wrapped once and carries the older batch", PourActionWrapping),
            ("Generic liquid transfer preserves non-water beverage batch age", GenericPourCallbacks),
            ("Customer recognition policy is exercised through production patch", CustomerRecognition),
            ("Tooltips show ceiling days and leave excluded native drinks unchanged", Tooltips),
        };

        Console.WriteLine("API STUB CONTRACT TESTS — linked production source; NOT a real game run.");
        Console.WriteLine("Does not validate Unity, ES3 serialization, Harmony patch binding, native pricing or refrigerator power.");
        int failures = 0;
        foreach (var test in tests)
        {
            Reset();
            try { test.Run(); Console.WriteLine("PASS " + test.Name); }
            catch (Exception ex) { failures++; Console.WriteLine("FAIL " + test.Name + ": " + ex); }
        }
        Console.WriteLine($"{tests.Length - failures}/{tests.Length} contracts passed; {assertions} assertions; {failures} failures.");
        return failures == 0 ? 0 : 1;
    }

    private static void Reset(int day = 10)
    {
        PlayerStore.Instance = new PlayerStore();
        StoreStation.Instance = new StoreStation { dayCounter = day };
        ItemConditionList.conditionLookup.Clear();
        ItemFeatureList.CategoryNames.Clear();
        MachineFridge.FreezeZones.Clear();
        FoodItemHelper.CalorieWrites = 0;
        // Connect this known postfix seam; Harmony discovery and injection are deliberately not simulated.
        FoodItemHelper.AfterSetCalories = ShelfLifeRuntime.OnNativeCaloriesSet;
    }

    private static GameItem Food(string id = "raw_meat", int calories = 1200)
    {
        var item = new GameItem { identifier = id };
        item.Types.Add("FOOD");
        item.ModifyTag(FoodItemHelper.CALORIE_VALUE_TAG, t => t.Enable().SetInt(calories));
        PlayerStore.Instance.Items.Add(item);
        return item;
    }

    private static GameItem Water(string id = "bottled_water", int volume = 750000)
    {
        var item = new GameItem { identifier = id, LiquidVolume = volume };
        item.Types.Add("WATER");
        Flag(item, WaterHelper.LIQUID_CONTAINER_TAG);
        PlayerStore.Instance.Items.Add(item);
        return item;
    }

    private static GameItem Drink(string id = "custom_juice", int volume = 750000)
    {
        var item = new GameItem { identifier = id, LiquidVolume = volume };
        item.Types.Add("BREVAGE");
        Flag(item, WaterHelper.LIQUID_CONTAINER_TAG);
        PlayerStore.Instance.Items.Add(item);
        return item;
    }

    private static void Flag(GameItem item, string name) => item.ModifyTag(name, t => t.Enable().SetInt(1));
    private static void RemainingLife(GameItem item, long units) => item.ModifyTag(Remaining, t => t.Enable().SetLong(units));
    private static ItemFeature Feature(GameItem item) => item.FindItemFeatureByID(GameFeatures.FeatureId);
    private static ItemCondition Condition(string suffix)
    {
        GameFeatures.EnsureRegistered();
        return ItemConditionList.conditionLookup[GameFeatures.Category]
            .Single(x => x.identifier == "probably_life_" + suffix);
    }

    private static void PrepareInitializes()
    {
        var item = Food();
        item.AddItemFeature(new ItemFeature("CATEGORY_FRESHNESS") { identifier = "old_freshness" });
        item.AddItemFeature(new ItemFeature("other") { identifier = "other" });
        ShelfLifeRuntime.Prepare(item);
        True(item.IsTag(ShelfLifeRuntime.InitializedTag), "initialized");
        Equal(4, item.GetTagReadonly(Total).GetInt(), "total days");
        Equal(400L, item.GetTagReadonly(Remaining).valueLong, "remaining units");
        Equal(10, item.GetTagReadonly(LastDay).GetInt(), "initial day");
        Equal(1200, item.GetTagReadonly(Baseline).GetInt(), "saved calorie baseline");
        Equal("新鲜", Feature(item).realCondition.display, "real label");
        Equal(30, Feature(item).fakeCondition.modValue, "fresh price modifier");
        True(!item.itemFeatures.Any(x => x.category == "CATEGORY_FRESHNESS"), "old freshness removed");
        True(item.FindItemFeatureByID("other") != null, "unrelated feature retained");
        ShelfLifeRuntime.Prepare(item);
        Equal(1, item.itemFeatures.Count(x => x.identifier == GameFeatures.FeatureId), "idempotent feature");
    }

    private static void FourConditions()
    {
        var item = Food();
        var stages = new[] { Freshness.Fresh, Freshness.Normal, Freshness.NearExpiry, Freshness.Expired };
        var modifiers = new[] { 30, 0, -20, -80 };
        var labels = new[] { "新鲜", "正常", "临期", "已过期" };
        for (int i = 0; i < stages.Length; i++)
        {
            GameFeatures.SetFreshness(item, stages[i]);
            var feature = Feature(item);
            Equal(modifiers[i], feature.realCondition.modValue, "real modifier " + labels[i]);
            Equal(modifiers[i], feature.fakeCondition.modValueDisplay, "visible modifier " + labels[i]);
            Equal(labels[i], feature.fakeCondition.display, "label " + labels[i]);
            Equal(ItemFeature.ValueStage.Final, feature.RecordedValueStage, "final stage " + labels[i]);
            True(feature.useCondition && feature.isExposable && !feature.isDisabled, "enabled condition " + labels[i]);
        }
        Equal("保质期", ItemFeatureList.CategoryNames[GameFeatures.Category], "labeler title");
        Equal(4, ItemConditionList.conditionLookup[GameFeatures.Category].Count, "four registered choices");
    }

    private static void NightStorageAndDeduplication()
    {
        var ambient = Food();
        var chilled = Food();
        var frozen = Food();
        Flag(chilled, MachineFridge.CHILLED_KEPT_COLD_TAG);
        Flag(frozen, MachineFridge.FROZEN_KEPT_FROZEN_TAG);
        PlayerStore.Instance.Items.Add(chilled); // The game traversal may yield the same object twice.
        ShelfLifeRuntime.ProcessNight();
        Equal(300L, ambient.GetTagReadonly(Remaining).valueLong, "ambient -1");
        Equal(367L, chilled.GetTagReadonly(Remaining).valueLong, "chilled -0.33");
        Equal(400L, frozen.GetTagReadonly(Remaining).valueLong, "frozen -0");
        Equal(1, chilled.GetTagReadonly(Storage).GetInt(), "chilled storage marker persisted");
        Equal(2, frozen.GetTagReadonly(Storage).GetInt(), "frozen storage marker persisted");
        ShelfLifeRuntime.ProcessNight();
        Equal(300L, ambient.GetTagReadonly(Remaining).valueLong, "repeat callback ignored");
        Equal(367L, chilled.GetTagReadonly(Remaining).valueLong, "duplicate object and hook ignored");
        StoreStation.Instance.dayCounter = 11;
        chilled.DisableTag(MachineFridge.CHILLED_KEPT_COLD_TAG);
        frozen.DisableTag(MachineFridge.FROZEN_KEPT_FROZEN_TAG);
        ShelfLifeRuntime.ProcessNight();
        Equal(267L, chilled.GetTagReadonly(Remaining).valueLong, "removed from fridge becomes ambient");
        Equal(300L, frozen.GetTagReadonly(Remaining).valueLong, "removed from freezer becomes ambient");
        Equal(0, chilled.GetTagReadonly(Storage).GetInt(), "ambient clears persisted storage label");
        Equal(12, ambient.GetTagReadonly(LastDay).GetInt(), "night target day committed");
    }

    private static void FrozenNormalization()
    {
        var item = Food();
        Flag(item, MachineFridge.CHILLED_KEPT_COLD_TAG);
        Flag(item, MachineFridge.FROZEN_KEPT_FROZEN_TAG);
        item.AddItemFeature(MachineFridge.CreateChilledFeature());
        item.AddItemFeature(MachineFridge.CreateFrozenFeature());
        StorageAdapter.NormalizeOvernightMarkers();
        True(!item.IsTag(MachineFridge.CHILLED_KEPT_COLD_TAG), "chilled marker removed");
        True(item.FindItemFeatureByID(MachineFridge.CHILLED_FEATURE_ID) == null, "chilled feature removed");
        True(item.FindItemFeatureByID(MachineFridge.FROZEN_FEATURE_ID) != null, "frozen feature retained");
        Equal(StorageMode.Frozen, StorageAdapter.GetOvernightMode(item), "frozen takes priority");
        var fridge = new GameItem();
        Flag(fridge, MachineFridge.FRIDGE_TAG);
        var zone = new GameInventory { Owner = fridge };
        MachineFridge.FreezeZones.Add(fridge, zone);
        item.parentInventory = zone;
        True(StorageAdapter.IsInsideFreezeZone(item), "native zone ownership");
        item.Owned = false;
        True(!StorageAdapter.MayAddManagedFood(item), "unowned food not admitted by extension");
    }

    private static void PersistedTagsAndLabels()
    {
        var original = Food();
        ShelfLifeRuntime.Prepare(original);
        RemainingLife(original, 100);
        ShelfLifeRuntime.Prepare(original);
        Feature(original).fakeCondition = Condition("fresh");
        Feature(original).SetExposed(true);
        var loaded = original.SnapshotRoundTrip();
        True(!ReferenceEquals(Feature(original).fakeCondition, Feature(loaded).fakeCondition), "conditions rehydrated as distinct objects");
        ItemConditionList.conditionLookup.Clear();
        PlayerStore.Instance.Items.Clear();
        PlayerStore.Instance.Items.Add(loaded);
        ShelfLifeRuntime.PrepareAll();
        Equal(100L, loaded.GetTagReadonly(Remaining).valueLong, "saved life not reset");
        Equal(10, loaded.GetTagReadonly(LastDay).GetInt(), "saved day not reset");
        Equal(1200, loaded.GetTagReadonly(Baseline).GetInt(), "saved calorie baseline not reduced again");
        Equal("临期", Feature(loaded).realCondition.display, "actual state restored");
        Equal("新鲜", Feature(loaded).fakeCondition.display, "altered printed label retained");
        True(Feature(loaded).IsExposed(), "exposure retained");
        True(ReferenceEquals(Feature(loaded).fakeCondition, Condition("fresh")), "label rebound to current registry");

        var honest = Food();
        ShelfLifeRuntime.Prepare(honest);
        var honestLoaded = honest.SnapshotRoundTrip();
        RemainingLife(honestLoaded, 300);
        ShelfLifeRuntime.Prepare(honestLoaded);
        Equal("正常", Feature(honestLoaded).fakeCondition.display, "honest cloned condition follows ageing by ID");
    }

    private static void AlteredLabelsAndCalories()
    {
        var item = Food();
        ShelfLifeRuntime.Prepare(item);
        RemainingLife(item, 100);
        ShelfLifeRuntime.Prepare(item);
        Feature(item).fakeCondition = Condition("fresh");
        ShelfLifeRuntime.Prepare(item);
        Equal(720, item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt(), "real near-expiry calories");
        Equal(-20, Feature(item).realCondition.modValue, "real price condition");
        Equal(30, Feature(item).fakeCondition.modValue, "printed price condition");
        Equal(1200, item.GetTagReadonly(Baseline).GetInt(), "baseline remains original");
        for (int i = 0; i < 5; i++) ShelfLifeRuntime.Prepare(item);
        Equal(720, item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt(), "calorie reduction does not compound");
        RemainingLife(item, -1);
        ShelfLifeRuntime.Prepare(item);
        Equal("已过期", Feature(item).realCondition.display, "real expiry advances");
        Equal("新鲜", Feature(item).fakeCondition.display, "fake label survives actual expiry");
        Equal(720, item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt(), "expired calories stay 60 percent");
        ShelfLifeRuntime.RemoveFromItem(item);
        Equal(1200, item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt(), "removal restores baseline");
    }

    private static void ProfileContracts()
    {
        var cases = new[]
        {
            new GameItem { identifier = "sign_food" },
            new GameItem { identifier = "pink_injector" },
            new GameItem { identifier = "industrial_fish_feed" },
            new GameItem { identifier = "gutterflow_pellet" },
            new GameItem { identifier = "empty_beer_bottle" },
            new GameItem { identifier = "tilapia" },
        };
        foreach (var item in cases)
        {
            item.Types.Add("FOOD"); // Some native excluded objects have broad types or calorie metadata.
            item.ModifyTag(FoodItemHelper.CALORIE_VALUE_TAG, x => x.Enable().SetInt(100));
            ShelfLifeRuntime.Prepare(item);
            True(!item.IsTag(ShelfLifeRuntime.InitializedTag), "excluded: " + item.identifier);
        }
        // Plain scrap has none of the native food metadata used by future-item fallback.
        var scrap = new GameItem { identifier = "plain_scrap_metal" };
        ShelfLifeRuntime.Prepare(scrap);
        True(!scrap.IsTag(ShelfLifeRuntime.InitializedTag), "ordinary non-food");
        var mushroom = new GameItem { identifier = "dream_cap" };
        mushroom.Types.Add("CHEMICAL_SUPPLIES");
        Flag(mushroom, FoodItemHelper.CALORIE_VALUE_TAG);
        ShelfLifeRuntime.Prepare(mushroom);
        True(!mushroom.IsTag(ShelfLifeRuntime.InitializedTag), "chemical dream cap excluded");
        mushroom.Types.Add("FOOD");
        ShelfLifeRuntime.Prepare(mushroom);
        Equal(3, mushroom.GetTagReadonly(Total).GetInt(), "native edible mushroom variant admitted");
        var roe = Food("tilapia_roe", 60);
        Flag(roe, "FISH_FERTILIZED_TAG");
        ShelfLifeRuntime.Prepare(roe);
        True(!roe.IsTag(ShelfLifeRuntime.InitializedTag), "fertilized roe excluded");
        var futureFish = Food("other_mod.fish_meal", 100);
        ShelfLifeRuntime.Prepare(futureFish);
        Equal(3, futureFish.GetTagReadonly(Total).GetInt(), "unknown edible fish fallback");

        foreach (string id in new[] { "med_bottle_red", "1ml_dropper" })
        {
            var intermediary = Water(id, volume: 0);
            intermediary.Types.Add("TOOL");
            intermediary.Types.Add("MEDICAL");
            ShelfLifeRuntime.Prepare(intermediary);
            True(!intermediary.IsTag(ShelfLifeRuntime.InitializedTag), "empty intermediary excluded: " + id);
            intermediary.LiquidVolume = 1000;
            ShelfLifeRuntime.Prepare(intermediary);
            True(!intermediary.IsTag(ShelfLifeRuntime.InitializedTag), "water remains native in intermediary: " + id);
            Flag(intermediary, "CHEMICAL_PRODUCT_TAG");
            ShelfLifeRuntime.Prepare(intermediary);
            True(!intermediary.IsTag(ShelfLifeRuntime.InitializedTag), "chemical intermediary excluded: " + id);
        }
    }

    private static void FactoryAndNativeCalories()
    {
        var item = Food(calories: 600);
        ShelfLifeRuntime.Prepare(item, deferCalories: true);
        True(!item.IsTag(Baseline), "factory hook defers calorie baseline");
        FoodItemHelper.SetCalories(item, 1800); // Native large/genetically nutritious factory variant.
        True(!item.IsTag(Baseline), "native factory update remains deferred");
        ShelfLifeRuntime.Prepare(item);
        Equal(1800, item.GetTagReadonly(Baseline).GetInt(), "first normal prepare captures final variant");
        RemainingLife(item, 100);
        ShelfLifeRuntime.Prepare(item);
        Equal(1080, item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt(), "variant baseline reduced once");
        Equal(1800, item.GetTagReadonly(Baseline).GetInt(), "internal effective calorie writes preserve baseline");
        FoodItemHelper.SetCalories(item, 2000); // Native recipe/genetic modification of an existing item.
        Equal(2000, item.GetTagReadonly(Baseline).GetInt(), "native change updates baseline");
        Equal(1200, item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt(), "current age reapplied to new baseline");
        ShelfLifeRuntime.Prepare(item);
        Equal(1200, item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt(), "callback does not compound reduction");
    }

    private static void EmptyBottleLifecycle()
    {
        var bottle = Drink();
        ShelfLifeRuntime.Prepare(bottle);
        RemainingLife(bottle, 100);
        ShelfLifeRuntime.Prepare(bottle);
        WaterHelper.EmptyContainer(bottle);
        ShelfLifeRuntime.Prepare(bottle);
        True(!bottle.IsTag(ShelfLifeRuntime.InitializedTag), "empty bottle batch removed");
        True(Feature(bottle) == null, "empty bottle shelf-life feature removed");
        True(!bottle.IsTag(Total) && !bottle.IsTag(Remaining) && !bottle.IsTag(LastDay), "old tags disabled");
        bottle.LiquidVolume = 100000;
        StoreStation.Instance.dayCounter = 11;
        ShelfLifeRuntime.Prepare(bottle);
        Equal(700L, bottle.GetTagReadonly(Remaining).valueLong, "refill initializes new juice life");
        Equal(11, bottle.GetTagReadonly(LastDay).GetInt(), "refill initializes current day");
        Flag(bottle, "CHEMICAL_PRODUCT_TAG");
        ShelfLifeRuntime.Prepare(bottle);
        True(!bottle.IsTag(ShelfLifeRuntime.InitializedTag), "chemical product is not managed juice");
    }

    private static void SplitCopiesLife()
    {
        var original = Food();
        ShelfLifeRuntime.Prepare(original);
        RemainingLife(original, 100);
        ShelfLifeRuntime.Prepare(original);
        Feature(original).fakeCondition = Condition("fresh");
        Feature(original).SetExposed(true);
        original.AddItemFeature(MachineFridge.CreateFrozenFeature());
        var split = Food();
        ShelfLifeRuntime.CopyLife(original, split, true);
        Equal(100L, split.GetTagReadonly(Remaining).valueLong, "remaining life copied");
        Equal(4, split.GetTagReadonly(Total).GetInt(), "total copied");
        Equal(10, split.GetTagReadonly(LastDay).GetInt(), "day copied");
        Equal(1200, split.GetTagReadonly(Baseline).GetInt(), "unreduced calorie baseline copied");
        Equal(720, split.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt(), "actual calories copied and applied");
        Equal("新鲜", Feature(split).fakeCondition.display, "printed label copied");
        True(Feature(split).IsExposed(), "exposure copied");
        True(split.FindItemFeatureByID(MachineFridge.FROZEN_FEATURE_ID) != null, "cold feature copied");
        RemainingLife(split, 50);
        Equal(100L, original.GetTagReadonly(Remaining).valueLong, "split tags independent");
    }

    private static void DrinkMixing()
    {
        var source = Drink();
        var target = Drink();
        ShelfLifeRuntime.Prepare(source);
        ShelfLifeRuntime.Prepare(target);
        RemainingLife(source, 500);
        RemainingLife(target, 100);
        var fromSource = ShelfLifeRuntime.CaptureLife(source);
        var fromTarget = ShelfLifeRuntime.CaptureLife(target);
        var earliest = ShelfLifeRuntime.Earliest(fromSource, fromTarget);
        True(ReferenceEquals(fromTarget, earliest), "earliest remaining finite batch selected");
        var spirit = new GameItem { identifier = "nudka" };
        var excludedSpirit = ShelfLifeRuntime.CaptureLife(spirit);
        True(excludedSpirit == null, "excluded spirit has no batch snapshot");
        True(ReferenceEquals(earliest, ShelfLifeRuntime.Earliest(excludedSpirit, earliest)), "excluded spirit does not refresh juice batch");
        True(ReferenceEquals(earliest, ShelfLifeRuntime.Earliest(earliest, null)), "missing batch ignored");
        True(ShelfLifeRuntime.Earliest(null, null) == null, "both missing");
        var receiver = Drink();
        ShelfLifeRuntime.ReceiveLife(receiver, earliest);
        Equal(100L, receiver.GetTagReadonly(Remaining).valueLong, "receiver inherits earliest remaining life");
        Equal(7, receiver.GetTagReadonly(Total).GetInt(), "receiver inherits juice total");
        Equal("临期", Feature(receiver).realCondition.display, "received age applied to condition");
    }

    private static void CustomerRecognition()
    {
        var item = Food();
        GameFeatures.SetFreshness(item, Freshness.Expired);
        Feature(item).fakeCondition = Condition("fresh");
        var prefix = typeof(ShelfLifeCustomerRecognitionPatch).GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static);
        var clients = new[]
        {
            (Faction: StoreClient.FACTION_LOWER, Id: "worker", Aug: false, Expected: true),
            (Faction: StoreClient.FACTION_UPPER, Id: "privateChef", Aug: false, Expected: true),
            (Faction: StoreClient.FACTION_UPPER, Id: "collector", Aug: false, Expected: false),
            (Faction: "other", Id: "privateChef", Aug: false, Expected: false),
            (Faction: StoreClient.FACTION_LOWER, Id: "worker", Aug: true, Expected: false),
            (Faction: StoreClient.FACTION_UPPER, Id: "privateChef", Aug: true, Expected: false),
        };
        foreach (var client in clients)
        {
            var instance = new StoreClient { clientFaction = client.Faction, identifier = client.Id, isAug = client.Aug };
            object[] args = { instance, Feature(item), false };
            Equal(false, (bool)prefix.Invoke(null, args), "production patch handles freshness");
            Equal(client.Expected, (bool)args[2], "customer " + client);
        }
        Feature(item).SetExposed(true);
        object[] exposed = { new StoreClient { clientFaction = StoreClient.FACTION_LOWER }, Feature(item), true };
        prefix.Invoke(null, exposed);
        Equal(false, (bool)exposed[2], "already exposed feature ignored");
        object[] unrelated = { new StoreClient(), new ItemFeature("other"), false };
        Equal(true, (bool)prefix.Invoke(null, unrelated), "unrelated feature remains native");
    }

    private static void PourActionWrapping()
    {
        var ration = Drink();
        var target = Drink();
        int originalCalls = 0;
        ration.onThisTargetItemFunc = (source, receiver) => { originalCalls++; receiver.LiquidVolume += 1000; };
        ShelfLifeRuntime.Prepare(ration);
        RemainingLife(ration, 100);
        ShelfLifeRuntime.Prepare(target);
        RemainingLife(target, 500);
        var wrapped = ration.onThisTargetItemFunc;
        ShelfLifeRuntime.Prepare(ration);
        ShelfLifeRuntime.Prepare(ration);
        True(ReferenceEquals(wrapped, ration.onThisTargetItemFunc), "same original action wrapped only once");
        ration.onThisTargetItemFunc(ration, target);
        Equal(1, originalCalls, "native action invoked once");
        Equal(100L, target.GetTagReadonly(Remaining).valueLong, "juice's older batch transferred");
        ration.onThisTargetItemFunc = (source, receiver) => originalCalls++;
        ShelfLifeRuntime.Prepare(ration);
        RemainingLife(target, 900);
        ration.onThisTargetItemFunc(ration, target);
        Equal(2, originalCalls, "replacement native action invoked");
        Equal(900L, target.GetTagReadonly(Remaining).valueLong, "failed/no-volume pour does not change life");
    }

    private static void GenericPourCallbacks()
    {
        var source = Drink();
        var target = Drink();
        ShelfLifeRuntime.Prepare(source);
        ShelfLifeRuntime.Prepare(target);
        RemainingLife(source, 100);
        RemainingLife(target, 500);
        var prefix = PrivateMethod(typeof(ShelfLifePourPatch), "Prefix");
        var postfix = PrivateMethod(typeof(ShelfLifePourPatch), "Postfix");
        object[] args = { source, target, null };
        prefix.Invoke(null, args);
        target.LiquidVolume += 100000;
        postfix.Invoke(null, new[] { source, target, args[2] });
        Equal(100L, target.GetTagReadonly(Remaining).valueLong, "generic transfer carries older juice batch");

        RemainingLife(target, 500);
        object[] noTransfer = { source, target, null };
        prefix.Invoke(null, noTransfer);
        postfix.Invoke(null, new[] { source, target, noTransfer[2] });
        Equal(500L, target.GetTagReadonly(Remaining).valueLong, "no volume gain leaves juice batch unchanged");

        var excludedWater = Water();
        object[] excludedTarget = { source, excludedWater, null };
        prefix.Invoke(null, excludedTarget);
        excludedWater.LiquidVolume += 100000;
        postfix.Invoke(null, new[] { source, excludedWater, excludedTarget[2] });
        True(!excludedWater.IsTag(ShelfLifeRuntime.InitializedTag), "generic transfer does not add shelf life to excluded water");
    }

    private static void ExcludedWaterAndAlcohol()
    {
        string[] ids =
        {
            "bottled_water_premium", "bottled_water", "small_bottled_water", "mini_bottle",
            "large_bottled_water", "water_jug", "water_ration", "water_ration_small",
            "red_beer", "wine_bottle", "nudka"
        };
        foreach (string id in ids)
        {
            var item = Water(id);
            item.Types.Add("BREVAGE");
            if (id is "red_beer" or "wine_bottle" or "nudka") item.Types.Add("ALCOHOL");
            if (id == "wine_bottle") Flag(item, WineHelper.WINE_CONTAINER_TAG);
            ShelfLifeRuntime.Prepare(item);
            True(!item.IsTag(ShelfLifeRuntime.InitializedTag), "excluded native drink: " + id);
            True(!item.IsTag(Total) && !item.IsTag(Remaining), "no expiry days for: " + id);
            True(Feature(item) == null, "no freshness price feature for: " + id);
            var tooltip = new RichTextBuilder();
            ShelfLifeRuntime.AfterTooltip(tooltip, item);
            Equal(0, tooltip.Lines.Count, "no shelf-life tooltip for: " + id);
            True(!StorageAdapter.IsManagedFood(item), "native refrigerator scope preserved: " + id);
        }
        var genericWater = Water("other_mod.pure_water");
        var genericAlcohol = Drink("other_mod.beer");
        genericAlcohol.Types.Add("ALCOHOL");
        var genericWine = Drink("other_mod.wine_container");
        Flag(genericWine, WineHelper.WINE_CONTAINER_TAG);
        foreach (var item in new[] { genericWater, genericAlcohol, genericWine })
        {
            ShelfLifeRuntime.Prepare(item);
            True(!item.IsTag(ShelfLifeRuntime.InitializedTag), "category exclusion: " + item.identifier);
        }
    }

    private static void ExcludedStateMigration()
    {
        foreach (string id in new[] { "bottled_water", "red_beer", "wine_bottle", "nudka" })
        {
            var item = Water(id);
            item.Types.Add("BREVAGE");
            if (id != "bottled_water") item.Types.Add("ALCOHOL");
            if (id == "wine_bottle") Flag(item, WineHelper.WINE_CONTAINER_TAG);
            Flag(item, MachineFridge.CHILLED_KEPT_COLD_TAG);
            item.ModifyTag("STRIP_TESTED_TAG", t => t.Enable().SetInt(1));
            item.ModifyTag("WINE_CONTAINER_STATE", t => t.Enable().SetInt(2));
            item.ModifyTag(Liquid.GetCurrentPartFromId("water"), t => t.Enable().SetInt(750000));
            item.ModifyTag(FoodItemHelper.CALORIE_VALUE_TAG, t => t.Enable().SetInt(600));
            foreach (string key in new[] { ShelfLifeRuntime.InitializedTag, Total, LastDay, Storage })
                item.ModifyTag(key, t => t.Enable().SetInt(key == Total ? 180 : 1));
            item.ModifyTag(Baseline, t => t.Enable().SetInt(1000));
            RemainingLife(item, 100);
            GameFeatures.SetFreshness(item, Freshness.NearExpiry);
            var nativePurity = new ItemFeature("CATEGORY_WATER_PURITY") { identifier = "native_purity" };
            nativePurity.SetConditions(new ItemCondition { identifier = "pure", modValue = 40 },
                new ItemCondition { identifier = "base", modValue = 0 });
            var nativeCold = MachineFridge.CreateChilledFeature();
            var nativeFreshness = new ItemFeature("CATEGORY_FRESHNESS") { identifier = "native_freshness" };
            item.AddItemFeature(nativePurity);
            item.AddItemFeature(nativeCold);
            item.AddItemFeature(nativeFreshness);
            var nativeTypes = new HashSet<string>(item.Types);
            var nativeTags = item.Tags.Where(x => !x.Key.StartsWith("probably_life_", StringComparison.Ordinal) &&
                x.Key != FoodItemHelper.CALORIE_VALUE_TAG).ToDictionary(x => x.Key, x => x.Value.Clone());
            ShelfLifeRuntime.Prepare(item);
            True(item.Tags.Where(x => x.Key.StartsWith("probably_life_", StringComparison.Ordinal))
                .All(x => !x.Value.Enabled), "all old mod tags disabled: " + id);
            True(Feature(item) == null, "old mod price modifier removed: " + id);
            Equal(1000, item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt(), "base calories restored: " + id);
            True(nativeTypes.SetEquals(item.Types), "native types unchanged: " + id);
            Equal(750000, item.LiquidVolume, "native liquid volume unchanged: " + id);
            True(ReferenceEquals(nativePurity, item.FindItemFeatureByID("native_purity")), "purity feature untouched: " + id);
            True(ReferenceEquals(nativeCold, item.FindItemFeatureByID(MachineFridge.CHILLED_FEATURE_ID)), "cold feature untouched: " + id);
            True(ReferenceEquals(nativeFreshness, item.FindItemFeatureByID("native_freshness")), "original freshness feature untouched: " + id);
            Equal("base", nativePurity.fakeCondition.identifier, "native altered purity label untouched: " + id);
            foreach (var entry in nativeTags)
            {
                var actual = item.GetTagReadonly(entry.Key);
                Equal(entry.Value.Enabled, actual.Enabled, "native tag enabled: " + entry.Key);
                Equal(entry.Value.valueInt, actual.valueInt, "native tag int: " + entry.Key);
                Equal(entry.Value.valueLong, actual.valueLong, "native tag long: " + entry.Key);
            }
            ShelfLifeRuntime.ProcessNight();
            True(!item.IsTag(ShelfLifeRuntime.InitializedTag), "night does not reintroduce excluded state: " + id);
        }

        // An already-running callback wrapper must also be removed when an item leaves mod scope.
        var changedBatch = Drink();
        int callbackCount = 0;
        Action<GameItem, GameItem> nativeAction = (source, target) => callbackCount++;
        changedBatch.onThisTargetItemFunc = nativeAction;
        ShelfLifeRuntime.Prepare(changedBatch);
        True(!ReferenceEquals(nativeAction, changedBatch.onThisTargetItemFunc), "managed action was wrapped");
        changedBatch.identifier = "bottled_water";
        changedBatch.Types.Add("WATER");
        ShelfLifeRuntime.Prepare(changedBatch);
        True(ReferenceEquals(nativeAction, changedBatch.onThisTargetItemFunc), "excluded migration restores original native action");
        changedBatch.onThisTargetItemFunc(changedBatch, changedBatch);
        Equal(1, callbackCount, "restored native action executes once");
    }

    private static void ManagedBeverageProfiles()
    {
        foreach (var profile in new[]
        {
            (Id: "processed_milk", Days: 7), (Id: "processed_juice", Days: 7),
            (Id: "galaxy_blend", Days: 7), (Id: "soda_red", Days: 180), (Id: "energy_drink", Days: 180)
        })
        {
            var item = Drink(profile.Id);
            ShelfLifeRuntime.Prepare(item);
            True(item.IsTag(ShelfLifeRuntime.InitializedTag), "managed beverage: " + profile.Id);
            Equal(profile.Days, item.GetTagReadonly(Total).GetInt(), "retained beverage profile: " + profile.Id);
            Equal(30, Feature(item).realCondition.modValue, "retained beverage price feature: " + profile.Id);
        }
        var luckyDrink = new GameItem { identifier = "liquid_luck" };
        luckyDrink.Types.Add("WATER_RATION");
        Flag(luckyDrink, "LIQUID_LUCK_TAG");
        ShelfLifeRuntime.Prepare(luckyDrink);
        Equal(180, luckyDrink.GetTagReadonly(Total).GetInt(), "liquid luck is a special beverage rather than excluded water");
    }

    private static MethodInfo PrivateMethod(Type type, string name) =>
        type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static) ??
        throw new MissingMethodException(type.FullName, name);

    private static void Tooltips()
    {
        var item = Food();
        ShelfLifeRuntime.Prepare(item);
        RemainingLife(item, 367);
        var builder = new RichTextBuilder();
        ShelfLifeRuntime.AfterTooltip(builder, item);
        Equal("保质期：4天", builder.Lines.Single(), "fractional life rounds up");
        var spirit = new GameItem { identifier = "nudka" };
        ShelfLifeRuntime.BeforeTooltip(builder, spirit);
        builder.Lines.Clear();
        ShelfLifeRuntime.AfterTooltip(builder, spirit);
        Equal(0, builder.Lines.Count, "excluded spirit has no shelf-life line");
    }

    private static void Equal<T>(T expected, T actual, string name)
    {
        assertions++;
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{name}: expected {expected}, actual {actual}");
    }
    private static void True(bool value, string name) => Equal(true, value, name);
}

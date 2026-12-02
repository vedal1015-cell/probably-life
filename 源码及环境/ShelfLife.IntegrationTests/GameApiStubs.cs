// API-shaped storage and callback substitutes only. No shelf-life, pricing, customer policy,
// or refrigeration algorithm is reproduced here. Production source is linked by the project.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type, string name) { }
        public HarmonyPatch(Type type, string name, Type[] arguments) { }
    }
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class HarmonyPriority : Attribute
    {
        public HarmonyPriority(int priority) { }
    }
    public static class Priority { public const int First = 800; }
}

public sealed class TagState
{
    public bool Enabled;
    public int valueInt;
    public long valueLong;
    public string valueString;
    public TagState Enable() { Enabled = true; return this; }
    public TagState SetInt(int value) { valueInt = value; return this; }
    public TagState SetLong(long value) { valueLong = value; return this; }
    public TagState SetString(string value) { valueString = value; return this; }
    public int GetInt() => valueInt;
    public string GetString() => valueString;
    public TagState Clone() => (TagState)MemberwiseClone();
}

public sealed class ItemCondition
{
    public string category, identifier, display;
    public int modValue, modValueDisplay;
    public ItemCondition Clone() => (ItemCondition)MemberwiseClone();
}

public sealed class ItemFeature
{
    public enum ValueStage { Early, Final }
    public string category, identifier;
    public bool isExposable, useCondition, isDisabled;
    public ItemCondition realCondition, fakeCondition;
    public ValueStage RecordedValueStage;
    private bool exposed;
    public ItemFeature(string category) { this.category = category; }
    public void SetValueStage(ValueStage stage) => RecordedValueStage = stage;
    public void SetConditions(ItemCondition real, ItemCondition fake)
    { realCondition = real; fakeCondition = fake; useCondition = true; }
    public bool IsExposed() => exposed;
    public void SetExposed(bool value) => exposed = value;
    public bool IsFeatureMatch() => realCondition?.identifier == fakeCondition?.identifier;
    public ItemFeature Clone()
    {
        var result = (ItemFeature)MemberwiseClone();
        result.realCondition = realCondition?.Clone();
        result.fakeCondition = fakeCondition?.Clone();
        return result;
    }
}

public static class ItemConditionList
{
    public static readonly Dictionary<string, List<ItemCondition>> conditionLookup = new();
}
public static class ItemFeatureList
{
    public static readonly Dictionary<string, string> CategoryNames = new();
}

public sealed class GameItem
{
    public string identifier;
    public GameInventory parentInventory;
    public bool Owned = true;
    public int LiquidVolume;
    public Action<GameItem, GameItem> onThisTargetItemFunc;
    public readonly Dictionary<string, TagState> Tags = new();
    public readonly HashSet<string> Types = new(StringComparer.Ordinal);
    public readonly List<ItemFeature> itemFeatures = new();
    public readonly List<GameItem> Children = new();
    public bool HaveType(string type) => Types.Contains(type);
    public bool IsTag(string key) => Tags.TryGetValue(key, out var value) && value.Enabled;
    public TagState GetTagReadonly(string key) => Tags.TryGetValue(key, out var value) ? value : new TagState();
    public GameItem ModifyTag(string key, Action<TagState> modify, bool ignored = false)
    {
        if (!Tags.TryGetValue(key, out var tag)) Tags.Add(key, tag = new TagState());
        modify(tag);
        return this;
    }
    public bool DisableTag(string key, bool ignored = false)
    {
        if (!Tags.TryGetValue(key, out var tag)) return false;
        bool wasEnabled = tag.Enabled;
        tag.Enabled = false;
        return wasEnabled;
    }
    public ItemFeature FindItemFeatureByID(string id) => itemFeatures.FirstOrDefault(x => x.identifier == id);
    public void RemoveItemFeatureByID(string id) => itemFeatures.RemoveAll(x => x.identifier == id);
    public void AddItemFeature(ItemFeature feature) => itemFeatures.Add(feature);
    public List<GameItem> FindAllChildItems() => new(Children);
    public GameItem GetSplitItem() => throw new NotSupportedException("Native split is not simulated.");
    public long GetCurrentValue() => throw new NotSupportedException("Native pricing is not simulated.");
    public long GetRefreshedValue() => throw new NotSupportedException("Native pricing is not simulated.");
    public long GetNegociatedValue() => throw new NotSupportedException("Native pricing is not simulated.");

    // Copies fields that the production adapter expects the game's item serialization to preserve.
    // This exercises rehydration contracts; it is not an ES3 compatibility implementation.
    public GameItem SnapshotRoundTrip()
    {
        var result = new GameItem { identifier = identifier, Owned = Owned, LiquidVolume = LiquidVolume };
        foreach (var type in Types) result.Types.Add(type);
        foreach (var tag in Tags) result.Tags.Add(tag.Key, tag.Value.Clone());
        foreach (var feature in itemFeatures) result.itemFeatures.Add(feature.Clone());
        return result;
    }
}

public sealed class PlayerStore
{
    public static PlayerStore Instance;
    public static bool HasInstance => Instance != null;
    public readonly List<GameItem> Items = new();
    public List<GameItem> FindAllItem(bool ignored) => new(Items);
}
public sealed class StoreStation
{
    public static StoreStation Instance;
    public int dayCounter;
}
public sealed class GameInventory
{
    public GameItem Owner;
    public GameItem GetParentItem() => Owner;
}
public sealed class RichTextBuilder
{
    public readonly List<string> Lines = new();
    public RichTextBuilder AddLine(string value) { Lines.Add(value); return this; }
}
public sealed class ModLog
{
    public void Log(string value) { }
    public void Warning(string value) { }
    public void Error(string value) { }
}
public static class DirectoryMaster
{
    public static GameItem Item(string id, bool ignored) => throw new NotSupportedException();
}
public static class GeneralHelper
{
    public static bool IsItemOwned(GameItem item) => item.Owned;
}
public static class FoodItemHelper
{
    public const string CALORIE_VALUE_TAG = "CALORIE_VALUE_TAG";
    public const string CANNED_FOOD_TAG = "CANNED_FOOD_TAG";
    public const string MEAT_FOOD_TAG = "MEAT_FOOD_TAG";
    public static int CalorieWrites;
    public static Action<GameItem, int> AfterSetCalories;
    public static bool IsMeatFood(GameItem item) => item.IsTag(MEAT_FOOD_TAG) ||
        !string.IsNullOrEmpty(item.GetTagReadonly("MEAT_TYPE_TAG").GetString());
    public static void SetCalories(GameItem item, int value)
    {
        CalorieWrites++;
        item.ModifyTag(CALORIE_VALUE_TAG, x => x.Enable().SetInt(value));
        AfterSetCalories?.Invoke(item, value); // Harness wires the production postfix callback explicitly.
    }
}
public static class WaterHelper
{
    public const string LIQUID_CONTAINER_TAG = "LIQUID_CONTAINER_TAG";
    public static bool IsEmpty(GameItem item) => !item.IsTag(LIQUID_CONTAINER_TAG) || item.LiquidVolume <= 0;
    public static int GetCurrentCapacityUL(GameItem item) => item.LiquidVolume;
    public static void EmptyContainer(GameItem item) => item.LiquidVolume = 0;
    public static void TransferLiquid(GameItem source, GameItem target) => throw new NotSupportedException();
}
public static class WineHelper
{
    public const string WINE_CONTAINER_TAG = "WINE_CONTAINER_TAG";
    public static bool IsFinishedWine(GameItem item) => item.IsTag(WINE_CONTAINER_TAG) &&
        item.GetTagReadonly("WINE_CONTAINER_STATE").GetInt() == 2;
}
public static class Liquid
{
    public static string GetCurrentPartFromId(string id) => "CURRENT_PART_" + id;
}
public static class MachineFridge
{
    public const string FROZEN_KEPT_FROZEN_TAG = "FROZEN_KEPT_FROZEN_TAG";
    public const string CHILLED_KEPT_COLD_TAG = "CHILLED_KEPT_COLD_TAG";
    public const string FROZEN_FEATURE_ID = "frozen";
    public const string CHILLED_FEATURE_ID = "chilled";
    public const string FRIDGE_TAG = "FRIDGE_TAG";
    public static readonly Dictionary<GameItem, GameInventory> FreezeZones = new();
    public static GameInventory GetFreezeZone(GameItem owner) => FreezeZones.GetValueOrDefault(owner);
    public static ItemFeature CreateFrozenFeature() => new("temperature") { identifier = FROZEN_FEATURE_ID };
    public static ItemFeature CreateChilledFeature() => new("temperature") { identifier = CHILLED_FEATURE_ID };
    public static bool MayZoneAcceptItem(GameItem item) => throw new NotSupportedException();
    public static bool IsChillable(GameItem item) => throw new NotSupportedException();
    public static bool IsFreezable(GameItem item) => throw new NotSupportedException();
    public static void HandleColdFeatureExpiry() => throw new NotSupportedException();
}
public sealed class StoreClient
{
    public const string FACTION_LOWER = "lower";
    public const string FACTION_UPPER = "upper";
    public string clientFaction, identifier;
    public bool isAug;
    public bool CanClientExposeThisFeature(ItemFeature feature) => throw new NotSupportedException();
}

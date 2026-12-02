using System;
using System.Collections.Generic;
using ProbablyStolen.ShelfLife.Core;

internal static class Program
{
    private static int assertions;

    private static int Main()
    {
        var tests = new (string Name, Action Run)[]
        {
            ("90% / 40% / 0 exact boundaries and adjacent units", Thresholds),
            ("ceiling display for positive and negative fractions", CeilingDisplay),
            ("three refrigerated nights consume exactly 0.99 days", Refrigerated),
            ("frozen nights preserve life and record cold label", Frozen),
            ("ambient night removes previous cold label", AmbientClearsColdLabel),
            ("same and previous day calls are idempotent", DuplicateDays),
            ("missed nights use individual historical modes", MixedStorageHistory),
            ("permanent items do not decay", Permanent),
            ("four states have required price and calorie effects", Multipliers),
            ("printed label cannot restore life or calories", PrintedLabelSeparation),
            ("recognition respects district, job and impostor priority", Recognition),
            ("restoring persisted state does not renew the item", RestoredState),
            ("invalid arguments are rejected", InvalidArguments),
            ("resolver failure commits only completed nights", ResolverFailure),
            ("expiry arithmetic overflow leaves that night uncommitted", DecayOverflow),
            ("maximum day processes without day-index overflow", MaximumDay)
        };

        int failures = 0;
        foreach (var test in tests)
        {
            try
            {
                test.Run();
                Console.WriteLine("PASS " + test.Name);
            }
            catch (Exception error)
            {
                failures++;
                Console.Error.WriteLine("FAIL " + test.Name + ": " + error.Message);
            }
        }
        Console.WriteLine($"{tests.Length - failures}/{tests.Length} scenarios passed; {assertions} assertions; {failures} failures.");
        return failures == 0 ? 0 : 1;
    }

    private static void Thresholds()
    {
        foreach (int days in new[] { 1, 2, 3, 5, 30, int.MaxValue })
        {
            Equal(Freshness.Fresh, ShelfLifeRules.GetFreshness(days, days * 100L));
            Equal(Freshness.Fresh, ShelfLifeRules.GetFreshness(days, days * 90L));
            Equal(Freshness.Normal, ShelfLifeRules.GetFreshness(days, days * 90L - 1));
            Equal(Freshness.Normal, ShelfLifeRules.GetFreshness(days, days * 40L + 1));
            Equal(Freshness.NearExpiry, ShelfLifeRules.GetFreshness(days, days * 40L));
            Equal(Freshness.NearExpiry, ShelfLifeRules.GetFreshness(days, 0));
            Equal(Freshness.Expired, ShelfLifeRules.GetFreshness(days, -1));
        }
        // The optional alternate policy must not silently change the confirmed default.
        Equal(Freshness.Expired, ShelfLifeRules.GetFreshness(5, 0, zeroIsExpired: true));
    }

    private static void CeilingDisplay()
    {
        var cases = new (long Units, long Days)[]
        {
            (501, 6), (500, 5), (499, 5), (100, 1), (99, 1), (1, 1),
            (0, 0), (-1, 0), (-33, 0), (-99, 0), (-100, -1), (-101, -1),
            (long.MaxValue, 92233720368547759L), (long.MinValue, -92233720368547758L)
        };
        foreach (var item in cases) Equal(item.Days, ShelfLifeRules.GetDisplayedDays(item.Units));
        Equal("保质期：0天", new ShelfLifeState(5, -33, 0).GetShelfLifeLine());
        Equal(Freshness.Expired, new ShelfLifeState(5, -33, 0).GetActualFreshness());
    }

    private static void Refrigerated()
    {
        var item = ShelfLifeState.CreateNew(5, 10);
        Equal(3, item.AdvanceToDay(13, _ => StorageMode.Refrigerated));
        Equal(401L, item.RemainingUnits);
        Equal("保质期：5天", item.GetShelfLifeLine());
        Equal(StorageMode.Refrigerated, item.StorageLabel);
        Equal("冷藏", ShelfLifeRules.GetStorageLabel(item.StorageLabel));
    }

    private static void Frozen()
    {
        var item = ShelfLifeState.CreateNew(3, 0);
        Equal(1000, item.AdvanceToDay(1000, _ => StorageMode.Frozen));
        Equal(300L, item.RemainingUnits);
        Equal(StorageMode.Frozen, item.StorageLabel);
        Equal("冷冻", ShelfLifeRules.GetStorageLabel(item.StorageLabel));
    }

    private static void AmbientClearsColdLabel()
    {
        foreach (var cold in new[] { StorageMode.Refrigerated, StorageMode.Frozen })
        {
            var item = ShelfLifeState.CreateNew(5, 0);
            item.AdvanceToDay(1, _ => cold);
            long before = item.RemainingUnits;
            item.AdvanceToDay(2, _ => StorageMode.Ambient);
            Equal(before - 100, item.RemainingUnits);
            Equal(StorageMode.Ambient, item.StorageLabel);
            Equal<string>(null, ShelfLifeRules.GetStorageLabel(item.StorageLabel));
        }
    }

    private static void DuplicateDays()
    {
        var item = ShelfLifeState.CreateNew(3, 5);
        Equal(1, item.AdvanceToDay(6, _ => StorageMode.Ambient));
        Equal(0, item.AdvanceToDay(6, _ => throw new Exception("Must not query storage twice.")));
        Equal(0, item.AdvanceToDay(5, null));
        Equal(200L, item.RemainingUnits);
        Equal(6, item.LastProcessedDay);
    }

    private static void MixedStorageHistory()
    {
        var item = ShelfLifeState.CreateNew(5, 7);
        var visitedDays = new List<int>();
        Equal(4, item.AdvanceToDay(11, day =>
        {
            visitedDays.Add(day);
            return day == 8 || day == 10 ? StorageMode.Refrigerated
                : day == 9 ? StorageMode.Frozen : StorageMode.Ambient;
        }));
        Equal("8,9,10,11", string.Join(",", visitedDays));
        Equal(334L, item.RemainingUnits);
        Equal(11, item.LastProcessedDay);
        Equal(StorageMode.Ambient, item.StorageLabel);
    }

    private static void Permanent()
    {
        var item = ShelfLifeState.CreateNew(null, 1);
        item.AdvanceToDay(100, _ => StorageMode.Refrigerated);
        Equal(true, item.IsPermanent);
        Equal(0L, item.RemainingUnits);
        Equal("保质期：永久", item.GetShelfLifeLine());
        Equal(Freshness.Fresh, item.GetActualFreshness());
        Equal(1m, item.GetCalorieMultiplier());
        Equal(StorageMode.Refrigerated, item.StorageLabel);
    }

    private static void Multipliers()
    {
        var cases = new (Freshness State, decimal Price, decimal Calories, string Label)[]
        {
            (Freshness.Fresh, 1.30m, 1m, "新鲜"),
            (Freshness.Normal, 1m, 1m, "正常"),
            (Freshness.NearExpiry, 0.80m, 0.60m, "临期"),
            (Freshness.Expired, 0.20m, 0.60m, "已过期")
        };
        foreach (var item in cases)
        {
            Equal(item.Price * 100m, ShelfLifeRules.PriceMultiplier(item.State) * 100m);
            Equal(item.Calories * 100m, ShelfLifeRules.CalorieMultiplier(item.State) * 100m);
            Equal(item.Label, ShelfLifeRules.GetLabel(item.State));
        }
    }

    private static void PrintedLabelSeparation()
    {
        var item = new ShelfLifeState(5, -1, 20);
        item.PrintLabel(Freshness.Fresh);
        Equal(-1L, item.RemainingUnits);
        Equal(Freshness.Fresh, item.GetVisibleFreshness());
        Equal(Freshness.Expired, item.GetActualFreshness());
        Equal(true, item.HasAlteredLabel());
        Equal(0.60m, item.GetCalorieMultiplier());
        Equal(Freshness.Fresh, item.GetCustomerFreshness(true, CustomerDistrict.Lower, true));
        Equal(Freshness.Expired, item.GetCustomerFreshness(false, CustomerDistrict.Lower, false));
        Equal(Freshness.Expired, item.GetCustomerFreshness(false, CustomerDistrict.Upper, true));
        Equal(Freshness.Fresh, item.GetCustomerFreshness(false, CustomerDistrict.Upper, false));
        item.ClearPrintedLabel();
        Equal(Freshness.Expired, item.GetVisibleFreshness());
        Equal(false, item.HasAlteredLabel());
        item.PrintLabel(Freshness.Expired);
        Equal(false, item.HasAlteredLabel());
    }

    private static void Recognition()
    {
        foreach (CustomerDistrict district in Enum.GetValues<CustomerDistrict>())
        {
            foreach (bool chef in new[] { false, true })
            {
                Equal(false, ShelfLifeRules.CanRecognizeAlteredLabel(true, district, chef));
                bool expected = district == CustomerDistrict.Lower ||
                    (district == CustomerDistrict.Upper && chef);
                Equal(expected, ShelfLifeRules.CanRecognizeAlteredLabel(false, district, chef));
            }
        }
    }

    private static void RestoredState()
    {
        var item = new ShelfLifeState(7, 123, 17, StorageMode.Frozen, Freshness.Normal);
        Equal(123L, item.RemainingUnits);
        Equal(Freshness.NearExpiry, item.GetActualFreshness());
        Equal(Freshness.Normal, item.GetVisibleFreshness());
        Equal(StorageMode.Frozen, item.StorageLabel);
        Equal(0, item.AdvanceToDay(17, _ => StorageMode.Ambient));
        Equal(123L, item.RemainingUnits);
        item.AdvanceToDay(18, _ => StorageMode.Refrigerated);
        Equal(90L, item.RemainingUnits);
    }

    private static void InvalidArguments()
    {
        Throws<ArgumentOutOfRangeException>(() => ShelfLifeState.CreateNew(0, 0));
        Throws<ArgumentOutOfRangeException>(() => ShelfLifeState.CreateNew(-1, 0));
        Throws<ArgumentOutOfRangeException>(() => ShelfLifeState.CreateNew(1, -1));
        Throws<ArgumentOutOfRangeException>(() => ShelfLifeRules.GetFreshness(0, 0));
        Throws<ArgumentOutOfRangeException>(() => ShelfLifeRules.DailyDecay((StorageMode)99));
        Throws<ArgumentOutOfRangeException>(() => ShelfLifeRules.PriceMultiplier((Freshness)99));
        Throws<ArgumentOutOfRangeException>(() => ShelfLifeRules.CalorieMultiplier((Freshness)99));
        Throws<ArgumentOutOfRangeException>(() => new ShelfLifeState(1, 100, 0, (StorageMode)99));
        Throws<ArgumentOutOfRangeException>(() => new ShelfLifeState(1, 100, 0, printedLabel: (Freshness)99));
        var item = ShelfLifeState.CreateNew(1, 0);
        Throws<ArgumentOutOfRangeException>(() => item.PrintLabel((Freshness)(-1)));
        Throws<ArgumentOutOfRangeException>(() => item.AdvanceToDay(-1, _ => StorageMode.Ambient));
        Throws<ArgumentNullException>(() => item.AdvanceToDay(1, null));
        Equal(100L, item.RemainingUnits);
        Equal(0, item.LastProcessedDay);
    }

    private static void ResolverFailure()
    {
        var item = ShelfLifeState.CreateNew(3, 0);
        Throws<InvalidOperationException>(() => item.AdvanceToDay(3, day =>
            day == 2 ? throw new InvalidOperationException("No history for day 2.") : StorageMode.Ambient));
        Equal(1, item.LastProcessedDay);
        Equal(200L, item.RemainingUnits);
        Equal(2, item.AdvanceToDay(3, _ => StorageMode.Refrigerated));
        Equal(134L, item.RemainingUnits);
    }

    private static void DecayOverflow()
    {
        var item = new ShelfLifeState(1, long.MinValue, 5, StorageMode.Frozen);
        Throws<OverflowException>(() => item.AdvanceToDay(6, _ => StorageMode.Ambient));
        Equal(long.MinValue, item.RemainingUnits);
        Equal(5, item.LastProcessedDay);
        Equal(StorageMode.Frozen, item.StorageLabel);
    }

    private static void MaximumDay()
    {
        var item = ShelfLifeState.CreateNew(int.MaxValue, int.MaxValue - 1);
        Equal(1, item.AdvanceToDay(int.MaxValue, _ => StorageMode.Ambient));
        Equal(int.MaxValue * 100L - 100, item.RemainingUnits);
        Equal(int.MaxValue, item.LastProcessedDay);
        Equal(0, item.AdvanceToDay(int.MaxValue, null));
    }

    private static void Equal<T>(T expected, T actual)
    {
        assertions++;
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"Expected {expected}, got {actual}.");
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        assertions++;
        try { action(); }
        catch (T) { return; }
        throw new Exception("Expected exception " + typeof(T).Name + ".");
    }
}

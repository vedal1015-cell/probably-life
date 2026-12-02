using System;

namespace ProbablyStolen.ShelfLife.Core
{
    /// <summary>
    /// Serializable values for one item. The game adapter owns persistence and item identity.
    /// Day numbers must come from the current save, never from the operating-system clock.
    /// </summary>
    public sealed class ShelfLifeState
    {
        public int? TotalDays { get; }
        public bool IsPermanent => !TotalDays.HasValue;
        public long RemainingUnits { get; private set; }
        public int LastProcessedDay { get; private set; }

        /// <summary>Last processed night's storage. Ambient means no cold-storage label.</summary>
        public StorageMode StorageLabel { get; private set; }

        /// <summary>Null follows actual freshness; a value represents a deliberately printed label.</summary>
        public Freshness? PrintedLabel { get; private set; }

        /// <summary>Restore persisted values without making an item fresh again on load.</summary>
        public ShelfLifeState(int? totalDays, long remainingUnits, int lastProcessedDay,
            StorageMode storageLabel = StorageMode.Ambient, Freshness? printedLabel = null)
        {
            ShelfLifeRules.ValidateTotalDays(totalDays);
            if (lastProcessedDay < 0) throw new ArgumentOutOfRangeException(nameof(lastProcessedDay));
            ShelfLifeRules.DailyDecay(storageLabel); // Validate even if the item is permanent.
            if (printedLabel.HasValue) ShelfLifeRules.ValidateFreshness(printedLabel.Value);

            TotalDays = totalDays;
            RemainingUnits = totalDays.HasValue ? remainingUnits : 0;
            LastProcessedDay = lastProcessedDay;
            StorageLabel = storageLabel;
            PrintedLabel = printedLabel;
        }

        public static ShelfLifeState CreateNew(int? totalDays, int currentDay)
        {
            ShelfLifeRules.ValidateTotalDays(totalDays);
            return new ShelfLifeState(totalDays, totalDays.GetValueOrDefault() * 100L, currentDay);
        }

        public Freshness GetActualFreshness(bool zeroIsExpired = false)
        {
            return ShelfLifeRules.GetFreshness(TotalDays, RemainingUnits, zeroIsExpired);
        }

        public Freshness GetVisibleFreshness(bool zeroIsExpired = false)
        {
            return PrintedLabel ?? GetActualFreshness(zeroIsExpired);
        }

        public Freshness GetCustomerFreshness(bool isImpostor, CustomerDistrict district, bool isChef,
            bool zeroIsExpired = false)
        {
            return ShelfLifeRules.CanRecognizeAlteredLabel(isImpostor, district, isChef)
                ? GetActualFreshness(zeroIsExpired)
                : GetVisibleFreshness(zeroIsExpired);
        }

        public bool HasAlteredLabel(bool zeroIsExpired = false)
        {
            return PrintedLabel.HasValue && PrintedLabel.Value != GetActualFreshness(zeroIsExpired);
        }

        public void PrintLabel(Freshness freshness)
        {
            ShelfLifeRules.ValidateFreshness(freshness);
            PrintedLabel = freshness;
        }

        public void ClearPrintedLabel()
        {
            PrintedLabel = null;
        }

        public decimal GetCalorieMultiplier(bool zeroIsExpired = false)
        {
            return ShelfLifeRules.CalorieMultiplier(GetActualFreshness(zeroIsExpired));
        }

        public string GetShelfLifeLine()
        {
            return IsPermanent ? "保质期：永久" : "保质期：" + ShelfLifeRules.GetDisplayedDays(RemainingUnits) + "天";
        }

        /// <summary>
        /// Advance once per unprocessed night. The resolver receives the day on which that night ends.
        /// The adapter must supply each missed night's actual storage; current storage cannot reconstruct history.
        /// Repeated calls for the same or an earlier day have no effect (e.g. duplicate hooks).
        /// </summary>
        public int AdvanceToDay(int currentDay, Func<int, StorageMode> storageForNightEndingOnDay)
        {
            if (currentDay < 0) throw new ArgumentOutOfRangeException(nameof(currentDay));
            if (currentDay <= LastProcessedDay) return 0;
            if (storageForNightEndingOnDay == null)
                throw new ArgumentNullException(nameof(storageForNightEndingOnDay));

            int processed = 0;
            while (LastProcessedDay < currentDay)
            {
                int nextDay = LastProcessedDay + 1;
                StorageMode storage = storageForNightEndingOnDay(nextDay);
                int decay = ShelfLifeRules.DailyDecay(storage);
                long remaining = IsPermanent ? RemainingUnits : checked(RemainingUnits - decay);

                // Commit a whole day only after validation succeeds; retry resumes at the first uncommitted day.
                RemainingUnits = remaining;
                StorageLabel = storage;
                LastProcessedDay = nextDay;
                processed++;
            }
            return processed;
        }
    }
}

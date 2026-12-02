using System;

namespace ProbablyStolen.ShelfLife.Core
{
    public enum Freshness
    {
        Fresh,
        Normal,
        NearExpiry,
        Expired
    }

    public enum StorageMode
    {
        Ambient,
        Refrigerated,
        Frozen
    }

    public enum CustomerDistrict
    {
        Other,
        Lower,
        Upper
    }

    /// <summary>Pure rules. One unit of remaining life is one hundredth of a day.</summary>
    public static class ShelfLifeRules
    {
        public const int UnitsPerDay = 100;

        public static int DailyDecay(StorageMode storage)
        {
            switch (storage)
            {
                case StorageMode.Ambient: return 100;
                case StorageMode.Refrigerated: return 33;
                case StorageMode.Frozen: return 0;
                default: throw new ArgumentOutOfRangeException(nameof(storage));
            }
        }

        /// <param name="totalDays">Null means permanent; otherwise strictly positive.</param>
        /// <param name="zeroIsExpired">Pending policy: false keeps exactly zero in NearExpiry.</param>
        public static Freshness GetFreshness(int? totalDays, long remainingUnits, bool zeroIsExpired = false)
        {
            ValidateTotalDays(totalDays);
            if (!totalDays.HasValue) return Freshness.Fresh;
            if (remainingUnits < 0 || (zeroIsExpired && remainingUnits == 0)) return Freshness.Expired;

            // Compare integer units directly; thresholds are exact even for short shelf lives.
            if (remainingUnits >= totalDays.Value * 90L) return Freshness.Fresh;
            if (remainingUnits <= totalDays.Value * 40L) return Freshness.NearExpiry;
            return Freshness.Normal;
        }

        /// <summary>Ceiling division, including negative remaining life (-0.33 days displays 0).</summary>
        public static long GetDisplayedDays(long remainingUnits)
        {
            long days = remainingUnits / UnitsPerDay;
            return remainingUnits % UnitsPerDay > 0 ? days + 1 : days;
        }

        public static decimal PriceMultiplier(Freshness freshness)
        {
            switch (freshness)
            {
                case Freshness.Fresh: return 1.30m;
                case Freshness.Normal: return 1.00m;
                case Freshness.NearExpiry: return 0.80m;
                case Freshness.Expired: return 0.20m;
                default: throw new ArgumentOutOfRangeException(nameof(freshness));
            }
        }

        public static decimal CalorieMultiplier(Freshness actualFreshness)
        {
            switch (actualFreshness)
            {
                case Freshness.Fresh:
                case Freshness.Normal: return 1.00m;
                case Freshness.NearExpiry:
                case Freshness.Expired: return 0.60m;
                default: throw new ArgumentOutOfRangeException(nameof(actualFreshness));
            }
        }

        public static bool CanRecognizeAlteredLabel(bool isImpostor, CustomerDistrict district, bool isChef)
        {
            return !isImpostor &&
                   (district == CustomerDistrict.Lower || (district == CustomerDistrict.Upper && isChef));
        }

        public static string GetLabel(Freshness freshness)
        {
            switch (freshness)
            {
                case Freshness.Fresh: return "新鲜";
                case Freshness.Normal: return "正常";
                case Freshness.NearExpiry: return "临期";
                case Freshness.Expired: return "已过期";
                default: throw new ArgumentOutOfRangeException(nameof(freshness));
            }
        }

        public static string GetStorageLabel(StorageMode storage)
        {
            switch (storage)
            {
                case StorageMode.Ambient: return null;
                case StorageMode.Refrigerated: return "冷藏";
                case StorageMode.Frozen: return "冷冻";
                default: throw new ArgumentOutOfRangeException(nameof(storage));
            }
        }

        internal static void ValidateTotalDays(int? totalDays)
        {
            if (totalDays.HasValue && totalDays.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(totalDays), "Use null for permanent items.");
        }

        internal static void ValidateFreshness(Freshness freshness)
        {
            if (freshness < Freshness.Fresh || freshness > Freshness.Expired)
                throw new ArgumentOutOfRangeException(nameof(freshness));
        }
    }
}

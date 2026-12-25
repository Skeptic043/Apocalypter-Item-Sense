using System;

namespace ItemSense.Core
{
    internal enum SenseCategory
    {
        General = 0,
        Weapon = 1,
        Ammo = 2,
        Food = 3,
        Liquid = 4,
        Container = 5,
        VehiclePart = 6,
        Repair = 7,
        Carcass = 8,
        Medical = 9,
        Armor = 10,
        Gear = 11
    }

    internal static class SenseCategoryInfo
    {
        // Ordered to match the README group table.
        public static readonly SenseCategory[] CycleOrder =
        {
            SenseCategory.Weapon,
            SenseCategory.Ammo,
            SenseCategory.Food,
            SenseCategory.Medical,
            SenseCategory.Armor,
            SenseCategory.Gear,
            SenseCategory.Liquid,
            SenseCategory.Container,
            SenseCategory.VehiclePart,
            SenseCategory.Repair,
            SenseCategory.Carcass,
            SenseCategory.General
        };

        public static string GetDisplayName(SenseCategory category)
        {
            switch (category)
            {
                case SenseCategory.Weapon: return "Weapons";
                case SenseCategory.Ammo: return "Ammo";
                case SenseCategory.Food: return "Food";
                case SenseCategory.Medical: return "Medical";
                case SenseCategory.Armor: return "Armor";
                case SenseCategory.Gear: return "Gear";
                case SenseCategory.Liquid: return "Fuel and liquids";
                case SenseCategory.Container: return "Backpacks and storage";
                case SenseCategory.VehiclePart: return "Vehicle parts";
                case SenseCategory.Repair: return "Repair items";
                case SenseCategory.Carcass: return "Carcasses";
                default: return "General";
            }
        }

        // Cycles All (null) -> each enabled category in CycleOrder -> All (null).
        public static SenseCategory? NextFilter(SenseCategory? current, Func<SenseCategory, bool> isEnabled)
        {
            int startIndex = -1;
            if (current.HasValue)
            {
                for (int i = 0; i < CycleOrder.Length; i++)
                {
                    if (CycleOrder[i] == current.Value)
                    {
                        startIndex = i;
                        break;
                    }
                }
            }

            for (int i = startIndex + 1; i < CycleOrder.Length; i++)
            {
                SenseCategory candidate = CycleOrder[i];
                if (isEnabled == null || isEnabled(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }
    }
}

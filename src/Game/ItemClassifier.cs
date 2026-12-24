using System;
using System.Collections.Generic;
using ItemSense.Core;

namespace ItemSense.Game
{
    internal static class ItemClassifier
    {
        // The game gives these no distinguishing tag or FSM, so they are recognized by prefab name.
        private static readonly string[] MedicalNames = { "bandage", "first_aid", "sanity_pills" };
        private static readonly string[] StorageNames = { "crate_", "box_cardboard" };
        private static readonly string[] GearNames =
        {
            "flashlight", "binocular", "bedroll", "gasoline_stove", "tin_can_light", "tin_can_nuts",
            "dew_collector", "maggot_farm", "cassette_"
        };

        public static SenseCategory Classify(string tag, ICollection<string> fsmNames, string objectName = null)
        {
            bool hasFood = Has(fsmNames, "Food") || Has(fsmNames, "Cook");

            // Catch all *_Dead animal/human bodies (including ones carrying Bodypart FSMs) while keeping cookable small critters as Food.
            if (tag == "Carcass" || Has(fsmNames, "Carcasse") || (SenseMath.IsDeadBodyName(objectName) && !hasFood))
            {
                return SenseCategory.Carcass;
            }

            if (NameStartsWith(objectName, MedicalNames))
            {
                return SenseCategory.Medical;
            }

            if (Has(fsmNames, "Armor") || NameStartsWith(objectName, "bodyarmor"))
            {
                return SenseCategory.Armor;
            }

            if (NameStartsWith(objectName, StorageNames))
            {
                return SenseCategory.Container;
            }

            if (NameStartsWith(objectName, GearNames))
            {
                return SenseCategory.Gear;
            }

            // Trophies share the loose vehicle part tag because they mount the same way.
            if (NameStartsWith(objectName, "trophy_"))
            {
                return SenseCategory.General;
            }

            if (tag == "vehPartRemoved" || IsBoltedVehiclePart(tag) || Has(fsmNames, "vehPart_Attach") || Has(fsmNames, "Bodypart"))
            {
                return SenseCategory.VehiclePart;
            }

            // Grenades carry the Ammo FSM, but unlike real ammo they explode.
            if (Has(fsmNames, "weaponType") || Has(fsmNames, "Weapon") || Has(fsmNames, "Shoot")
                || (Has(fsmNames, "Ammo") && Has(fsmNames, "Explosion")))
            {
                return SenseCategory.Weapon;
            }

            if (Has(fsmNames, "Ammo") || Has(fsmNames, "IDAmmo"))
            {
                return SenseCategory.Ammo;
            }

            if (Has(fsmNames, "Repairbox") || Has(fsmNames, "UseRepair") || NameStartsWith(objectName, "Toolbox"))
            {
                return SenseCategory.Repair;
            }

            if (Has(fsmNames, "Capacity"))
            {
                return SenseCategory.Container;
            }

            if (Has(fsmNames, "UseCan") || Has(fsmNames, "LiquidAmount")
                || tag == "Gasoline" || tag == "Diesel" || tag == "MotorOil" || tag == "Water")
            {
                return SenseCategory.Liquid;
            }

            return hasFood ? SenseCategory.Food : SenseCategory.General;
        }

        public static bool IsBoltedVehiclePart(string tag)
        {
            return string.Equals(tag, "vehPart", StringComparison.Ordinal);
        }

        private static bool Has(ICollection<string> fsmNames, string name)
        {
            return fsmNames != null && fsmNames.Contains(name);
        }

        private static bool NameStartsWith(string objectName, params string[] prefixes)
        {
            if (string.IsNullOrEmpty(objectName))
            {
                return false;
            }

            for (int i = 0; i < prefixes.Length; i++)
            {
                if (objectName.StartsWith(prefixes[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

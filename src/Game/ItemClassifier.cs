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

        // Loose-detection keyword tables (only consulted when exact API and vanilla rules return General).
        private static readonly HashSet<string> LooseSkipTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "empty", "explode", "exploded", "explosion", "trophy", "bud", "plant"
        };

        private static readonly HashSet<string> LooseCarcassTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "carcass", "carcasse", "corpse", "cadaver"
        };

        private static readonly HashSet<string> LooseMedicalTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "medkit", "medpack", "bandage", "bandages", "firstaid", "aidkit", "pills", "pill",
            "medicine", "syringe", "morphine", "painkiller", "painkillers", "antidote", "splint",
            "tourniquet", "salve", "stim", "stimpack", "meds", "healthkit", "medbag",
            "cigar", "cigars", "cigarette", "cigarettes", "smoke", "smokes", "joint", "weed"
        };

        private static readonly HashSet<string> LooseArmorTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "armor", "armour", "bodyarmor", "armorplate", "kevlar", "vest", "platecarrier",
            "helmet", "ballistic", "cuirass"
        };

        // Explicit ammo words are checked before weapon words so "Shotgun_Shells" or "Rifle_Ammo" classify as Ammo.
        private static readonly HashSet<string> LooseExplicitAmmoTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ammo", "ammunition", "bullet", "bullets", "cartridge", "cartridges", "round", "rounds",
            "shell", "shells", "buckshot", "slug", "slugs", "magazine", "mag", "arrow", "arrows"
        };

        private static readonly HashSet<string> LooseWeaponTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "weapon", "gun", "pistol", "revolver", "rifle", "carbine", "shotgun", "smg", "lmg",
            "sniper", "crossbow", "bow", "machete", "knife", "dagger", "blade", "sword", "axe",
            "hatchet", "crowbar", "grenade", "frag", "molotov", "dynamite", "launcher",
            "flamethrower", "ak", "akm", "ak47", "ak74", "m16", "m16a1", "m4", "ar15", "glock",
            "mp5", "uzi", "katana", "spear", "shiv", "blastlance"
        };

        // Caliber-only tokens are checked after weapon words so "9mm_Pistol" stays Weapon while "9mm_Box" becomes Ammo.
        private static readonly HashSet<string> LooseCaliberTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "9mm", "556mm", "56mm", "762mm", "62mm", "12gauge", "20gauge", "45acp", "308win", "3006", "caliber"
        };

        private static readonly HashSet<string> LooseRepairTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "repair", "repairbox", "repairkit", "toolbox", "toolkit", "wrench", "spanner",
            "welder", "blowtorch", "screwdriver", "hammer", "ducttape", "patchkit", "ratchet", "pliers"
        };

        private static readonly HashSet<string> LooseGearTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "flashlight", "torch", "lantern", "headlamp", "battery", "batteries", "binocular",
            "binoculars", "bedroll", "sleepingbag", "tent", "stove", "campstove", "cassette",
            "radio", "walkie", "compass", "gps", "lighter", "matches", "flare", "flares",
            "nvg", "goggles", "nuts", "currency", "money", "collector", "gasmask", "lockpick", "keycard"
        };

        private static readonly HashSet<string> LooseContainerTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "backpack", "rucksack", "duffel", "satchel", "crate", "chest", "footlocker", "locker",
            "pouch", "briefcase", "suitcase", "container", "storage", "cardboard", "box"
        };

        private static readonly HashSet<string> LooseLiquidTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "gasoline", "diesel", "petrol", "fuel", "oil", "motoroil", "coolant", "antifreeze",
            "water", "jerrycan", "fuelcan", "canister", "canteen", "kerosene", "propane", "liquid"
        };

        private static readonly HashSet<string> LooseVehiclePartTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "engine", "motor", "radiator", "wheel", "tire", "tyre", "bumper", "hood", "bonnet",
            "trunk", "fender", "spoiler", "exhaust", "muffler", "turbo", "turbocharger",
            "supercharger", "carburetor", "alternator", "sparkplug", "transmission", "gearbox",
            "gearlever", "shifter", "steeringwheel", "windshield", "windscreen", "headlight",
            "taillight", "chassis", "axle", "suspension", "liftkit", "roofrack", "rollcage",
            "seat", "door", "gauge", "speedo", "speedometer", "tachometer", "clutch", "brake",
            "brakes", "drivetrain", "differential", "piston", "intake", "manifold", "vehpart"
        };

        private static readonly HashSet<string> LooseFoodTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "food", "ration", "rations", "mre", "meat", "steak", "jerky", "bacon", "sausage",
            "fish", "soup", "stew", "beans", "corn", "bread", "cracker", "crackers", "biscuit",
            "biscuits", "cookie", "cookies", "chocolate", "candy", "snack", "chips", "cereal",
            "pasta", "noodles", "rice", "fruit", "apple", "orange", "banana", "berry", "berries",
            "potato", "carrot", "mushroom", "cheese", "milk", "egg", "eggs", "honey", "jam",
            "dogfood", "catfood", "canned", "cooked", "drink", "soda", "cola", "juice", "coffee",
            "tea", "beer", "whiskey", "vodka", "wine", "alcohol", "booze", "meal", "pizza",
            "burger", "sandwich", "pie", "cake"
        };

        public static SenseCategory Classify(string tag, ICollection<string> fsmNames, string objectName = null)
        {
            return Classify(tag, fsmNames, objectName, null, null);
        }

        public static SenseCategory Classify(
            string tag,
            ICollection<string> fsmNames,
            string objectName,
            string displayName,
            ICollection<string> extraHints = null)
        {
            bool hasFood = Has(fsmNames, "Food") || Has(fsmNames, "Cook");

            // Catch all *_Dead animal/human bodies (including ones carrying Bodypart FSMs) while keeping cookable small critters as Food.
            if (tag == "Carcass" || Has(fsmNames, "Carcasse") || (SenseMath.IsDeadBodyName(objectName) && !hasFood))
            {
                return SenseCategory.Carcass;
            }

            if (Has(fsmNames, "Smoke") || NameStartsWith(objectName, MedicalNames))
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

            if (hasFood)
            {
                return SenseCategory.Food;
            }

            return ClassifyLoose(objectName, displayName, fsmNames, extraHints);
        }

        // Conservative keyword fallback for non-vanilla items that lack vanilla tags/FSMs.
        // Only runs once on cache misses for items that would otherwise land in General.
        internal static SenseCategory ClassifyLoose(
            string objectName,
            string displayName,
            ICollection<string> fsmNames,
            ICollection<string> extraHints = null)
        {
            var tokens = new List<string>(16);
            CollectTokens(objectName, tokens);
            CollectTokens(displayName, tokens);

            if (tokens.Count > 0 && HasAny(tokens, LooseSkipTokens))
            {
                return SenseCategory.General;
            }

            if (fsmNames != null)
            {
                foreach (string fsm in fsmNames)
                {
                    CollectTokens(fsm, tokens);
                }
            }

            if (extraHints != null)
            {
                foreach (string hint in extraHints)
                {
                    CollectTokens(hint, tokens);
                }
            }

            if (tokens.Count == 0)
            {
                return SenseCategory.General;
            }

            if (HasAny(tokens, LooseCarcassTokens)) return SenseCategory.Carcass;
            if (HasAny(tokens, LooseMedicalTokens) || HasAdjacentPair(tokens, "first", "aid")) return SenseCategory.Medical;
            if (HasAny(tokens, LooseArmorTokens)) return SenseCategory.Armor;
            if (HasAny(tokens, LooseExplicitAmmoTokens)) return SenseCategory.Ammo;
            if (HasAny(tokens, LooseWeaponTokens)) return SenseCategory.Weapon;
            if (HasAny(tokens, LooseCaliberTokens)
                || HasAdjacentPair(tokens, "12", "gauge")
                || HasAdjacentPair(tokens, "20", "gauge")) return SenseCategory.Ammo;
            if (HasAny(tokens, LooseRepairTokens)) return SenseCategory.Repair;
            if (HasAny(tokens, LooseGearTokens) || HasAdjacentPair(tokens, "sleeping", "bag")) return SenseCategory.Gear;
            if (HasAny(tokens, LooseContainerTokens)) return SenseCategory.Container;
            if (HasAny(tokens, LooseLiquidTokens)) return SenseCategory.Liquid;
            if (HasAny(tokens, LooseVehiclePartTokens)) return SenseCategory.VehiclePart;
            if (HasAny(tokens, LooseFoodTokens)) return SenseCategory.Food;

            return SenseCategory.General;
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

        private static bool HasAny(List<string> tokens, HashSet<string> table)
        {
            for (int i = 0; i < tokens.Count; i++)
            {
                if (table.Contains(tokens[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasAdjacentPair(List<string> tokens, string first, string second)
        {
            for (int i = 0; i + 1 < tokens.Count; i++)
            {
                if (string.Equals(tokens[i], first, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(tokens[i + 1], second, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static void CollectTokens(string text, List<string> tokens)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            int endLimit = text.IndexOf("(Clone)", StringComparison.OrdinalIgnoreCase);
            if (endLimit < 0)
            {
                endLimit = text.Length;
            }

            int start = -1;
            for (int i = 0; i <= endLimit; i++)
            {
                bool inRange = i < endLimit;
                char c = inRange ? text[i] : '\0';
                bool isAlnum = inRange && char.IsLetterOrDigit(c);

                if (!isAlnum)
                {
                    if (start >= 0)
                    {
                        AddToken(text, start, i - start, tokens);
                        start = -1;
                    }
                    continue;
                }

                if (start < 0)
                {
                    start = i;
                    continue;
                }

                // Split CamelCase boundaries (e.g. "CustomMedkit" -> "Custom", "Medkit", "9mmPistol" -> "9mm", "Pistol").
                char prev = text[i - 1];
                bool camelSplit = (char.IsLower(prev) && char.IsUpper(c))
                    || (char.IsUpper(prev) && char.IsUpper(c) && i + 1 < endLimit && char.IsLower(text[i + 1]))
                    || (char.IsDigit(prev) && char.IsUpper(c));

                if (camelSplit)
                {
                    AddToken(text, start, i - start, tokens);
                    start = i;
                }
            }
        }

        private static void AddToken(string text, int start, int length, List<string> tokens)
        {
            if (length < 2)
            {
                return;
            }

            string token = text.Substring(start, length);
            tokens.Add(token);

            // Also strip trailing digits on alpha-led tokens (e.g. "Medkit2" -> "Medkit") so numbered variants match.
            if (char.IsLetter(token[0]) && char.IsDigit(token[token.Length - 1]))
            {
                int trimLen = token.Length;
                while (trimLen > 0 && char.IsDigit(token[trimLen - 1]))
                {
                    trimLen--;
                }

                if (trimLen >= 2)
                {
                    tokens.Add(token.Substring(0, trimLen));
                }
            }
        }
    }
}

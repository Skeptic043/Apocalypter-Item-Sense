using System;
using ItemSense.Core;
using UnityEngine;

namespace ItemSense
{
    /// <summary>
    /// Public API for other mods to classify custom items into Item Sense's 12 built-in groups.
    /// All methods use primitive and Unity types so callers can bind via soft dependency or reflection.
    /// </summary>
    public static class ItemSenseApi
    {
        public const int ApiVersion = 1;

        public const string General = "General";
        public const string Weapons = "Weapons";
        public const string Ammo = "Ammo";
        public const string Food = "Food";
        public const string Medical = "Medical";
        public const string Armor = "Armor";
        public const string Gear = "Gear";
        public const string Liquids = "Fuel and liquids";
        public const string Containers = "Backpacks and storage";
        public const string VehicleParts = "Vehicle parts";
        public const string Repair = "Repair items";
        public const string Carcasses = "Carcasses";

        /// <summary>
        /// Returns the 12 built-in group names supported by Item Sense.
        /// </summary>
        public static string[] GetGroupNames()
        {
            string[] copy = new string[ItemSenseRegistry.CanonicalGroupNames.Length];
            Array.Copy(ItemSenseRegistry.CanonicalGroupNames, copy, copy.Length);
            return copy;
        }

        /// <summary>
        /// Returns true when the given group name matches one of Item Sense's 12 built-in groups.
        /// </summary>
        public static bool IsValidGroup(string group)
        {
            return ItemSenseRegistry.TryParseGroup(group, out _);
        }

        /// <summary>
        /// Assigns a prefab or GameObject name (ignoring any "(Clone)" suffix) to one of the 12 groups.
        /// </summary>
        public static bool RegisterItem(string prefabName, string group)
        {
            return RegisterItem(prefabName, group, null);
        }

        /// <summary>
        /// Assigns a prefab or GameObject name (ignoring any "(Clone)" suffix) to one of the 12 groups,
        /// with an optional display name for the floating label.
        /// </summary>
        public static bool RegisterItem(string prefabName, string group, string displayName)
        {
            if (!ItemSenseRegistry.TryParseGroup(group, out SenseCategory category))
            {
                return false;
            }

            return ItemSenseRegistry.RegisterItem(prefabName, category, displayName);
        }

        /// <summary>
        /// Removes a previously registered exact item rule.
        /// </summary>
        public static bool UnregisterItem(string prefabName)
        {
            return ItemSenseRegistry.UnregisterItem(prefabName);
        }

        /// <summary>
        /// Assigns all items whose name starts with <paramref name="namePrefix"/> to one of the 12 groups.
        /// Longer prefixes take precedence over shorter ones.
        /// </summary>
        public static bool RegisterPrefix(string namePrefix, string group)
        {
            if (!ItemSenseRegistry.TryParseGroup(group, out SenseCategory category))
            {
                return false;
            }

            return ItemSenseRegistry.RegisterPrefix(namePrefix, category);
        }

        /// <summary>
        /// Removes a previously registered prefix rule.
        /// </summary>
        public static bool UnregisterPrefix(string namePrefix)
        {
            return ItemSenseRegistry.UnregisterPrefix(namePrefix);
        }

        /// <summary>
        /// Prevents items with the given prefab or GameObject name from being highlighted.
        /// </summary>
        public static bool IgnoreItem(string prefabName)
        {
            return ItemSenseRegistry.IgnoreItem(prefabName);
        }

        /// <summary>
        /// Removes an ignore rule added with <see cref="IgnoreItem"/>.
        /// </summary>
        public static bool UnignoreItem(string prefabName)
        {
            return ItemSenseRegistry.UnignoreItem(prefabName);
        }

        /// <summary>
        /// Registers a live GameObject instance into one of the 12 groups (works even if not on layer 9).
        /// Destroyed objects are pruned automatically.
        /// </summary>
        public static bool RegisterObject(GameObject target, string group)
        {
            return RegisterObject(target, group, null);
        }

        /// <summary>
        /// Registers a live GameObject instance into one of the 12 groups with an optional display name
        /// (works even if not on layer 9). Destroyed objects are pruned automatically.
        /// </summary>
        public static bool RegisterObject(GameObject target, string group, string displayName)
        {
            if (!ItemSenseRegistry.TryParseGroup(group, out SenseCategory category))
            {
                return false;
            }

            return ItemSenseRegistry.RegisterObject(target, category, displayName);
        }

        /// <summary>
        /// Removes a live GameObject registration added with <see cref="RegisterObject"/>.
        /// </summary>
        public static bool UnregisterObject(GameObject target)
        {
            return ItemSenseRegistry.UnregisterObject(target);
        }

        /// <summary>
        /// Registers a custom classifier callback invoked once per newly discovered item during a pulse.
        /// Return a built-in group name to classify, "Ignore" to hide the item, or null/empty to fall through.
        /// </summary>
        public static bool RegisterClassifier(Func<GameObject, string> classifier)
        {
            return ItemSenseRegistry.RegisterClassifier(classifier);
        }

        /// <summary>
        /// Removes a classifier callback added with <see cref="RegisterClassifier"/>.
        /// </summary>
        public static bool UnregisterClassifier(Func<GameObject, string> classifier)
        {
            return ItemSenseRegistry.UnregisterClassifier(classifier);
        }
    }
}

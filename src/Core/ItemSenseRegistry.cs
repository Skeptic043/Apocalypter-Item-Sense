using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace ItemSense.Core
{
    internal sealed class RegisteredItemRule
    {
        public SenseCategory Category;
        public string DisplayName;
    }

    internal sealed class RegisteredPrefixRule
    {
        public string Prefix;
        public SenseCategory Category;
    }

    internal sealed class RegisteredObjectRule
    {
        public GameObject Target;
        public SenseCategory Category;
        public string DisplayName;
    }

    internal static class ItemSenseRegistry
    {
        internal static readonly string[] CanonicalGroupNames =
        {
            "General",
            "Weapons",
            "Ammo",
            "Food",
            "Fuel and liquids",
            "Backpacks and storage",
            "Vehicle parts",
            "Repair items",
            "Carcasses",
            "Medical",
            "Armor",
            "Gear"
        };

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, RegisteredItemRule> ExactItems =
            new Dictionary<string, RegisteredItemRule>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<RegisteredPrefixRule> Prefixes = new List<RegisteredPrefixRule>();
        private static readonly HashSet<string> IgnoredItems =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, RegisteredObjectRule> Objects =
            new Dictionary<int, RegisteredObjectRule>();
        private static readonly List<Func<GameObject, string>> Classifiers =
            new List<Func<GameObject, string>>();

        private static int _version;
        private static int _registeredObjectCount;
        private static int _classifierCount;
        private static int _ignoredCount;
        private static int _nameRuleCount;

        public static int Version => Volatile.Read(ref _version);
        public static bool HasRegisteredObjects => Volatile.Read(ref _registeredObjectCount) > 0;
        public static bool HasClassifiers => Volatile.Read(ref _classifierCount) > 0;
        public static bool HasIgnoredItems => Volatile.Read(ref _ignoredCount) > 0;
        public static bool HasNameRules => Volatile.Read(ref _nameRuleCount) > 0;

        public static string NormalizePrefabName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return null;
            }

            string trimmed = rawName.Trim();
            int cloneIdx = trimmed.IndexOf("(Clone)", StringComparison.OrdinalIgnoreCase);
            if (cloneIdx >= 0)
            {
                trimmed = trimmed.Substring(0, cloneIdx).Trim();
            }

            return trimmed.Length > 0 ? trimmed : null;
        }

        public static bool IsIgnoreToken(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string key = NormalizeGroupKey(value);
            return key == "ignore" || key == "none" || key == "skip" || key == "exclude";
        }

        public static bool TryParseGroup(string group, out SenseCategory category)
        {
            category = SenseCategory.General;
            if (string.IsNullOrWhiteSpace(group))
            {
                return false;
            }

            switch (NormalizeGroupKey(group))
            {
                case "general":
                    category = SenseCategory.General;
                    return true;
                case "weapon":
                case "weapons":
                    category = SenseCategory.Weapon;
                    return true;
                case "ammo":
                case "ammunition":
                    category = SenseCategory.Ammo;
                    return true;
                case "food":
                    category = SenseCategory.Food;
                    return true;
                case "liquid":
                case "liquids":
                case "fuel":
                case "fuelandliquids":
                    category = SenseCategory.Liquid;
                    return true;
                case "container":
                case "containers":
                case "storage":
                case "backpack":
                case "backpacks":
                case "backpacksandstorage":
                    category = SenseCategory.Container;
                    return true;
                case "vehiclepart":
                case "vehicleparts":
                case "part":
                case "parts":
                    category = SenseCategory.VehiclePart;
                    return true;
                case "repair":
                case "repairitem":
                case "repairitems":
                    category = SenseCategory.Repair;
                    return true;
                case "carcass":
                case "carcasses":
                    category = SenseCategory.Carcass;
                    return true;
                case "medical":
                case "med":
                case "meds":
                case "medicine":
                    category = SenseCategory.Medical;
                    return true;
                case "armor":
                case "armour":
                    category = SenseCategory.Armor;
                    return true;
                case "gear":
                    category = SenseCategory.Gear;
                    return true;
                default:
                    return false;
            }
        }

        public static bool RegisterItem(string prefabName, SenseCategory category, string displayName)
        {
            string key = NormalizePrefabName(prefabName);
            if (key == null)
            {
                return false;
            }

            string cleanDisplay = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
            lock (Sync)
            {
                IgnoredItems.Remove(key);
                ExactItems[key] = new RegisteredItemRule
                {
                    Category = category,
                    DisplayName = cleanDisplay
                };
                UpdateCountsAndBumpLocked();
            }

            return true;
        }

        public static bool UnregisterItem(string prefabName)
        {
            string key = NormalizePrefabName(prefabName);
            if (key == null)
            {
                return false;
            }

            lock (Sync)
            {
                if (!ExactItems.Remove(key))
                {
                    return false;
                }

                UpdateCountsAndBumpLocked();
                return true;
            }
        }

        public static bool RegisterPrefix(string namePrefix, SenseCategory category)
        {
            if (string.IsNullOrWhiteSpace(namePrefix))
            {
                return false;
            }

            string clean = namePrefix.Trim();
            lock (Sync)
            {
                for (int i = 0; i < Prefixes.Count; i++)
                {
                    if (string.Equals(Prefixes[i].Prefix, clean, StringComparison.OrdinalIgnoreCase))
                    {
                        Prefixes[i].Category = category;
                        UpdateCountsAndBumpLocked();
                        return true;
                    }
                }

                Prefixes.Add(new RegisteredPrefixRule
                {
                    Prefix = clean,
                    Category = category
                });
                // Longest prefixes match first so specific prefixes override broader ones.
                Prefixes.Sort((a, b) => b.Prefix.Length.CompareTo(a.Prefix.Length));
                UpdateCountsAndBumpLocked();
            }

            return true;
        }

        public static bool UnregisterPrefix(string namePrefix)
        {
            if (string.IsNullOrWhiteSpace(namePrefix))
            {
                return false;
            }

            string clean = namePrefix.Trim();
            lock (Sync)
            {
                for (int i = 0; i < Prefixes.Count; i++)
                {
                    if (string.Equals(Prefixes[i].Prefix, clean, StringComparison.OrdinalIgnoreCase))
                    {
                        Prefixes.RemoveAt(i);
                        UpdateCountsAndBumpLocked();
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool IgnoreItem(string prefabName)
        {
            string key = NormalizePrefabName(prefabName);
            if (key == null)
            {
                return false;
            }

            lock (Sync)
            {
                bool removedExact = ExactItems.Remove(key);
                bool addedIgnore = IgnoredItems.Add(key);
                if (removedExact || addedIgnore)
                {
                    UpdateCountsAndBumpLocked();
                }
            }

            return true;
        }

        public static bool UnignoreItem(string prefabName)
        {
            string key = NormalizePrefabName(prefabName);
            if (key == null)
            {
                return false;
            }

            lock (Sync)
            {
                if (!IgnoredItems.Remove(key))
                {
                    return false;
                }

                UpdateCountsAndBumpLocked();
                return true;
            }
        }

        public static bool RegisterObject(GameObject target, SenseCategory category, string displayName)
        {
            if (!target)
            {
                return false;
            }

            string cleanDisplay = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
            int id = target.GetInstanceID();
            lock (Sync)
            {
                Objects[id] = new RegisteredObjectRule
                {
                    Target = target,
                    Category = category,
                    DisplayName = cleanDisplay
                };
                UpdateCountsAndBumpLocked();
            }

            return true;
        }

        public static bool UnregisterObject(GameObject target)
        {
            if (ReferenceEquals(target, null))
            {
                return false;
            }

            int id = target.GetInstanceID();
            lock (Sync)
            {
                if (!Objects.Remove(id))
                {
                    return false;
                }

                UpdateCountsAndBumpLocked();
                return true;
            }
        }

        public static bool RegisterClassifier(Func<GameObject, string> classifier)
        {
            if (classifier == null)
            {
                return false;
            }

            lock (Sync)
            {
                if (Classifiers.Contains(classifier))
                {
                    return false;
                }

                Classifiers.Add(classifier);
                UpdateCountsAndBumpLocked();
                return true;
            }
        }

        public static bool UnregisterClassifier(Func<GameObject, string> classifier)
        {
            if (classifier == null)
            {
                return false;
            }

            lock (Sync)
            {
                if (!Classifiers.Remove(classifier))
                {
                    return false;
                }

                UpdateCountsAndBumpLocked();
                return true;
            }
        }

        public static bool IsIgnored(string rawObjectName)
        {
            string key = NormalizePrefabName(rawObjectName);
            if (key == null)
            {
                return false;
            }

            lock (Sync)
            {
                return IgnoredItems.Count > 0 && IgnoredItems.Contains(key);
            }
        }

        public static bool TryMatchName(string rawObjectName, out SenseCategory category, out string displayName)
        {
            category = SenseCategory.General;
            displayName = null;

            string key = NormalizePrefabName(rawObjectName);
            if (key == null)
            {
                return false;
            }

            lock (Sync)
            {
                if (IgnoredItems.Count > 0 && IgnoredItems.Contains(key))
                {
                    return false;
                }

                if (ExactItems.Count > 0 && ExactItems.TryGetValue(key, out RegisteredItemRule exact))
                {
                    category = exact.Category;
                    displayName = exact.DisplayName;
                    return true;
                }

                for (int i = 0; i < Prefixes.Count; i++)
                {
                    RegisteredPrefixRule rule = Prefixes[i];
                    if (key.StartsWith(rule.Prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        category = rule.Category;
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool TryGetObject(int instanceId, out RegisteredObjectRule rule)
        {
            lock (Sync)
            {
                return Objects.TryGetValue(instanceId, out rule);
            }
        }

        public static void CopyRegisteredObjects(List<RegisteredObjectRule> destination, List<int> staleIds)
        {
            destination.Clear();
            staleIds.Clear();

            lock (Sync)
            {
                if (Objects.Count == 0)
                {
                    return;
                }

                foreach (KeyValuePair<int, RegisteredObjectRule> kvp in Objects)
                {
                    if (!kvp.Value.Target)
                    {
                        staleIds.Add(kvp.Key);
                    }
                    else
                    {
                        destination.Add(kvp.Value);
                    }
                }

                for (int i = 0; i < staleIds.Count; i++)
                {
                    Objects.Remove(staleIds[i]);
                }

                if (staleIds.Count > 0)
                {
                    Volatile.Write(ref _registeredObjectCount, Objects.Count);
                }
            }
        }

        public static void CopyClassifiers(List<Func<GameObject, string>> destination)
        {
            destination.Clear();
            lock (Sync)
            {
                if (Classifiers.Count > 0)
                {
                    destination.AddRange(Classifiers);
                }
            }
        }

        internal static void ClearForTests()
        {
            lock (Sync)
            {
                ExactItems.Clear();
                Prefixes.Clear();
                IgnoredItems.Clear();
                Objects.Clear();
                Classifiers.Clear();
                UpdateCountsAndBumpLocked();
            }
        }

        private static void UpdateCountsAndBumpLocked()
        {
            Volatile.Write(ref _registeredObjectCount, Objects.Count);
            Volatile.Write(ref _classifierCount, Classifiers.Count);
            Volatile.Write(ref _ignoredCount, IgnoredItems.Count);
            Volatile.Write(ref _nameRuleCount, ExactItems.Count + Prefixes.Count);
            Interlocked.Increment(ref _version);
        }

        private static string NormalizeGroupKey(string value)
        {
            char[] buf = new char[value.Length];
            int len = 0;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsLetterOrDigit(c))
                {
                    buf[len++] = char.ToLowerInvariant(c);
                }
            }

            return new string(buf, 0, len);
        }
    }
}

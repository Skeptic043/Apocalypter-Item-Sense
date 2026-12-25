using System;
using System.Collections.Generic;
using HutongGames.PlayMaker;
using ItemSense.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ItemSense.Game
{
    internal sealed class ApocalypterItemProvider : ISenseProvider
    {
        private const int ItemLayer = 9;
        private const int ItemLayerMask = 1 << ItemLayer;
        private const string GameSceneName = "Game";
        private const string GrabFsmName = "GrabItem";

        private Collider[] _overlapBuffer = new Collider[512];
        private readonly HashSet<int> _seenIds = new HashSet<int>();
        private readonly HashSet<string> _fsmNameScratch = new HashSet<string>();
        private readonly Dictionary<int, SenseItem> _itemCache = new Dictionary<int, SenseItem>(128);
        private readonly HashSet<int> _skippedIds = new HashSet<int>();
        private readonly List<RegisteredObjectRule> _registeredObjectsScratch = new List<RegisteredObjectRule>(16);
        private readonly List<int> _staleObjectIdsScratch = new List<int>(8);
        private readonly List<Func<GameObject, string>> _classifiersScratch = new List<Func<GameObject, string>>(8);
        private readonly List<MonoBehaviour> _behaviourScratch = new List<MonoBehaviour>(16);
        private readonly List<string> _scriptHintScratch = new List<string>(8);

        private bool _inGameScene;
        private FsmGameObject _heldItemVar;
        private int _lastRegistryVersion = -1;

        public void OnSceneLoaded(Scene scene)
        {
            _inGameScene = scene.name == GameSceneName;
            _heldItemVar = null;
            _itemCache.Clear();
            _skippedIds.Clear();

            if (!_inGameScene)
            {
                return;
            }

            PlayMakerFSM[] fsms = UnityEngine.Object.FindObjectsOfType<PlayMakerFSM>(true);
            for (int i = 0; i < fsms.Length; i++)
            {
                PlayMakerFSM fsm = fsms[i];
                if (fsm && fsm.FsmName == GrabFsmName)
                {
                    _heldItemVar = fsm.FsmVariables.FindFsmGameObject("Item");
                    break;
                }
            }
        }

        public bool ShouldSuppress()
        {
            if (!_inGameScene)
            {
                return true;
            }

            bool settingsOpen = ConfigManagerBridge.IsOpen();
            if (Time.timeScale <= 0.001f && !settingsOpen)
            {
                return true;
            }

            // Allow BepInEx Configuration Manager (F1) or Apocasetter (F6) to stay open while adjusting live settings.
            if (Cursor.visible && Cursor.lockState != CursorLockMode.Locked && !settingsOpen)
            {
                return true;
            }

            return false;
        }

        public void Scan(Vector3 origin, float radius, List<SenseItem> results)
        {
            _seenIds.Clear();

            int registryVersion = ItemSenseRegistry.Version;
            if (registryVersion != _lastRegistryVersion)
            {
                _itemCache.Clear();
                _skippedIds.Clear();
                _lastRegistryVersion = registryVersion;
            }

            int count = Physics.OverlapSphereNonAlloc(
                origin,
                radius,
                _overlapBuffer,
                ItemLayerMask,
                QueryTriggerInteraction.Collide);

            if (count == _overlapBuffer.Length && _overlapBuffer.Length < 4096)
            {
                _overlapBuffer = new Collider[_overlapBuffer.Length * 2];
                count = Physics.OverlapSphereNonAlloc(
                    origin,
                    radius,
                    _overlapBuffer,
                    ItemLayerMask,
                    QueryTriggerInteraction.Collide);
            }

            GameObject heldItem = _heldItemVar != null ? _heldItemVar.Value : null;
            bool ignoreBolted = SenseConfig.IgnoreBoltedVehicleParts.Value;
            bool hasRegisteredObjects = ItemSenseRegistry.HasRegisteredObjects;
            bool hasIgnoredItems = ItemSenseRegistry.HasIgnoredItems;
            bool hasNameRules = ItemSenseRegistry.HasNameRules;
            bool hasClassifiers = ItemSenseRegistry.HasClassifiers;
            if (hasClassifiers)
            {
                ItemSenseRegistry.CopyClassifiers(_classifiersScratch);
            }

            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapBuffer[i];
                _overlapBuffer[i] = null;
                if (!col)
                {
                    continue;
                }

                GameObject root = ResolveItemRoot(col.gameObject);
                if (!root || !root.activeInHierarchy)
                {
                    continue;
                }

                int id = root.GetInstanceID();
                if (!_seenIds.Add(id))
                {
                    continue;
                }

                RegisteredObjectRule objectRule = null;
                if (hasRegisteredObjects)
                {
                    ItemSenseRegistry.TryGetObject(id, out objectRule);
                }

                TryAddCandidate(root, id, heldItem, ignoreBolted, objectRule, hasIgnoredItems, hasNameRules, hasClassifiers, results);
            }

            // Include live objects registered through ItemSenseApi even if they are not on layer 9.
            if (hasRegisteredObjects)
            {
                ItemSenseRegistry.CopyRegisteredObjects(_registeredObjectsScratch, _staleObjectIdsScratch);
                float radiusSqr = radius * radius;

                for (int i = 0; i < _registeredObjectsScratch.Count; i++)
                {
                    RegisteredObjectRule rule = _registeredObjectsScratch[i];
                    GameObject target = rule.Target;
                    if (!target || !target.activeInHierarchy)
                    {
                        continue;
                    }

                    if ((target.transform.position - origin).sqrMagnitude > radiusSqr)
                    {
                        continue;
                    }

                    int id = target.GetInstanceID();
                    if (!_seenIds.Add(id))
                    {
                        continue;
                    }

                    TryAddCandidate(target, id, heldItem, ignoreBolted, rule, hasIgnoredItems, hasNameRules, hasClassifiers, results);
                }

                _registeredObjectsScratch.Clear();
                _staleObjectIdsScratch.Clear();
            }

            _classifiersScratch.Clear();
            _fsmNameScratch.Clear();
            _seenIds.Clear();
        }

        private void TryAddCandidate(
            GameObject root,
            int id,
            GameObject heldItem,
            bool ignoreBolted,
            RegisteredObjectRule objectRule,
            bool hasIgnoredItems,
            bool hasNameRules,
            bool hasClassifiers,
            List<SenseItem> results)
        {
            if (heldItem && (root == heldItem || root.transform.IsChildOf(heldItem.transform)))
            {
                return;
            }

            if (objectRule == null && ignoreBolted && ItemClassifier.IsBoltedVehiclePart(root.tag))
            {
                return;
            }

            // Reuse metadata for items already seen during the current pulse so rescans stay cheap.
            if (_itemCache.TryGetValue(id, out SenseItem cached) && cached.GameObject)
            {
                cached.Color = SenseConfig.GetCategoryColor(cached.Category);
                results.Add(cached);
                return;
            }

            if (_skippedIds.Contains(id))
            {
                return;
            }

            if (objectRule == null && hasIgnoredItems && ItemSenseRegistry.IsIgnored(root.name))
            {
                _skippedIds.Add(id);
                return;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(false);
            if (renderers == null || renderers.Length == 0)
            {
                _skippedIds.Add(id);
                return;
            }

            PlayMakerFSM[] fsms = null;
            string displayName = objectRule?.DisplayName;
            SenseCategory category;

            if (objectRule != null)
            {
                category = objectRule.Category;
            }
            else if (TryEvaluateClassifiers(root, hasClassifiers, out category, out bool ignored))
            {
                if (ignored)
                {
                    _skippedIds.Add(id);
                    return;
                }
            }
            else if (hasNameRules && ItemSenseRegistry.TryMatchName(root.name, out category, out string apiDisplayName))
            {
                if (string.IsNullOrEmpty(displayName))
                {
                    displayName = apiDisplayName;
                }
            }
            else
            {
                fsms = root.GetComponents<PlayMakerFSM>();
                _fsmNameScratch.Clear();
                if (fsms != null)
                {
                    for (int f = 0; f < fsms.Length; f++)
                    {
                        if (fsms[f] && !string.IsNullOrEmpty(fsms[f].FsmName))
                        {
                            _fsmNameScratch.Add(fsms[f].FsmName);
                        }
                    }
                }

                if (string.IsNullOrEmpty(displayName))
                {
                    displayName = ItemNameReader.ReadDisplayName(root, fsms);
                }

                category = ItemClassifier.Classify(root.tag, _fsmNameScratch, root.name, displayName);
                if (category == SenseCategory.General)
                {
                    category = ClassifyFromCustomScripts(root, displayName);
                }
            }

            if (string.IsNullOrEmpty(displayName))
            {
                if (fsms == null)
                {
                    fsms = root.GetComponents<PlayMakerFSM>();
                }

                displayName = ItemNameReader.ReadDisplayName(root, fsms);
            }

            var item = new SenseItem
            {
                GameObject = root,
                Transform = root.transform,
                Renderers = renderers,
                DisplayName = displayName,
                Category = category,
                Color = SenseConfig.GetCategoryColor(category),
                DiscoveredAt = -1f
            };

            _itemCache[id] = item;
            results.Add(item);
        }

        private bool TryEvaluateClassifiers(
            GameObject root,
            bool hasClassifiers,
            out SenseCategory category,
            out bool ignored)
        {
            category = SenseCategory.General;
            ignored = false;

            if (!hasClassifiers || _classifiersScratch.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < _classifiersScratch.Count; i++)
            {
                Func<GameObject, string> classifier = _classifiersScratch[i];
                if (classifier == null)
                {
                    continue;
                }

                string result;
                try
                {
                    result = classifier(root);
                }
                catch (Exception ex)
                {
                    ItemSenseRegistry.UnregisterClassifier(classifier);
                    _classifiersScratch[i] = null;
                    Plugin.Log?.LogWarning($"Removed custom ItemSenseApi classifier after exception: {ex.Message}");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(result))
                {
                    continue;
                }

                if (ItemSenseRegistry.IsIgnoreToken(result))
                {
                    ignored = true;
                    return true;
                }

                if (ItemSenseRegistry.TryParseGroup(result, out category))
                {
                    return true;
                }
            }

            return false;
        }

        // Only runs once on cache miss for items that fell all the way through to General.
        private SenseCategory ClassifyFromCustomScripts(GameObject root, string displayName)
        {
            _behaviourScratch.Clear();
            _scriptHintScratch.Clear();
            root.GetComponents(_behaviourScratch);

            for (int i = 0; i < _behaviourScratch.Count; i++)
            {
                MonoBehaviour mb = _behaviourScratch[i];
                if (!mb)
                {
                    continue;
                }

                Type type = mb.GetType();
                string ns = type.Namespace;
                if (!string.IsNullOrEmpty(ns)
                    && (ns.StartsWith("UnityEngine", StringComparison.Ordinal)
                        || ns.StartsWith("HutongGames", StringComparison.Ordinal)
                        || ns.StartsWith("TMPro", StringComparison.Ordinal)
                        || ns.StartsWith("ItemSense", StringComparison.Ordinal)))
                {
                    continue;
                }

                _scriptHintScratch.Add(type.Name);
            }

            _behaviourScratch.Clear();
            if (_scriptHintScratch.Count == 0)
            {
                return SenseCategory.General;
            }

            // Pass object and display names so skip tokens (empty, explode, trophy) still apply.
            SenseCategory loose = ItemClassifier.ClassifyLoose(root.name, displayName, null, _scriptHintScratch);
            _scriptHintScratch.Clear();
            return loose;
        }

        public bool IsItemStillValid(SenseItem item)
        {
            if (item == null || !item.GameObject || !item.GameObject.activeInHierarchy)
            {
                return false;
            }

            GameObject heldItem = _heldItemVar != null ? _heldItemVar.Value : null;
            if (heldItem && (item.GameObject == heldItem || item.Transform.IsChildOf(heldItem.transform)))
            {
                return false;
            }

            if (SenseConfig.IgnoreBoltedVehicleParts.Value
                && ItemClassifier.IsBoltedVehiclePart(item.GameObject.tag)
                && (!ItemSenseRegistry.HasRegisteredObjects || !ItemSenseRegistry.TryGetObject(item.GameObject.GetInstanceID(), out _)))
            {
                return false;
            }

            return true;
        }

        public void Reset()
        {
            _seenIds.Clear();
            _fsmNameScratch.Clear();
            _itemCache.Clear();
            _skippedIds.Clear();
            _registeredObjectsScratch.Clear();
            _staleObjectIdsScratch.Clear();
            _classifiersScratch.Clear();
            _behaviourScratch.Clear();
            _scriptHintScratch.Clear();
        }

        private static GameObject ResolveItemRoot(GameObject go)
        {
            Transform current = go.transform;
            while (current.parent && current.parent.gameObject.layer == ItemLayer)
            {
                current = current.parent;
            }

            return current.gameObject;
        }
    }
}

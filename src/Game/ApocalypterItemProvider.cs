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

        private bool _inGameScene;
        private FsmGameObject _heldItemVar;

        public void OnSceneLoaded(Scene scene)
        {
            _inGameScene = scene.name == GameSceneName;
            _heldItemVar = null;
            _itemCache.Clear();

            if (!_inGameScene)
            {
                return;
            }

            PlayMakerFSM[] fsms = Object.FindObjectsOfType<PlayMakerFSM>(true);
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

            if (Time.timeScale <= 0.001f)
            {
                return true;
            }

            // Allow BepInEx Configuration Manager (F1) to stay open while adjusting live settings.
            if (Cursor.visible && Cursor.lockState != CursorLockMode.Locked && !ConfigManagerBridge.IsOpen())
            {
                return true;
            }

            return false;
        }

        public void Scan(Vector3 origin, float radius, List<SenseItem> results)
        {
            _seenIds.Clear();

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

                if (heldItem && (root == heldItem || root.transform.IsChildOf(heldItem.transform)))
                {
                    continue;
                }

                if (ignoreBolted && ItemClassifier.IsBoltedVehiclePart(root.tag))
                {
                    continue;
                }

                // Reuse metadata for items already seen during the current pulse so rescans stay cheap.
                if (_itemCache.TryGetValue(id, out SenseItem cached) && cached.GameObject)
                {
                    cached.Color = SenseConfig.GetCategoryColor(cached.Category);
                    cached.ScanDistance = Vector3.Distance(origin, cached.Transform.position);
                    results.Add(cached);
                    continue;
                }

                Renderer[] renderers = root.GetComponentsInChildren<Renderer>(false);
                if (renderers == null || renderers.Length == 0)
                {
                    continue;
                }

                PlayMakerFSM[] fsms = root.GetComponents<PlayMakerFSM>();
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

                SenseCategory category = ItemClassifier.Classify(root.tag, _fsmNameScratch, root.name);
                string displayName = ItemNameReader.ReadDisplayName(root, fsms);
                float dist = Vector3.Distance(origin, root.transform.position);

                var item = new SenseItem
                {
                    GameObject = root,
                    Transform = root.transform,
                    Renderers = renderers,
                    DisplayName = displayName,
                    Category = category,
                    Color = SenseConfig.GetCategoryColor(category),
                    ScanDistance = dist,
                    DiscoveredAt = -1f
                };

                _itemCache[id] = item;
                results.Add(item);
            }

            _fsmNameScratch.Clear();
            _seenIds.Clear();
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

            if (SenseConfig.IgnoreBoltedVehicleParts.Value && ItemClassifier.IsBoltedVehiclePart(item.GameObject.tag))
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

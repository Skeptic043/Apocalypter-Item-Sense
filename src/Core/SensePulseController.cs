using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace ItemSense.Core
{
    internal sealed class SensePulseController
    {
        // Exclude Ignore Raycast (2), UI (5), Player (6), and Item (9) so loot piles do not occlude loot behind them.
        private const int OcclusionMask = ~((1 << 2) | (1 << 5) | (1 << 6) | (1 << 9));
        private const float RescanMoveDistSqr = 0.35f * 0.35f;
        private const float RescanIntervalSeconds = 0.2f;
        private const float NewItemFadeInSeconds = 0.25f;

        private readonly ISenseProvider _provider;
        private readonly SenseOutlineRenderer _outlineRenderer;
        private readonly SenseOverlay _overlay;
        private readonly SenseAudio _audio;
        private readonly ManualLogSource _log;

        private readonly List<SenseItem> _activeItems = new List<SenseItem>(64);
        private float[] _alphas = new float[64];
        private float[] _camDistances = new float[64];
        private bool[] _occluded = new bool[64];

        private bool _pulseActive;
        private bool _hasRenderOrigin;
        private SenseCategory? _activeFilter;
        private float _pulseElapsed;
        private float _pulseMaxRadius;
        private Vector3 _pulseOrigin;
        private Vector3 _lastScanPos;
        private float _rescanTimer;
        private float _cooldownRemaining;

        public SensePulseController(ISenseProvider provider, ManualLogSource log)
        {
            _provider = provider;
            _log = log;
            _outlineRenderer = new SenseOutlineRenderer(log);
            _overlay = new SenseOverlay();
            _audio = new SenseAudio();
        }

        public void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_cooldownRemaining > 0f)
            {
                _cooldownRemaining -= dt;
                if (_cooldownRemaining < 0f) _cooldownRemaining = 0f;
            }

            if (!SenseConfig.Enabled.Value || _provider.ShouldSuppress())
            {
                if (_pulseActive)
                {
                    EndPulse(startCooldown: false);
                }

                _overlay.UpdateToast(dt);
                return;
            }

            _overlay.UpdateToast(dt);

            bool configOpen = ConfigManagerBridge.IsOpen();
            bool filterCycled = false;
            if (!configOpen && SenseConfig.IsFilterCycleDown())
            {
                CycleFilter();
                filterCycled = true;
            }

            if (!filterCycled && !_pulseActive && !configOpen && _cooldownRemaining <= 0f && SenseConfig.IsTriggerDown())
            {
                StartPulse();
            }

            if (!_pulseActive)
            {
                return;
            }

            Camera cam = Camera.main;
            if (!cam)
            {
                EndPulse(startCooldown: false);
                return;
            }

            Vector3 scanOrigin = _hasRenderOrigin ? _pulseOrigin : cam.transform.position;
            _pulseElapsed += dt;
            _rescanTimer += dt;

            float waveSpeed = Mathf.Max(1f, SenseConfig.WaveSpeed.Value);
            float waveReach = SenseMath.WaveReach(_pulseMaxRadius);
            float waveTime = SenseMath.WaveArrivalSeconds(_pulseMaxRadius, waveSpeed, waveReach);
            float holdEnd = waveTime + SenseConfig.HoldDuration.Value;
            float fadeDuration = Mathf.Max(0.1f, SenseConfig.FadeOutDuration.Value);
            float totalDuration = holdEnd + fadeDuration;

            if (_pulseElapsed >= totalDuration)
            {
                EndPulse(startCooldown: true);
                return;
            }

            // Rescan as the player moves so items entering/leaving range are added or dropped dynamically.
            if (_rescanTimer >= RescanIntervalSeconds || (scanOrigin - _lastScanPos).sqrMagnitude >= RescanMoveDistSqr)
            {
                RescanAt(scanOrigin);
            }

            for (int i = _activeItems.Count - 1; i >= 0; i--)
            {
                if (!_provider.IsItemStillValid(_activeItems[i]))
                {
                    _activeItems.RemoveAt(i);
                }
            }

            float waveStrength = Mathf.Clamp01((totalDuration - _pulseElapsed) / 0.4f);
            bool wantOutlines = SenseConfig.OutlineEnabled.Value && _activeItems.Count > 0;
            bool wantWave = SenseConfig.ShowPulseWave.Value
                && waveStrength > 0f
                && _pulseElapsed <= SenseMath.WaveVisibleSeconds(waveSpeed, waveReach, SenseConfig.PulseWaveTrail.Value);
            _outlineRenderer.PrepareCamera(cam, wantOutlines, wantWave);
        }

        // Runs right before Camera.main renders (after LateUpdate and Camera.onPreCull), so both
        // the wave shader and 2D screen-space labels match any camera mod that overrides camera
        // transforms or worldToCameraMatrix (such as 3rd-person chase cameras).
        public void OnCameraPreRender(Camera cam)
        {
            if (!_pulseActive || !cam || cam != Camera.main)
            {
                return;
            }

            float waveSpeed = Mathf.Max(1f, SenseConfig.WaveSpeed.Value);
            float waveFadeWidth = SenseMath.WaveFadeWidth(SenseConfig.WaveFadeWidth.Value, _pulseMaxRadius);
            float waveReach = SenseMath.WaveReach(_pulseMaxRadius);
            float waveTime = SenseMath.WaveArrivalSeconds(_pulseMaxRadius, waveSpeed, waveReach);
            float holdEnd = waveTime + SenseConfig.HoldDuration.Value;
            float fadeDuration = Mathf.Max(0.1f, SenseConfig.FadeOutDuration.Value);
            float totalDuration = holdEnd + fadeDuration;

            if (_pulseElapsed >= totalDuration)
            {
                return;
            }

            Vector3 renderCamPos = cam.cameraToWorldMatrix.MultiplyPoint3x4(Vector3.zero);
            _pulseOrigin = renderCamPos;
            _hasRenderOrigin = true;

            float waveRadius = SenseMath.WaveRadiusAt(_pulseElapsed, waveSpeed, waveReach);
            bool checkOcclusion = SenseConfig.OccludeBehindWalls.Value;

            for (int i = _activeItems.Count - 1; i >= 0; i--)
            {
                if (!_activeItems[i].Transform)
                {
                    _activeItems.RemoveAt(i);
                }
            }

            EnsureBuffers(_activeItems.Count);
            for (int i = 0; i < _activeItems.Count; i++)
            {
                SenseItem item = _activeItems[i];
                if (!IsCategoryVisible(item.Category))
                {
                    _alphas[i] = 0f;
                    _camDistances[i] = float.MaxValue;
                    _occluded[i] = false;
                    continue;
                }

                float liveDist = Vector3.Distance(renderCamPos, item.Transform.position);
                _camDistances[i] = liveDist;

                if (liveDist > _pulseMaxRadius)
                {
                    _alphas[i] = 0f;
                    _occluded[i] = false;
                    continue;
                }

                float waveAlpha = SenseMath.ComputeWaveAlpha(
                    liveDist,
                    waveRadius,
                    waveFadeWidth,
                    _pulseElapsed,
                    holdEnd,
                    fadeDuration);

                // Smoothly fade in items walked into after the wave already expanded past their distance.
                float entryFade = 1f;
                if (item.DiscoveredAt > 0f)
                {
                    float age = _pulseElapsed - item.DiscoveredAt;
                    entryFade = SenseMath.Clamp01(age / NewItemFadeInSeconds);
                    entryFade = entryFade * entryFade * (3f - 2f * entryFade);
                }

                float distAlpha = SenseMath.ComputeDistanceAlpha(liveDist, _pulseMaxRadius);
                _alphas[i] = waveAlpha * distAlpha * entryFade;

                if (checkOcclusion && _alphas[i] > 0.01f)
                {
                    Vector3 anchor = item.GetWorldAnchor();
                    Vector3 center = item.Transform.position;
                    _occluded[i] = IsPointOccluded(renderCamPos, anchor, item.Transform)
                        && IsPointOccluded(renderCamPos, center, item.Transform);
                }
                else
                {
                    _occluded[i] = false;
                }
            }

            _outlineRenderer.Render(cam, _activeItems, _alphas, _occluded, renderCamPos, _pulseElapsed, waveSpeed, waveReach,
                Mathf.Clamp01((totalDuration - _pulseElapsed) / 0.4f));
            _overlay.Render(cam, _activeItems, _alphas, _camDistances, _occluded);
        }

        public void RefreshStyles()
        {
            for (int i = 0; i < _activeItems.Count; i++)
            {
                _activeItems[i].Color = SenseConfig.GetCategoryColor(_activeItems[i].Category);
            }

            if (_activeFilter.HasValue && !SenseConfig.IsCategoryEnabled(_activeFilter.Value))
            {
                _activeFilter = null;
            }

            if (!SenseConfig.Enabled.Value && _pulseActive)
            {
                EndPulse(startCooldown: false);
            }
            else if (!SenseConfig.OutlineEnabled.Value && !SenseConfig.ShowPulseWave.Value)
            {
                _outlineRenderer.Detach();
            }
        }

        public void Reset()
        {
            EndPulse(startCooldown: false);
            _overlay.HideAll();
            _activeFilter = null;
            _cooldownRemaining = 0f;
            _provider.Reset();
        }

        public void Dispose()
        {
            Reset();
            _outlineRenderer.Dispose();
            _overlay.Dispose();
            _audio.Dispose();
        }

        private void RescanAt(Vector3 origin)
        {
            _lastScanPos = origin;
            _rescanTimer = 0f;
            _activeItems.Clear();
            _provider.Scan(origin, _pulseMaxRadius, _activeItems);

            for (int i = 0; i < _activeItems.Count; i++)
            {
                if (_activeItems[i].DiscoveredAt < 0f)
                {
                    _activeItems[i].DiscoveredAt = _pulseElapsed;
                }
            }

            EnsureBuffers(_activeItems.Count);
        }

        private static bool IsPointOccluded(Vector3 origin, Vector3 targetPos, Transform itemRoot)
        {
            Vector3 dir = targetPos - origin;
            float dist = dir.magnitude;
            if (dist <= 0.15f)
            {
                return false;
            }

            if (Physics.Raycast(origin, dir / dist, out RaycastHit hit, dist - 0.08f, OcclusionMask, QueryTriggerInteraction.Ignore))
            {
                Transform hitT = hit.transform;
                if (hitT == itemRoot || hitT.IsChildOf(itemRoot) || itemRoot.IsChildOf(hitT))
                {
                    return false;
                }

                return true;
            }

            return false;
        }

        private void StartPulse()
        {
            Camera cam = Camera.main;
            if (!cam)
            {
                return;
            }

            _provider.Reset();
            _pulseOrigin = cam.transform.position;
            _hasRenderOrigin = false;
            _pulseMaxRadius = SenseConfig.Radius.Value;
            _pulseElapsed = 0f;
            _pulseActive = true;
            RescanAt(_pulseOrigin);
            _audio.PlayPulse();
            _log?.LogDebug($"Pulse started: found {_activeItems.Count} items within {_pulseMaxRadius:0.#} m.");
        }

        private bool IsCategoryVisible(SenseCategory category)
        {
            if (!SenseConfig.IsCategoryEnabled(category))
            {
                return false;
            }

            return !_activeFilter.HasValue || _activeFilter.Value == category;
        }

        private void CycleFilter()
        {
            _activeFilter = SenseCategoryInfo.NextFilter(_activeFilter, SenseConfig.IsCategoryEnabled);
            if (_activeFilter.HasValue)
            {
                string groupName = SenseCategoryInfo.GetDisplayName(_activeFilter.Value).ToUpperInvariant();
                _overlay.ShowModeToast($"ITEM SENSE: {groupName}", SenseConfig.GetCategoryColor(_activeFilter.Value));
            }
            else
            {
                _overlay.ShowModeToast("ITEM SENSE: ALL", Color.white);
            }
        }

        private void EndPulse(bool startCooldown)
        {
            _pulseActive = false;
            _hasRenderOrigin = false;
            _pulseElapsed = 0f;
            _rescanTimer = 0f;
            _activeItems.Clear();
            _provider.Reset();
            _outlineRenderer.Detach();
            _overlay.HideMarkers();
            _audio.Stop();

            if (startCooldown)
            {
                _cooldownRemaining = SenseConfig.Cooldown.Value;
            }
        }

        private void EnsureBuffers(int count)
        {
            if (_alphas.Length < count)
            {
                int newSize = Mathf.Max(count, _alphas.Length * 2);
                _alphas = new float[newSize];
                _camDistances = new float[newSize];
                _occluded = new bool[newSize];
            }
        }
    }
}

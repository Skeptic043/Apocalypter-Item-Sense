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

                return;
            }

            bool configOpen = ConfigManagerBridge.IsOpen();
            if (!_pulseActive && !configOpen && _cooldownRemaining <= 0f && SenseConfig.IsTriggerDown())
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

            Vector3 camPos = cam.transform.position;
            _pulseOrigin = camPos;

            // Pause pulse decay and rescans while Configuration Manager is open so live edits stay steady.
            if (!configOpen)
            {
                _pulseElapsed += dt;
                _rescanTimer += dt;
            }

            float waveSpeed = Mathf.Max(1f, SenseConfig.WaveSpeed.Value);
            float waveFadeWidth = SenseConfig.WaveFadeWidth.Value;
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
            if (!configOpen && (_rescanTimer >= RescanIntervalSeconds || (camPos - _lastScanPos).sqrMagnitude >= RescanMoveDistSqr))
            {
                RescanAt(camPos);
            }

            float waveRadius = SenseMath.WaveRadiusAt(_pulseElapsed, waveSpeed, waveReach);
            bool checkOcclusion = SenseConfig.OccludeBehindWalls.Value;

            EnsureBuffers(_activeItems.Count);
            for (int i = _activeItems.Count - 1; i >= 0; i--)
            {
                if (!_provider.IsItemStillValid(_activeItems[i]))
                {
                    _activeItems.RemoveAt(i);
                }
            }

            for (int i = 0; i < _activeItems.Count; i++)
            {
                SenseItem item = _activeItems[i];
                if (!SenseConfig.IsCategoryEnabled(item.Category))
                {
                    _alphas[i] = 0f;
                    _camDistances[i] = float.MaxValue;
                    _occluded[i] = false;
                    continue;
                }

                float liveDist = Vector3.Distance(camPos, item.Transform.position);
                item.ScanDistance = liveDist;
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
                    _occluded[i] = IsPointOccluded(camPos, anchor, item.Transform)
                        && IsPointOccluded(camPos, center, item.Transform);
                }
                else
                {
                    _occluded[i] = false;
                }
            }

            _outlineRenderer.Render(cam, _activeItems, _alphas, _occluded, _pulseOrigin, _pulseElapsed, waveSpeed, waveReach,
                Mathf.Clamp01((totalDuration - _pulseElapsed) / 0.4f));
            _overlay.Render(cam, _activeItems, _alphas, _camDistances, _occluded);
        }

        public void RefreshStyles()
        {
            for (int i = 0; i < _activeItems.Count; i++)
            {
                _activeItems[i].Color = SenseConfig.GetCategoryColor(_activeItems[i].Category);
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
            _pulseMaxRadius = SenseConfig.Radius.Value;
            _pulseElapsed = 0f;
            _pulseActive = true;
            RescanAt(_pulseOrigin);
            _audio.PlayPulse();
            _log?.LogDebug($"Pulse started: found {_activeItems.Count} items within {_pulseMaxRadius:0.#} m.");
        }

        private void EndPulse(bool startCooldown)
        {
            _pulseActive = false;
            _pulseElapsed = 0f;
            _rescanTimer = 0f;
            _activeItems.Clear();
            _provider.Reset();
            _outlineRenderer.Detach();
            _overlay.HideAll();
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

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ItemSense.Core
{
    internal sealed class SenseOverlay
    {
        private sealed class MarkerWidget
        {
            public RectTransform Root;
            public RectTransform AnchorDot;
            public Image AnchorImage;
            public RectTransform LineRect;
            public Image LineImage;
            public RectTransform PillRect;
            public Image PillImage;
            public Image AccentImage;
            public Text LabelText;
            public int LastFontSize;
        }

        private struct LabelCandidate
        {
            public string DisplayName;
            public Color Color;
            public float Alpha;
            public float CamDistance;
            public Vector3 WorldAnchor;
            public float AnchorX;
            public float AnchorY;
            public float PriorityScore;
            public int StackCount;
            public float PillWidth;
            public float PillHeight;
            public string Text;
        }

        private const float ToastFadeInSeconds = 0.08f;
        private const float ToastHoldSeconds = 1.6f;
        private const float ToastFadeOutSeconds = 0.45f;

        private GameObject _canvasGo;
        private RectTransform _canvasRect;
        private Font _font;
        private Font _hudFont;
        private bool _hudFontIsGameFont;
        private readonly List<MarkerWidget> _pool = new List<MarkerWidget>(32);
        private readonly List<LabelCandidate> _candidates = new List<LabelCandidate>(64);
        private LabelRect[] _layoutRects = new LabelRect[64];

        private RectTransform _toastRect;
        private Image _toastBg;
        private Image _toastAccent;
        private Text _toastText;
        private Shadow _toastShadow;
        private Color _toastAccentColor = Color.white;
        private float _toastElapsed;
        private bool _toastActive;
        private bool _markersVisible;

        public void EnsureCreated()
        {
            if (_canvasGo)
            {
                return;
            }

            _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            _canvasGo = new GameObject("ItemSense_OverlayCanvas")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            UnityEngine.Object.DontDestroyOnLoad(_canvasGo);

            Canvas canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            canvas.pixelPerfect = false;

            _canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _canvasRect = _canvasGo.GetComponent<RectTransform>();
            CreateToastWidget();
            _canvasGo.SetActive(false);
        }

        public void ShowModeToast(string message, Color accentColor)
        {
            EnsureCreated();
            EnsureGameHudFont();

            if (_toastText && _hudFont && _toastText.font != _hudFont)
            {
                _toastText.font = _hudFont;
            }

            _toastAccentColor = accentColor;
            _toastElapsed = 0f;
            _toastActive = true;

            if (_toastText)
            {
                _toastText.text = message;
                float width = Mathf.Clamp(_toastText.preferredWidth + 40f, 180f, 640f);
                _toastRect.sizeDelta = new Vector2(width, 46f);
            }

            if (!_canvasGo.activeSelf)
            {
                _canvasGo.SetActive(true);
            }

            if (_toastRect && !_toastRect.gameObject.activeSelf)
            {
                _toastRect.gameObject.SetActive(true);
            }

            ApplyToastAlpha(0.01f);
        }

        public void UpdateToast(float dt)
        {
            if (!_toastActive)
            {
                return;
            }

            _toastElapsed += dt;
            float total = ToastFadeInSeconds + ToastHoldSeconds + ToastFadeOutSeconds;
            if (_toastElapsed >= total)
            {
                HideToast();
                return;
            }

            float alpha;
            if (_toastElapsed < ToastFadeInSeconds)
            {
                float t = SenseMath.Clamp01(_toastElapsed / ToastFadeInSeconds);
                alpha = t * t * (3f - 2f * t);
            }
            else if (_toastElapsed < ToastFadeInSeconds + ToastHoldSeconds)
            {
                alpha = 1f;
            }
            else
            {
                float t = SenseMath.Clamp01(1f - (_toastElapsed - ToastFadeInSeconds - ToastHoldSeconds) / ToastFadeOutSeconds);
                alpha = t * t * (3f - 2f * t);
            }

            ApplyToastAlpha(alpha);
        }

        public void HideMarkers()
        {
            _markersVisible = false;
            if (!_canvasGo)
            {
                return;
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i].Root.gameObject.activeSelf)
                {
                    _pool[i].Root.gameObject.SetActive(false);
                }
            }

            if (!_toastActive && _canvasGo.activeSelf)
            {
                _canvasGo.SetActive(false);
            }
        }

        public void HideAll()
        {
            HideToast();
            HideMarkers();
        }

        public void Render(
            Camera cam,
            List<SenseItem> items,
            float[] alphas,
            float[] camDistances,
            bool[] occluded)
        {
            bool showLabels = SenseConfig.ShowLabels.Value;
            bool showLines = showLabels && SenseConfig.ShowLeaderLines.Value;
            if (!showLabels || !cam || items.Count == 0)
            {
                HideMarkers();
                return;
            }

            EnsureCreated();
            _markersVisible = true;
            if (!_canvasGo.activeSelf)
            {
                _canvasGo.SetActive(true);
            }

            float screenW = Screen.width;
            float screenH = Screen.height;
            float centerX = screenW * 0.5f;
            float centerY = screenH * 0.5f;
            float labelDist = SenseConfig.LabelDistance.Value;
            float crosshairRadius = SenseConfig.CrosshairLabelRadius.Value;
            int fontSize = SenseConfig.LabelFontSize.Value;
            bool showDist = SenseConfig.ShowDistanceInLabel.Value;
            bool occlude = SenseConfig.OccludeBehindWalls.Value;
            bool stackDupes = SenseConfig.StackDuplicateLabels.Value;
            float stackDistSqr = SenseConfig.StackDistanceMeters.Value * SenseConfig.StackDistanceMeters.Value;
            int maxLabels = Mathf.Max(1, SenseConfig.MaxVisibleLabels.Value);

            _candidates.Clear();

            for (int i = 0; i < items.Count; i++)
            {
                float alpha = alphas[i];
                if (alpha <= 0.01f)
                {
                    continue;
                }

                if (occlude && occluded[i])
                {
                    continue;
                }

                SenseItem item = items[i];
                if (!item.Transform)
                {
                    continue;
                }

                Vector3 worldAnchor = item.GetWorldAnchor();
                Vector3 sp = cam.WorldToScreenPoint(worldAnchor);
                float camDist = camDistances[i];

                if (!SenseMath.ShouldShowLabel(
                    camDist,
                    labelDist,
                    sp.x,
                    sp.y,
                    sp.z,
                    screenW,
                    screenH,
                    crosshairRadius))
                {
                    continue;
                }

                // Group identical nearby items (for example Bandage x3 or Cassette Mix x3) to reduce pile clutter.
                if (stackDupes)
                {
                    int mergedIdx = -1;
                    for (int c = 0; c < _candidates.Count; c++)
                    {
                        LabelCandidate existing = _candidates[c];
                        if (!string.Equals(existing.DisplayName, item.DisplayName, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if ((existing.WorldAnchor - worldAnchor).sqrMagnitude <= stackDistSqr)
                        {
                            mergedIdx = c;
                            break;
                        }
                    }

                    if (mergedIdx >= 0)
                    {
                        LabelCandidate m = _candidates[mergedIdx];
                        m.StackCount++;
                        if (camDist < m.CamDistance)
                        {
                            m.CamDistance = camDist;
                            m.WorldAnchor = worldAnchor;
                            m.AnchorX = sp.x;
                            m.AnchorY = sp.y;
                        }
                        if (alpha > m.Alpha)
                        {
                            m.Alpha = alpha;
                        }
                        _candidates[mergedIdx] = m;
                        continue;
                    }
                }

                float dx = sp.x - centerX;
                float dy = sp.y - centerY;
                float crosshairDist = Mathf.Sqrt(dx * dx + dy * dy);
                // Prioritize items near the crosshair, then closest to the player.
                float score = crosshairDist + camDist * 18f;

                _candidates.Add(new LabelCandidate
                {
                    DisplayName = item.DisplayName,
                    Color = item.Color,
                    Alpha = alpha,
                    CamDistance = camDist,
                    WorldAnchor = worldAnchor,
                    AnchorX = sp.x,
                    AnchorY = sp.y,
                    PriorityScore = score,
                    StackCount = 1
                });
            }

            if (_candidates.Count == 0)
            {
                HideMarkers();
                return;
            }

            _candidates.Sort((a, b) => a.PriorityScore.CompareTo(b.PriorityScore));
            int count = Mathf.Min(_candidates.Count, maxLabels);

            if (_layoutRects.Length < count)
            {
                _layoutRects = new LabelRect[Mathf.Max(count, _layoutRects.Length * 2)];
            }

            float pillHeight = fontSize + 9f;

            // Measure each label and compute its initial ideal position.
            for (int i = 0; i < count; i++)
            {
                LabelCandidate cand = _candidates[i];
                MarkerWidget w = GetOrCreateWidget(i);
                if (w.LastFontSize != fontSize)
                {
                    w.LabelText.fontSize = fontSize;
                    w.LastFontSize = fontSize;
                }

                string nameText = cand.StackCount > 1
                    ? $"{cand.DisplayName} x{cand.StackCount}"
                    : cand.DisplayName;
                string fullText = showDist
                    ? $"{nameText}  {SenseMath.FormatDistance(cand.CamDistance)}"
                    : nameText;

                cand.Text = fullText;
                w.LabelText.text = fullText;
                cand.PillWidth = Mathf.Clamp(w.LabelText.preferredWidth + 14f, 44f, 290f);
                cand.PillHeight = pillHeight;
                _candidates[i] = cand;

                SenseMath.ComputeLeaderLabelPoint(
                    cand.AnchorX,
                    cand.AnchorY,
                    screenW,
                    screenH,
                    offsetX: 28f,
                    offsetY: 28f,
                    labelWidth: cand.PillWidth,
                    labelHeight: cand.PillHeight,
                    out float labelX,
                    out float labelY);

                _layoutRects[i] = new LabelRect
                {
                    Index = i,
                    X = labelX,
                    Y = labelY,
                    Width = cand.PillWidth,
                    Height = cand.PillHeight
                };
            }

            // Push overlapping pills vertically apart while leader lines stay pinned to true item anchors.
            SenseMath.ResolveLabelOverlaps(_layoutRects, count, screenH, gapPx: 4f);

            for (int r = 0; r < count; r++)
            {
                LabelRect lr = _layoutRects[r];
                int i = lr.Index;
                LabelCandidate cand = _candidates[i];
                MarkerWidget w = GetOrCreateWidget(i);

                if (!w.Root.gameObject.activeSelf)
                {
                    w.Root.gameObject.SetActive(true);
                }

                Color col = cand.Color;
                col.a = cand.Alpha;

                w.AnchorDot.anchoredPosition = new Vector2(cand.AnchorX, cand.AnchorY);
                w.AnchorImage.color = col;
                w.AnchorDot.gameObject.SetActive(showLines);

                w.PillRect.sizeDelta = new Vector2(lr.Width, lr.Height);
                w.PillRect.anchoredPosition = new Vector2(lr.X, lr.Y);
                w.PillRect.gameObject.SetActive(true);

                w.PillImage.color = new Color(0.05f, 0.06f, 0.08f, 0.76f * cand.Alpha);
                w.AccentImage.color = col;
                w.LabelText.color = new Color(0.95f, 0.97f, 1f, cand.Alpha);

                if (showLines)
                {
                    float attachX = (lr.X + lr.Width * 0.5f >= cand.AnchorX) ? lr.X : lr.X + lr.Width;
                    float attachY = lr.Y;
                    Vector2 start = new Vector2(cand.AnchorX, cand.AnchorY);
                    Vector2 end = new Vector2(attachX, attachY);
                    Vector2 delta = end - start;
                    float length = delta.magnitude;
                    float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

                    w.LineRect.anchoredPosition = start;
                    w.LineRect.sizeDelta = new Vector2(length, 1.5f);
                    w.LineRect.localRotation = Quaternion.Euler(0f, 0f, angle);
                    w.LineImage.color = new Color(col.r, col.g, col.b, 0.85f * cand.Alpha);
                    w.LineRect.gameObject.SetActive(length > 2f);
                }
                else
                {
                    w.LineRect.gameObject.SetActive(false);
                }
            }

            HideUnused(count);
        }

        private void HideUnused(int used)
        {
            for (int i = used; i < _pool.Count; i++)
            {
                if (_pool[i].Root.gameObject.activeSelf)
                {
                    _pool[i].Root.gameObject.SetActive(false);
                }
            }
        }

        public void Dispose()
        {
            _pool.Clear();
            _candidates.Clear();
            _toastActive = false;
            _markersVisible = false;
            _toastRect = null;
            _toastBg = null;
            _toastAccent = null;
            _toastText = null;
            _toastShadow = null;
            if (_canvasGo)
            {
                UnityEngine.Object.Destroy(_canvasGo);
                _canvasGo = null;
                _canvasRect = null;
            }
        }

        private void HideToast()
        {
            _toastActive = false;
            _toastElapsed = 0f;
            if (_toastRect && _toastRect.gameObject.activeSelf)
            {
                _toastRect.gameObject.SetActive(false);
            }

            if (!_markersVisible && _canvasGo && _canvasGo.activeSelf)
            {
                _canvasGo.SetActive(false);
            }
        }

        private void ApplyToastAlpha(float alpha)
        {
            if (_toastBg)
            {
                _toastBg.color = new Color(0.05f, 0.06f, 0.08f, 0.80f * alpha);
            }

            if (_toastAccent)
            {
                _toastAccent.color = new Color(_toastAccentColor.r, _toastAccentColor.g, _toastAccentColor.b, 0.95f * alpha);
            }

            if (_toastText)
            {
                _toastText.color = new Color(0.96f, 0.97f, 0.98f, alpha);
            }

            if (_toastShadow)
            {
                _toastShadow.effectColor = new Color(0f, 0f, 0f, 0.85f * alpha);
            }
        }

        private void EnsureGameHudFont()
        {
            if (_hudFontIsGameFont && _hudFont)
            {
                return;
            }

            Font[] fonts = Resources.FindObjectsOfTypeAll<Font>();
            for (int i = 0; i < fonts.Length; i++)
            {
                Font f = fonts[i];
                if (f && f.name.IndexOf("Helveticrap", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _hudFont = f;
                    _hudFontIsGameFont = true;
                    return;
                }
            }

            if (!_hudFont)
            {
                _hudFont = _font;
            }
        }

        private void CreateToastWidget()
        {
            var toastGo = new GameObject("ModeToast")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            _toastRect = toastGo.AddComponent<RectTransform>();
            _toastRect.SetParent(_canvasRect, false);
            _toastRect.anchorMin = new Vector2(0.5f, 1f);
            _toastRect.anchorMax = new Vector2(0.5f, 1f);
            _toastRect.pivot = new Vector2(0.5f, 1f);
            _toastRect.anchoredPosition = new Vector2(0f, -42f);
            _toastRect.sizeDelta = new Vector2(280f, 46f);

            _toastBg = toastGo.AddComponent<Image>();
            _toastBg.raycastTarget = false;

            var accentGo = new GameObject("AccentBar");
            RectTransform accentRect = accentGo.AddComponent<RectTransform>();
            accentRect.SetParent(_toastRect, false);
            accentRect.anchorMin = new Vector2(0f, 0f);
            accentRect.anchorMax = new Vector2(1f, 0f);
            accentRect.pivot = new Vector2(0.5f, 0f);
            accentRect.anchoredPosition = Vector2.zero;
            accentRect.sizeDelta = new Vector2(0f, 3f);
            _toastAccent = accentGo.AddComponent<Image>();
            _toastAccent.raycastTarget = false;

            var textGo = new GameObject("ToastText");
            RectTransform textRect = textGo.AddComponent<RectTransform>();
            textRect.SetParent(_toastRect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(14f, 4f);
            textRect.offsetMax = new Vector2(-14f, -2f);

            EnsureGameHudFont();
            _toastText = textGo.AddComponent<Text>();
            _toastText.font = _hudFont;
            _toastText.fontSize = 24;
            _toastText.alignment = TextAnchor.MiddleCenter;
            _toastText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _toastText.verticalOverflow = VerticalWrapMode.Overflow;
            _toastText.supportRichText = false;
            _toastText.raycastTarget = false;

            _toastShadow = textGo.AddComponent<Shadow>();
            _toastShadow.effectDistance = new Vector2(2f, -2f);

            toastGo.SetActive(false);
        }

        private MarkerWidget GetOrCreateWidget(int index)
        {
            if (index < _pool.Count)
            {
                return _pool[index];
            }

            var rootGo = new GameObject($"SenseMarker_{index}")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            RectTransform root = rootGo.AddComponent<RectTransform>();
            root.SetParent(_canvasRect, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            var lineGo = new GameObject("LeaderLine");
            RectTransform lineRect = lineGo.AddComponent<RectTransform>();
            lineRect.SetParent(root, false);
            lineRect.anchorMin = Vector2.zero;
            lineRect.anchorMax = Vector2.zero;
            lineRect.pivot = new Vector2(0f, 0.5f);
            Image lineImg = lineGo.AddComponent<Image>();
            lineImg.raycastTarget = false;

            var dotGo = new GameObject("AnchorDot");
            RectTransform dotRect = dotGo.AddComponent<RectTransform>();
            dotRect.SetParent(root, false);
            dotRect.anchorMin = Vector2.zero;
            dotRect.anchorMax = Vector2.zero;
            dotRect.pivot = new Vector2(0.5f, 0.5f);
            dotRect.sizeDelta = new Vector2(5f, 5f);
            dotRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image dotImg = dotGo.AddComponent<Image>();
            dotImg.raycastTarget = false;

            var pillGo = new GameObject("LabelPill");
            RectTransform pillRect = pillGo.AddComponent<RectTransform>();
            pillRect.SetParent(root, false);
            pillRect.anchorMin = Vector2.zero;
            pillRect.anchorMax = Vector2.zero;
            pillRect.pivot = new Vector2(0f, 0.5f);
            Image pillImg = pillGo.AddComponent<Image>();
            pillImg.raycastTarget = false;

            var accentGo = new GameObject("AccentBar");
            RectTransform accentRect = accentGo.AddComponent<RectTransform>();
            accentRect.SetParent(pillRect, false);
            accentRect.anchorMin = new Vector2(0f, 0f);
            accentRect.anchorMax = new Vector2(0f, 1f);
            accentRect.pivot = new Vector2(0f, 0.5f);
            accentRect.anchoredPosition = Vector2.zero;
            accentRect.sizeDelta = new Vector2(3f, 0f);
            Image accentImg = accentGo.AddComponent<Image>();
            accentImg.raycastTarget = false;

            var textGo = new GameObject("LabelText");
            RectTransform textRect = textGo.AddComponent<RectTransform>();
            textRect.SetParent(pillRect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(8f, 0f);
            textRect.offsetMax = new Vector2(-4f, 0f);
            Text labelText = textGo.AddComponent<Text>();
            labelText.font = _font;
            labelText.alignment = TextAnchor.MiddleLeft;
            labelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            labelText.verticalOverflow = VerticalWrapMode.Overflow;
            labelText.supportRichText = false;
            labelText.raycastTarget = false;

            var widget = new MarkerWidget
            {
                Root = root,
                AnchorDot = dotRect,
                AnchorImage = dotImg,
                LineRect = lineRect,
                LineImage = lineImg,
                PillRect = pillRect,
                PillImage = pillImg,
                AccentImage = accentImg,
                LabelText = labelText,
                LastFontSize = -1
            };

            _pool.Add(widget);
            return widget;
        }
    }
}

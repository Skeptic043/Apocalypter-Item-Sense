using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ItemSense.Core
{
    internal struct LabelRect
    {
        public int Index;
        public float X;
        public float Y; // vertical center
        public float Width;
        public float Height;
    }

    internal static class SenseMath
    {
        private static readonly Regex TrailingIndexRegex = new Regex(@"[_\s]+(\d+)$", RegexOptions.Compiled);
        private static readonly Regex MultiSpaceRegex = new Regex(@"\s+", RegexOptions.Compiled);

        // The wave leaves at full speed and eases off, reaching twice the scan radius as it dissolves.
        public static float WaveReach(float scanRadius)
        {
            return Math.Max(1f, scanRadius * 2f);
        }

        public static float WaveRadiusAt(float elapsed, float speed, float reach)
        {
            return reach * (1f - (float)Math.Exp(-elapsed * speed / reach));
        }

        public static float WaveArrivalSeconds(float distance, float speed, float reach)
        {
            return -(reach / speed) * (float)Math.Log(1f - distance / reach);
        }

        // Capped so the wave always travels far enough to light items at the edge of the scan fully.
        public static float WaveFadeWidth(float width, float scanRadius)
        {
            return Math.Min(width, scanRadius * 0.5f);
        }

        // Until the front has dissolved, its echo rings have followed (0.86 s) and the glow has faded.
        public static float WaveVisibleSeconds(float speed, float reach, float trailSeconds)
        {
            return WaveArrivalSeconds(reach * 0.95f, speed, reach) + Math.Max(trailSeconds * 1.5f, 1f);
        }

        public static float ComputeWaveAlpha(
            float itemDistance,
            float waveRadius,
            float waveFadeWidth,
            float elapsed,
            float holdEnd,
            float fadeDuration)
        {
            if (itemDistance > waveRadius)
            {
                return 0f;
            }

            float band = waveFadeWidth > 0.01f ? waveFadeWidth : 0.01f;
            float fadeIn = Clamp01((waveRadius - itemDistance) / band);

            float fadeOut = 1f;
            if (elapsed > holdEnd)
            {
                float dur = fadeDuration > 0.01f ? fadeDuration : 0.01f;
                fadeOut = Clamp01(1f - (elapsed - holdEnd) / dur);
            }

            // Smoothstep for clean organic fade in/out without harsh pops.
            fadeIn = fadeIn * fadeIn * (3f - 2f * fadeIn);
            fadeOut = fadeOut * fadeOut * (3f - 2f * fadeOut);
            return fadeIn * fadeOut;
        }

        public static float ComputeDistanceAlpha(float itemDistance, float maxRadius)
        {
            if (maxRadius <= 0.01f)
            {
                return 1f;
            }

            float t = Clamp01(itemDistance / maxRadius);
            // Keep items full brightness through 70% of range, then taper gently to 0.35 at the edge.
            if (t <= 0.7f)
            {
                return 1f;
            }

            float edge = (t - 0.7f) / 0.3f;
            return 1f - edge * 0.65f;
        }

        public static bool ShouldShowLabel(
            float cameraDistance,
            float labelDistance,
            float screenX,
            float screenY,
            float screenZ,
            float screenWidth,
            float screenHeight,
            float crosshairRadiusPx)
        {
            if (screenZ <= 0.05f)
            {
                return false;
            }

            if (screenX < -20f || screenX > screenWidth + 20f || screenY < -20f || screenY > screenHeight + 20f)
            {
                return false;
            }

            if (cameraDistance <= labelDistance)
            {
                return true;
            }

            if (crosshairRadiusPx > 0f)
            {
                float dx = screenX - screenWidth * 0.5f;
                float dy = screenY - screenHeight * 0.5f;
                return dx * dx + dy * dy <= crosshairRadiusPx * crosshairRadiusPx;
            }

            return false;
        }

        public static string FormatDistance(float distanceMeters)
        {
            if (distanceMeters < 0f)
            {
                distanceMeters = 0f;
            }

            return distanceMeters < 10f
                ? $"{distanceMeters:0.0} m"
                : $"{distanceMeters:0} m";
        }

        public static bool IsDeadBodyName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return false;
            }

            string s = rawName.Trim();
            int cloneIdx = s.IndexOf("(Clone)", StringComparison.OrdinalIgnoreCase);
            if (cloneIdx >= 0)
            {
                s = s.Substring(0, cloneIdx).Trim();
            }

            s = TrailingIndexRegex.Replace(s, string.Empty).Trim();
            return s.EndsWith("_Dead", StringComparison.OrdinalIgnoreCase)
                || s.EndsWith(" Dead", StringComparison.OrdinalIgnoreCase);
        }

        public static string CleanObjectName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return "Item";
            }

            string s = rawName.Trim();
            int cloneIdx = s.IndexOf("(Clone)", StringComparison.OrdinalIgnoreCase);
            if (cloneIdx >= 0)
            {
                s = s.Substring(0, cloneIdx).Trim();
            }

            s = s.Replace('_', ' ');
            s = TrailingIndexRegex.Replace(s, string.Empty);
            s = MultiSpaceRegex.Replace(s, " ").Trim();

            if (s.Length == 0)
            {
                return "Item";
            }

            return char.ToUpperInvariant(s[0]) + (s.Length > 1 ? s.Substring(1) : string.Empty);
        }

        public static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        public static void ComputeLeaderLabelPoint(
            float anchorX,
            float anchorY,
            float screenWidth,
            float screenHeight,
            float offsetX,
            float offsetY,
            float labelWidth,
            float labelHeight,
            out float labelX,
            out float labelY)
        {
            float dirX = anchorX > screenWidth * 0.78f ? -1f : 1f;
            float dirY = anchorY > screenHeight * 0.82f ? -1f : 1f;

            labelX = anchorX + dirX * offsetX;
            labelY = anchorY + dirY * offsetY;

            const float margin = 8f;
            float minX = margin;
            float maxX = Math.Max(minX, screenWidth - labelWidth - margin);
            float minY = margin + labelHeight * 0.5f;
            float maxY = Math.Max(minY, screenHeight - labelHeight * 0.5f - margin);

            if (dirX < 0f)
            {
                labelX -= labelWidth;
            }

            if (labelX < minX) labelX = minX;
            if (labelX > maxX) labelX = maxX;
            if (labelY < minY) labelY = minY;
            if (labelY > maxY) labelY = maxY;
        }

        // Greedy vertical anti-overlap resolver so dense piles stack cleanly while leader lines still point to each item.
        public static void ResolveLabelOverlaps(
            LabelRect[] rects,
            int count,
            float screenHeight,
            float gapPx = 4f)
        {
            if (rects == null || count <= 1)
            {
                return;
            }

            const float margin = 8f;
            // Process bottom-to-top by Y so stacks expand upward smoothly.
            for (int i = 1; i < count; i++)
            {
                LabelRect key = rects[i];
                int j = i - 1;
                while (j >= 0 && rects[j].Y > key.Y)
                {
                    rects[j + 1] = rects[j];
                    j--;
                }
                rects[j + 1] = key;
            }

            for (int i = 1; i < count; i++)
            {
                float maxY = screenHeight - margin - rects[i].Height * 0.5f;
                for (int pass = 0; pass < 2; pass++)
                {
                    bool moved = false;
                    for (int j = 0; j < i; j++)
                    {
                        if (!Overlaps(rects[i], rects[j], gapPx))
                        {
                            continue;
                        }

                        float pushUpY = rects[j].Y + (rects[j].Height + rects[i].Height) * 0.5f + gapPx;
                        if (pushUpY <= maxY)
                        {
                            rects[i].Y = pushUpY;
                            moved = true;
                        }
                        else
                        {
                            float minY = margin + rects[i].Height * 0.5f;
                            float pushDownY = rects[j].Y - (rects[j].Height + rects[i].Height) * 0.5f - gapPx;
                            if (pushDownY >= minY)
                            {
                                rects[i].Y = pushDownY;
                                moved = true;
                            }
                        }
                    }

                    if (!moved)
                    {
                        break;
                    }
                }
            }
        }

        private static bool Overlaps(LabelRect a, LabelRect b, float gapPx)
        {
            bool xOverlap = a.X < b.X + b.Width + gapPx && a.X + a.Width + gapPx > b.X;
            if (!xOverlap)
            {
                return false;
            }

            float halfH = (a.Height + b.Height) * 0.5f + gapPx;
            return Math.Abs(a.Y - b.Y) < halfH;
        }
    }
}

using UnityEngine;

namespace ItemSense.Core
{
    internal sealed class SenseItem
    {
        public GameObject GameObject;
        public Transform Transform;
        public Renderer[] Renderers;
        public string DisplayName;
        public SenseCategory Category;
        public Color Color;
        public float ScanDistance;
        public float DiscoveredAt = -1f;

        public Vector3 GetWorldAnchor()
        {
            if (!Transform)
            {
                return Vector3.zero;
            }

            if (Renderers != null)
            {
                bool any = false;
                Bounds worldBounds = default;
                for (int i = 0; i < Renderers.Length; i++)
                {
                    Renderer r = Renderers[i];
                    if (!r || !r.enabled || !r.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    if (!any)
                    {
                        worldBounds = r.bounds;
                        any = true;
                    }
                    else
                    {
                        worldBounds.Encapsulate(r.bounds);
                    }
                }

                if (any)
                {
                    // Aim near the upper center of the item so leader lines rise cleanly off flat ground loot.
                    return new Vector3(
                        worldBounds.center.x,
                        Mathf.Lerp(worldBounds.center.y, worldBounds.max.y, 0.55f),
                        worldBounds.center.z);
                }
            }

            return Transform.position + Vector3.up * 0.1f;
        }
    }
}

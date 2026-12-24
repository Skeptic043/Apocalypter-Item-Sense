using System.Collections.Generic;
using UnityEngine;

namespace ItemSense.Core
{
    internal interface ISenseProvider
    {
        void Scan(Vector3 origin, float radius, List<SenseItem> results);
        bool IsItemStillValid(SenseItem item);
        bool ShouldSuppress();
        void Reset();
    }
}

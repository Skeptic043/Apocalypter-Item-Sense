# Item Sense Mod API

Other mods can assign their own items to any of Item Sense's 12 built-in groups so they inherit the player's configured colors and category toggles. New custom groups cannot be registered.

Items placed on Apocalypter's pickup layer (layer 9) are already picked up by Item Sense automatically, and unrecognized items fall back to keyword matching on their prefab name, display name and custom script names before landing in `General`. Use `ItemSenseApi` when you want exact group placement, a custom label name, an ignore rule or highlighting for a live `GameObject` that is not on layer 9.

## Built-in group names

Pass any of these group names (matching is case-insensitive and also accepts singular/enum forms such as `Weapon`, `Liquid`, `Container`, `VehiclePart`, `Repair` and `Carcass`):

- `General` (`ItemSenseApi.General`)
- `Weapons` (`ItemSenseApi.Weapons`)
- `Ammo` (`ItemSenseApi.Ammo`)
- `Food` (`ItemSenseApi.Food`)
- `Medical` (`ItemSenseApi.Medical`)
- `Armor` (`ItemSenseApi.Armor`)
- `Gear` (`ItemSenseApi.Gear`)
- `Fuel and liquids` (`ItemSenseApi.Liquids`)
- `Backpacks and storage` (`ItemSenseApi.Containers`)
- `Vehicle parts` (`ItemSenseApi.VehicleParts`)
- `Repair items` (`ItemSenseApi.Repair`)
- `Carcasses` (`ItemSenseApi.Carcasses`)

## Methods

All methods are static on `ItemSense.ItemSenseApi`. Registration and validation methods return `bool` (`false` if the group name or input is invalid). Calls are safe in any plugin load order, and Item Sense refreshes its item cache when registrations change.

- `ItemSenseApi.RegisterItem(string prefabName, string group)` and `RegisterItem(string prefabName, string group, string displayName)`: assigns an exact prefab or `GameObject` name (ignoring any `(Clone)` suffix) to a group, with an optional label name.
- `ItemSenseApi.UnregisterItem(string prefabName)`: removes an exact item rule.
- `ItemSenseApi.RegisterPrefix(string namePrefix, string group)`: assigns every item whose name starts with `namePrefix` to a group. Longer prefixes override shorter ones, and exact item rules override prefixes.
- `ItemSenseApi.UnregisterPrefix(string namePrefix)`: removes a prefix rule.
- `ItemSenseApi.IgnoreItem(string prefabName)` and `UnignoreItem(string prefabName)`: hides a prefab name from Item Sense.
- `ItemSenseApi.RegisterObject(GameObject target, string group)` and `RegisterObject(GameObject target, string group, string displayName)`: registers a live `GameObject` instance (even if it is not on layer 9). Destroyed objects are pruned automatically.
- `ItemSenseApi.UnregisterObject(GameObject target)`: removes a live `GameObject` registration.
- `ItemSenseApi.RegisterClassifier(Func<GameObject, string> classifier)` and `UnregisterClassifier(Func<GameObject, string> classifier)`: registers a callback invoked once per newly discovered item during a pulse. Return a group name to classify, `"Ignore"` to hide the item, or `null` to fall through. If a callback throws, Item Sense logs a warning and removes it.
- `ItemSenseApi.GetGroupNames()` and `ItemSenseApi.IsValidGroup(string group)`: inspects the 12 supported group names.
- `ItemSenseApi.ApiVersion`: currently `1`.

Resolution order during a pulse: `RegisterObject` -> `IgnoreItem` -> `RegisterClassifier` -> `RegisterItem` -> `RegisterPrefix` -> vanilla rules -> loose keyword fallback.

## Soft dependency example

Reference `ItemSense.dll` with `<Private>false</Private>` and mark the dependency optional so your mod still runs without Item Sense:

```csharp
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;

[BepInPlugin("com.example.mymod", "My Mod", "1.0.0")]
[BepInDependency("com.skeptic043.apocalypter.itemsense", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class MyModPlugin : BaseUnityPlugin
{
    private void Awake()
    {
        if (Chainloader.PluginInfos.ContainsKey("com.skeptic043.apocalypter.itemsense"))
        {
            RegisterWithItemSense();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RegisterWithItemSense()
    {
        ItemSense.ItemSenseApi.RegisterItem("my_medkit", ItemSense.ItemSenseApi.Medical, "Field Medkit");
        ItemSense.ItemSenseApi.RegisterPrefix("my_ammo_", ItemSense.ItemSenseApi.Ammo);
    }
}
```

Keep the `ItemSenseApi` calls in a separate `[MethodImpl(MethodImplOptions.NoInlining)]` method so Mono does not inline them into `Awake` and try to resolve `ItemSense.dll` when Item Sense is not installed.

## Zero-reference reflection example

Every method uses standard .NET and Unity types, so you can also call `ItemSenseApi` without referencing `ItemSense.dll`. Add `[BepInDependency("com.skeptic043.apocalypter.itemsense", BepInDependency.DependencyFlags.SoftDependency)]` if you run this in `Awake()`, or run it in `Start()`:

```csharp
using System;
using System.Reflection;
using BepInEx.Bootstrap;

if (Chainloader.PluginInfos.TryGetValue("com.skeptic043.apocalypter.itemsense", out var info) && info.Instance != null)
{
    Type api = info.Instance.GetType().Assembly.GetType("ItemSense.ItemSenseApi");
    MethodInfo registerItem = api?.GetMethod("RegisterItem", new[] { typeof(string), typeof(string), typeof(string) });
    registerItem?.Invoke(null, new object[] { "my_medkit", "Medical", "Field Medkit" });
}
```

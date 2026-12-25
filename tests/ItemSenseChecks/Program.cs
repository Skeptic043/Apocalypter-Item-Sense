using System;
using System.Collections.Generic;
using ItemSense;
using ItemSense.Core;
using ItemSense.Game;

internal static class Program
{
    private static int _failures;

    private static int Main()
    {
        TestWaveTiming();
        CheckWaveAlpha();
        CheckDistanceAlpha();
        CheckShouldShowLabel();
        CheckFormatDistance();
        CheckCleanObjectName();
        CheckLeaderLayout();
        CheckLabelAntiOverlap();
        CheckClassifierAndBoltedParts();
        CheckItemGroups();
        CheckLooseDetection();
        CheckPublicApi();
        CheckFilterCycle();

        if (_failures > 0)
        {
            Console.Error.WriteLine($"FAILED: {_failures} check(s) failed.");
            return 1;
        }

        Console.WriteLine("PASS: all ItemSense offline checks succeeded.");
        return 0;
    }

    private static void CheckWaveAlpha()
    {
        // Before wave reaches item
        AssertClose(0f, SenseMath.ComputeWaveAlpha(15f, 10f, 3f, 0.5f, 5f, 1.5f), 0.0001f, "before wave");
        // Mid-transition as wave crosses item
        float mid = SenseMath.ComputeWaveAlpha(10f, 11.5f, 3f, 0.5f, 5f, 1.5f);
        AssertTrue(mid > 0.4f && mid < 0.6f, $"mid fade-in expected ~0.5, got {mid}");
        // Fully held
        AssertClose(1f, SenseMath.ComputeWaveAlpha(5f, 15f, 3f, 2f, 5f, 1.5f), 0.0001f, "full hold");
        // Halfway through fade out
        float fadeMid = SenseMath.ComputeWaveAlpha(5f, 25f, 3f, 5.75f, 5f, 1.5f);
        AssertTrue(fadeMid > 0.4f && fadeMid < 0.6f, $"mid fade-out expected ~0.5, got {fadeMid}");
        // After fade out completes
        AssertClose(0f, SenseMath.ComputeWaveAlpha(5f, 25f, 3f, 6.5f, 5f, 1.5f), 0.0001f, "after fade-out");
    }

    private static void CheckDistanceAlpha()
    {
        AssertClose(1f, SenseMath.ComputeDistanceAlpha(0f, 20f), 0.0001f, "dist 0");
        AssertClose(1f, SenseMath.ComputeDistanceAlpha(14f, 20f), 0.0001f, "dist 70%");
        AssertClose(0.35f, SenseMath.ComputeDistanceAlpha(20f, 20f), 0.0001f, "dist edge");
        float mid = SenseMath.ComputeDistanceAlpha(17f, 20f);
        AssertTrue(mid > 0.6f && mid < 0.75f, $"dist taper expected ~0.675, got {mid}");
    }

    private static void CheckShouldShowLabel()
    {
        // Close item in front of camera
        AssertTrue(SenseMath.ShouldShowLabel(4f, 10f, 200f, 200f, 4f, 1920f, 1080f, 150f), "close item visible");
        // Behind camera
        AssertTrue(!SenseMath.ShouldShowLabel(2f, 10f, 960f, 540f, -1f, 1920f, 1080f, 150f), "behind camera hidden");
        // Far item near crosshair
        AssertTrue(SenseMath.ShouldShowLabel(18f, 10f, 1000f, 560f, 18f, 1920f, 1080f, 150f), "far crosshair visible");
        // Far item away from crosshair
        AssertTrue(!SenseMath.ShouldShowLabel(18f, 10f, 200f, 200f, 18f, 1920f, 1080f, 150f), "far edge hidden");
        // Off-screen even when close
        AssertTrue(!SenseMath.ShouldShowLabel(2f, 10f, -100f, 540f, 2f, 1920f, 1080f, 150f), "off-screen hidden");
    }

    private static void CheckFormatDistance()
    {
        AssertEqual("0.0 m", SenseMath.FormatDistance(-2f), "negative clamped");
        AssertEqual("3.4 m", SenseMath.FormatDistance(3.44f), "near 1 decimal");
        AssertEqual("15 m", SenseMath.FormatDistance(15.2f), "far integer");
    }

    private static void CheckCleanObjectName()
    {
        AssertEqual("Ammo box 9mm", SenseMath.CleanObjectName("ammo_box_9mm(Clone)"), "clone strip");
        AssertEqual("Repairbox small", SenseMath.CleanObjectName("Repairbox_small"), "underscore");
        AssertEqual("Pipe pistol", SenseMath.CleanObjectName("pipe_pistol_0"), "trailing index");
        AssertEqual("Item", SenseMath.CleanObjectName("   "), "blank fallback");
    }

    private static void CheckLeaderLayout()
    {
        SenseMath.ComputeLeaderLabelPoint(300f, 400f, 1920f, 1080f, 28f, 32f, 120f, 22f, out float lx, out float ly);
        AssertTrue(lx > 300f && ly > 400f, $"normal leader expected right/up, got ({lx},{ly})");

        SenseMath.ComputeLeaderLabelPoint(1880f, 1050f, 1920f, 1080f, 28f, 32f, 120f, 22f, out float rx, out float ry);
        AssertTrue(rx + 120f <= 1920f && ry <= 1080f, $"corner leader must stay on-screen, got ({rx},{ry})");
        AssertTrue(rx < 1880f && ry < 1050f, $"corner leader flips left/down, got ({rx},{ry})");
    }

    private static void CheckLabelAntiOverlap()
    {
        var rects = new[]
        {
            new LabelRect { Index = 0, X = 500f, Y = 500f, Width = 140f, Height = 22f },
            new LabelRect { Index = 1, X = 510f, Y = 505f, Width = 140f, Height = 22f },
            new LabelRect { Index = 2, X = 520f, Y = 510f, Width = 140f, Height = 22f },
            new LabelRect { Index = 3, X = 900f, Y = 505f, Width = 120f, Height = 22f }, // separate column
        };

        SenseMath.ResolveLabelOverlaps(rects, rects.Length, 1080f, 4f);

        LabelRect FindByIndex(int id)
        {
            for (int k = 0; k < rects.Length; k++)
            {
                if (rects[k].Index == id) return rects[k];
            }
            throw new Exception($"Missing index {id}");
        }

        // First three pills overlap horizontally so they must have >= 26 px vertical separation (22 height + 4 gap).
        for (int a = 0; a < 3; a++)
        {
            for (int b = a + 1; b < 3; b++)
            {
                float dy = Math.Abs(FindByIndex(a).Y - FindByIndex(b).Y);
                AssertTrue(dy >= 25.9f, $"pills {a} and {b} still overlap (dy={dy})");
            }
        }

        // Pill in separate column should remain unmoved.
        AssertClose(505f, FindByIndex(3).Y, 0.01f, "separate column untouched");
    }

    private static void CheckClassifierAndBoltedParts()
    {
        AssertTrue(ItemClassifier.IsBoltedVehiclePart("vehPart"), "vehPart is bolted");
        AssertTrue(!ItemClassifier.IsBoltedVehiclePart("vehPartRemoved"), "vehPartRemoved is loose");
        AssertTrue(!ItemClassifier.IsBoltedVehiclePart("Untagged"), "untagged is not bolted");

        AssertTrue(SenseMath.IsDeadBodyName("Bodyguard_Dead"), "Bodyguard_Dead");
        AssertTrue(SenseMath.IsDeadBodyName("Zombie_Runner_Dead(Clone)"), "Zombie_Runner_Dead(Clone)");
        AssertTrue(!SenseMath.IsDeadBodyName("Deadbolt_Lock"), "Deadbolt_Lock not dead");

        AssertEqual(SenseCategory.Carcass, ItemClassifier.Classify("Carcass", new List<string>(), "Nightwalker_Dead"), "carcass tag");
        AssertEqual(SenseCategory.Carcass, ItemClassifier.Classify("Rigidbody", new List<string> { "Bodypart", "ID", "ItemName" }, "Bodyguard_Dead"), "Bodyguard_Dead overrides Bodypart");
        AssertEqual(SenseCategory.Carcass, ItemClassifier.Classify("Rigidbody", new List<string> { "ID", "ItemName" }, "Arachnid_Dead(Clone)"), "Arachnid_Dead clone");
        AssertEqual(SenseCategory.Food, ItemClassifier.Classify("Rigidbody", new List<string> { "Cook", "Food", "ID" }, "Lizard_Dead"), "Lizard_Dead stays Food");
        AssertEqual(SenseCategory.VehiclePart, ItemClassifier.Classify("vehPartRemoved", new List<string> { "vehPart_Attach", "ID" }, "1.2L I4"), "engine part");
        AssertEqual(SenseCategory.Weapon, ItemClassifier.Classify("Rigidbody", new List<string> { "weaponType", "ItemName" }, "22_pipe_pistol_0"), "weapon");
        AssertEqual(SenseCategory.Ammo, ItemClassifier.Classify("Rigidbody", new List<string> { "Ammo", "IDAmmo" }, "ammo_box_9mm"), "ammo");
        AssertEqual(SenseCategory.Repair, ItemClassifier.Classify("Rigidbody", new List<string> { "Repairbox" }, "Repairbox_Small"), "repair");
        AssertEqual(SenseCategory.Container, ItemClassifier.Classify("Rigidbody", new List<string> { "Capacity" }, "backpack_medium"), "backpack");
        AssertEqual(SenseCategory.Liquid, ItemClassifier.Classify("Rigidbody", new List<string> { "UseCan", "LiquidAmount" }, "Gasoline_Can"), "liquid");
        AssertEqual(SenseCategory.Food, ItemClassifier.Classify("Rigidbody", new List<string> { "Food" }, "Can_Beans"), "food");
        AssertEqual(SenseCategory.Medical, ItemClassifier.Classify("Rigidbody", new List<string> { "Smoke", "ID" }, "cigar"), "cigar is medical");
        AssertEqual(SenseCategory.Medical, ItemClassifier.Classify("Rigidbody", new List<string> { "Smoke", "ID" }, "cigarette_bactrian"), "cigarette is medical");
        AssertEqual(SenseCategory.Medical, ItemClassifier.Classify("Rigidbody", new List<string> { "Smoke", "ID" }, "weed_bag"), "weed is medical");
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("Untagged", new List<string> { "ID" }, "cigar_bud_item"), "cigar bud stays general");
    }

    private static void TestWaveTiming()
    {
        float reach = SenseMath.WaveReach(10f);
        float arrival = SenseMath.WaveArrivalSeconds(10f, 28f, reach);
        AssertClose(10f, SenseMath.WaveRadiusAt(arrival, 28f, reach), 0.01f, "wave reaches the scan radius when it says it does");
        AssertTrue(SenseMath.WaveRadiusAt(60f, 28f, reach) <= reach, "wave never passes its reach");
        AssertTrue(SenseMath.WaveVisibleSeconds(28f, reach, 1.6f) > arrival + 1.6f, "trail outlasts the sweep of the scan radius");

        // The last echo ring follows the front by 0.86 s, even on the shortest, fastest pulse.
        float shortReach = SenseMath.WaveReach(5f);
        float dissolved = SenseMath.WaveArrivalSeconds(shortReach * 0.95f, 100f, shortReach);
        AssertTrue(SenseMath.WaveVisibleSeconds(100f, shortReach, 0.2f) > dissolved + 0.86f, "last echo ring finishes");

        // Items at the edge of a small scan still light up fully with the widest fade.
        float fade = SenseMath.WaveFadeWidth(12f, 5f);
        float settled = SenseMath.WaveRadiusAt(2f, 28f, shortReach);
        AssertClose(1f, SenseMath.ComputeWaveAlpha(5f, settled, fade, 2f, 5f, 1.5f), 0.0001f, "edge item fully lit");
        AssertClose(3.5f, SenseMath.WaveFadeWidth(3.5f, 10f), 0.0001f, "default fade width unchanged");
    }
    private static void CheckItemGroups()
    {
        AssertEqual(SenseCategory.VehiclePart, ItemClassifier.Classify("vehPartRemoved", new List<string> { "ID" }, "door_car_1_L"), "door_car_1_L");
        AssertEqual(SenseCategory.VehiclePart, ItemClassifier.Classify("vehPartRemoved", new List<string> { "BumperDamage" }, "bumper_10"), "bumper_10");
        AssertEqual(SenseCategory.Medical, ItemClassifier.Classify("Rigidbody", new List<string> { "Quantity" }, "bandage_1(Clone)"), "bandage_1(Clone)");
        AssertEqual(SenseCategory.Medical, ItemClassifier.Classify("Rigidbody", new List<string> { "Food" }, "sanity_pills"), "sanity_pills");
        AssertEqual(SenseCategory.Armor, ItemClassifier.Classify("Rigidbody", new List<string> { "Armor" }, "armorplate"), "armorplate");
        AssertEqual(SenseCategory.Armor, ItemClassifier.Classify("Rigidbody", new List<string> { "Capacity" }, "bodyarmor_type_1"), "bodyarmor_type_1");
        AssertEqual(SenseCategory.Container, ItemClassifier.Classify("Rigidbody", new List<string> { "Capacity" }, "backpack_small"), "backpack_small");
        AssertEqual(SenseCategory.Container, ItemClassifier.Classify("vehPartRemoved", new List<string> { "Attach" }, "crate_metal"), "crate_metal");
        AssertEqual(SenseCategory.Gear, ItemClassifier.Classify("vehPartRemoved", new List<string> { "ItemName" }, "cassette_chill"), "cassette_chill");
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("vehPartRemoved", new List<string> { "Attach" }, "trophy_buzzgut"), "trophy_buzzgut");
        AssertEqual(SenseCategory.Repair, ItemClassifier.Classify("Rigidbody", new List<string> { "ItemName" }, "Toolbox"), "Toolbox");
        AssertEqual(SenseCategory.Weapon, ItemClassifier.Classify("Rigidbody", new List<string> { "Ammo", "Explosion" }, "grenade"), "grenade");
    }

    private static void CheckLooseDetection()
    {
        var emptyFsms = new List<string>();

        // Vanilla General items must stay General under loose detection.
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("Rigidbody", emptyFsms, "dogfood_can_empty", "Empty Can"), "empty dogfood stays General");
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("Rigidbody", emptyFsms, "alcohol_canister_empty", "Empty Canister"), "empty alcohol stays General");
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("Rigidbody", emptyFsms, "grenade_explode"), "grenade_explode stays General");
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("Rigidbody", emptyFsms, "blastlance_1_explode"), "blastlance_1_explode stays General");
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("Rigidbody", emptyFsms, "cigar_bud_item"), "cigar_bud_item stays General");
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("Rigidbody", emptyFsms, "cigarette_bud"), "cigarette_bud stays General");
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("Rigidbody", emptyFsms, "joint_bud"), "joint_bud stays General");
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("Rigidbody", emptyFsms, "plant_tobacco", "Tobacco Plant"), "plant_tobacco stays General");
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("Rigidbody", emptyFsms, "plant_weed", "Weed Plant"), "plant_weed stays General");
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("vehPartRemoved", emptyFsms, "trophy_rifle"), "trophy stays General");
        AssertEqual(SenseCategory.Medical, ItemClassifier.Classify("Untagged", emptyFsms, "Mod_Cigarettes", "Pack of Cigarettes"), "mod cigarettes -> Medical");

        // Modded items without vanilla tags or FSMs are classified loosely by prefab name, display name, or script hint.
        AssertEqual(SenseCategory.Medical, ItemClassifier.Classify("Untagged", emptyFsms, "Mod_Medkit2(Clone)"), "mod medkit");
        AssertEqual(SenseCategory.Medical, ItemClassifier.Classify("Untagged", emptyFsms, "CustomItem_04", "Military First Aid Kit"), "mod display name first aid");
        AssertEqual(SenseCategory.Ammo, ItemClassifier.Classify("Untagged", emptyFsms, "Mod_Shotgun_Shells"), "shotgun shells -> Ammo");
        AssertEqual(SenseCategory.Ammo, ItemClassifier.Classify("Untagged", emptyFsms, "CustomRifleAmmo"), "rifle ammo -> Ammo");
        AssertEqual(SenseCategory.Weapon, ItemClassifier.Classify("Untagged", emptyFsms, "Mod_9mmPistol(Clone)"), "9mm pistol -> Weapon");
        AssertEqual(SenseCategory.Ammo, ItemClassifier.Classify("Untagged", emptyFsms, "Mod_9mmBox"), "9mm box -> Ammo");
        AssertEqual(SenseCategory.Armor, ItemClassifier.Classify("Untagged", emptyFsms, "KevlarVest_Heavy"), "kevlar vest -> Armor");
        AssertEqual(SenseCategory.Repair, ItemClassifier.Classify("Untagged", emptyFsms, "Custom_RepairKit"), "repair kit -> Repair");
        AssertEqual(SenseCategory.Gear, ItemClassifier.Classify("Untagged", emptyFsms, "Camp_Sleeping_Bag"), "sleeping bag -> Gear");
        AssertEqual(SenseCategory.Gear, ItemClassifier.Classify("Untagged", emptyFsms, "Mod_FlashlightPro"), "flashlight -> Gear");
        AssertEqual(SenseCategory.Container, ItemClassifier.Classify("Untagged", emptyFsms, "TacticalBackpack"), "backpack -> Container");
        AssertEqual(SenseCategory.Liquid, ItemClassifier.Classify("Untagged", emptyFsms, "Jerrycan_Diesel"), "diesel jerrycan -> Liquid");
        AssertEqual(SenseCategory.VehiclePart, ItemClassifier.Classify("Untagged", emptyFsms, "ModdedV8Engine"), "engine -> VehiclePart");
        AssertEqual(SenseCategory.Food, ItemClassifier.Classify("Untagged", emptyFsms, "Soda_Bottle"), "soda bottle -> Food");
        AssertEqual(SenseCategory.Food, ItemClassifier.Classify("Untagged", emptyFsms, "MRE_Ration_Pack"), "MRE ration -> Food");
        AssertEqual(SenseCategory.Carcass, ItemClassifier.Classify("Untagged", emptyFsms, "MutantCorpse_01"), "corpse -> Carcass");

        // Custom script type-name fallback for generically named modded prefabs.
        AssertEqual(SenseCategory.Medical, ItemClassifier.Classify("Untagged", emptyFsms, "ModItem_01", "Item 01", new[] { "CustomStimpackBehaviour" }), "script hint -> Medical");
        // Skip tokens still override custom script hints.
        AssertEqual(SenseCategory.General, ItemClassifier.ClassifyLoose("mod_can_empty", "Empty Can", null, new[] { "LiquidCanBehaviour" }), "empty overrides script hint");
        AssertEqual(SenseCategory.General, ItemClassifier.ClassifyLoose("trophy_custom", "Boss Trophy", null, new[] { "WeaponMount" }), "trophy overrides script hint");
        // Punctuated and spaced calibers.
        AssertEqual(SenseCategory.Ammo, ItemClassifier.Classify("Untagged", emptyFsms, "Mod_5.56mm_Box"), "5.56mm box -> Ammo");
        AssertEqual(SenseCategory.Ammo, ItemClassifier.Classify("Untagged", emptyFsms, "Mod_12_Gauge"), "12 gauge -> Ammo");
    }

    private static void CheckPublicApi()
    {
        ItemSenseRegistry.ClearForTests();

        AssertEqual(12, ItemSenseApi.GetGroupNames().Length, "12 built-in groups");
        AssertTrue(ItemSenseApi.IsValidGroup(ItemSenseApi.Weapons), "Weapons constant valid");
        AssertTrue(ItemSenseApi.IsValidGroup("fuel and liquids"), "case-insensitive group valid");
        AssertTrue(ItemSenseApi.IsValidGroup("VehiclePart"), "enum alias valid");
        AssertTrue(!ItemSenseApi.IsValidGroup("NotARealGroup"), "unknown group rejected");
        AssertTrue(!ItemSenseApi.RegisterItem("bad_item", "NotARealGroup"), "RegisterItem rejects unknown group");
        AssertTrue(!ItemSenseApi.RegisterPrefix("bad_", "CustomNewGroup"), "RegisterPrefix rejects custom groups");

        int v0 = ItemSenseRegistry.Version;
        AssertTrue(ItemSenseApi.RegisterItem("mod_special(Clone)", ItemSenseApi.Medical, "Super Medkit"), "RegisterItem succeeds");
        AssertTrue(ItemSenseRegistry.Version > v0, "registration bumps version");
        AssertTrue(ItemSenseRegistry.TryMatchName("mod_special(Clone)", out SenseCategory cat, out string disp), "exact match hits");
        AssertEqual(SenseCategory.Medical, cat, "exact match category");
        AssertEqual("Super Medkit", disp, "exact match display name");
        AssertTrue(ItemSenseRegistry.TryMatchName("MOD_SPECIAL", out cat, out disp), "case-insensitive without Clone");
        AssertEqual(SenseCategory.Medical, cat, "case-insensitive category");

        // Longer prefix overrides shorter prefix; exact item overrides prefix.
        AssertTrue(ItemSenseApi.RegisterPrefix("mod_", ItemSenseApi.Gear), "short prefix registered");
        AssertTrue(ItemSenseApi.RegisterPrefix("mod_gun_", ItemSenseApi.Weapons), "long prefix registered");
        AssertTrue(ItemSenseRegistry.TryMatchName("mod_gun_ak(Clone)", out cat, out _), "long prefix matches");
        AssertEqual(SenseCategory.Weapon, cat, "long prefix wins over short");
        AssertTrue(ItemSenseRegistry.TryMatchName("mod_compass", out cat, out _), "short prefix matches");
        AssertEqual(SenseCategory.Gear, cat, "short prefix category");
        AssertTrue(ItemSenseRegistry.TryMatchName("mod_special", out cat, out _), "exact still wins over prefix");
        AssertEqual(SenseCategory.Medical, cat, "exact beats prefix");

        // IgnoreItem overrides exact registration and can be removed.
        AssertTrue(ItemSenseRegistry.IsIgnoreToken("Ignore"), "IsIgnoreToken recognizes Ignore");
        AssertTrue(ItemSenseRegistry.IsIgnoreToken("none"), "IsIgnoreToken recognizes none");
        AssertTrue(!ItemSenseRegistry.IsIgnoreToken("Weapons"), "IsIgnoreToken rejects group");
        AssertTrue(ItemSenseApi.IgnoreItem("mod_special"), "IgnoreItem succeeds");
        AssertTrue(ItemSenseRegistry.HasIgnoredItems, "HasIgnoredItems true");
        AssertTrue(ItemSenseRegistry.IsIgnored("mod_special(Clone)"), "IsIgnored matches with Clone");
        AssertTrue(!ItemSenseRegistry.TryMatchName("mod_special", out _, out _), "IgnoreItem clears exact rule");
        AssertTrue(ItemSenseApi.UnignoreItem("mod_special"), "UnignoreItem succeeds");
        AssertTrue(!ItemSenseRegistry.HasIgnoredItems, "HasIgnoredItems false");
        AssertTrue(!ItemSenseRegistry.IsIgnored("mod_special"), "no longer ignored");

        // UnregisterItem removes exact rule cleanly.
        AssertTrue(ItemSenseApi.RegisterItem("temp_mod_item", ItemSenseApi.Repair), "register temp item");
        AssertTrue(ItemSenseApi.UnregisterItem("temp_mod_item(Clone)"), "UnregisterItem removes with Clone");
        AssertTrue(!ItemSenseApi.UnregisterItem("temp_mod_item"), "second UnregisterItem returns false");
        AssertTrue(!ItemSenseRegistry.TryMatchName("temp_mod_item", out _, out _), "temp item no longer matched");

        // Unregister cleans up cleanly.
        AssertTrue(ItemSenseApi.UnregisterPrefix("mod_gun_"), "UnregisterPrefix succeeds");
        AssertTrue(ItemSenseRegistry.TryMatchName("mod_gun_ak", out cat, out _), "falls back to short prefix");
        AssertEqual(SenseCategory.Gear, cat, "fallback prefix category");
        AssertTrue(ItemSenseApi.UnregisterPrefix("mod_"), "remove short prefix");
        AssertTrue(!ItemSenseRegistry.TryMatchName("mod_gun_ak", out _, out _), "no prefix left");

        // Classifier register/unregister without crashing on duplicates or nulls.
        Func<UnityEngine.GameObject, string> cb = _ => ItemSenseApi.Ammo;
        AssertTrue(ItemSenseApi.RegisterClassifier(cb), "RegisterClassifier succeeds");
        AssertTrue(!ItemSenseApi.RegisterClassifier(cb), "duplicate RegisterClassifier returns false");
        AssertTrue(ItemSenseRegistry.HasClassifiers, "HasClassifiers true");
        AssertTrue(ItemSenseApi.UnregisterClassifier(cb), "UnregisterClassifier succeeds");
        AssertTrue(!ItemSenseRegistry.HasClassifiers, "HasClassifiers false after unregister");

        ItemSenseRegistry.ClearForTests();
    }

    private static void CheckFilterCycle()
    {
        // Full cycle through all 12 categories returns to All (null).
        SenseCategory? current = null;
        var visited = new List<SenseCategory>();
        for (int i = 0; i < 12; i++)
        {
            current = SenseCategoryInfo.NextFilter(current, _ => true);
            AssertTrue(current.HasValue, $"cycle step {i} should return a category");
            visited.Add(current.Value);
            AssertTrue(!string.IsNullOrWhiteSpace(SenseCategoryInfo.GetDisplayName(current.Value)), $"display name for {current.Value}");
        }
        AssertEqual(12, visited.Count, "cycles all 12 groups");
        AssertEqual(SenseCategory.Weapon, visited[0], "first cycled group is Weapons");
        AssertEqual(SenseCategory.General, visited[11], "last cycled group is General");
        AssertTrue(!SenseCategoryInfo.NextFilter(current, _ => true).HasValue, "wraps back to All (null)");

        // Skips disabled categories and handles all-disabled safely.
        Func<SenseCategory, bool> onlyMedAndAmmo = c => c == SenseCategory.Ammo || c == SenseCategory.Medical;
        AssertEqual(SenseCategory.Ammo, SenseCategoryInfo.NextFilter(null, onlyMedAndAmmo).Value, "skips disabled to Ammo");
        AssertEqual(SenseCategory.Medical, SenseCategoryInfo.NextFilter(SenseCategory.Ammo, onlyMedAndAmmo).Value, "skips disabled to Medical");
        AssertTrue(!SenseCategoryInfo.NextFilter(SenseCategory.Medical, onlyMedAndAmmo).HasValue, "wraps to All after last enabled");
        AssertTrue(!SenseCategoryInfo.NextFilter(null, _ => false).HasValue, "all disabled stays All");
    }

    private static void AssertTrue(bool cond, string label)
    {
        if (!cond)
        {
            Console.Error.WriteLine($"FAIL [{label}]");
            _failures++;
        }
    }

    private static void AssertClose(float expected, float actual, float eps, string label)
    {
        if (Math.Abs(expected - actual) > eps)
        {
            Console.Error.WriteLine($"FAIL [{label}]: expected {expected}, got {actual}");
            _failures++;
        }
    }

    private static void AssertEqual<T>(T expected, T actual, string label)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            Console.Error.WriteLine($"FAIL [{label}]: expected '{expected}', got '{actual}'");
            _failures++;
        }
    }
}

using System;
using System.Collections.Generic;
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
        AssertEqual(SenseCategory.General, ItemClassifier.Classify("Untagged", new List<string> { "ID" }, "Cigar"), "general");
    }

    private static void TestWaveTiming()
    {
        float reach = SenseMath.WaveReach(10f);
        float arrival = SenseMath.WaveArrivalSeconds(10f, 28f, reach);
        AssertClose(10f, SenseMath.WaveRadiusAt(arrival, 28f, reach), 0.01f, "wave reaches the scan radius when it says it does");
        AssertTrue(SenseMath.WaveRadiusAt(60f, 28f, reach) <= reach, "wave never passes its reach");
        AssertTrue(SenseMath.WaveVisibleSeconds(28f, reach, 1.6f) > arrival + 1.6f, "trail outlasts the sweep of the scan radius");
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

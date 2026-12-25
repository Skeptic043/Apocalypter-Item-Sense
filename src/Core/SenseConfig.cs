using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace ItemSense.Core
{
    internal static class SenseConfig
    {
        public static ConfigEntry<bool> Apocasetter;
        public static ConfigEntry<bool> Enabled;
        public static ConfigEntry<KeyboardShortcut> PulseKey;
        public static ConfigEntry<KeyboardShortcut> FilterCycleKey;

        public static ConfigEntry<float> Radius;
        public static ConfigEntry<float> WaveSpeed;
        public static ConfigEntry<float> WaveFadeWidth;
        public static ConfigEntry<float> HoldDuration;
        public static ConfigEntry<float> FadeOutDuration;
        public static ConfigEntry<float> Cooldown;

        public static ConfigEntry<bool> ShowPulseWave;
        public static ConfigEntry<Color> PulseWaveColor;
        public static ConfigEntry<float> PulseWaveWidth;
        public static ConfigEntry<float> PulseWaveIntensity;
        public static ConfigEntry<float> PulseWaveTrail;

        public static ConfigEntry<bool> PlayPulseSound;
        public static ConfigEntry<float> PulseSoundVolume;

        public static ConfigEntry<bool> OutlineEnabled;
        public static ConfigEntry<float> OutlineThickness;
        public static ConfigEntry<float> OutlineIntensity;
        public static ConfigEntry<float> GlowIntensity;
        public static ConfigEntry<float> InnerTint;
        public static ConfigEntry<bool> OccludeBehindWalls;
        public static ConfigEntry<float> OcclusionDepthBias;

        public static ConfigEntry<bool> ShowLeaderLines;
        public static ConfigEntry<bool> ShowLabels;
        public static ConfigEntry<float> LabelDistance;
        public static ConfigEntry<float> CrosshairLabelRadius;
        public static ConfigEntry<int> LabelFontSize;
        public static ConfigEntry<bool> ShowDistanceInLabel;
        public static ConfigEntry<int> MaxVisibleLabels;
        public static ConfigEntry<bool> StackDuplicateLabels;
        public static ConfigEntry<float> StackDistanceMeters;

        public static ConfigEntry<bool> IgnoreBoltedVehicleParts;

        public static ConfigEntry<bool> ShowGeneral;
        public static ConfigEntry<bool> ShowWeapons;
        public static ConfigEntry<bool> ShowAmmo;
        public static ConfigEntry<bool> ShowFood;
        public static ConfigEntry<bool> ShowLiquids;
        public static ConfigEntry<bool> ShowContainers;
        public static ConfigEntry<bool> ShowVehicleParts;
        public static ConfigEntry<bool> ShowRepair;
        public static ConfigEntry<bool> ShowCarcasses;
        public static ConfigEntry<bool> ShowMedical;
        public static ConfigEntry<bool> ShowArmor;
        public static ConfigEntry<bool> ShowGear;

        public static ConfigEntry<Color> ColorGeneral;
        public static ConfigEntry<Color> ColorWeapons;
        public static ConfigEntry<Color> ColorAmmo;
        public static ConfigEntry<Color> ColorFood;
        public static ConfigEntry<Color> ColorLiquids;
        public static ConfigEntry<Color> ColorContainers;
        public static ConfigEntry<Color> ColorVehicleParts;
        public static ConfigEntry<Color> ColorRepair;
        public static ConfigEntry<Color> ColorCarcasses;
        public static ConfigEntry<Color> ColorMedical;
        public static ConfigEntry<Color> ColorArmor;
        public static ConfigEntry<Color> ColorGear;

        public static void Bind(ConfigFile config)
        {
            Apocasetter = config.Bind("General", "Apocasetter", true,
                "Show in the Apocasetter Mods menu.");
            Enabled = config.Bind("General", "Enabled", true,
                "Enable Item Sense. Turn off to immediately clear any active pulse.");
            PulseKey = config.Bind("General", "Pulse shortcut", new KeyboardShortcut(KeyCode.I),
                "Press a key or key combination to rebind the Item Sense pulse.");
            FilterCycleKey = config.Bind("General", "Filter cycle shortcut", new KeyboardShortcut(KeyCode.I, KeyCode.LeftAlt),
                "Press a key or key combination to cycle between scanning all items and scanning a single category.");

            Radius = config.Bind("Pulse", "Scan radius (meters)", 10f,
                new ConfigDescription("Maximum distance from the player scanned when pulsing.",
                    new AcceptableValueRange<float>(5f, 60f)));
            WaveSpeed = config.Bind("Pulse", "Wave speed (m/s)", 35f,
                new ConfigDescription("How fast the pulse ring launches. It slows down as it travels outward.",
                    new AcceptableValueRange<float>(8f, 100f)));
            WaveFadeWidth = config.Bind("Pulse", "Wave fade width (meters)", 3.5f,
                new ConfigDescription("Softness of the leading edge as the pulse sweeps over an item. Uses at most half the scan radius.",
                    new AcceptableValueRange<float>(0.5f, 12f)));
            HoldDuration = config.Bind("Pulse", "Hold duration (seconds)", 4.5f,
                new ConfigDescription("How long highlighted items stay visible before fading out.",
                    new AcceptableValueRange<float>(1f, 20f)));
            FadeOutDuration = config.Bind("Pulse", "Fade out duration (seconds)", 1.5f,
                new ConfigDescription("How long highlights take to fade out at the end of a pulse.",
                    new AcceptableValueRange<float>(0.25f, 6f)));
            Cooldown = config.Bind("Pulse", "Cooldown (seconds)", 0.5f,
                new ConfigDescription("Minimum delay after a pulse ends before another pulse can start.",
                    new AcceptableValueRange<float>(0f, 15f)));

            ShowPulseWave = config.Bind("Pulse Wave", "Show expanding wave", true,
                "Render a visible world-space scan ring sweeping outward across terrain and objects.");
            PulseWaveColor = config.Bind("Pulse Wave", "Wave color", new Color(1f, 1f, 1f, 1f),
                "Color of the expanding scan wave.");
            PulseWaveWidth = config.Bind("Pulse Wave", "Wave width (meters)", 0.4f,
                new ConfigDescription("Thickness of the leading scan ring.",
                    new AcceptableValueRange<float>(0.4f, 4f)));
            PulseWaveIntensity = config.Bind("Pulse Wave", "Wave intensity", 0.3f,
                new ConfigDescription("Brightness of the expanding scan wave.",
                    new AcceptableValueRange<float>(0.1f, 1.5f)));
            PulseWaveTrail = config.Bind("Pulse Wave", "Trail duration (seconds)", 0.4f,
                new ConfigDescription("How long surfaces stay lit after the wave passes over them.",
                    new AcceptableValueRange<float>(0.2f, 5f)));

            PlayPulseSound = config.Bind("Audio", "Play pulse sound", true,
                "Play an original synthesized sonar pulse sound when triggering Item Sense.");
            PulseSoundVolume = config.Bind("Audio", "Pulse sound volume", 0.55f,
                new ConfigDescription("Volume of the synthesized pulse sound.",
                    new AcceptableValueRange<float>(0f, 1f)));

            OutlineEnabled = config.Bind("Visuals", "3D glowing outlines", true,
                "Draw 3D silhouette outlines and soft glow around sensed items.");
            OutlineThickness = config.Bind("Visuals", "Outline thickness", 2.0f,
                new ConfigDescription("Pixel thickness of the sharp outer silhouette rim.",
                    new AcceptableValueRange<float>(0.75f, 5f)));
            OutlineIntensity = config.Bind("Visuals", "Outline intensity", 0.95f,
                new ConfigDescription("Opacity and brightness of the sharp outer silhouette rim.",
                    new AcceptableValueRange<float>(0.1f, 1.5f)));
            GlowIntensity = config.Bind("Visuals", "Glow intensity", 0.55f,
                new ConfigDescription("Strength of the soft outer halo around each outline.",
                    new AcceptableValueRange<float>(0f, 2f)));
            InnerTint = config.Bind("Visuals", "Inner tint", 0.06f,
                new ConfigDescription("Subtle translucent color wash across the item itself.",
                    new AcceptableValueRange<float>(0f, 0.7f)));
            OccludeBehindWalls = config.Bind("Visuals", "Occlude behind walls", true,
                "Hide occluded items (both outline and label) behind walls and solid objects.");
            OcclusionDepthBias = config.Bind("Visuals", "Occlusion depth bias", 0.05f,
                new ConfigDescription("Small forward depth margin when occlusion is enabled so flat ground items do not flicker.",
                    new AcceptableValueRange<float>(0f, 0.25f)));

            ShowLeaderLines = config.Bind("Labels", "Show leader lines", true,
                "Draw a thin leader line connecting each labeled item to its nameplate.");
            ShowLabels = config.Bind("Labels", "Show name labels", true,
                "Show floating item names and distances during a pulse.");
            LabelDistance = config.Bind("Labels", "Label distance (meters)", 10f,
                new ConfigDescription("Items closer than this can show a label and leader line while pulsed.",
                    new AcceptableValueRange<float>(0f, 60f)));
            CrosshairLabelRadius = config.Bind("Labels", "Crosshair label radius (px)", 180f,
                new ConfigDescription("Distant items within this pixel distance of screen center also qualify for a label.",
                    new AcceptableValueRange<float>(0f, 600f)));
            LabelFontSize = config.Bind("Labels", "Label font size", 13,
                new ConfigDescription("Font size of floating item labels.",
                    new AcceptableValueRange<int>(10, 24)));
            ShowDistanceInLabel = config.Bind("Labels", "Show distance in label", true,
                "Append distance in meters to each floating item label.");
            MaxVisibleLabels = config.Bind("Labels", "Max visible labels", 12,
                new ConfigDescription("Maximum number of floating labels shown at once (prioritized by crosshair proximity and distance). Remaining items keep their 3D outlines.",
                    new AcceptableValueRange<int>(1, 40)));
            StackDuplicateLabels = config.Bind("Labels", "Stack nearby duplicates", true,
                "Combine identical nearby item labels into a single count (for example Bandage x3).");
            StackDistanceMeters = config.Bind("Labels", "Stack distance (meters)", 2.5f,
                new ConfigDescription("World-space distance within which identical item names combine into one label.",
                    new AcceptableValueRange<float>(0.5f, 10f)));

            IgnoreBoltedVehicleParts = config.Bind("Filters", "Ignore bolted vehicle parts", true,
                "Skip vehicle parts that are currently attached to a vehicle.");

            ShowGeneral = config.Bind("Categories", "Show general items", true, "Highlight miscellaneous loose items.");
            ShowWeapons = config.Bind("Categories", "Show weapons", true, "Highlight weapons.");
            ShowAmmo = config.Bind("Categories", "Show ammo", true, "Highlight ammo boxes and loose rounds.");
            ShowFood = config.Bind("Categories", "Show food", true, "Highlight food and drink.");
            ShowLiquids = config.Bind("Categories", "Show fuel and liquids", true, "Highlight fuel, oil, water, and canisters.");
            ShowContainers = config.Bind("Categories", "Show backpacks and storage", true, "Highlight backpacks, crates, and boxes.");
            ShowVehicleParts = config.Bind("Categories", "Show loose vehicle parts", true, "Highlight detached vehicle parts.");
            ShowRepair = config.Bind("Categories", "Show repair items", true, "Highlight repair boxes and toolboxes.");
            ShowMedical = config.Bind("Categories", "Show medical", true, "Highlight bandages, first aid kits, pills, and smokes.");
            ShowArmor = config.Bind("Categories", "Show armor", true, "Highlight body armor and armor plates.");
            ShowGear = config.Bind("Categories", "Show gear", true, "Highlight flashlights, batteries, camping gear, cassettes, and nuts.");
            ShowCarcasses = config.Bind("Categories", "Show carcasses", true, "Highlight animal and mutant carcasses.");

            ColorGeneral = config.Bind("Colors", "General", (Color)new Color32(0x8F, 0x9B, 0xA8, 255), "Outline and label color for general items.");
            ColorWeapons = config.Bind("Colors", "Weapons", (Color)new Color32(0xFF, 0x3B, 0x3B, 255), "Outline and label color for weapons and grenades.");
            ColorAmmo = config.Bind("Colors", "Ammo", (Color)new Color32(0xFF, 0xDD, 0x1F, 255), "Outline and label color for ammo.");
            ColorFood = config.Bind("Colors", "Food", (Color)new Color32(0x5F, 0xE0, 0x4A, 255), "Outline and label color for food and drink.");
            ColorMedical = config.Bind("Colors", "Medical", (Color)new Color32(0xFF, 0x85, 0xC8, 255), "Outline and label color for bandages, first aid kits, pills, and smokes.");
            ColorArmor = config.Bind("Colors", "Armor", (Color)new Color32(0x3F, 0x82, 0xFF, 255), "Outline and label color for body armor and armor plates.");
            ColorGear = config.Bind("Colors", "Gear", (Color)new Color32(0xFF, 0xFF, 0xFF, 255), "Outline and label color for flashlights, batteries, camping gear, cassettes, and nuts.");
            ColorLiquids = config.Bind("Colors", "Fuel and liquids", (Color)new Color32(0x3D, 0xDC, 0xFF, 255), "Outline and label color for fuel, oil, and water.");
            ColorContainers = config.Bind("Colors", "Backpacks and storage", (Color)new Color32(0xBC, 0x5C, 0xFF, 255), "Outline and label color for backpacks, crates, and boxes.");
            ColorVehicleParts = config.Bind("Colors", "Vehicle parts", (Color)new Color32(0xFF, 0x8A, 0x1F, 255), "Outline and label color for loose vehicle parts.");
            ColorRepair = config.Bind("Colors", "Repair items", (Color)new Color32(0x14, 0xCF, 0xA0, 255), "Outline and label color for repair boxes and toolboxes.");
            ColorCarcasses = config.Bind("Colors", "Carcasses", (Color)new Color32(0xA3, 0x44, 0x68, 255), "Outline and label color for carcasses.");
        }

        public static bool IsCategoryEnabled(SenseCategory category)
        {
            switch (category)
            {
                case SenseCategory.Weapon: return ShowWeapons.Value;
                case SenseCategory.Ammo: return ShowAmmo.Value;
                case SenseCategory.Food: return ShowFood.Value;
                case SenseCategory.Liquid: return ShowLiquids.Value;
                case SenseCategory.Container: return ShowContainers.Value;
                case SenseCategory.VehiclePart: return ShowVehicleParts.Value;
                case SenseCategory.Repair: return ShowRepair.Value;
                case SenseCategory.Carcass: return ShowCarcasses.Value;
                case SenseCategory.Medical: return ShowMedical.Value;
                case SenseCategory.Armor: return ShowArmor.Value;
                case SenseCategory.Gear: return ShowGear.Value;
                default: return ShowGeneral.Value;
            }
        }

        public static Color GetCategoryColor(SenseCategory category)
        {
            switch (category)
            {
                case SenseCategory.Weapon: return ColorWeapons.Value;
                case SenseCategory.Ammo: return ColorAmmo.Value;
                case SenseCategory.Food: return ColorFood.Value;
                case SenseCategory.Liquid: return ColorLiquids.Value;
                case SenseCategory.Container: return ColorContainers.Value;
                case SenseCategory.VehiclePart: return ColorVehicleParts.Value;
                case SenseCategory.Repair: return ColorRepair.Value;
                case SenseCategory.Carcass: return ColorCarcasses.Value;
                case SenseCategory.Medical: return ColorMedical.Value;
                case SenseCategory.Armor: return ColorArmor.Value;
                case SenseCategory.Gear: return ColorGear.Value;
                default: return ColorGeneral.Value;
            }
        }

        // Check MainKey and configured modifiers directly instead of KeyboardShortcut.IsDown(),
        // because BepInEx 5 blocks KeyboardShortcut.IsDown() whenever any other key (such as WASD) is held.
        public static bool IsTriggerDown()
        {
            return IsShortcutDown(PulseKey.Value);
        }

        public static bool IsFilterCycleDown()
        {
            return IsShortcutDown(FilterCycleKey.Value);
        }

        public static bool IsShortcutDown(KeyboardShortcut shortcut)
        {
            if (shortcut.MainKey == KeyCode.None || !Input.GetKeyDown(shortcut.MainKey))
            {
                return false;
            }

            IEnumerable<KeyCode> mods = shortcut.Modifiers;
            if (mods != null)
            {
                foreach (KeyCode mod in mods)
                {
                    if (mod != KeyCode.None && !Input.GetKey(mod))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public static bool IsConfigKeyChange(string section)
        {
            return string.Equals(section, "Colors", StringComparison.Ordinal)
                || string.Equals(section, "Categories", StringComparison.Ordinal)
                || string.Equals(section, "Visuals", StringComparison.Ordinal)
                || string.Equals(section, "Labels", StringComparison.Ordinal)
                || string.Equals(section, "Pulse Wave", StringComparison.Ordinal);
        }
    }
}

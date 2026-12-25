using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;

namespace ItemSense.Core
{
    // Optional reflection bridge for BepInEx Configuration Manager and Apocasetter so an active pulse
    // stays visible while adjusting live settings and keystrokes in the settings UI do not trigger pulses.
    internal static class ConfigManagerBridge
    {
        private const string ConfigManagerTypeName = "ConfigurationManager.ConfigurationManager";
        private const string ApocasetterGuid = "com.denis.apocalypter.apocasetter";
        private const string ApocasetterBlockerTypeName = "Apocasetter.InputBlocker";

        private static bool _resolved;
        private static BaseUnityPlugin _configManagerInstance;
        private static PropertyInfo _displayingProp;
        private static FieldInfo _apocasetterActiveField;

        public static bool IsOpen()
        {
            if (!_resolved)
            {
                _resolved = true;
                foreach (PluginInfo info in Chainloader.PluginInfos.Values)
                {
                    if (info?.Instance == null)
                    {
                        continue;
                    }

                    Type pluginType = info.Instance.GetType();
                    if (_configManagerInstance == null && pluginType.FullName == ConfigManagerTypeName)
                    {
                        _configManagerInstance = info.Instance;
                        _displayingProp = pluginType.GetProperty("DisplayingWindow", BindingFlags.Public | BindingFlags.Instance);
                    }
                    else if (_apocasetterActiveField == null
                        && string.Equals(info.Metadata?.GUID, ApocasetterGuid, StringComparison.OrdinalIgnoreCase))
                    {
                        Type blockerType = pluginType.Assembly.GetType(ApocasetterBlockerTypeName);
                        _apocasetterActiveField = blockerType?.GetField("Active", BindingFlags.Public | BindingFlags.Static);
                    }
                }
            }

            if (_configManagerInstance && _displayingProp != null)
            {
                try
                {
                    if (_displayingProp.GetValue(_configManagerInstance, null) is bool open && open)
                    {
                        return true;
                    }
                }
                catch
                {
                }
            }

            if (_apocasetterActiveField != null)
            {
                try
                {
                    if (_apocasetterActiveField.GetValue(null) is bool active && active)
                    {
                        return true;
                    }
                }
                catch
                {
                }
            }

            return false;
        }
    }
}

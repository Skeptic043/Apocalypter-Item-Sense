using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;

namespace ItemSense.Core
{
    // Optional reflection bridge to keep an active pulse visible while the user tweaks settings in BepInEx Configuration Manager.
    internal static class ConfigManagerBridge
    {
        private const string TypeName = "ConfigurationManager.ConfigurationManager";
        private static bool _resolved;
        private static BaseUnityPlugin _instance;
        private static PropertyInfo _displayingProp;

        public static bool IsOpen()
        {
            if (!_resolved)
            {
                _resolved = true;
                foreach (PluginInfo info in Chainloader.PluginInfos.Values)
                {
                    if (info?.Instance != null && info.Instance.GetType().FullName == TypeName)
                    {
                        _instance = info.Instance;
                        _displayingProp = _instance.GetType().GetProperty("DisplayingWindow", BindingFlags.Public | BindingFlags.Instance);
                        break;
                    }
                }
            }

            if (!_instance || _displayingProp == null)
            {
                return false;
            }

            try
            {
                return _displayingProp.GetValue(_instance, null) is bool open && open;
            }
            catch
            {
                return false;
            }
        }
    }
}

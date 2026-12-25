using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using ItemSense.Core;
using ItemSense.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ItemSense
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.skeptic043.apocalypter.itemsense";
        public const string PluginName = "Item Sense";
        public const string PluginVersion = "0.2.3";

        internal static ManualLogSource Log { get; private set; }

        private ApocalypterItemProvider _provider;
        private SensePulseController _controller;

        private void Awake()
        {
            Log = Logger;
            SenseConfig.Bind(Config);
            Config.SettingChanged += OnSettingChanged;

            _provider = new ApocalypterItemProvider();
            _controller = new SensePulseController(_provider, Log);

            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            Camera.onPreRender += OnCameraPreRender;

            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid())
            {
                _provider.OnSceneLoaded(active);
            }

            Log.LogInfo($"{PluginName} {PluginVersion} loaded (pulse key: {SenseConfig.PulseKey.Value}).");
        }

        private void Update()
        {
            _controller?.Update();
        }

        private void OnDestroy()
        {
            Camera.onPreRender -= OnCameraPreRender;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            Config.SettingChanged -= OnSettingChanged;
            _controller?.Dispose();
            _controller = null;
            _provider = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _controller?.Reset();
            _provider?.OnSceneLoaded(scene);
        }

        private void OnSceneUnloaded(Scene scene)
        {
            _controller?.Reset();
        }

        private void OnCameraPreRender(Camera cam)
        {
            _controller?.OnCameraPreRender(cam);
        }

        private void OnSettingChanged(object sender, SettingChangedEventArgs e)
        {
            if (_controller == null)
            {
                return;
            }

            if (e?.ChangedSetting == SenseConfig.Enabled || SenseConfig.IsConfigKeyChange(e?.ChangedSetting?.Definition?.Section))
            {
                _controller.RefreshStyles();
            }
        }
    }
}

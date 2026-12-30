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
        public const string PluginVersion = "0.2.4";

        internal static ManualLogSource Log { get; private set; }

        private void Awake()
        {
            Log = Logger;
            SenseConfig.Bind(Config);

            // Host the runtime loop on a HideAndDontSave object so it survives when BepInEx_Manager
            // is destroyed on startup under default BepInEx 5 (HideManagerGameObject = false).
            var runnerGo = new GameObject("ItemSense_Runner")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            DontDestroyOnLoad(runnerGo);
            SenseRunner runner = runnerGo.AddComponent<SenseRunner>();
            runner.Initialize(Config, Log);

            Log.LogInfo($"{PluginName} {PluginVersion} loaded (pulse key: {SenseConfig.PulseKey.Value}).");
        }

        private sealed class SenseRunner : MonoBehaviour
        {
            private ConfigFile _config;
            private ApocalypterItemProvider _provider;
            private SensePulseController _controller;

            public void Initialize(ConfigFile config, ManualLogSource log)
            {
                _config = config;
                _provider = new ApocalypterItemProvider();
                _controller = new SensePulseController(_provider, log);

                _config.SettingChanged += OnSettingChanged;
                SceneManager.sceneLoaded += OnSceneLoaded;
                SceneManager.sceneUnloaded += OnSceneUnloaded;
                Camera.onPreRender += OnCameraPreRender;

                Scene active = SceneManager.GetActiveScene();
                if (active.IsValid())
                {
                    _provider.OnSceneLoaded(active);
                }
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
                if (_config != null)
                {
                    _config.SettingChanged -= OnSettingChanged;
                    _config = null;
                }

                _controller?.Dispose();
                _controller = null;
                _provider = null;
            }

            private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
            {
                if (mode == LoadSceneMode.Additive)
                {
                    return;
                }

                _controller?.Reset();
                _provider?.OnSceneLoaded(scene);
            }

            private void OnSceneUnloaded(Scene scene)
            {
                if (scene.name == "Game")
                {
                    _controller?.Reset();
                }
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
}

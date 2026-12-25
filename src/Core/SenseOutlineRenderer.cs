using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;

namespace ItemSense.Core
{
    internal sealed class SenseOutlineRenderer
    {
        private const string BundleResourceName = "ItemSense.Assets.itemsense_shaders.bundle";
        private const string ShaderAssetName = "Hidden/ItemSense/Outline";
        private const CameraEvent AttachEvent = CameraEvent.AfterForwardAlpha;

        private static readonly int SenseColorId = Shader.PropertyToID("_SenseColor");
        private static readonly int DepthBiasId = Shader.PropertyToID("_DepthBias");
        private static readonly int UseDepthId = Shader.PropertyToID("_UseDepth");
        private static readonly int BlurStepId = Shader.PropertyToID("_BlurStep");
        private static readonly int BlurTexId = Shader.PropertyToID("_BlurTex");
        private static readonly int OutlineThicknessId = Shader.PropertyToID("_OutlineThickness");
        private static readonly int OutlineIntensityId = Shader.PropertyToID("_OutlineIntensity");
        private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");
        private static readonly int InnerTintId = Shader.PropertyToID("_InnerTint");
        private static readonly int MaskRtId = Shader.PropertyToID("_ItemSenseMaskRT");
        private static readonly int BlurTempRtId = Shader.PropertyToID("_ItemSenseBlurTempRT");
        private static readonly int BlurRtId = Shader.PropertyToID("_ItemSenseBlurRT");
        private static readonly int InvProjId = Shader.PropertyToID("_ItemSenseInvProj");
        private static readonly int CamToWorldId = Shader.PropertyToID("_ItemSenseCamToWorld");
        private static readonly int PulseOriginId = Shader.PropertyToID("_PulseOrigin");
        private static readonly int PulseWaveColorId = Shader.PropertyToID("_PulseWaveColor");
        private static readonly int WaveElapsedId = Shader.PropertyToID("_WaveElapsed");
        private static readonly int WaveSpeedId = Shader.PropertyToID("_WaveSpeed");
        private static readonly int WaveReachId = Shader.PropertyToID("_WaveReach");
        private static readonly int WaveTrailId = Shader.PropertyToID("_WaveTrail");
        private static readonly int WaveWidthId = Shader.PropertyToID("_WaveWidth");
        private static readonly int WaveIntensityId = Shader.PropertyToID("_WaveIntensity");
        private static readonly int ZTestId = Shader.PropertyToID("_ZTest");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly ManualLogSource _log;
        private AssetBundle _bundle;
        private Material _outlineMaterial;
        private Material _fallbackMaterial;
        private bool _usingFallback;
        private bool _initialized;

        private Camera _attachedCamera;
        private DepthTextureMode _savedDepthMode;
        private bool _depthModeOverridden;
        private CommandBuffer _commandBuffer;
        private readonly List<MaterialPropertyBlock> _mpbPool = new List<MaterialPropertyBlock>(64);

        public SenseOutlineRenderer(ManualLogSource log)
        {
            _log = log;
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _commandBuffer = new CommandBuffer { name = "ItemSense_Outlines" };

            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(BundleResourceName))
                {
                    if (stream != null)
                    {
                        byte[] data = new byte[stream.Length];
                        int offset = 0;
                        while (offset < data.Length)
                        {
                            int read = stream.Read(data, offset, data.Length - offset);
                            if (read <= 0) break;
                            offset += read;
                        }

                        _bundle = AssetBundle.LoadFromMemory(data);
                        if (_bundle != null)
                        {
                            Shader[] shaders = _bundle.LoadAllAssets<Shader>();
                            Shader shader = (shaders != null && shaders.Length > 0 ? shaders[0] : null)
                                ?? _bundle.LoadAsset<Shader>(ShaderAssetName)
                                ?? Shader.Find(ShaderAssetName);

                            if (shader && shader.isSupported)
                            {
                                _outlineMaterial = new Material(shader)
                                {
                                    name = "ItemSense_OutlineMaterial",
                                    hideFlags = HideFlags.HideAndDontSave
                                };
                                _usingFallback = false;
                                _log?.LogInfo($"Loaded outline shader '{shader.name}' from embedded bundle.");
                                return;
                            }

                            _log?.LogWarning("Embedded outline shader loaded but is not supported; falling back to translucent tint.");
                        }
                        else
                        {
                            _log?.LogWarning("Failed to load embedded outline AssetBundle; falling back to translucent tint.");
                        }
                    }
                    else
                    {
                        _log?.LogWarning($"Embedded resource '{BundleResourceName}' not found; falling back to translucent tint.");
                    }
                }
            }
            catch (System.Exception ex)
            {
                _log?.LogWarning($"Error loading outline shader bundle: {ex.Message}; falling back to translucent tint.");
            }

            Shader fallback = Shader.Find("Hidden/Internal-Colored");
            if (fallback)
            {
                _fallbackMaterial = new Material(fallback)
                {
                    name = "ItemSense_FallbackMaterial",
                    hideFlags = HideFlags.HideAndDontSave
                };
                _fallbackMaterial.SetInt(SrcBlendId, (int)BlendMode.SrcAlpha);
                _fallbackMaterial.SetInt(DstBlendId, (int)BlendMode.OneMinusSrcAlpha);
                _fallbackMaterial.SetInt(ZWriteId, 0);
                _usingFallback = true;
                _log?.LogInfo("Using Hidden/Internal-Colored fallback tint renderer.");
            }
            else
            {
                _log?.LogWarning("No usable outline or fallback shader found.");
            }
        }

        // Attaches the command buffer and enables depth texture before culling so _CameraDepthTexture
        // is ready on the first rendered frame of a pulse.
        public void PrepareCamera(Camera cam, bool wantOutlines, bool wantWave)
        {
            if (!cam || (!wantOutlines && !wantWave))
            {
                Detach();
                return;
            }

            EnsureInitialized();
            Material activeMat = _usingFallback ? _fallbackMaterial : _outlineMaterial;
            if (!activeMat || _commandBuffer == null)
            {
                Detach();
                return;
            }

            bool occlude = SenseConfig.OccludeBehindWalls.Value;
            bool canWave = wantWave && !_usingFallback;
            if (!wantOutlines && !canWave)
            {
                Detach();
                return;
            }

            EnsureAttached(cam);
            UpdateDepthMode(cam, (occlude && wantOutlines && !_usingFallback) || canWave);
        }

        public void Render(
            Camera cam,
            List<SenseItem> items,
            float[] alphas,
            bool[] occluded,
            Vector3 pulseOrigin,
            float waveElapsed,
            float waveSpeed,
            float waveReach,
            float waveStrength)
        {
            bool wantOutlines = SenseConfig.OutlineEnabled.Value && items.Count > 0;
            bool wantWave = SenseConfig.ShowPulseWave.Value
                && waveStrength > 0f
                && waveElapsed <= SenseMath.WaveVisibleSeconds(waveSpeed, waveReach, SenseConfig.PulseWaveTrail.Value);

            PrepareCamera(cam, wantOutlines, wantWave);
            if (_attachedCamera != cam || _commandBuffer == null)
            {
                return;
            }

            bool occlude = SenseConfig.OccludeBehindWalls.Value;
            bool canWave = wantWave && !_usingFallback;

            _commandBuffer.Clear();

            if (_usingFallback)
            {
                if (wantOutlines)
                {
                    RenderFallback(items, alphas, occluded, occlude);
                }
                return;
            }

            if (canWave)
            {
                RenderPulseWave(cam, pulseOrigin, waveElapsed, waveSpeed, waveReach, waveStrength);
            }

            if (wantOutlines)
            {
                RenderSilhouetteOutline(cam, items, alphas, occluded, occlude);
            }
        }

        private void RenderPulseWave(Camera cam, Vector3 pulseOrigin, float waveElapsed, float waveSpeed, float waveReach, float waveStrength)
        {
            _outlineMaterial.SetMatrix(InvProjId, cam.projectionMatrix.inverse);
            _outlineMaterial.SetMatrix(CamToWorldId, cam.cameraToWorldMatrix);
            _outlineMaterial.SetVector(PulseOriginId, new Vector4(pulseOrigin.x, pulseOrigin.y, pulseOrigin.z, 1f));
            _outlineMaterial.SetColor(PulseWaveColorId, SenseConfig.PulseWaveColor.Value);
            _outlineMaterial.SetFloat(WaveElapsedId, waveElapsed);
            _outlineMaterial.SetFloat(WaveSpeedId, waveSpeed);
            _outlineMaterial.SetFloat(WaveReachId, waveReach);
            _outlineMaterial.SetFloat(WaveTrailId, SenseConfig.PulseWaveTrail.Value);
            _outlineMaterial.SetFloat(WaveWidthId, SenseConfig.PulseWaveWidth.Value);
            _outlineMaterial.SetFloat(WaveIntensityId, SenseConfig.PulseWaveIntensity.Value * waveStrength);

            _commandBuffer.Blit(Texture2D.blackTexture, BuiltinRenderTextureType.CameraTarget, _outlineMaterial, 3);
        }

        private void RenderSilhouetteOutline(Camera cam, List<SenseItem> items, float[] alphas, bool[] occluded, bool occlude)
        {
            _outlineMaterial.SetFloat(UseDepthId, occlude ? 1f : 0f);
            _outlineMaterial.SetFloat(DepthBiasId, SenseConfig.OcclusionDepthBias.Value);
            _outlineMaterial.SetFloat(OutlineThicknessId, SenseConfig.OutlineThickness.Value);
            _outlineMaterial.SetFloat(OutlineIntensityId, SenseConfig.OutlineIntensity.Value);
            _outlineMaterial.SetFloat(GlowIntensityId, SenseConfig.GlowIntensity.Value);
            _outlineMaterial.SetFloat(InnerTintId, SenseConfig.InnerTint.Value);

            int w = Mathf.Max(1, cam.pixelWidth);
            int h = Mathf.Max(1, cam.pixelHeight);
            int hw = Mathf.Max(1, w / 2);
            int hh = Mathf.Max(1, h / 2);

            _commandBuffer.GetTemporaryRT(MaskRtId, w, h, 0, FilterMode.Bilinear, RenderTextureFormat.ARGB32);
            _commandBuffer.GetTemporaryRT(BlurTempRtId, hw, hh, 0, FilterMode.Bilinear, RenderTextureFormat.ARGB32);
            _commandBuffer.GetTemporaryRT(BlurRtId, hw, hh, 0, FilterMode.Bilinear, RenderTextureFormat.ARGB32);

            _commandBuffer.SetRenderTarget(MaskRtId);
            _commandBuffer.ClearRenderTarget(false, true, new Color(0f, 0f, 0f, 0f));

            int mpbIndex = 0;
            bool drewAny = false;

            for (int i = 0; i < items.Count; i++)
            {
                float alpha = alphas[i];
                if (alpha <= 0.01f)
                {
                    continue;
                }

                // Skip fully occluded items so partials sticking through walls do not glow without a label.
                if (occlude && occluded[i])
                {
                    continue;
                }

                SenseItem item = items[i];
                if (item.Renderers == null)
                {
                    continue;
                }

                Color col = item.Color;
                col.a = Mathf.Clamp01(alpha);

                MaterialPropertyBlock mpb = GetMpb(mpbIndex++);
                mpb.Clear();
                mpb.SetColor(SenseColorId, col);

                for (int rIdx = 0; rIdx < item.Renderers.Length; rIdx++)
                {
                    Renderer r = item.Renderers[rIdx];
                    if (!r || !r.enabled || !r.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    if (r is MeshRenderer)
                    {
                        MeshFilter mf = r.GetComponent<MeshFilter>();
                        Mesh mesh = mf ? mf.sharedMesh : null;
                        if (!mesh) continue;

                        Matrix4x4 matrix = r.transform.localToWorldMatrix;
                        int submeshes = mesh.subMeshCount;
                        for (int s = 0; s < submeshes; s++)
                        {
                            _commandBuffer.DrawMesh(mesh, matrix, _outlineMaterial, s, 0, mpb);
                        }

                        drewAny = true;
                    }
                    else if (r is SkinnedMeshRenderer smr && smr.sharedMesh)
                    {
                        _commandBuffer.SetGlobalColor(SenseColorId, col);
                        int submeshes = smr.sharedMesh.subMeshCount;
                        for (int s = 0; s < submeshes; s++)
                        {
                            _commandBuffer.DrawRenderer(smr, _outlineMaterial, s, 0);
                        }

                        drewAny = true;
                    }
                }
            }

            if (drewAny)
            {
                _commandBuffer.SetGlobalVector(BlurStepId, new Vector2(1.5f / hw, 0f));
                _commandBuffer.Blit(MaskRtId, BlurTempRtId, _outlineMaterial, 1);

                _commandBuffer.SetGlobalVector(BlurStepId, new Vector2(0f, 1.5f / hh));
                _commandBuffer.Blit(BlurTempRtId, BlurRtId, _outlineMaterial, 1);

                _commandBuffer.SetGlobalTexture(BlurTexId, BlurRtId);
                _commandBuffer.Blit(MaskRtId, BuiltinRenderTextureType.CameraTarget, _outlineMaterial, 2);
            }

            _commandBuffer.ReleaseTemporaryRT(MaskRtId);
            _commandBuffer.ReleaseTemporaryRT(BlurTempRtId);
            _commandBuffer.ReleaseTemporaryRT(BlurRtId);
        }

        private void RenderFallback(List<SenseItem> items, float[] alphas, bool[] occluded, bool occlude)
        {
            _fallbackMaterial.SetInt(ZTestId, occlude ? (int)CompareFunction.LessEqual : (int)CompareFunction.Always);
            float tintAlpha = Mathf.Clamp01(Mathf.Max(0.25f, SenseConfig.InnerTint.Value + 0.18f));
            int mpbIndex = 0;

            for (int i = 0; i < items.Count; i++)
            {
                float alpha = alphas[i];
                if (alpha <= 0.01f) continue;
                if (occlude && occluded[i]) continue;

                SenseItem item = items[i];
                if (item.Renderers == null) continue;

                Color col = item.Color;
                col.a = Mathf.Clamp01(alpha * tintAlpha);

                MaterialPropertyBlock mpb = GetMpb(mpbIndex++);
                mpb.Clear();
                mpb.SetColor(ColorId, col);

                for (int rIdx = 0; rIdx < item.Renderers.Length; rIdx++)
                {
                    Renderer r = item.Renderers[rIdx];
                    if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;

                    if (r is MeshRenderer)
                    {
                        MeshFilter mf = r.GetComponent<MeshFilter>();
                        Mesh mesh = mf ? mf.sharedMesh : null;
                        if (!mesh) continue;

                        Matrix4x4 matrix = r.transform.localToWorldMatrix;
                        for (int s = 0; s < mesh.subMeshCount; s++)
                        {
                            _commandBuffer.DrawMesh(mesh, matrix, _fallbackMaterial, s, 0, mpb);
                        }
                    }
                }
            }
        }

        private MaterialPropertyBlock GetMpb(int index)
        {
            while (_mpbPool.Count <= index)
            {
                _mpbPool.Add(new MaterialPropertyBlock());
            }

            return _mpbPool[index];
        }

        private void EnsureAttached(Camera cam)
        {
            if (_attachedCamera == cam)
            {
                return;
            }

            Detach();
            _attachedCamera = cam;
            _attachedCamera.AddCommandBuffer(AttachEvent, _commandBuffer);
        }

        private void UpdateDepthMode(Camera cam, bool needDepth)
        {
            if (needDepth && !_depthModeOverridden)
            {
                _savedDepthMode = cam.depthTextureMode;
                cam.depthTextureMode |= DepthTextureMode.Depth;
                _depthModeOverridden = true;
            }
            else if (!needDepth && _depthModeOverridden)
            {
                RestoreDepthMode();
            }
        }

        private void RestoreDepthMode()
        {
            if (_depthModeOverridden && _attachedCamera)
            {
                _attachedCamera.depthTextureMode = _savedDepthMode;
            }

            _depthModeOverridden = false;
        }

        public void Detach()
        {
            RestoreDepthMode();
            if (_attachedCamera && _commandBuffer != null)
            {
                _attachedCamera.RemoveCommandBuffer(AttachEvent, _commandBuffer);
            }

            _commandBuffer?.Clear();
            _attachedCamera = null;
        }

        public void Dispose()
        {
            Detach();
            _commandBuffer?.Dispose();
            _commandBuffer = null;

            if (_outlineMaterial)
            {
                Object.Destroy(_outlineMaterial);
                _outlineMaterial = null;
            }

            if (_fallbackMaterial)
            {
                Object.Destroy(_fallbackMaterial);
                _fallbackMaterial = null;
            }

            if (_bundle)
            {
                _bundle.Unload(true);
                _bundle = null;
            }

            _mpbPool.Clear();
            _initialized = false;
        }
    }
}

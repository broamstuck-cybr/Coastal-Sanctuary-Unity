using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace CoastalSanctuary.Runtime
{
    [ExecuteAlways]
    [DefaultExecutionOrder(10000)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Coastal Sanctuary/Rendering/Planar Mirror Reflection")]
    public sealed class PlanarMirrorReflection : MonoBehaviour
    {
        public Renderer TargetRenderer;
        [Min(16)] public int TextureResolution = 432;
        [Min(0f)] public float ClipPlaneOffset = 0.04f;
        public LayerMask ReflectLayers = ~0;

        private static readonly int ReflectionTexId =
            Shader.PropertyToID("_ReflectionTex");
        private static readonly int PlazaReflectionId =
            Shader.PropertyToID("_SanctuaryReflectionTex");
        private static readonly int PlazaAvailableId =
            Shader.PropertyToID("_SanctuaryReflectionAvailable");

        private static bool s_IsRendering;

        private Camera _reflectionCamera;
        private HDAdditionalCameraData _cameraData;
        private readonly RenderPipeline.StandardRequest _request = new RenderPipeline.StandardRequest();
        private RenderTexture _reflectionTexture;
        private MaterialPropertyBlock _propertyBlock;
        private Renderer _boundRenderer;
        private Texture _previousTexture;
        private bool _isRendering;
        private bool _disposePending;

        private void Reset()
        {
            TargetRenderer = GetComponent<Renderer>();
        }

        private void OnEnable()
        {
            _disposePending = false;

            if (TargetRenderer == null)
                TargetRenderer = GetComponent<Renderer>();
        }

        private void OnValidate()
        {
            TextureResolution = Mathf.Clamp(TextureResolution, 16, 8192);
            ClipPlaneOffset = Mathf.Max(0f, ClipPlaneOffset);
        }

        private void OnDisable()
        {
            Shutdown();
        }

        private void OnDestroy()
        {
            Shutdown();
        }

        private void Shutdown()
        {
            ClearPlazaReflection();

            if (_isRendering)
            {
                _disposePending = true;
                return;
            }

            DisposeResources();
        }

        private static void ClearPlazaReflection()
        {
            Shader.SetGlobalFloat(PlazaAvailableId, 0f);
            Shader.SetGlobalTexture(PlazaReflectionId, Texture2D.blackTexture);
        }

        private void LateUpdate()
        {
            // WHY: A render request from beginCameraRendering would re-enter HDRP's render graph.
            if (Application.isPlaying || !Application.isBatchMode)
                RenderOnce(Camera.main);
        }

        public void RenderOnce(Camera sourceCamera)
        {
            if (s_IsRendering)
                return;

            ClearPlazaReflection();
            if (!isActiveAndEnabled || !sourceCamera || !TargetRenderer ||
                !TargetRenderer.enabled || !TargetRenderer.gameObject.activeInHierarchy ||
                sourceCamera.cameraType == CameraType.Reflection ||
                sourceCamera.cameraType == CameraType.Preview ||
                (sourceCamera.cullingMask & (1 << TargetRenderer.gameObject.layer)) == 0 ||
                sourceCamera.transform.position.y <= TargetRenderer.transform.position.y ||
                GraphicsSettings.currentRenderPipeline is not HDRenderPipelineAsset ||
                SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            s_IsRendering = true;
            _isRendering = true;

            Renderer target = TargetRenderer;
            bool previousForceRenderingOff = target.forceRenderingOff;
            RenderTexture previousActiveTexture = RenderTexture.active;

            try
            {
                if (_boundRenderer != null && _boundRenderer != target)
                    UnbindTexture();

                EnsureCamera();

                if (!EnsureTexture(sourceCamera.aspect))
                    return;

                ConfigureCamera(sourceCamera, target.transform.position.y);

                target.forceRenderingOff = true;
                _request.destination = _reflectionTexture;
                if (!RenderPipeline.SupportsRenderRequest(_reflectionCamera, _request))
                    return;

                RenderPipeline.SubmitRenderRequest(_reflectionCamera, _request);

                if (!_disposePending &&
                    isActiveAndEnabled &&
                    target != null &&
                    target == TargetRenderer)
                {
                    _reflectionTexture.GenerateMips();
                    BindTexture(target);
                    Shader.SetGlobalTexture(PlazaReflectionId, _reflectionTexture);
                    Shader.SetGlobalFloat(PlazaAvailableId, 1f);
                }
            }
            finally
            {
                _request.destination = null;
                RenderTexture.active = previousActiveTexture;

                if (target != null)
                    target.forceRenderingOff = previousForceRenderingOff;

                _isRendering = false;
                s_IsRendering = false;

                if (_disposePending)
                    DisposeResources();
            }
        }

        private void EnsureCamera()
        {
            if (_reflectionCamera == null)
            {
                var cameraObject = new GameObject(
                    $"Planar Reflection Camera ({GetInstanceID()})")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };

                cameraObject.SetActive(false);

                _reflectionCamera = cameraObject.AddComponent<Camera>();
                _reflectionCamera.enabled = false;
                _reflectionCamera.cameraType = CameraType.Reflection;

                _cameraData = cameraObject.AddComponent<HDAdditionalCameraData>();
                _cameraData.invertFaceCulling = true;
                _cameraData.xrRendering = false;
                _cameraData.customRenderingSettings = true;
                SetFrameOption(FrameSettingsField.ExposureControl, true);
                SetFrameOption(FrameSettingsField.Postprocess, false);
                SetFrameOption(FrameSettingsField.SSR, false);
                SetFrameOption(FrameSettingsField.SSAO, false);
                SetFrameOption(FrameSettingsField.ContactShadows, false);
                SetFrameOption(FrameSettingsField.Volumetrics, false);
                SetFrameOption(FrameSettingsField.MotionVectors, false);

                cameraObject.SetActive(true);
            }
        }

        private void SetFrameOption(FrameSettingsField field, bool enabled)
        {
            _cameraData.renderingPathCustomFrameSettings.SetEnabled(field, enabled);
            _cameraData.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = true;
        }

        private bool EnsureTexture(float aspect)
        {
            int limit = Mathf.Min(8192, SystemInfo.maxTextureSize);
            int height = Mathf.Clamp(TextureResolution, 16, limit);
            int width = Mathf.Min(limit, Mathf.CeilToInt(height * Mathf.Clamp(aspect, 1f, 2.4f) / 16f) * 16);

            // WHY: Reuse the wider allocation when Game and Scene views alternate.
            if (_reflectionTexture != null &&
                _reflectionTexture.width >= width &&
                _reflectionTexture.height == height)
            {
                if (_reflectionTexture.IsCreated())
                    return true;

                if (_reflectionTexture.Create())
                    return true;
            }

            ReleaseTexture();

            if (SystemInfo.SupportsRenderTextureFormat(
                    RenderTextureFormat.ARGBHalf))
            {
                _reflectionTexture = CreateTexture(
                    width, height, RenderTextureFormat.ARGBHalf);
            }

            if (_reflectionTexture == null &&
                SystemInfo.SupportsRenderTextureFormat(
                    RenderTextureFormat.ARGB32))
            {
                _reflectionTexture = CreateTexture(
                    width, height, RenderTextureFormat.ARGB32);
            }

            return _reflectionTexture != null;
        }

        private RenderTexture CreateTexture(
            int width,
            int height,
            RenderTextureFormat format)
        {
            var texture = new RenderTexture(
                width,
                height,
                24,
                format,
                RenderTextureReadWrite.Default)
            {
                name = $"Planar Reflection ({GetInstanceID()})",
                hideFlags = HideFlags.HideAndDontSave,
                dimension = TextureDimension.Tex2D,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                antiAliasing = 1,
                useMipMap = true,
                autoGenerateMips = false,
                useDynamicScale = false,
                enableRandomWrite = false
            };

            if (texture.Create())
                return texture;

            texture.Release();
            DestroyResource(texture);
            return null;
        }

        private void ConfigureCamera(Camera sourceCamera, float planeHeight)
        {
            _reflectionCamera.CopyFrom(sourceCamera);
            _reflectionCamera.enabled = false;
            _reflectionCamera.cameraType = CameraType.Reflection;
            _reflectionCamera.targetTexture = _reflectionTexture;
            _reflectionCamera.rect = new Rect(0f, 0f, 1f, 1f);
            _reflectionCamera.aspect = sourceCamera.aspect;
            _reflectionCamera.cullingMask = ReflectLayers.value;
            _reflectionCamera.useOcclusionCulling = false;
            _reflectionCamera.allowMSAA = false;
            _reflectionCamera.allowDynamicResolution = false;
            _reflectionCamera.allowHDR =
                _reflectionTexture.format == RenderTextureFormat.ARGBHalf;

            if (_reflectionCamera.clearFlags == CameraClearFlags.Depth ||
                _reflectionCamera.clearFlags == CameraClearFlags.Nothing)
            {
                _reflectionCamera.clearFlags = CameraClearFlags.SolidColor;
            }

            if (sourceCamera.TryGetComponent<HDAdditionalCameraData>(out var sourceData))
            {
                _cameraData.volumeLayerMask = sourceData.volumeLayerMask;
                _cameraData.volumeAnchorOverride = sourceData.volumeAnchorOverride
                    ? sourceData.volumeAnchorOverride : sourceCamera.transform;
                _cameraData.clearColorMode = sourceData.clearColorMode;
                _cameraData.backgroundColorHDR = sourceData.backgroundColorHDR;
            }
            else
            {
                _cameraData.volumeLayerMask = 1;
                _cameraData.volumeAnchorOverride = sourceCamera.transform;
                _cameraData.clearColorMode = HDAdditionalCameraData.ClearColorMode.Sky;
            }

            Matrix4x4 reflectionMatrix = Matrix4x4.identity;
            reflectionMatrix.m11 = -1f;
            reflectionMatrix.m13 = 2f * planeHeight;

            Transform sourceTransform = sourceCamera.transform;

            Vector3 reflectedPosition =
                reflectionMatrix.MultiplyPoint3x4(sourceTransform.position);

            Vector3 reflectedForward =
                Vector3.Reflect(sourceTransform.forward, Vector3.up);

            Vector3 reflectedUp =
                Vector3.Reflect(sourceTransform.up, Vector3.up);

            _reflectionCamera.transform.SetPositionAndRotation(
                reflectedPosition,
                Quaternion.LookRotation(reflectedForward, reflectedUp));

            Matrix4x4 viewMatrix =
                sourceCamera.worldToCameraMatrix * reflectionMatrix;

            _reflectionCamera.worldToCameraMatrix = viewMatrix;
            _reflectionCamera.projectionMatrix = sourceCamera.projectionMatrix;

            Vector3 clipPoint = new Vector3(
                0f,
                planeHeight + Mathf.Max(0f, ClipPlaneOffset),
                0f);

            Vector3 cameraSpacePoint = viewMatrix.MultiplyPoint3x4(clipPoint);
            Vector3 cameraSpaceNormal =
                viewMatrix.MultiplyVector(Vector3.up).normalized;

            Vector4 clipPlane = new Vector4(
                cameraSpaceNormal.x,
                cameraSpaceNormal.y,
                cameraSpaceNormal.z,
                -Vector3.Dot(cameraSpacePoint, cameraSpaceNormal));

            Matrix4x4 obliqueProjection =
                _reflectionCamera.CalculateObliqueMatrix(clipPlane);

            _reflectionCamera.projectionMatrix = obliqueProjection;
            _reflectionCamera.nonJitteredProjectionMatrix = obliqueProjection;
            _reflectionCamera.cullingMatrix = obliqueProjection * viewMatrix;
        }

        private void BindTexture(Renderer target)
        {
            _propertyBlock ??= new MaterialPropertyBlock();

            target.GetPropertyBlock(_propertyBlock);

            if (_boundRenderer != target)
            {
                _previousTexture = _propertyBlock.GetTexture(ReflectionTexId);

                if (_previousTexture == null)
                {
                    Material material = target.sharedMaterial;

                    if (material != null &&
                        material.HasProperty(ReflectionTexId))
                    {
                        _previousTexture =
                            material.GetTexture(ReflectionTexId);
                    }
                }

                _boundRenderer = target;
            }

            _propertyBlock.SetTexture(ReflectionTexId, _reflectionTexture);
            target.SetPropertyBlock(_propertyBlock);
        }

        private void UnbindTexture()
        {
            if (_boundRenderer != null && _propertyBlock != null)
            {
                _boundRenderer.GetPropertyBlock(_propertyBlock);

                if (_propertyBlock.GetTexture(ReflectionTexId) ==
                    _reflectionTexture)
                {
                    _propertyBlock.SetTexture(
                        ReflectionTexId,
                        _previousTexture != null
                            ? _previousTexture
                            : Texture2D.blackTexture);

                    _boundRenderer.SetPropertyBlock(_propertyBlock);
                }
            }

            _boundRenderer = null;
            _previousTexture = null;
        }

        private void ReleaseTexture()
        {
            UnbindTexture();

            if (_reflectionCamera != null)
                _reflectionCamera.targetTexture = null;

            if (_reflectionTexture == null)
                return;

            if (RenderTexture.active == _reflectionTexture)
                RenderTexture.active = null;

            _reflectionTexture.Release();
            DestroyResource(_reflectionTexture);
            _reflectionTexture = null;
        }

        private void DisposeResources()
        {
            _disposePending = false;

            ReleaseTexture();

            if (_reflectionCamera != null)
            {
                _reflectionCamera.enabled = false;
                DestroyResource(_reflectionCamera.gameObject);
            }

            _reflectionCamera = null;
            _cameraData = null;
            _propertyBlock = null;
        }

        private static void DestroyResource(Object resource)
        {
            if (resource == null)
                return;

            if (Application.isPlaying)
                Destroy(resource);
            else
                DestroyImmediate(resource);
        }
    }
}

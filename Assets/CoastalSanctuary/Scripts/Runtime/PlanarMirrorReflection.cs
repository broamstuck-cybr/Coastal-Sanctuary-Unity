using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CoastalSanctuary.Runtime
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Coastal Sanctuary/Rendering/Planar Mirror Reflection")]
    public sealed class PlanarMirrorReflection : MonoBehaviour
    {
        public Renderer TargetRenderer;
        [Min(16)] public int TextureResolution = 512;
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
        private UniversalAdditionalCameraData _cameraData;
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

            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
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
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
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

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            ClearPlazaReflection();
        }

        private void OnBeginCameraRendering(
            ScriptableRenderContext context,
            Camera sourceCamera)
        {
            if (!CanRender(sourceCamera))
                return;

            if (sourceCamera.cameraType != CameraType.Game &&
                sourceCamera.cameraType != CameraType.SceneView)
                return;

            if (sourceCamera.TryGetComponent<UniversalAdditionalCameraData>(
                    out var sourceData) &&
                sourceData.renderType == CameraRenderType.Overlay)
                return;

            int targetLayer = 1 << TargetRenderer.gameObject.layer;

            if ((sourceCamera.cullingMask & targetLayer) == 0)
                return;

            if (sourceCamera.transform.position.y <=
                TargetRenderer.transform.position.y)
                return;

            RenderReflection(sourceCamera, context, false);
        }

        public void RenderOnce(Camera sourceCamera)
        {
            if (!CanRender(sourceCamera))
                return;

            RenderReflection(sourceCamera, default, true);
        }

        private bool CanRender(Camera sourceCamera)
        {
            return !s_IsRendering &&
                   !_isRendering &&
                   isActiveAndEnabled &&
                   sourceCamera != null &&
                   sourceCamera != _reflectionCamera &&
                   sourceCamera.cameraType != CameraType.Reflection &&
                   sourceCamera.cameraType != CameraType.Preview &&
                   TargetRenderer != null &&
                   TargetRenderer.enabled &&
                   TargetRenderer.gameObject.activeInHierarchy &&
                   GraphicsSettings.currentRenderPipeline
                       is UniversalRenderPipelineAsset &&
                   RenderPipelineManager.currentPipeline
                       is UniversalRenderPipeline &&
                   SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
        }

        private void RenderReflection(
            Camera sourceCamera,
            ScriptableRenderContext context,
            bool useRenderRequest)
        {
            s_IsRendering = true;
            _isRendering = true;

            Renderer target = TargetRenderer;
            bool previousInvertCulling = GL.invertCulling;
            bool previousForceRenderingOff = target.forceRenderingOff;
            RenderTexture previousActiveTexture = RenderTexture.active;

            try
            {
                // WHY: Wet stone must never read from the texture currently being rendered.
                ClearPlazaReflection();
                if (_boundRenderer != null && _boundRenderer != target)
                    UnbindTexture();

                EnsureCamera();

                if (!EnsureTexture(sourceCamera.aspect))
                    return;

                ConfigureCamera(sourceCamera, target.transform.position.y);

                target.forceRenderingOff = true;
                GL.invertCulling = !previousInvertCulling;

                if (useRenderRequest)
                {
                    var request = new UniversalRenderPipeline.SingleCameraRequest
                    {
                        destination = _reflectionTexture
                    };

                    if (!RenderPipeline.SupportsRenderRequest(
                            _reflectionCamera, request))
                        return;

                    RenderPipeline.SubmitRenderRequest(
                        _reflectionCamera, request);
                }
                else
                {
#pragma warning disable CS0618
                    UniversalRenderPipeline.RenderSingleCamera(
                        context, _reflectionCamera);
#pragma warning restore CS0618
                }

                if (!_disposePending &&
                    isActiveAndEnabled &&
                    target != null &&
                    target == TargetRenderer)
                {
                    _reflectionTexture.GenerateMips();
                    BindTexture(target);
                    if (!useRenderRequest)
                    {
                        Shader.SetGlobalTexture(PlazaReflectionId, _reflectionTexture);
                        Shader.SetGlobalFloat(PlazaAvailableId, 1f);
                    }
                }
            }
            finally
            {
                GL.invertCulling = previousInvertCulling;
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

                _cameraData =
                    cameraObject.AddComponent<UniversalAdditionalCameraData>();

                cameraObject.SetActive(true);
            }
            else if (_cameraData == null)
            {
                _cameraData = _reflectionCamera.GetUniversalAdditionalCameraData();
            }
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

            _cameraData.renderType = CameraRenderType.Base;
            _cameraData.renderPostProcessing = false;
            _cameraData.renderShadows = true;
            _cameraData.requiresColorOption = CameraOverrideOption.Off;
            _cameraData.requiresDepthOption = CameraOverrideOption.Off;
            _cameraData.antialiasing = AntialiasingMode.None;
            _cameraData.allowXRRendering = false;

            if (sourceCamera.TryGetComponent<UniversalAdditionalCameraData>(
                    out var sourceData))
            {
                _cameraData.volumeLayerMask = sourceData.volumeLayerMask;
                _cameraData.volumeTrigger = sourceData.volumeTrigger;
                _cameraData.renderShadows = sourceData.renderShadows;
            }
            else
            {
                _cameraData.volumeLayerMask = 1;
                _cameraData.volumeTrigger = null;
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

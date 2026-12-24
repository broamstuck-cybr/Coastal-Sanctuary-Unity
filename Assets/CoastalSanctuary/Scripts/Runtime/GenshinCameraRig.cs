using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering;

namespace CoastalSanctuary.Runtime
{
    public enum CameraMode
    {
        TitleOrbit,
        GameplayOrbit,
        ShowcasePedestal
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(100)]
    public class GenshinCameraRig : MonoBehaviour
    {
        [Header("Targets")]
        public Transform GameplayTarget;
        public Transform ShowcaseTarget;

        [Header("Controls")]
        public bool FreeLookEnabled = true;
        public bool ReducedMotion = false;

        [Range(0.05f, 5f)]
        public float Sensitivity = 1.0f;

        [Header("Gameplay Orbit")]
        [SerializeField] private float gameplayFocusHeight = 1.42f;
        [SerializeField] private float gameplayDistance = 4.6f;
        [SerializeField] private float gameplayPitch = 16f;
        [SerializeField] private float gameplayYaw;
        [SerializeField] private float gameplayFov = 58f;

        [SerializeField, Min(0.001f)]
        private float lookSmoothTime = 0.055f;

        [SerializeField, Min(0.001f)]
        private float followSmoothTime = 0.075f;

        [SerializeField, Min(0.001f)]
        private float zoomSmoothTime = 0.14f;

        [SerializeField, Min(0.001f)]
        private float mouseDegreesPerPixel = 0.145f;

        [SerializeField, Min(0.01f)]
        private float scrollZoomStep = 0.48f;

        [Header("Camera Collision")]
        [SerializeField] private LayerMask collisionMask = ~0;

        [SerializeField, Min(0.01f)]
        private float collisionRadius = 0.22f;

        [SerializeField, Min(0f)]
        private float collisionPadding = 0.055f;

        [SerializeField, Min(0.001f)]
        private float collisionRecoveryTime = 0.18f;

        [Header("Showcase Pedestal")]
        [SerializeField] private float showcaseYaw = 180f;
        [SerializeField] private float showcasePitch = 4f;
        public Shader ShowcaseBackdropShader;

        public bool ShowcaseAutoRotate { get; set; }
        public bool ShowcasePanEnabled { get; set; }
        public float ShowcaseDistance { get; private set; } = 3.25f;
        public Vector2 ShowcasePanOffset { get; private set; }
        public int ShowcaseBackdropIndex { get; private set; }

        [SerializeField, Min(0.001f)]
        private float showcaseSmoothTime = 0.18f;

        [SerializeField, Min(0.001f)]
        private float showcaseDragSpeed = 0.24f;

        [SerializeField, Min(0.1f)]
        private float showcaseFriction = 7.5f;

        [SerializeField, Min(1f)]
        private float showcaseMaxSpeed = 540f;

        [Header("Title Orbit")]
        [SerializeField] private Transform titleFocus;
        [SerializeField] private Vector3 titleFocusOffset = new Vector3(0f, 2.8f, 0f);
        [SerializeField] private float titleDistance = 19f;
        [SerializeField] private float titlePitch = 19f;
        [SerializeField] private float titleYaw = -32f;
        [SerializeField] private float titleFov = 48f;
        [SerializeField] private float titleOrbitSpeed = 1.65f;
        [SerializeField] private float titleDriftHeight = 0.28f;
        [SerializeField] private float titleDriftSpeed = 0.32f;

        [Header("Impact")]
        [SerializeField, Min(0f)]
        private float shakePositionStrength = 0.055f;

        [SerializeField, Min(0f)]
        private float shakeRotationStrength = 0.65f;

        [SerializeField, Min(0.01f)]
        private float shakeDecay = 5.8f;

        [SerializeField, Min(1f)]
        private float shakeFrequency = 28f;

        public CameraMode Mode { get; private set; } = CameraMode.TitleOrbit;

        public Vector3 LookDirectionXZ
        {
            get
            {
                float radians = _viewYaw * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
            }
        }

        public Vector3 RightDirectionXZ
        {
            get
            {
                float radians = _viewYaw * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(radians), 0f, -Mathf.Sin(radians));
            }
        }

        private const float MinPitch = -14f;
        private const float MaxPitch = 70f;
        private const float MinDistance = 2.4f;
        private const float MaxDistance = 6.8f;
        private const float MaxFrameTime = 0.1f;
        private const float TeleportThreshold = 8f;

        private readonly struct ShowcasePreset
        {
            public readonly float Height;
            public readonly float Distance;
            public readonly float Fov;

            public ShowcasePreset(float height, float distance, float fov)
            {
                Height = height;
                Distance = distance;
                Fov = fov;
            }
        }

        private static readonly ShowcasePreset[] ShowcasePresets =
        {
            new ShowcasePreset(0.92f, 3.20f, 40f),
            new ShowcasePreset(1.22f, 1.85f, 36f),
            new ShowcasePreset(1.48f, 0.96f, 30f)
        };

        private static readonly Color32[] ShowcaseBackdrops =
        {
            new Color32(0, 0, 0, 0),
            new Color32(0x17, 0x20, 0x33, 255),
            new Color32(0x07, 0x11, 0x10, 255),
            new Color32(0x19, 0x19, 0x19, 255),
            new Color32(0x2b, 0x20, 0x24, 255),
            new Color32(0xe8, 0xe2, 0xd8, 255)
        };

        private float OrbitSensitivity => Sensitivity *
            (SanctuaryGameState.Instance ? SanctuaryGameState.Instance.CameraSensitivity : 1f);

        private Camera _camera;
        private GenshinCombatController _combat;
        private Transform _cachedTransform;
        private Transform _lastTarget;

        private RaycastHit[] _castHits = new RaycastHit[16];
        private Collider[] _overlaps = new Collider[16];

        private Vector3 _fallbackTitleFocus;
        private Vector3 _smoothedFocus;
        private Vector3 _focusVelocity;

        private float _viewYaw;
        private float _viewPitch;
        private float _yawVelocity;
        private float _pitchVelocity;

        private float _smoothedDistance;
        private float _distanceVelocity;
        private float _collisionDistance;
        private float _collisionVelocity;
        private float _smoothedFov;
        private float _fovVelocity;
        private float _burstElapsed;
        private float _burstDuration;

        private int _showcasePreset;
        private float _showcaseAngularVelocity;
        private int _lastShowcaseInputFrame = -1;
        private ButtonControl _showcaseDragButton;
        private bool _showcasePanning;
        private Transform _showcaseHero;
        private readonly List<Transform> _showcaseBones = new();
        private float _showcaseFrontYaw;
        private GameObject _backdrop;
        private Mesh _backdropMesh;
        private Material _backdropMaterial;
        private Renderer _platform;

        private float _titleAngle;
        private float _titleTime;
        private float _trauma;
        private float _shakeTime;
        private float _impact;
        private float _impactSide;

        private bool _snapPending = true;
        private bool _applicationFocused = true;
        private bool _skipMouseDelta = true;
        private bool _wasPointerLocked;

        private void Awake()
        {
            _cachedTransform = transform;
            _camera = GetComponent<Camera>();
            if (GameplayTarget) _combat = GameplayTarget.GetComponent<GenshinCombatController>();

            _camera.orthographic = false;
            _camera.nearClipPlane = Mathf.Clamp(_camera.nearClipPlane, 0.01f, 0.08f);

            gameplayDistance = Mathf.Clamp(gameplayDistance, MinDistance, MaxDistance);
            gameplayPitch = Mathf.Clamp(gameplayPitch, MinPitch, MaxPitch);

            _titleAngle = titleYaw;
            _viewYaw = titleYaw;
            _viewPitch = titlePitch;

            _fallbackTitleFocus = _cachedTransform.position
                + _cachedTransform.forward * Mathf.Max(0.1f, titleDistance);

            _applicationFocused = Application.isFocused;
        }

        private void OnEnable()
        {
            _snapPending = true;
            _skipMouseDelta = true;
            _wasPointerLocked = Cursor.lockState == CursorLockMode.Locked;
            RefreshBackdrop();
        }

        private void OnDisable()
        {
            SetCursorLock(false);
            ResetMotion();
            _trauma = _impact = 0f;
            RefreshBackdrop();
        }

        private void OnDestroy()
        {
            if (_backdrop) Destroy(_backdrop);
            if (_backdropMesh) Destroy(_backdropMesh);
            if (_backdropMaterial) Destroy(_backdropMaterial);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            _applicationFocused = hasFocus;
            if (!hasFocus) SetCursorLock(false);
            _skipMouseDelta = true;
            _showcaseDragButton = null;
            _showcaseAngularVelocity = 0f;
        }

        private void OnValidate()
        {
            gameplayDistance = Mathf.Clamp(gameplayDistance, MinDistance, MaxDistance);
            gameplayPitch = Mathf.Clamp(gameplayPitch, MinPitch, MaxPitch);
            gameplayFov = Mathf.Clamp(gameplayFov, 15f, 100f);

            showcasePitch = Mathf.Clamp(showcasePitch, -18f, 38f);
            titleDistance = Mathf.Max(0.1f, titleDistance);
            titlePitch = Mathf.Clamp(titlePitch, -10f, 80f);
            titleFov = Mathf.Clamp(titleFov, 15f, 100f);

            Sensitivity = Mathf.Clamp(Sensitivity, 0.05f, 5f);
        }

        public void SetMode(CameraMode mode)
        {
            if (mode != CameraMode.TitleOrbit
                && mode != CameraMode.GameplayOrbit
                && mode != CameraMode.ShowcasePedestal)
            {
                return;
            }

            if (Mode == mode)
                return;

            Mode = mode;
            _snapPending = true;
            _skipMouseDelta = true;
            _trauma = _impact = 0f;
            _lastTarget = null;

            ResetMotion();

            switch (Mode)
            {
                case CameraMode.GameplayOrbit:
                    _viewYaw = gameplayYaw;
                    _viewPitch = gameplayPitch;
                    break;

                case CameraMode.ShowcasePedestal:
                    ResetShowcaseView();
                    _viewYaw = showcaseYaw;
                    _viewPitch = showcasePitch;
                    break;

                case CameraMode.TitleOrbit:
                    _viewYaw = _titleAngle;
                    _viewPitch = titlePitch;
                    break;
            }

            RefreshBackdrop();
        }

        public void SetShowcaseZoom(int preset)
        {
            _showcasePreset = Mathf.Clamp(preset, 0, ShowcasePresets.Length - 1);
            ShowcaseDistance = ShowcasePresets[_showcasePreset].Distance;
        }

        public void ResetShowcaseView()
        {
            SetShowcaseZoom(0);
            ShowcasePanOffset = Vector2.zero;
            showcasePitch = 4f;
            _showcaseHero = ShowcaseHero();
            showcaseYaw = _showcaseFrontYaw = FrontYaw(_showcaseHero);
            _showcaseAngularVelocity = 0f;
            _showcaseDragButton = null;
            _lastShowcaseInputFrame = -1;
            if (Mode == CameraMode.ShowcasePedestal) _snapPending = true;
        }

        private Transform ShowcaseHero()
        {
            if (!ShowcaseTarget || !_combat || _combat.HeroModels == null) return null;
            int index = _combat.ActiveHeroIndex;
            if ((uint)index >= _combat.HeroModels.Length) return null;
            var model = _combat.HeroModels[index];
            return model && model.transform.IsChildOf(ShowcaseTarget) ? model.transform : null;
        }

        private float FrontYaw(Transform hero)
        {
            Vector3 front = ShowcaseTarget ? ShowcaseTarget.forward : Vector3.forward;
            if (hero)
            {
                front = hero.forward;
                Transform head = null, left = null, right = null;
                hero.GetComponentsInChildren(true, _showcaseBones);
                foreach (var bone in _showcaseBones)
                {
                    if (bone.name == "Head_M") head = bone;
                    if (bone.name is "eye_L" or "EyeL") left = bone;
                    if (bone.name is "eye_R" or "EyeR") right = bone;
                }
                _showcaseBones.Clear();
                if (head && left && right && Vector3.Dot((left.position + right.position) * .5f - head.position, front) < 0f)
                    front = -front;
            }
            return WrapAngle(Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg + 180f);
        }

        public static Color ShowcaseBackdropColor(int index) =>
            ShowcaseBackdrops[Mathf.Clamp(index, 0, ShowcaseBackdrops.Length - 1)];

        public void SetShowcaseBackdrop(int index)
        {
            ShowcaseBackdropIndex = Mathf.Clamp(index, 0, ShowcaseBackdrops.Length - 1);
            RefreshBackdrop();
        }

        private void RefreshBackdrop()
        {
            bool active = isActiveAndEnabled && Mode == CameraMode.ShowcasePedestal && ShowcaseTarget;
            if (!active || ShowcaseBackdropIndex == 0)
            {
                if (_backdrop) _backdrop.SetActive(false);
                if (_platform) _platform.forceRenderingOff = false;
                return;
            }

            if (!_backdrop)
            {
                Shader shader = ShowcaseBackdropShader ? ShowcaseBackdropShader : Shader.Find("HDRP/Unlit");
                if (!shader) shader = Shader.Find("Unlit/Color");
                if (!shader)
                {
                    Debug.LogWarning("No unlit shader available for the showcase backdrop.", this);
                    return;
                }

                _backdropMaterial = new Material(shader) { name = "ShowcaseBackdrop" };
                _backdropMesh = CreateBackdropMesh();
                _backdrop = new GameObject("ShowcaseBackdrop");
                _backdrop.AddComponent<MeshFilter>().sharedMesh = _backdropMesh;
                var surface = _backdrop.AddComponent<MeshRenderer>();
                surface.sharedMaterial = _backdropMaterial;
                surface.shadowCastingMode = ShadowCastingMode.Off;
                surface.receiveShadows = false;
                surface.lightProbeUsage = LightProbeUsage.Off;
                surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            _backdrop.transform.position = ShowcaseTarget.position;
            Color color = ShowcaseBackdropColor(ShowcaseBackdropIndex);
            if (_backdropMaterial.HasProperty("_UnlitColor")) _backdropMaterial.SetColor("_UnlitColor", color);
            else if (_backdropMaterial.HasProperty("_BaseColor")) _backdropMaterial.SetColor("_BaseColor", color);
            else _backdropMaterial.color = color;
            _backdrop.SetActive(true);
        }

        private static Mesh CreateBackdropMesh()
        {
            const int slices = 32, stacks = 16;
            var vertices = new Vector3[slices * (stacks + 1)];
            var indices = new int[slices * (stacks - 1) * 6];
            int next = 0;
            for (int y = 0; y <= stacks; y++)
            {
                float latitude = Mathf.PI * y / stacks;
                float radius = y == stacks ? 0f : Mathf.Sin(latitude);
                for (int x = 0; x < slices; x++)
                {
                    float angle = 2f * Mathf.PI * x / slices;
                    int a = y * slices + x;
                    int b = y * slices + (x + 1) % slices;
                    vertices[a] = 12f * new Vector3(radius * Mathf.Cos(angle), Mathf.Cos(latitude), radius * Mathf.Sin(angle));
                    if (y == stacks) continue;

                    if (y < stacks - 1)
                    {
                        indices[next++] = a;
                        indices[next++] = a + slices;
                        indices[next++] = b + slices;
                    }
                    if (y > 0)
                    {
                        indices[next++] = a;
                        indices[next++] = b + slices;
                        indices[next++] = b;
                    }
                }
            }

            var mesh = new Mesh { name = "ShowcaseDome", vertices = vertices, triangles = indices };
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void RotateShowcase(float deltaYaw)
        {
            if (!float.IsFinite(deltaYaw))
                return;

            if (_lastShowcaseInputFrame != Time.frameCount)
                _showcaseAngularVelocity = 0f;

            showcaseYaw = WrapAngle(showcaseYaw + deltaYaw);

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, MaxFrameTime);

            _showcaseAngularVelocity = ReducedMotion
                ? 0f
                : Mathf.Clamp(
                    _showcaseAngularVelocity + deltaYaw / dt,
                    -showcaseMaxSpeed,
                    showcaseMaxSpeed);

            _lastShowcaseInputFrame = Time.frameCount;
        }

        public void AlignAfterTeleport(float yaw)
        {
            gameplayYaw = WrapAngle(yaw);
            _snapPending = true;
            _skipMouseDelta = true;
            _trauma = _impact = 0f;
            _burstDuration = 0f;
        }

        public void TriggerBurstCamera(float duration = 0.95f)
        {
            if (!isActiveAndEnabled || ReducedMotion || Mode != CameraMode.GameplayOrbit ||
                !float.IsFinite(duration) || duration <= 0f) return;

            _burstElapsed = 0f;
            _burstDuration = duration;
        }

        private float UpdateBurst(float dt)
        {
            if (ReducedMotion) _burstDuration = 0f;
            if (_burstDuration <= 0f) return 0f;

            float peak = _burstDuration * (0.42f / 0.95f);
            float previous = _burstElapsed;
            _burstElapsed += dt;
            if (previous < peak && _burstElapsed >= peak) AddShake(0.36f);
            if (_burstElapsed < peak) return Mathf.SmoothStep(0f, 1f, _burstElapsed / peak);
            if (_burstElapsed >= _burstDuration)
            {
                _burstDuration = 0f;
                return 0f;
            }
            return Mathf.SmoothStep(1f, 0f, (_burstElapsed - peak) / (_burstDuration - peak));
        }

        public void AddShake(float amount) => AddTrauma(amount);

        public void AddTrauma(float amount)
        {
            if (ReducedMotion || amount <= 0f || !float.IsFinite(amount))
                return;

            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        public void AddImpact(Vector3 direction, float strength)
        {
            if (!isActiveAndEnabled || ReducedMotion || Mode != CameraMode.GameplayOrbit ||
                !float.IsFinite(strength) || strength <= 0f) return;

            AddShake(strength);
            _impact = Mathf.Max(_impact, Mathf.Clamp01(strength));
            _impactSide = Vector3.Dot(direction.normalized, RightDirectionXZ);
        }

        private void SetCursorLock(bool locked)
        {
            var mode = locked ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != mode)
            {
                Cursor.lockState = mode;
                _skipMouseDelta = true;
            }
            if (Cursor.visible == locked) Cursor.visible = !locked;
        }

        private void LateUpdate()
        {
            if (_camera == null)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, MaxFrameTime);

            if (dt <= 0f)
                return;

            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;

            bool allowInput = _applicationFocused && !SanctuaryPlaytestCapture.Requested
                && mouse != null && (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame);
            bool alt = keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
            bool gameplayInput = allowInput && Mode == CameraMode.GameplayOrbit && GameplayTarget
                && Time.timeScale > 0f && (!_combat || _combat.ActiveMode == GameScreenMode.Play)
                && !(FreeLookEnabled && alt);

            SetCursorLock(gameplayInput && FreeLookEnabled);
            bool pointerLocked = Cursor.lockState == CursorLockMode.Locked;
            if (_wasPointerLocked != pointerLocked)
            {
                _wasPointerLocked = pointerLocked;
                _skipMouseDelta = true;
            }

            Vector2 mouseDelta = allowInput && !_skipMouseDelta
                ? mouse.delta.ReadValue()
                : Vector2.zero;

            _skipMouseDelta = false;

            switch (Mode)
            {
                case CameraMode.GameplayOrbit:
                    UpdateGameplay(mouse, mouseDelta, gameplayInput, pointerLocked, dt);
                    break;

                case CameraMode.ShowcasePedestal:
                    UpdateShowcase(mouse, mouseDelta, allowInput, dt);
                    break;

                case CameraMode.TitleOrbit:
                    UpdateTitle(dt);
                    break;
            }

            if (ReducedMotion)
            {
                _trauma = _impact = 0f;
            }
            else
            {
                _trauma = Mathf.MoveTowards(_trauma, 0f, shakeDecay * Time.unscaledDeltaTime);
                _impact = Mathf.MoveTowards(_impact, 0f, 3.8f * Time.unscaledDeltaTime);
                _shakeTime += dt * shakeFrequency;
            }
        }

        private void UpdateGameplay(
            Mouse mouse,
            Vector2 mouseDelta,
            bool allowInput,
            bool pointerLocked,
            float dt)
        {
            if (GameplayTarget == null)
            {
                _snapPending = true;
                return;
            }

            TrackTarget(GameplayTarget);

            if (allowInput)
            {
                bool looking = FreeLookEnabled ? pointerLocked : mouse.rightButton.isPressed;

                if (looking)
                {
                    float speed = mouseDegreesPerPixel * OrbitSensitivity;

                    gameplayYaw = WrapAngle(gameplayYaw + mouseDelta.x * speed);
                    gameplayPitch = Mathf.Clamp(
                        gameplayPitch - mouseDelta.y * speed,
                        MinPitch,
                        MaxPitch);
                }

                float scroll = mouse.scroll.ReadValue().y;

                if (Mathf.Abs(scroll) > 0.001f)
                {
                    float steps = Mathf.Abs(scroll) > 10f
                        ? scroll / 120f
                        : scroll;

                    gameplayDistance = Mathf.Clamp(
                        gameplayDistance - steps * scrollZoomStep,
                        MinDistance,
                        MaxDistance);
                }
            }

            Vector3 focus = GameplayTarget.position + Vector3.up * gameplayFocusHeight;

            if ((focus - _smoothedFocus).sqrMagnitude
                > TeleportThreshold * TeleportThreshold)
            {
                _snapPending = true;
            }

            ApplyOrbit(
                focus,
                gameplayYaw,
                gameplayPitch,
                gameplayDistance,
                gameplayFov,
                lookSmoothTime,
                followSmoothTime,
                zoomSmoothTime,
                true,
                dt);
        }

        private void UpdateShowcase(
            Mouse mouse,
            Vector2 mouseDelta,
            bool allowInput,
            float dt)
        {
            if (ShowcaseTarget == null)
            {
                _lastTarget = null;
                RefreshBackdrop();
                _snapPending = true;
                return;
            }

            if (_lastTarget != ShowcaseTarget)
            {
                TrackTarget(ShowcaseTarget);
                if (_platform) _platform.forceRenderingOff = false;
                var platform = ShowcaseTarget.Find("ObsidianPlatform");
                _platform = platform ? platform.GetComponent<Renderer>() : null;
                RefreshBackdrop();
            }

            Transform hero = ShowcaseHero();
            if (hero != _showcaseHero)
            {
                float front = FrontYaw(hero);
                showcaseYaw = WrapAngle(showcaseYaw + front - _showcaseFrontYaw);
                _showcaseHero = hero;
                _showcaseFrontYaw = front;
                _snapPending = true;
            }

            bool externalInput = _lastShowcaseInputFrame == Time.frameCount;
            if (!allowInput || _showcaseDragButton?.isPressed != true)
                _showcaseDragButton = null;

            if (allowInput && !(EventSystem.current && EventSystem.current.IsPointerOverGameObject()))
            {
                if (_showcaseDragButton == null)
                {
                    if (mouse.middleButton.wasPressedThisFrame) _showcaseDragButton = mouse.middleButton;
                    else if (mouse.rightButton.wasPressedThisFrame) _showcaseDragButton = mouse.rightButton;
                    else if (mouse.leftButton.wasPressedThisFrame) _showcaseDragButton = mouse.leftButton;

                    if (_showcaseDragButton != null)
                    {
                        _showcasePanning = _showcaseDragButton == mouse.middleButton ||
                            (_showcaseDragButton == mouse.leftButton && ShowcasePanEnabled);
                        _showcaseAngularVelocity = 0f;
                        mouseDelta = Vector2.zero;
                    }
                }

                float scroll = mouse.scroll.ReadValue().y;
                float steps = Mathf.Abs(scroll) > 10f ? scroll / 120f : scroll;
                ShowcaseDistance = Mathf.Clamp(ShowcaseDistance - steps * .18f, .85f, 4.4f);
            }

            bool dragging = _showcaseDragButton != null;
            if (dragging && !externalInput)
            {
                if (_showcasePanning)
                {
                    float viewHeight = 2f * _smoothedDistance * Mathf.Tan(_smoothedFov * .5f * Mathf.Deg2Rad);
                    Vector2 pan = ShowcasePanOffset - mouseDelta * (viewHeight / Mathf.Max(1, _camera.pixelHeight));
                    ShowcasePanOffset = new Vector2(Mathf.Clamp(pan.x, -.9f, .9f), Mathf.Clamp(pan.y, -.55f, .75f));
                }
                else
                {
                    Vector2 delta = mouseDelta * (showcaseDragSpeed * OrbitSensitivity);
                    showcaseYaw = WrapAngle(showcaseYaw + delta.x);
                    showcasePitch = Mathf.Clamp(showcasePitch - delta.y, -18f, 38f);
                    float speed = Mathf.Clamp(delta.x / dt, -showcaseMaxSpeed, showcaseMaxSpeed);
                    _showcaseAngularVelocity = Mathf.Lerp(_showcaseAngularVelocity, speed, 1f - Mathf.Exp(-24f * dt));
                }
            }
            else if (!externalInput && !ReducedMotion)
            {
                float friction = Mathf.Max(0.1f, showcaseFriction);
                float decay = Mathf.Exp(-friction * dt);
                float auto = ShowcaseAutoRotate ? 22f * dt : 0f;
                showcaseYaw = WrapAngle(showcaseYaw + auto + _showcaseAngularVelocity * (1f - decay) / friction);
                _showcaseAngularVelocity *= decay;
                if (Mathf.Abs(_showcaseAngularVelocity) < 0.05f)
                    _showcaseAngularVelocity = 0f;
            }

            if (ReducedMotion) _showcaseAngularVelocity = 0f;

            ShowcasePreset preset = ShowcasePresets[_showcasePreset];
            Vector3 focus = ShowcaseTarget.position + Vector3.up * preset.Height;
            float rotationTime = dragging || externalInput ? 0.035f : 0.085f;
            ApplyOrbit(focus, showcaseYaw, showcasePitch, ShowcaseDistance, preset.Fov,
                rotationTime, showcaseSmoothTime, showcaseSmoothTime, false, dt);

            bool studio = _backdrop && _backdrop.activeSelf;
            if (studio) _backdrop.transform.position = ShowcaseTarget.position;
            if (_platform)
                _platform.forceRenderingOff = studio || _cachedTransform.position.y < ShowcaseTarget.position.y;
        }

        private void UpdateTitle(float dt)
        {
            Transform anchor = titleFocus != null ? titleFocus : GameplayTarget;

            TrackTarget(anchor);

            if (!ReducedMotion)
            {
                _titleTime += dt;
                _titleAngle = WrapAngle(_titleAngle + titleOrbitSpeed * dt);
            }

            Vector3 focus = anchor != null
                ? anchor.position + titleFocusOffset
                : _fallbackTitleFocus;

            float pitch = titlePitch;

            if (!ReducedMotion)
            {
                float phase = _titleTime * titleDriftSpeed;

                focus.y += Mathf.Sin(phase) * titleDriftHeight;
                pitch += Mathf.Sin(phase * 0.73f) * 0.65f;
            }

            ApplyOrbit(
                focus,
                _titleAngle,
                pitch,
                titleDistance,
                titleFov,
                0.42f,
                0.55f,
                0.55f,
                false,
                dt);
        }

        private void ApplyOrbit(
            Vector3 focus,
            float yaw,
            float pitch,
            float distance,
            float fov,
            float rotationTime,
            float focusTime,
            float distanceTime,
            bool resolveCollision,
            float dt)
        {
            bool snap = _snapPending;

            if (snap)
            {
                ResetSmoothing();

                _smoothedFocus = focus;
                _viewYaw = yaw;
                _viewPitch = pitch;
                _smoothedDistance = distance;
                _collisionDistance = distance;
                _smoothedFov = fov;
                _snapPending = false;
            }
            else
            {
                _smoothedFocus = Vector3.SmoothDamp(
                    _smoothedFocus,
                    focus,
                    ref _focusVelocity,
                    focusTime,
                    Mathf.Infinity,
                    dt);

                _viewYaw = Mathf.SmoothDampAngle(
                    _viewYaw,
                    yaw,
                    ref _yawVelocity,
                    rotationTime,
                    Mathf.Infinity,
                    dt);

                _viewPitch = Mathf.SmoothDampAngle(
                    _viewPitch,
                    pitch,
                    ref _pitchVelocity,
                    rotationTime,
                    Mathf.Infinity,
                    dt);

                _smoothedDistance = Mathf.SmoothDamp(
                    _smoothedDistance,
                    distance,
                    ref _distanceVelocity,
                    distanceTime,
                    Mathf.Infinity,
                    dt);

                _smoothedFov = Mathf.SmoothDamp(
                    _smoothedFov,
                    fov,
                    ref _fovVelocity,
                    distanceTime,
                    Mathf.Infinity,
                    dt);
            }

            float burst = resolveCollision ? UpdateBurst(dt) : 0f;
            float shakeStrength = !resolveCollision || ReducedMotion ? 0f :
                (SanctuaryGameState.Instance ? SanctuaryGameState.Instance.ShakeStrength : 0.75f);
            float pulse = _impact * _impact * shakeStrength;
            _camera.fieldOfView = _smoothedFov - 6f * burst - 2.6f * pulse;
            Quaternion rotation = Quaternion.Euler(_viewPitch, _viewYaw, 0f);
            Vector3 offset = rotation * Vector3.back * _smoothedDistance;
            offset -= rotation * new Vector3(_impactSide, 0.4f, 0f) * (shakePositionStrength * pulse);

            if (shakeStrength > 0f && _trauma > 0f)
            {
                float strength = _trauma * _trauma * shakeStrength;

                float x = SampleNoise(13.17f);
                float y = SampleNoise(37.83f);
                float roll = SampleNoise(71.49f);

                offset += rotation * new Vector3(x, y, 0f)
                    * (shakePositionStrength * strength);

                rotation *= Quaternion.Euler(
                    y * shakeRotationStrength * strength,
                    x * shakeRotationStrength * strength,
                    roll * shakeRotationStrength * strength * 0.55f);
            }

            Vector3 position;

            if (resolveCollision)
            {
                float desiredDistance = offset.magnitude;

                Vector3 direction = desiredDistance > 0.0001f
                    ? offset / desiredDistance
                    : rotation * Vector3.back;

                float safeDistance = GetSafeDistance(
                    _smoothedFocus,
                    direction,
                    desiredDistance);

                if (snap || safeDistance <= _collisionDistance)
                {
                    _collisionDistance = safeDistance;
                    _collisionVelocity = 0f;
                }
                else
                {
                    _collisionDistance = Mathf.SmoothDamp(
                        _collisionDistance,
                        safeDistance,
                        ref _collisionVelocity,
                        collisionRecoveryTime,
                        Mathf.Infinity,
                        dt);

                    _collisionDistance = Mathf.Min(_collisionDistance, safeDistance);
                }

                // WHY: Keep the cinematic offset out of collision recovery and the player's zoom.
                float framedDistance = Mathf.Min(_collisionDistance, desiredDistance - 0.75f * burst);
                position = _smoothedFocus + direction * framedDistance;
            }
            else
            {
                position = _smoothedFocus + offset;
                if (Mode == CameraMode.ShowcasePedestal)
                    position += rotation * new Vector3(ShowcasePanOffset.x, ShowcasePanOffset.y, 0f);
            }

            _cachedTransform.SetPositionAndRotation(position, rotation);
        }

        private float GetSafeDistance(
            Vector3 origin,
            Vector3 direction,
            float desiredDistance)
        {
            float near = _camera.nearClipPlane;
            float halfHeight = near * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfWidth = halfHeight * _camera.aspect;

            float radius = Mathf.Max(
                collisionRadius,
                Mathf.Sqrt(near * near + halfHeight * halfHeight + halfWidth * halfWidth));

            int overlapCount;

            do
            {
                overlapCount = Physics.OverlapSphereNonAlloc(
                    origin,
                    radius,
                    _overlaps,
                    collisionMask,
                    QueryTriggerInteraction.Ignore);

                if (overlapCount < _overlaps.Length)
                    break;

                System.Array.Resize(ref _overlaps, _overlaps.Length * 2);
            }
            while (true);

            for (int i = 0; i < overlapCount; i++)
            {
                Collider obstacle = _overlaps[i];

                if (IsIgnored(obstacle))
                    continue;

                Vector3 away = origin - obstacle.ClosestPoint(origin);

                if (away.sqrMagnitude < 0.000001f
                    || Vector3.Dot(away, direction) <= 0f)
                {
                    return 0f;
                }
            }

            int hitCount;

            do
            {
                hitCount = Physics.SphereCastNonAlloc(
                    origin,
                    radius,
                    direction,
                    _castHits,
                    desiredDistance + collisionPadding,
                    collisionMask,
                    QueryTriggerInteraction.Ignore);

                if (hitCount < _castHits.Length)
                    break;

                System.Array.Resize(ref _castHits, _castHits.Length * 2);
            }
            while (true);

            float safeDistance = desiredDistance;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _castHits[i];

                if (IsIgnored(hit.collider))
                    continue;

                safeDistance = Mathf.Min(
                    safeDistance,
                    Mathf.Max(0f, hit.distance - collisionPadding));
            }

            return safeDistance;
        }

        private bool IsIgnored(Collider obstacle)
        {
            if (obstacle == null)
                return true;

            Transform obstacleTransform = obstacle.transform;

            if (obstacleTransform == _cachedTransform
                || obstacleTransform.IsChildOf(_cachedTransform))
            {
                return true;
            }

            if (GameplayTarget == null)
                return false;

            if (obstacleTransform == GameplayTarget
                || obstacleTransform.IsChildOf(GameplayTarget))
            {
                return true;
            }

            Rigidbody body = obstacle.attachedRigidbody;

            return body != null && GameplayTarget.IsChildOf(body.transform);
        }

        private void TrackTarget(Transform target)
        {
            if (_lastTarget == target)
                return;

            _lastTarget = target;
            _snapPending = true;
        }

        private void ResetMotion()
        {
            ResetSmoothing();
            _burstDuration = 0f;

            _showcaseAngularVelocity = 0f;
            _showcaseDragButton = null;
            _lastShowcaseInputFrame = -1;
        }

        private void ResetSmoothing()
        {
            _focusVelocity = Vector3.zero;
            _yawVelocity = 0f;
            _pitchVelocity = 0f;
            _distanceVelocity = 0f;
            _collisionVelocity = 0f;
            _fovVelocity = 0f;
        }

        private float SampleNoise(float seed)
        {
            return Mathf.PerlinNoise(seed, _shakeTime) * 2f - 1f;
        }

        private static float WrapAngle(float angle)
        {
            return Mathf.Repeat(angle + 180f, 360f) - 180f;
        }
    }
}

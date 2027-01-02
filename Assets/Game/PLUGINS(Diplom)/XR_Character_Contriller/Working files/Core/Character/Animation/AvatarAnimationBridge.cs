using System;
using Core.Character.Events;
using UnityEngine;

namespace Core.Character.Animation
{
    // После поворота и переноса модели (-50/-40), но в том же Update: параметры
    // попадают в Animator в этом же кадре, а не в следующем, как из LateUpdate.
    [DefaultExecutionOrder(100)]
    public class AvatarAnimationBridge : MonoBehaviour
    {
        [Header("Animator")]
        [SerializeField] private Animator _animator;

        [Header("State Source")]
        [SerializeField] private MonoBehaviour _stateSourceBehaviour;

        [Header("Locomotion Blend")]
        [Tooltip("Скорость клипов при темпе 1, м/с: с ней стопа в опоре движется относительно корпуса. " +
                 "Это свойство анимаций, а не настройка персонажа: по нему подбираются смесь и темп шага.")]
        [SerializeField] private GaitClip _walkClip = new GaitClip(1.8f, 0.9f);
        [SerializeField] private GaitClip _runClip = new GaitClip(9.8f, 0.625f);
        [SerializeField] private GaitClip _backSlowClip = new GaitClip(1.8f, 1.8f);
        [SerializeField] private GaitClip _backFastClip = new GaitClip(3.6f, 0.9f);
        [Tooltip("Общая скорость клипов пригибания: PrepareCrouchLocomotion выравнивает их через timeScale.")]
        [SerializeField] private float _crouchClipSpeed = 3.5f;
        [Tooltip("Пределы темпа шага: вне их ноги выглядят замедленными или мельтешат.")]
        [SerializeField] private Vector2 _playbackRateLimits = new Vector2(0.6f, 1.8f);
        [Tooltip("Скорость поворота корпуса, при которой наклон в вираж максимален, градусов/сек.")]
        [SerializeField] private float _leanFullTurnRate = 180f;
        [Tooltip("Доля клипов виража (Run/Walk L/R) при максимальном наклоне.")]
        [SerializeField, Range(0f, 1f)] private float _maxLean = 0.6f;
        [SerializeField] private float _leanSmooth = 6f;

        // Метки blend tree Locomotion/CrouchBlend.
        private const float WalkMark = 2f;
        private const float RunMark = 6f;
        private const float IdleClipDuration = 1.133f;

        [Serializable]
        private struct GaitClip
        {
            public float Speed;
            public float Duration;
            public float Stride => Speed * Duration;

            public GaitClip(float speed, float duration)
            {
                Speed = speed;
                Duration = duration;
            }
        }

        [Header("Motion")]
        [SerializeField] private bool _autoDetectJumpLand = true;
        [SerializeField] private float _jumpVerticalThreshold = 0.5f;
        [SerializeField] private float _speedSmooth = 12f;
        [SerializeField] private float _verticalSmooth = 12f;

        [Header("Crouch Entry")]
        [Tooltip("Время воспроизведения только Crouch Idle при входе в пригибание на ходу.")]
        [SerializeField, Min(0f)] private float _crouchIdleEntryDuration = 0.01f;
        private float _crouchIdleUntil;
        private AnimationLocomotionMode _previousLocomotionMode;

        [Header("Ground")]
        [SerializeField] private bool _useRaycastGrounded = true;
        [SerializeField] private LayerMask _groundMask = ~0;
        [SerializeField] private float _groundCheckDistance = 1.5f;
        [SerializeField] private float _groundCheckOffset = 0.1f;

        [Header("Foot Grounding")]
        [Tooltip("Ставить ступни на пол: поднимать тело и подгибать ногу, если подошва уходит под землю.")]
        [SerializeField] private bool _footGrounding = true;
        private FootGrounding _feet;
        private bool _feetSearched;

        [Header("Wings")]
        [Tooltip("Складывать крылья вдоль стен, пола и потолка, чтобы они не проходили насквозь.")]
        [SerializeField] private bool _wingObstacleAvoidance = true;
        private WingObstacleAvoidance _wings;
        private bool _wingsSearched;

        [Header("Upper Body Orientation")]
        [Tooltip("Доворачивать корпус и голову к направлению газа, не меняя направление ног.")]
        [SerializeField] private bool _upperBodyOrientation = true;
        [SerializeField] private float _maxBodyYaw = 35f;
        [SerializeField] private float _maxHeadYaw = 35f;
        [SerializeField] private float _orientationSmooth = 12f;

        [Header("Debug")]
        [Tooltip("Писать состояния аниматора в консоль. Логи каждый кадр сами вызывают рывки в редакторе.")]
        [SerializeField] private bool _logStates;

        public event Action<AnimationEventType> EventRaised;
        
        public float Speed { get; private set; }
        public float VerticalSpeed { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsFlying { get; private set; }

        public bool AutoDetectJumpLand
        {
            get => _autoDetectJumpLand;
            set => _autoDetectJumpLand = value;
        }
        private ICharacterEvents _events;
        
        private IAnimationStateSource _stateSource;
        private Vector3 _lastPosition;
        private Vector2 _planarVelocity;
        // Предел скорости изменения точки смеси. Физика может сменить скорость за
        // один шаг (12 → 3 м/с при пригибании), поза за один кадр — нет.
        private const float GaitBlendRate = 18f;
        private const float CrouchBlendRate = 12f;
        // Поворот на месте: скорость вращения, при которой шаг полный, и доля
        // шага ходьбы. Без него тело вращалось на приклеенных к полу ступнях.
        private const float TurnStepFullRate = 60f;
        private const float TurnStepAmount = 0.6f;
        private const float TurnStepSmooth = 8f;
        private float _turnStep;
        private const float PlaybackRateChange = 8f;
        // Длина цикла клипов Fly_idle и Fly_normalA, сек.
        private const float WingCycleDuration = 0.8333f;
        // Взмах по нажатию: крылья бьют чаще обычного полёта.
        private const float WingFlapDuration = 0.4f;
        private const float WingFlapRate = 1.5f;
        // В этой фазе крылья подняты: удар вниз приходится на первые 0.1 с.
        private const float WingFlapPhase = 0.6f;
        // Столкновение завершает полёт на шаг физики раньше, чем приходит событие
        // приземления: без паузы тело вставало на ноги вместо кувырка.
        private const float FlightExitDelay = 0.05f;
        private float _wingFlapUntil = -1f;
        private float _flyingUntil = -1f;
        private float _divingUntil = -1f;
        private bool _hasWingFlap;
        private float _wingPhase;
        private bool _hasWingPhase;
        private float _playbackRate = 1f;
        private Vector2 _gaitBlend;
        private Vector2 _crouchBlend;
        private bool _hasCrouchBlend;
        private float _lean;
        private float _lastYaw;
        private bool _hasPlaybackRate;
        private bool _initialized;
        private bool _prevGrounded = true;
        private bool? _externalGrounded;

        private bool _hasSpeed;
        private bool _hasMoveX;
        private bool _hasMoveZ;
        private bool _hasVerticalSpeed;
        private bool _hasGrounded;
        private bool _hasFlying;
        private bool _hasFlightBraking;
        private bool _hasDiving;
        private bool _hasLedgeHanging;
        private bool _hasLedgeClimbing;
        private bool _hasLedgeMove;
        private bool _hasLocomotionMode;
        private bool _hasJump;
        private bool _hasLand;
        private bool _hasActionId;
        private bool _hasAction;
        private bool _hasJumpPhase;

        private Transform _spineBone;
        private Transform _chestBone;
        private Transform _headBone;
        private float _bodyYaw;
        private float _headYaw;
        private float _diagTimer;
        private AnimationLocomotionMode? _debugLocomotionMode;
        private float _locomotionDebugUntil;
        private float _nextLocomotionDebug;
        private float _lastJumpTime = -10f;
        private float _jumpDebugUntil;

        private Transform MotionTransform => _animator != null ? _animator.transform : transform;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
        private static readonly int WingPhaseHash = Animator.StringToHash("WingPhase");
        private static readonly int CrouchXHash = Animator.StringToHash("CrouchX");
        private static readonly int CrouchZHash = Animator.StringToHash("CrouchZ");
        private static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int IsFlyingHash = Animator.StringToHash("IsFlying");
        private static readonly int FlightBrakingHash = Animator.StringToHash("FlightBraking");
        private static readonly int IsDivingHash = Animator.StringToHash("IsDiving");
        private static readonly int IsLedgeHangingHash = Animator.StringToHash("IsLedgeHanging");
        private static readonly int IsLedgeClimbingHash = Animator.StringToHash("IsLedgeClimbing");
        private static readonly int LedgeMoveHash = Animator.StringToHash("LedgeMove");
        private static readonly int LocomotionModeHash = Animator.StringToHash("LocomotionMode");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int LandHash = Animator.StringToHash("Land");
        private static readonly int ActionIdHash = Animator.StringToHash("ActionId");
        private static readonly int ActionHash = Animator.StringToHash("Action");
        private static readonly int JumpPhaseHash = Animator.StringToHash("JumpPhase");
        private static readonly int PlaybackRateHash = Animator.StringToHash("LocomotionRate");
        private static readonly int[] AirStates = StateHashes(
            "JumpStart", "JumpAir", "JumpOverStart", "JumpOverAir",
            "Flight", "FlightNormal", "FlightSpeedup", "FlightBraking", "WingFlap", "DartDive");
        // Состояния, из которых в контроллере есть переход JumpOverEnd.
        private static readonly int[] RollLandingStates = StateHashes(
            "JumpOverStart", "JumpOverAir", "Flight", "DartDive");
        // Ступни стоят на полу; в подкате, кувырке и падении ногами управляет только клип.
        private static readonly int[] PlantedStates = StateHashes(
            "Locomotion", "CrouchLocomotion", "JumpStart", "JumpAir");
        private static readonly int[] SlideStates = StateHashes("SlideStart", "SlideHold", "SlideEnd");
        private static readonly int SlideStartTriggerHash = Animator.StringToHash("SlideStart");
        private static readonly int SlideEndTriggerHash = Animator.StringToHash("SlideEnd");
        private static readonly int SlideCancelTriggerHash = Animator.StringToHash("SlideCancel");
        private static readonly int WingFlapActiveHash = Animator.StringToHash("WingFlapActive");
        // Состояния, где крылья уже машут по общей фазе.
        private static readonly int[] FlappingStates = StateHashes(
            "JumpAir", "Flight", "FlightBraking", "WingFlap");
        private static readonly int JumpOverStartTriggerHash = Animator.StringToHash("JumpOverStart");
        private static readonly int JumpOverEndTriggerHash = Animator.StringToHash("JumpOverEnd");
        private static readonly int SlipStartTriggerHash = Animator.StringToHash("SlipStart");
        private static readonly int SlipRecoverTriggerHash = Animator.StringToHash("SlipRecover");

        private void Awake()
        {
            if (_animator == null)
                _animator = FindHumanoidAnimator();

            if (_stateSource == null)
                _stateSource = _stateSourceBehaviour as IAnimationStateSource;

            CacheParameters();
            CacheOrientationBones();

            if (_animator != null)
                _animator.applyRootMotion = false;

            _lastPosition = MotionTransform.position;
            _initialized = true;
        }

        private void Start()
        {
            DisableDuplicateDrivers();
        }

        private void DisableDuplicateDrivers()
        {
            if (_animator == null)
                return;

            bool isFacadeBridge = GetComponent<AvatarFacade>() != null;
            AvatarAnimationBridge[] bridges = FindObjectsOfType<AvatarAnimationBridge>();
            foreach (AvatarAnimationBridge other in bridges)
            {
                if (other == this || other._animator != _animator)
                    continue;

                bool otherIsFacadeBridge = other.GetComponent<AvatarFacade>() != null;
                if (isFacadeBridge && !otherIsFacadeBridge)
                {
                    other.enabled = false;
                }
                else if (!isFacadeBridge && otherIsFacadeBridge)
                {
                    enabled = false;
                    return;
                }
                else if (transform == _animator.transform)
                {
                    other.enabled = false;
                }
                else if (other.transform == _animator.transform)
                {
                    enabled = false;
                    return;
                }
            }
        }

        /// <summary>
        /// Возвращает аниматор в чистое стоячее состояние (Locomotion, скорость 0)
        /// без активных триггеров подката, прыжка, скольжения или захвата края.
        /// </summary>
        public void ResetToIdleForStart()
        {
            Speed = 0f;
            VerticalSpeed = 0f;
            IsGrounded = true;
            IsFlying = false;
            _planarVelocity = Vector2.zero;
            _gaitBlend = Vector2.zero;
            _crouchBlend = Vector2.zero;
            _hasCrouchBlend = false;
            _lean = 0f;
            _bodyYaw = 0f;
            _headYaw = 0f;
            _playbackRate = 1f;
            _wingFlapUntil = -1f;
            _flyingUntil = -1f;
            _divingUntil = -1f;
            _crouchIdleUntil = 0f;
            _previousLocomotionMode = AnimationLocomotionMode.Automatic;
            _lastPosition = MotionTransform.position;

            if (_animator == null)
                return;

            foreach (AnimatorControllerParameter parameter in _animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Trigger)
                    _animator.ResetTrigger(parameter.nameHash);
            }

            if (_hasSpeed) _animator.SetFloat(SpeedHash, 0f);
            if (_hasMoveX) _animator.SetFloat(MoveXHash, 0f);
            if (_hasMoveZ) _animator.SetFloat(MoveZHash, 0f);
            if (_hasVerticalSpeed) _animator.SetFloat(VerticalSpeedHash, 0f);
            _animator.SetFloat(CrouchXHash, 0f);
            _animator.SetFloat(CrouchZHash, 0f);
            if (_hasPlaybackRate) _animator.SetFloat(PlaybackRateHash, 1f);

            if (_hasGrounded) _animator.SetBool(GroundedHash, true);
            if (_hasFlying) _animator.SetBool(IsFlyingHash, false);
            if (_hasFlightBraking) _animator.SetBool(FlightBrakingHash, false);
            if (_hasDiving) _animator.SetBool(IsDivingHash, false);
            if (_hasLedgeHanging) _animator.SetBool(IsLedgeHangingHash, false);
            if (_hasLedgeClimbing) _animator.SetBool(IsLedgeClimbingHash, false);
            if (_hasLedgeMove) _animator.SetFloat(LedgeMoveHash, 0f);
            if (_hasLocomotionMode) _animator.SetInteger(LocomotionModeHash, (int)AnimationLocomotionMode.Automatic);
            if (_hasJumpPhase) _animator.SetInteger(JumpPhaseHash, 0);
            if (_hasJump) _animator.ResetTrigger(JumpHash);
            if (_hasLand) _animator.ResetTrigger(LandHash);

            _animator.Play("Locomotion", 0, 0f);
            _animator.Update(0f);
        }

        public void SetAnimator(Animator animator)
        {
            _animator = animator;
            CacheParameters();
            CacheOrientationBones();

            if (_animator != null)
                _animator.applyRootMotion = false;
        }

        public void BindAnimatorFromChildren()
        {
            if (_animator == null)
                _animator = FindHumanoidAnimator();

            CacheParameters();
            CacheOrientationBones();
        }

        private void CacheOrientationBones()
        {
            _spineBone = null;
            _chestBone = null;
            _headBone = null;
            // Аватар сменился: кости и точки подошвы нужно найти заново.
            _feet?.Reset();
            _feet = null;
            _feetSearched = false;
            ReleaseWings();

            if (_animator == null || !_animator.isHuman)
                return;

            _spineBone = _animator.GetBoneTransform(HumanBodyBones.Spine);
            _chestBone = _animator.GetBoneTransform(HumanBodyBones.Chest);
            _headBone = _animator.GetBoneTransform(HumanBodyBones.Head);
        }

        private Animator FindHumanoidAnimator()
        {
            Animator fallback = null;
            Animator[] animators = GetComponentsInChildren<Animator>(true);
            foreach (Animator candidate in animators)
            {
                if (candidate.avatar != null && candidate.avatar.isHuman)
                    return candidate;

                if (fallback == null && candidate.avatar != null)
                    fallback = candidate;
            }

            return fallback != null ? fallback : (animators.Length > 0 ? animators[0] : null);
        }

        public void SetStateSource(IAnimationStateSource source)
        {
            _stateSource = source;

            // AvatarFacade привязывает корневой мост, который затем отключается
            // как дубликат. Передаём источник всем мостам внутри этого аватара:
            // активный мост на дочернем Animator тоже должен получать WalkModeActive.
            foreach (AvatarAnimationBridge other in GetComponentsInChildren<AvatarAnimationBridge>(true))
                other._stateSource = source;
        }

        public void SetExternalGrounded(bool? grounded)
        {
            _externalGrounded = grounded;
        }

        public void SetExternalFlying(bool flying)
        {
            if (IsFlying == flying)
                return;

            PushEvent(flying ? AnimationEventType.EnterFlight : AnimationEventType.ExitFlight);
        }

        /// <summary>Прямой вызов для NPC без BallCharacterController и его событий.</summary>
        public bool PlaySlipFall()
        {
            if (_animator == null)
                return false;

            HandleSlipStarted();
            return true;
        }

        /// <summary>Подъём после падения для автономного NPC без PhysicsDriver.</summary>
        public bool PlaySlipRecovery()
        {
            if (_animator == null)
                return false;

            HandleSlipRecoveryStarted();
            return true;
        }

        public void PushEvent(AnimationEventType type, int actionId = 0)
        {
            switch (type)
            {
                case AnimationEventType.EnterFlight:
                    IsFlying = true;
                    break;
                case AnimationEventType.ExitFlight:
                    IsFlying = false;
                    break;
                case AnimationEventType.Jump:
                    if (Time.time - _lastJumpTime < 0.2f)
                        break;
                    _lastJumpTime = Time.time;
                    _jumpDebugUntil = Time.time + 1f;
                    ResetGroundTriggers();
                    // Крылья прыжка с места не видны ещё 0.25 с: после отрыва они
                    // должны начинать с удара вниз, как в начале клипа.
                    if (!IsInState(AirStates))
                        _wingPhase = Mathf.Repeat(-0.25f / WingCycleDuration, 1f);
                    if (_animator != null && _hasJump)
                        _animator.SetTrigger(JumpHash);
                    break;
                case AnimationEventType.Land:
                    // Из наземных состояний переход Land не срабатывает, и триггер
                    // остаётся взведённым: следующий прыжок обрывался на первом кадре.
                    if (_animator != null && _hasLand && IsInState(AirStates))
                        _animator.SetTrigger(LandHash);
                    break;
                case AnimationEventType.Action:
                    if (_animator != null)
                    {
                        if (_hasActionId)
                            _animator.SetInteger(ActionIdHash, actionId);
                        if (_hasAction)
                            _animator.SetTrigger(ActionHash);
                    }
                    break;
            }

            EventRaised?.Invoke(type);
        }

        private void Update()
        {
            if (!_initialized)
            {
                _lastPosition = MotionTransform.position;
                _initialized = true;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
                dt = 0.0001f;

            float rawSpeed;
            float rawVertical;
            Vector3 localVelocity;

            if (_stateSource is Controllers.BallCharacterController controller &&
                controller.Rigidbody != null)
            {
                // Управляемый персонаж: скорость задаёт физический драйвер,
                // а не визуальные смещения модели.
                Vector3 worldVelocity = controller.Rigidbody.linearVelocity;
                rawSpeed = new Vector3(worldVelocity.x, 0f, worldVelocity.z).magnitude;
                rawVertical = worldVelocity.y;
                localVelocity = Quaternion.Inverse(MotionTransform.rotation) * worldVelocity;

                // Назад в полёте означает взмахи на малой скорости, даже если
                // физический планер ещё продолжает терять набранный ход.
                if (controller.IsFlightBraking)
                    rawSpeed = 0f;
            }
            else
            {
                // Самостоятельный NPC: контроллер не обязателен, фоновая
                // анимация вычисляется по перемещению объекта с Animator.
                Vector3 delta = MotionTransform.position - _lastPosition;
                rawSpeed = new Vector3(delta.x, 0f, delta.z).magnitude / dt;
                rawVertical = delta.y / dt;
                localVelocity = Quaternion.Inverse(MotionTransform.rotation) * (delta / dt);
            }

            _lastPosition = MotionTransform.position;

            Speed = Mathf.Lerp(Speed, rawSpeed, 1f - Mathf.Exp(-_speedSmooth * dt));
            VerticalSpeed = Mathf.Lerp(VerticalSpeed, rawVertical, 1f - Mathf.Exp(-_verticalSmooth * dt));

            bool grounded = ResolveGrounded();

            if (_stateSource != null && _stateSource.TryGetFlying(out bool flying))
                SetExternalFlying(flying);

            // При подключённых событиях контроллера автодетект дублирует Jump:
            // после отложенного импульса он перезапускает стартовую анимацию.
            if (_autoDetectJumpLand && _events == null)
            {
                if (_prevGrounded && !grounded && VerticalSpeed > _jumpVerticalThreshold)
                    PushEvent(AnimationEventType.Jump);
                else if (!_prevGrounded && grounded)
                    PushEvent(AnimationEventType.Land);
            }

            _prevGrounded = grounded;
            IsGrounded = grounded;

            ApplyAnimator(localVelocity, dt);
            if (_logStates)
                LogJumpState();
        }

        // Кости правим после того, как Animator записал позу этого кадра.
        private void LateUpdate()
        {
            ApplyUpperBodyOrientation(Mathf.Max(Time.deltaTime, 0.0001f));
            ApplyFootGrounding(Time.deltaTime);
            ApplyWingObstacles(Time.deltaTime);
        }

        // Последними: посадка на пол двигает всю модель вместе с крыльями.
        private void ApplyWingObstacles(float dt)
        {
            if (!_wingObstacleAvoidance)
            {
                ReleaseWings();
                return;
            }

            if (!_wingsSearched)
            {
                _wingsSearched = true;
                AvatarFacade facade = GetComponentInParent<AvatarFacade>();
                Rigidbody body = _stateSource is Controllers.BallCharacterController controller
                    ? controller.Rigidbody
                    : null;
                _wings = WingObstacleAvoidance.Create(
                    _animator,
                    facade != null ? facade.transform : transform,
                    body != null ? body.transform : null);
            }
            _wings?.Apply(dt);
        }

        private void ReleaseWings()
        {
            _wings?.Dispose();
            _wings = null;
            _wingsSearched = false;
        }

        private void ApplyFootGrounding(float dt)
        {
            if (!(_stateSource is Controllers.BallCharacterController controller) || controller.Rigidbody == null)
                return;

            if (!_feetSearched)
            {
                _feetSearched = true;
                _feet = FootGrounding.Create(_animator, controller.Rigidbody.transform);
            }
            if (_feet == null)
                return;

            // Во время стартового наклона ступнями управляет общая поза модели:
            // посадка на пол не должна выпрямлять корпус обратно.
            if (_footGrounding && !controller.IsDartLaunching)
                _feet.Apply(IsGrounded, IsInState(PlantedStates), _groundMask, dt);
            else
                _feet.Reset();
        }

        private void LogJumpState()
        {
            if (_animator == null || Time.time > _jumpDebugUntil)
                return;

            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            AnimatorClipInfo[] clips = _animator.GetCurrentAnimatorClipInfo(0);
            string clipNames = clips.Length == 0
                ? "NO_CLIPS"
                : string.Join(",", System.Array.ConvertAll(clips, c =>
                    c.clip == null ? "NULL" : c.clip.name));
            Debug.Log($"[JumpState] {name} stateHash={state.shortNameHash} time={state.normalizedTime:F3} clips={clipNames}");
        }

        private void ApplyUpperBodyOrientation(float dt)
        {
            if (!_upperBodyOrientation || !(_stateSource is Controllers.BallCharacterController controller))
                return;

            Vector3 targetDirection = controller.Orientation;
            targetDirection.y = 0f;
            if (targetDirection.sqrMagnitude < 0.0001f)
                return;

            float targetYaw = Vector3.SignedAngle(
                MotionTransform.forward,
                targetDirection.normalized,
                Vector3.up
            );
            // Лёжа и на краю корпус не доворачиваем, но убираем доворот плавно.
            if (controller.IsSliding || controller.IsSlipping || controller.IsLedgeActive)
                targetYaw = 0f;

            float targetBodyYaw = Mathf.Clamp(
                targetYaw * 0.65f,
                -_maxBodyYaw,
                _maxBodyYaw
            );
            float targetHeadYaw = Mathf.Clamp(
                targetYaw - targetBodyYaw,
                -_maxHeadYaw,
                _maxHeadYaw
            );

            float smooth = 1f - Mathf.Exp(-_orientationSmooth * dt);
            _bodyYaw = Mathf.LerpAngle(_bodyYaw, targetBodyYaw, smooth);
            _headYaw = Mathf.LerpAngle(_headYaw, targetHeadYaw, smooth);

            // Animator уже записал позу в этом кадре. Добавляем только yaw
            // верхней части тела: таз и ноги остаются направлены по движению.
            if (_spineBone != null)
                _spineBone.rotation = Quaternion.AngleAxis(_bodyYaw * 0.35f, Vector3.up) * _spineBone.rotation;
            if (_chestBone != null)
                _chestBone.rotation = Quaternion.AngleAxis(_bodyYaw * 0.65f, Vector3.up) * _chestBone.rotation;
            if (_headBone != null)
                _headBone.rotation = Quaternion.AngleAxis(_headYaw, Vector3.up) * _headBone.rotation;
        }

        private bool ResolveGrounded()
        {
            if (_externalGrounded.HasValue)
                return _externalGrounded.Value;

            if (_stateSource != null && _stateSource.TryGetGrounded(out bool grounded))
                return grounded;

            if (!_useRaycastGrounded)
                return true;

            Vector3 origin = MotionTransform.position + Vector3.up * _groundCheckOffset;
            return Physics.Raycast(origin, Vector3.down, _groundCheckDistance, _groundMask, QueryTriggerInteraction.Ignore);
        }

        private void ApplyAnimator(Vector3 localVelocity, float dt)
        {
            if (_animator == null)
                return;

            AnimationLocomotionMode mode = _stateSource != null
                ? _stateSource.LocomotionMode
                : AnimationLocomotionMode.Automatic;

            if (mode != _previousLocomotionMode)
            {
                if (mode == AnimationLocomotionMode.CrouchMove && Speed > 0.1f)
                    _crouchIdleUntil = Time.time + _crouchIdleEntryDuration;
                _previousLocomotionMode = mode;
            }

            bool holdCrouchIdle = mode == AnimationLocomotionMode.CrouchMove &&
                                  Time.time < _crouchIdleUntil;
            // Одно сглаживание на все параметры походки. Направление и величина —
            // из реальной скорости тела, а не из ввода: ноги идут туда же, куда шар.
            Vector2 targetVelocity = holdCrouchIdle
                ? Vector2.zero
                : new Vector2(localVelocity.x, localVelocity.z);
            _planarVelocity = Vector2.Lerp(
                _planarVelocity, targetVelocity, 1f - Mathf.Exp(-_speedSmooth * dt));

            // Обе смеси считаем всегда: при переходе между бегом и пригибанием
            // уходящая поза должна оставаться собой.
            Vector2 crouchTarget = ResolveCrouch(_planarVelocity, out float crouchRate);
            Vector2 gaitTarget = ResolveGait(_planarVelocity, dt, out float gaitRate);
            _crouchBlend = Vector2.MoveTowards(_crouchBlend, crouchTarget, CrouchBlendRate * dt);
            _gaitBlend = Vector2.MoveTowards(_gaitBlend, gaitTarget, GaitBlendRate * dt);

            bool crouchMove = mode == AnimationLocomotionMode.CrouchMove;
            _playbackRate = Mathf.MoveTowards(
                _playbackRate, crouchMove ? crouchRate : gaitRate, PlaybackRateChange * dt);
            bool flapping = Time.time < _wingFlapUntil;
            if (_hasWingFlap)
                _animator.SetBool(WingFlapActiveHash, flapping);
            _wingPhase = Mathf.Repeat(
                _wingPhase + dt * (flapping ? WingFlapRate : 1f) / WingCycleDuration, 1f);
            if (_hasWingPhase)
                _animator.SetFloat(WingPhaseHash, _wingPhase);
            // Старый контроллер без CrouchX/CrouchZ: смеси делят MoveX/MoveZ.
            Vector2 move = crouchMove && !_hasCrouchBlend ? _crouchBlend : _gaitBlend;
            if (_hasCrouchBlend)
            {
                _animator.SetFloat(CrouchXHash, _crouchBlend.x);
                _animator.SetFloat(CrouchZHash, _crouchBlend.y);
            }

            if (_hasSpeed)
                _animator.SetFloat(SpeedHash, Speed);
            if (_hasMoveX)
                _animator.SetFloat(MoveXHash, move.x);
            if (_hasMoveZ)
                _animator.SetFloat(MoveZHash, move.y);
            if (_hasPlaybackRate)
                _animator.SetFloat(PlaybackRateHash, _playbackRate);

            if (_hasVerticalSpeed)
                _animator.SetFloat(VerticalSpeedHash, VerticalSpeed);
            if (_hasGrounded)
                _animator.SetBool(GroundedHash, IsGrounded);
            if (_hasFlying)
            {
                // Полёт запрошен, но физика ждёт вершину прыжка. Поза начинает
                // переход сразу, иначе тело успевает уйти в нырок вниз головой.
                bool pending = _stateSource is Controllers.BallCharacterController pendingController &&
                               pendingController.IsFlightPending;
                if (IsFlying || pending)
                    _flyingUntil = Time.time + FlightExitDelay;
                _animator.SetBool(IsFlyingHash, Time.time < _flyingUntil);
            }
            if (_hasFlightBraking)
            {
                bool flightBraking = _stateSource is Controllers.BallCharacterController controller &&
                                     controller.IsFlightBraking;
                _animator.SetBool(FlightBrakingHash, flightBraking);
            }
            if (_hasDiving)
            {
                bool diving = _stateSource is Controllers.BallCharacterController diveController &&
                              diveController.IsDiving;
                if (diving)
                    _divingUntil = Time.time + FlightExitDelay;
                _animator.SetBool(IsDivingHash, Time.time < _divingUntil);
            }
            if (_stateSource is Controllers.BallCharacterController ledgeController)
            {
                if (ledgeController.IsLedgeActive)
                {
                    // Событие прыжка могло прийти в том же кадре, что и захват:
                    // не оставляем взведённый триггер, который перебьёт позу на краю.
                    _animator.ResetTrigger(JumpHash);
                    ResetGroundTriggers();
                }
                if (_hasLedgeHanging)
                    _animator.SetBool(IsLedgeHangingHash, ledgeController.IsLedgeHanging);
                if (_hasLedgeClimbing)
                    _animator.SetBool(IsLedgeClimbingHash, ledgeController.IsLedgeClimbing);
                if (_hasLedgeMove)
                    _animator.SetFloat(LedgeMoveHash, ledgeController.LedgeMoveInput);
            }
            if (_hasLocomotionMode)
            {
                _animator.SetInteger(LocomotionModeHash, (int)mode);
                if (_debugLocomotionMode != mode)
                {
                    _debugLocomotionMode = mode;
                    _locomotionDebugUntil = Time.time + 1f;
                    _nextLocomotionDebug = 0f;
                }
                if (_logStates)
                    LogLocomotionState(mode);
            }

            // Фаза прыжка: 0 = Grounded, 1 = RisingMin, 2 = Rising, 3 = Falling.
            // Позволяет аниматору отличать подъём от падения.
            if (_hasJumpPhase && _stateSource is Controllers.BallCharacterController jumpController)
                _animator.SetInteger(JumpPhaseHash, (int)jumpController.JumpPhase);
        }

        /// <summary>
        /// Точка blend tree и темп, при которых шаг смеси проходит ровно столько,
        /// сколько тело. Клипы Walk/Run L/R — это тот же шаг вперёд с наклоном
        /// в вираж, а не стрейф, поэтому ось X задаёт поворот корпуса.
        /// </summary>
        private Vector2 ResolveGait(Vector2 velocity, float dt, out float playbackRate)
        {
            float yaw = MotionTransform.eulerAngles.y;
            float turnRate = Mathf.DeltaAngle(_lastYaw, yaw) / dt;
            _lastYaw = yaw;
            float targetLean = Mathf.Clamp(turnRate / Mathf.Max(1f, _leanFullTurnRate), -1f, 1f) * _maxLean;
            _lean = Mathf.Lerp(_lean, targetLean, 1f - Mathf.Exp(-_leanSmooth * dt));

            float speed = velocity.magnitude;
            bool backward = velocity.y < -0.35f * speed;
            GaitClip slow = backward ? _backSlowClip : _walkClip;
            GaitClip fast = backward ? _backFastClip : _runClip;

            float mark;
            float stride;
            float duration;
            if (speed <= slow.Speed)
            {
                float blend = speed / slow.Speed;
                mark = WalkMark * blend;
                stride = slow.Stride * blend;
                duration = Mathf.Lerp(IdleClipDuration, slow.Duration, blend);
            }
            else
            {
                float blend = Mathf.InverseLerp(slow.Speed, fast.Speed, speed);
                mark = Mathf.Lerp(WalkMark, RunMark, blend);
                stride = Mathf.Lerp(slow.Stride, fast.Stride, blend);
                duration = Mathf.Lerp(slow.Duration, fast.Duration, blend);
            }

            // Почти стоим — играет idle, его темп менять нельзя.
            playbackRate = speed < 0.1f
                ? 1f
                : Mathf.Clamp(speed * duration / Mathf.Max(0.001f, stride),
                    _playbackRateLimits.x, _playbackRateLimits.y);

            // Переступание нужно, только пока тело почти стоит: на ходу ноги и так шагают.
            float standing = 1f - Mathf.Clamp01(speed / (0.5f * slow.Speed));
            float targetStep = Mathf.Clamp(turnRate / TurnStepFullRate, -1f, 1f) * standing;
            _turnStep = Mathf.Lerp(_turnStep, targetStep, 1f - Mathf.Exp(-TurnStepSmooth * dt));
            Vector2 turnStep = new Vector2(_turnStep * TurnStepAmount * WalkMark, 0f);

            if (backward)
                return new Vector2(0f, -mark) + turnStep;

            float leanAngle = _lean * Mathf.PI * 0.5f;
            return new Vector2(Mathf.Sin(leanAngle), Mathf.Cos(leanAngle)) * mark + turnStep;
        }

        /// <summary>Пригибание: клипы настоящие стрейфовые, направление берём как есть.</summary>
        private Vector2 ResolveCrouch(Vector2 velocity, out float playbackRate)
        {
            float speed = velocity.magnitude;
            float ratio = speed / Mathf.Max(0.01f, _crouchClipSpeed);
            playbackRate = speed < 0.1f
                ? 1f
                : Mathf.Clamp(ratio, _playbackRateLimits.x, _playbackRateLimits.y);
            // Полная амплитуда шага уже на половине скорости клипа, дальше растёт темп.
            return Vector2.ClampMagnitude(
                velocity / Mathf.Max(0.01f, _crouchClipSpeed * 0.5f), 1f) * WalkMark;
        }

        private static int[] StateHashes(params string[] names) =>
            Array.ConvertAll(names, Animator.StringToHash);

        private bool IsInState(int[] states)
        {
            if (_animator == null)
                return false;
            return Array.IndexOf(states, _animator.GetCurrentAnimatorStateInfo(0).shortNameHash) >= 0 ||
                   (_animator.IsInTransition(0) &&
                    Array.IndexOf(states, _animator.GetNextAnimatorStateInfo(0).shortNameHash) >= 0);
        }

        /// <summary>Новый прыжок не должен унаследовать неистраченные наземные триггеры.</summary>
        private void ResetGroundTriggers()
        {
            if (_animator == null) return;
            _animator.ResetTrigger(LandHash);
            _animator.ResetTrigger(JumpOverEndTriggerHash);
            _animator.ResetTrigger(SlideStartTriggerHash);
            _animator.ResetTrigger(SlideEndTriggerHash);
            _animator.ResetTrigger(SlideCancelTriggerHash);
        }

        private void LogLocomotionState(AnimationLocomotionMode mode)
        {
            if (Time.time > _locomotionDebugUntil || Time.time < _nextLocomotionDebug)
                return;

            _nextLocomotionDebug = Time.time + 0.25f;
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            AnimatorClipInfo[] clips = _animator.GetCurrentAnimatorClipInfo(0);
            string clipNames = clips.Length == 0
                ? "NO_CLIPS"
                : string.Join(",", Array.ConvertAll(clips, clip =>
                    clip.clip == null ? "NULL" : clip.clip.name));
            string controllerState = _stateSource is Controllers.BallCharacterController controller
                ? controller.CurrentState.ToString()
                : "NO_CONTROLLER";
            string sourceType = _stateSource == null ? "NULL" : _stateSource.GetType().Name;
            string controllerName = _animator.runtimeAnimatorController == null
                ? "NULL"
                : _animator.runtimeAnimatorController.name;

            Debug.Log(
                $"[LocomotionDebug] bridge={name} animator={_animator.name} " +
                $"controller={controllerName} source={sourceType} state={controllerState} " +
                $"mode={mode} animatorMode={_animator.GetInteger(LocomotionModeHash)} " +
                $"isHuman={_animator.isHuman} stateHash={state.fullPathHash} clips={clipNames}", this);
        }

        private void CacheParameters()
        {
            _hasSpeed = false;
            _hasPlaybackRate = false;
            _hasMoveX = false;
            _hasMoveZ = false;
            _hasCrouchBlend = false;
            _hasWingPhase = false;
            _hasWingFlap = false;
            _hasVerticalSpeed = false;
            _hasGrounded = false;
            _hasFlying = false;
            _hasFlightBraking = false;
            _hasDiving = false;
            _hasLedgeHanging = false;
            _hasLedgeClimbing = false;
            _hasLedgeMove = false;
            _hasLocomotionMode = false;
            _hasJump = false;
            _hasLand = false;
            _hasActionId = false;
            _hasAction = false;
            _hasJumpPhase = false;

            if (_animator == null)
                return;

            foreach (AnimatorControllerParameter parameter in _animator.parameters)
            {
                switch (parameter.name)
                {
                    case "Speed": _hasSpeed = true; break;
                    case "MoveX": _hasMoveX = true; break;
                    case "LocomotionRate": _hasPlaybackRate = true; break;
                    case "MoveZ": _hasMoveZ = true; break;
                    case "WingPhase": _hasWingPhase = true; break;
                    case "WingFlapActive": _hasWingFlap = true; break;
                    case "CrouchZ": _hasCrouchBlend = true; break;
                    case "VerticalSpeed": _hasVerticalSpeed = true; break;
                    case "Grounded": _hasGrounded = true; break;
                    case "IsFlying": _hasFlying = true; break;
                    case "FlightBraking": _hasFlightBraking = true; break;
                    case "IsDiving": _hasDiving = true; break;
                    case "IsLedgeHanging": _hasLedgeHanging = true; break;
                    case "IsLedgeClimbing": _hasLedgeClimbing = true; break;
                    case "LedgeMove": _hasLedgeMove = true; break;
                    case "LocomotionMode": _hasLocomotionMode = true; break;
                    case "Jump": _hasJump = true; break;
                    case "Land": _hasLand = true; break;
                    case "ActionId": _hasActionId = true; break;
                    case "Action": _hasAction = true; break;
                    case "JumpPhase": _hasJumpPhase = true; break;
                }
            }
        }
        
        public void SetEventSource(ICharacterEvents source)
        {
            Unsubscribe();
            _events = source;
            Subscribe();
        }
        private void OnEnable()  => Subscribe();
        private void OnDisable()
        {
            Unsubscribe();
            ReleaseWings();
        }

        private void Subscribe()
        {
            if (_events == null) return;
            _events.JumpStarted         += HandleJumped;
            _events.JumpOverStarted     += HandleJumpOverStarted;
            _events.JumpEnded           += HandleLanded;
            _events.SlideStarted        += HandleSlideStarted;
            _events.SlideEndRequested   += HandleSlideEndRequested;
            _events.SlideCancelled      += HandleSlideCancelled;
            _events.WingFlapStarted     += HandleWingFlapStarted;
            _events.SlipStarted         += HandleSlipStarted;
            _events.SlipRecoveryStarted += HandleSlipRecoveryStarted;
        }
        
        private void HandleJumped()
        {
            PushEvent(AnimationEventType.Jump);
        }

        private void HandleLanded(LandingKind landingKind)
        {
            if (_animator != null)
            {
                _animator.ResetTrigger(JumpOverStartTriggerHash);
                _animator.ResetTrigger(JumpOverEndTriggerHash);
            }

            bool specialLanding = landingKind == LandingKind.JumpOver ||
                                  landingKind == LandingKind.DartDive;
            if (specialLanding && IsInState(RollLandingStates))
            {
                // Состояние выбирается только видимыми переходами Animator.
                _animator.SetTrigger(JumpOverEndTriggerHash);
                return;
            }

            PushEvent(AnimationEventType.Land);
        }

        private void HandleJumpOverStarted()
        {
            if (_animator == null) return;
            _lastJumpTime = Time.time;
            _jumpDebugUntil = Time.time + 1f;
            ResetGroundTriggers();
            _animator.ResetTrigger(JumpHash);
            _animator.SetTrigger(JumpOverStartTriggerHash);
        }

        private void HandleSlideStarted()
        {
            if (_animator == null) return;
            _animator.ResetTrigger(SlideEndTriggerHash);
            _animator.ResetTrigger(SlideCancelTriggerHash);
            _animator.SetTrigger(SlideStartTriggerHash);
        }

        private void HandleSlideEndRequested()
        {
            if (_animator == null) return;
            _animator.SetTrigger(SlideEndTriggerHash);
        }

        private void HandleSlideCancelled()
        {
            if (_animator == null) return;
            _animator.ResetTrigger(SlideStartTriggerHash);
            _animator.ResetTrigger(SlideEndTriggerHash);
            // Прыжок из подката уже сменил состояние: отмена не должна его сбить.
            if (IsInState(SlideStates) && Time.time - _lastJumpTime > 0.3f)
                _animator.SetTrigger(SlideCancelTriggerHash);
        }

        private void HandleWingFlapStarted()
        {
            if (_animator == null) return;
            // Крылья уже машут — только ускоряем, иначе они прыгнули бы в другую фазу.
            if (!IsInState(FlappingStates))
                _wingPhase = WingFlapPhase;
            _wingFlapUntil = Time.time + WingFlapDuration;
        }

        private void HandleSlipStarted()
        {
            if (_animator == null) return;
            _animator.ResetTrigger(SlipRecoverTriggerHash);
            _animator.SetTrigger(SlipStartTriggerHash);
        }

        private void HandleSlipRecoveryStarted()
        {
            if (_animator == null) return;
            _animator.ResetTrigger(SlipStartTriggerHash);
            _animator.SetTrigger(SlipRecoverTriggerHash);
        }

        private void Unsubscribe()
        {
            if (_events == null) return;
            _events.JumpStarted         -= HandleJumped;
            _events.JumpOverStarted     -= HandleJumpOverStarted;
            _events.JumpEnded           -= HandleLanded;
            _events.SlideStarted        -= HandleSlideStarted;
            _events.SlideEndRequested   -= HandleSlideEndRequested;
            _events.SlideCancelled      -= HandleSlideCancelled;
            _events.WingFlapStarted     -= HandleWingFlapStarted;
            _events.SlipStarted         -= HandleSlipStarted;
            _events.SlipRecoveryStarted -= HandleSlipRecoveryStarted;
        }
    }
}

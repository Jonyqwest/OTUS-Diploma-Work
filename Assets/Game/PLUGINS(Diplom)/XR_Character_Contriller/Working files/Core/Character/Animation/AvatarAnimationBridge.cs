using System;
using Core.Character.Events;
using UnityEngine;

namespace Core.Character.Animation
{
    public class AvatarAnimationBridge : MonoBehaviour
    {
        [Header("Animator")]
        [SerializeField] private Animator _animator;

        [Header("State Source")]
        [SerializeField] private MonoBehaviour _stateSourceBehaviour;

        [Header("Locomotion Blend")]
        [SerializeField] private float _runAnimRadius = 6f;
        [Tooltip("Реальная скорость, при которой анимация ходьбы играет на полную (должна совпадать с maxWalkSpeed конфига).")]
        [SerializeField] private float _walkAnimFullSpeed = 6f;
        [Tooltip("Реальная скорость, при которой анимация бега играет на полную. Выше — бег без дальнейшего переключения.")]
        [SerializeField] private float _runAnimFullSpeed = 12f;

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

        [Header("Upper Body Orientation")]
        [Tooltip("Доворачивать корпус и голову к направлению газа, не меняя направление ног.")]
        [SerializeField] private bool _upperBodyOrientation = true;
        [SerializeField] private float _maxBodyYaw = 35f;
        [SerializeField] private float _maxHeadYaw = 35f;
        [SerializeField] private float _orientationSmooth = 12f;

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
        private float _moveX;
        private float _moveZ;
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
        private static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int IsFlyingHash = Animator.StringToHash("IsFlying");
        private static readonly int FlightBrakingHash = Animator.StringToHash("FlightBraking");
        private static readonly int IsDivingHash = Animator.StringToHash("IsDiving");
        private static readonly int LocomotionModeHash = Animator.StringToHash("LocomotionMode");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int LandHash = Animator.StringToHash("Land");
        private static readonly int ActionIdHash = Animator.StringToHash("ActionId");
        private static readonly int ActionHash = Animator.StringToHash("Action");
        private static readonly int JumpPhaseHash = Animator.StringToHash("JumpPhase");
        private static readonly int JumpStartStateHash = Animator.StringToHash("Base Layer.JumpStart");
        private static readonly int SlideStartTriggerHash = Animator.StringToHash("SlideStart");
        private static readonly int SlideEndTriggerHash = Animator.StringToHash("SlideEnd");
        private static readonly int SlideCancelTriggerHash = Animator.StringToHash("SlideCancel");
        private static readonly int WingFlapTriggerHash = Animator.StringToHash("WingFlap");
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
                    if (_animator != null)
                        _animator.Play(JumpStartStateHash, 0, 0f);
                    break;
                case AnimationEventType.Land:
                    if (_animator != null && _hasLand)
                        _animator.SetTrigger(LandHash);
                    Debug.Log($"[Anim] Land trigger (hasLand={_hasLand})");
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

        private void LateUpdate()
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
                localVelocity = MotionTransform.InverseTransformDirection(worldVelocity);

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
                localVelocity = MotionTransform.InverseTransformDirection(delta / dt);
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
            ApplyUpperBodyOrientation(dt);
            LogJumpState();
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
            if (!_upperBodyOrientation || !(_stateSource is Controllers.BallCharacterController controller) ||
                controller.IsSliding)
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
            Vector3 targetMove = holdCrouchIdle ? Vector3.zero : localVelocity;
            if (!holdCrouchIdle && _stateSource != null &&
                _stateSource.TryGetLocomotionDirection(out Vector3 worldDir))
            {
                Vector3 localDir = MotionTransform.InverseTransformDirection(worldDir);
                localDir.y = 0f;
                if (localDir.sqrMagnitude > 0.0001f)
                {
                    // Маппинг реальной скорости в пространство blend-tree (ходьба на
                    // метке 2, бег на метке _runAnimRadius): переключение ходьба→бег
                    // привязано к конфигу, а не зашито на 2/6 м/с.
                    float walkPos = 2f;
                    float mappedSpeed;
                    if (Speed <= _walkAnimFullSpeed)
                    {
                        mappedSpeed = Speed * (walkPos / Mathf.Max(0.01f, _walkAnimFullSpeed));
                    }
                    else
                    {
                        float runRange = Mathf.Max(0.01f, _runAnimFullSpeed - _walkAnimFullSpeed);
                        mappedSpeed = walkPos +
                            (Speed - _walkAnimFullSpeed) * (_runAnimRadius - walkPos) / runRange;
                    }

                    float maxRadius = mode == AnimationLocomotionMode.CrouchMove
                        ? walkPos
                        : _runAnimRadius;
                    float magnitude = Mathf.Clamp(mappedSpeed, 0f, maxRadius);
                    targetMove = localDir.normalized * magnitude;
                }
            }

            float smooth = 1f - Mathf.Exp(-_speedSmooth * dt);
            _moveX = Mathf.Lerp(_moveX, targetMove.x, smooth);
            _moveZ = Mathf.Lerp(_moveZ, targetMove.z, smooth);

            if (_hasSpeed)
                _animator.SetFloat(SpeedHash, Speed);
            if (_hasMoveX)
                _animator.SetFloat(MoveXHash, _moveX);
            if (_hasMoveZ)
                _animator.SetFloat(MoveZHash, _moveZ);

            if (_hasVerticalSpeed)
                _animator.SetFloat(VerticalSpeedHash, VerticalSpeed);
            if (_hasGrounded)
                _animator.SetBool(GroundedHash, IsGrounded);
            if (_hasFlying)
                _animator.SetBool(IsFlyingHash, IsFlying);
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
                _animator.SetBool(IsDivingHash, diving);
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
                LogLocomotionState(mode);
            }

            // Фаза прыжка: 0 = Grounded, 1 = RisingMin, 2 = Rising, 3 = Falling.
            // Позволяет аниматору отличать подъём от падения.
            if (_hasJumpPhase && _stateSource is Controllers.BallCharacterController jumpController)
                _animator.SetInteger(JumpPhaseHash, (int)jumpController.JumpPhase);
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
            _hasMoveX = false;
            _hasMoveZ = false;
            _hasVerticalSpeed = false;
            _hasGrounded = false;
            _hasFlying = false;
            _hasFlightBraking = false;
            _hasDiving = false;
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
                    case "MoveZ": _hasMoveZ = true; break;
                    case "VerticalSpeed": _hasVerticalSpeed = true; break;
                    case "Grounded": _hasGrounded = true; break;
                    case "IsFlying": _hasFlying = true; break;
                    case "FlightBraking": _hasFlightBraking = true; break;
                    case "IsDiving": _hasDiving = true; break;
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
        private void OnDisable() => Unsubscribe();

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
            if (specialLanding && _animator != null)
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
            _animator.ResetTrigger(JumpOverStartTriggerHash);
            _animator.SetTrigger(JumpOverStartTriggerHash);
        }

        private void HandleSlideStarted()
        {
            if (_animator == null) return;
            _animator.ResetTrigger(SlideEndTriggerHash);
            _animator.ResetTrigger(SlideCancelTriggerHash);
            _animator.SetTrigger(SlideStartTriggerHash);
            Debug.Log("[Anim] SlideStart trigger");
        }

        private void HandleSlideEndRequested()
        {
            if (_animator == null) return;
            _animator.SetTrigger(SlideEndTriggerHash);
            Debug.Log("[Anim] SlideEnd trigger");
        }

        private void HandleSlideCancelled()
        {
            if (_animator == null) return;
            _animator.ResetTrigger(SlideStartTriggerHash);
            _animator.ResetTrigger(SlideEndTriggerHash);
            _animator.SetTrigger(SlideCancelTriggerHash);
        }

        private void HandleWingFlapStarted()
        {
            if (_animator == null) return;
            _animator.ResetTrigger(WingFlapTriggerHash);
            _animator.SetTrigger(WingFlapTriggerHash);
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

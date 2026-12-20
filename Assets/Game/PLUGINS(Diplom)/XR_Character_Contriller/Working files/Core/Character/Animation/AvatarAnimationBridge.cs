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
        private float _lastJumpTime = -10f;
        private float _jumpDebugUntil;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
        private static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int IsFlyingHash = Animator.StringToHash("IsFlying");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int LandHash = Animator.StringToHash("Land");
        private static readonly int ActionIdHash = Animator.StringToHash("ActionId");
        private static readonly int ActionHash = Animator.StringToHash("Action");
        private static readonly int JumpPhaseHash = Animator.StringToHash("JumpPhase");
        private static readonly int JumpStartStateHash = Animator.StringToHash("Base Layer.JumpStart");
        private static readonly int LocomotionStateHash = Animator.StringToHash("Base Layer.Locomotion");
        private static readonly int SlideStartTriggerHash = Animator.StringToHash("SlideStart");
        private static readonly int SlideEndTriggerHash = Animator.StringToHash("SlideEnd");
        private static readonly int SlideCancelTriggerHash = Animator.StringToHash("SlideCancel");

        private void Awake()
        {
            if (_animator == null)
                _animator = FindHumanoidAnimator();

            _stateSource = _stateSourceBehaviour as IAnimationStateSource;

            CacheParameters();
            CacheOrientationBones();

            if (_animator != null)
                _animator.applyRootMotion = false;

            _lastPosition = transform.position;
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

            AvatarAnimationBridge[] bridges = FindObjectsOfType<AvatarAnimationBridge>();
            foreach (AvatarAnimationBridge other in bridges)
            {
                if (other == this || other._animator != _animator)
                    continue;

                // Основной мост — на самом Animator. Внешний мост с тем же
                // Animator не должен повторно перезапускать состояния.
                if (transform == _animator.transform)
                {
                    other.enabled = false;
                    Debug.Log($"[Anim] Duplicate bridge disabled: {other.name}");
                }
                else if (other.transform == _animator.transform)
                {
                    enabled = false;
                    Debug.Log($"[Anim] Duplicate bridge disabled: {name}");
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
                    if (_animator != null)
                        _animator.Play(LocomotionStateHash, 0, 0f);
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
                _lastPosition = transform.position;
                _initialized = true;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
                dt = 0.0001f;

            Vector3 delta = transform.position - _lastPosition;
            _lastPosition = transform.position;

            float rawSpeed = new Vector3(delta.x, 0f, delta.z).magnitude / dt;
            float rawVertical = delta.y / dt;

            Speed = Mathf.Lerp(Speed, rawSpeed, 1f - Mathf.Exp(-_speedSmooth * dt));
            VerticalSpeed = Mathf.Lerp(VerticalSpeed, rawVertical, 1f - Mathf.Exp(-_verticalSmooth * dt));

            Vector3 localVelocity = transform.InverseTransformDirection(delta / dt);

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
                transform.forward,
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

            Vector3 origin = transform.position + Vector3.up * _groundCheckOffset;
            return Physics.Raycast(origin, Vector3.down, _groundCheckDistance, _groundMask, QueryTriggerInteraction.Ignore);
        }

        private void ApplyAnimator(Vector3 localVelocity, float dt)
        {
            if (_animator == null)
                return;

            Vector3 targetMove = localVelocity;
            if (_stateSource != null && _stateSource.TryGetLocomotionDirection(out Vector3 worldDir))
            {
                Vector3 localDir = transform.InverseTransformDirection(worldDir);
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

                    float magnitude = Mathf.Clamp(mappedSpeed, 0f, _runAnimRadius);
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

            // Фаза прыжка: 0 = Grounded, 1 = RisingMin, 2 = Rising, 3 = Falling.
            // Позволяет аниматору отличать подъём от падения.
            if (_hasJumpPhase && _stateSource is Controllers.BallCharacterController jumpController)
                _animator.SetInteger(JumpPhaseHash, (int)jumpController.JumpPhase);
        }

        private void CacheParameters()
        {
            _hasSpeed = false;
            _hasMoveX = false;
            _hasMoveZ = false;
            _hasVerticalSpeed = false;
            _hasGrounded = false;
            _hasFlying = false;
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
            _events.JumpEnded           += HandleLanded;
            _events.SlideStarted        += HandleSlideStarted;
            _events.SlideEndRequested   += HandleSlideEndRequested;
            _events.SlideCancelled      += HandleSlideCancelled;
        }
        
        private void HandleJumped()        => PushEvent(AnimationEventType.Jump);
        private void HandleLanded()        => PushEvent(AnimationEventType.Land);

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

        private void Unsubscribe()
        {
            if (_events == null) return;
            _events.JumpStarted         -= HandleJumped;
            _events.JumpEnded           -= HandleLanded;
            _events.SlideStarted        -= HandleSlideStarted;
            _events.SlideEndRequested   -= HandleSlideEndRequested;
            _events.SlideCancelled      -= HandleSlideCancelled;
        }
    }
}

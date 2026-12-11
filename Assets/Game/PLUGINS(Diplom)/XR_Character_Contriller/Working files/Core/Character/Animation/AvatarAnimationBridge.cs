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

        private void Awake()
        {
            if (_animator == null)
                _animator = FindHumanoidAnimator();

            _stateSource = _stateSourceBehaviour as IAnimationStateSource;

            CacheParameters();

            if (_animator != null)
                _animator.applyRootMotion = false;

            _lastPosition = transform.position;
            _initialized = true;
        }

        public void SetAnimator(Animator animator)
        {
            _animator = animator;
            CacheParameters();

            if (_animator != null)
                _animator.applyRootMotion = false;
        }

        public void BindAnimatorFromChildren()
        {
            if (_animator == null)
                _animator = FindHumanoidAnimator();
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
                    if (_hasJump && _animator != null)
                        _animator.SetTrigger(JumpHash);
                    break;
                case AnimationEventType.Land:
                    if (_hasLand && _animator != null)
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

            if (_autoDetectJumpLand)
            {
                if (_prevGrounded && !grounded && VerticalSpeed > _jumpVerticalThreshold)
                    PushEvent(AnimationEventType.Jump);
                else if (!_prevGrounded && grounded)
                    PushEvent(AnimationEventType.Land);
            }

            _prevGrounded = grounded;
            IsGrounded = grounded;

            ApplyAnimator(localVelocity, dt);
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
                    float magnitude = Mathf.Clamp(Speed, 0f, _runAnimRadius);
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
            _events.JumpEnded         += HandleLanded;
        }
        
        private void HandleJumped()        => PushEvent(AnimationEventType.Jump);
        private void HandleLanded()        => PushEvent(AnimationEventType.Land);

        private void Unsubscribe()
        {
            if (_events == null) return;
            _events.JumpStarted    -= HandleJumped;
            _events.JumpEnded      -= HandleLanded;
        }
    }
}

using Core.Character.Capsule;
using Core.Character.Controllers;
using Core.Character.Events;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class UncontrolledWanderTest : MonoBehaviour, ISlideKnockdownTarget
{
    [SerializeField] private float _speed = 2f;
    [SerializeField] private float _turnSpeed = 8f;
    [SerializeField] private float _changeDirectionInterval = 4f;
    [SerializeField] private float _wanderRadius = 8f;

    [Header("Slide Knockdown")]
    [SerializeField, Min(0f)] private float _slipFallDuration = 0.4f;
    [SerializeField, Min(0f)] private float _slipRecoveryDuration = 1f;

    private IControllable _unit;
    private BallCharacterController _ball;
    private Core.Character.Animation.AvatarAnimationBridge _animationBridge;
    private Rigidbody _body;
    private Rigidbody _driverBody;
    private Collider[] _driverColliders;
    private bool _possessedPhysics = true;
    private FallowModelFromCapsul _follower;
    private Vector3 _origin;
    private Vector3 _direction;
    private float _timer;
    private bool _wandering;
    private bool _fallbackSlipping;
    private bool _slipRecoveryNotified;
    private float _slipElapsed;

    public bool IsSlipping => _fallbackSlipping || (_ball != null && _ball.IsSlipping);

    private void Awake()
    {
        _animationBridge = GetComponent<Core.Character.Animation.AvatarAnimationBridge>();
        if (_animationBridge == null)
            _animationBridge = GetComponentInChildren<Core.Character.Animation.AvatarAnimationBridge>(true);

        _body = GetComponent<Rigidbody>();
        if (_body == null)
            _body = gameObject.AddComponent<Rigidbody>();

        _body.mass = 60f;
        _body.linearDamping = 0f;
        _body.angularDamping = 0.05f;
        _body.useGravity = true;
        _body.isKinematic = false;
        _body.constraints = RigidbodyConstraints.FreezeRotation;
        _body.interpolation = RigidbodyInterpolation.Interpolate;
        _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    private void Start()
    {
        _unit = GetComponent<IControllable>();

        var facade = GetComponent<AvatarFacade>();
        if (facade != null && facade.Driver is BallCharacterController ball)
        {
            _ball = ball;
            _driverBody = ball.GetComponent<Rigidbody>();
            _driverColliders = ball.GetComponentsInChildren<Collider>(true);
            _follower = ball.GetComponentInChildren<FallowModelFromCapsul>(true);
        }

        SetPhysicsMode(false);
        _origin = _body != null ? _body.position : transform.position;
        PickDirection();
    }

    private void Update()
    {
        if (_fallbackSlipping)
        {
            TickFallbackSlip(Time.deltaTime);
            return;
        }

        bool controlled = _unit != null && _unit.isUnderControl;

        if (controlled)
        {
            SetPhysicsMode(true);
            if (_wandering)
                StopWandering();
            return;
        }

        SetPhysicsMode(false);

        if (!_wandering)
            StartWandering();

        if (IsSlipping)
            return;

        TickWander();
    }

    private void FixedUpdate()
    {
        if (!_wandering || _body == null) return;

        if (IsSlipping)
        {
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            return;
        }

        // У NPC без PhysicsDriver визуальную модель поворачивает не RotateBallCapsule,
        // а это тело. Раньше наличие Rigidbody завершало TickWander до поворота.
        if (_ball == null && _direction.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(_direction, Vector3.up);
            _body.MoveRotation(Quaternion.Slerp(
                _body.rotation,
                targetRotation,
                _turnSpeed * Time.fixedDeltaTime));
        }

        if (_body.isKinematic)
        {
            _body.MovePosition(_body.position + _direction * _speed * Time.fixedDeltaTime);
            return;
        }

        Vector3 velocity = _body.linearVelocity;
        _body.linearVelocity = new Vector3(_direction.x * _speed, velocity.y, _direction.z * _speed);
        SyncDriverToBody();
    }

    private void SetPhysicsMode(bool possessed)
    {
        if (_possessedPhysics == possessed && _driverBody != null)
            return;

        _possessedPhysics = possessed;
        if (_body != null)
            _body.isKinematic = possessed;

        if (_driverBody != null)
            _driverBody.isKinematic = !possessed;

        if (_driverColliders != null)
        {
            foreach (Collider driverCollider in _driverColliders)
            {
                if (driverCollider != null)
                    driverCollider.enabled = possessed;
            }
        }

        if (_follower != null)
            _follower.enabled = possessed;
    }

    private void SyncDriverToBody()
    {
        if (_possessedPhysics || _driverBody == null || _body == null)
            return;

        _driverBody.MovePosition(_body.position);
    }

    /// <summary>Единая точка сбивания: с полноценным драйвером и без него.</summary>
    public bool TryTriggerSlideKnockDown(BallCharacterController source)
    {
        if (IsSlipping || (_ball != null && _ball == source))
            return false;

        if (_ball != null)
        {
            Debug.Log($"[SlideHit] {name}: контакт получен, запущен SlipStart через BallCharacterController.", this);
            _ball.TriggerSlip();
            return true;
        }

        // В текущей сцене у NPC удалён AvatarFacade. В этом случае достаточно
        // остановить его собственное тело и проиграть те же клипы через мост.
        _fallbackSlipping = true;
        _slipElapsed = 0f;
        _slipRecoveryNotified = false;
        _body.linearVelocity = Vector3.zero;
        _body.angularVelocity = Vector3.zero;

        bool animationStarted = _animationBridge != null && _animationBridge.PlaySlipFall();
        Debug.Log(
            $"[SlideHit] {name}: контакт получен без PhysicsDriver; " +
            $"Rigidbody остановлен, SweepFall={(animationStarted ? "запущен" : "НЕ запущен")}.",
            this);
        if (!animationStarted)
        {
            Debug.LogWarning(
                $"[SlideHit] {name}: не найден AvatarAnimationBridge с Animator — падение без анимации.",
                this);
        }
        return true;
    }

    private void TickFallbackSlip(float dt)
    {
        _slipElapsed += dt;
        if (!_slipRecoveryNotified && _slipElapsed >= _slipFallDuration)
        {
            _slipRecoveryNotified = true;
            _animationBridge?.PlaySlipRecovery();
        }

        if (_slipElapsed >= _slipFallDuration + _slipRecoveryDuration)
            _fallbackSlipping = false;
    }

    private void StartWandering()
    {
        _wandering = true;

        if (_follower != null)
            _follower.enabled = true;

        PickDirection();
    }

    private void StopWandering()
    {
        _wandering = false;

        if (_body != null && !_body.isKinematic)
        {
            Vector3 velocity = _body.linearVelocity;
            _body.linearVelocity = new Vector3(0f, velocity.y, 0f);
        }
    }

    private void TickWander()
    {
        _timer += Time.deltaTime;
        if (_timer >= _changeDirectionInterval)
        {
            _timer = 0f;
            PickDirection();
        }

        Vector3 current = _body != null ? _body.position : transform.position;
        Vector3 flat = new Vector3(current.x, _origin.y, current.z);
        Vector3 offset = flat - _origin;

        if (offset.sqrMagnitude > _wanderRadius * _wanderRadius)
            _direction = Vector3.ProjectOnPlane(-offset, Vector3.up).normalized;

        if (_direction.sqrMagnitude < 0.0001f)
            PickDirection();

        if (_ball != null)
            _ball.Orientation = _direction;

        if (_body != null) return;

        transform.position = flat + _direction * _speed * Time.deltaTime;
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            Quaternion.LookRotation(_direction),
            _turnSpeed * Time.deltaTime);
    }

    private void PickDirection()
    {
        float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        _direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
    }
}

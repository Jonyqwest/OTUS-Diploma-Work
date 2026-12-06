using Core.Character.Capsule;
using Core.Character.Controllers;
using UnityEngine;

public class UncontrolledWanderTest : MonoBehaviour
{
    [SerializeField] private float _speed = 2f;
    [SerializeField] private float _turnSpeed = 8f;
    [SerializeField] private float _changeDirectionInterval = 4f;
    [SerializeField] private float _wanderRadius = 8f;

    private IControllable _unit;
    private BallCharacterController _ball;
    private Rigidbody _body;
    private FallowModelFromCapsul _follower;
    private Vector3 _origin;
    private Vector3 _direction;
    private float _timer;
    private bool _wandering;

    private void Start()
    {
        _unit = GetComponent<IControllable>();

        var facade = GetComponent<AvatarFacade>();
        if (facade != null && facade.Driver is BallCharacterController ball)
        {
            _ball = ball;
            _body = ball.GetComponent<Rigidbody>();
            _follower = ball.GetComponentInChildren<FallowModelFromCapsul>(true);
        }

        _origin = _body != null ? _body.position : transform.position;
        PickDirection();
    }

    private void Update()
    {
        bool controlled = _unit != null && _unit.isUnderControl;

        if (controlled)
        {
            if (_wandering)
                StopWandering();
            return;
        }

        if (!_wandering)
            StartWandering();

        TickWander();
    }

    private void FixedUpdate()
    {
        if (!_wandering || _body == null) return;

        if (_body.isKinematic)
        {
            _body.MovePosition(_body.position + _direction * _speed * Time.fixedDeltaTime);
            return;
        }

        Vector3 velocity = _body.linearVelocity;
        _body.linearVelocity = new Vector3(_direction.x * _speed, velocity.y, _direction.z * _speed);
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

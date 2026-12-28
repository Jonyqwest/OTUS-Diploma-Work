using UnityEngine;
using Core.Character.Controllers;

// После RotateBallCapsule (-50).
[DefaultExecutionOrder(-40)]
public class FallowModelFromCapsul : MonoBehaviour
{
    [SerializeField]
    private RigBall _rigBall;

    private Transform _transform => _rigBall?.BallCenter ?? transform;
    private Transform _owner => _rigBall.Owner;
    private BallCharacterController _controller;

    // Физика обновляет крен 50 раз в секунду и сбрасывает его в ноль при касании.
    private const float BankSmoothTime = 0.1f;
    private float _bank;
    private float _bankVelocity;

    private void Awake()
    {
        if (_rigBall != null)
            _controller = _rigBall.GetComponent<BallCharacterController>();
    }

    private void Update()
    {
        // На паузе SmoothDamp с нулевым шагом времени портит скорость (NaN).
        if (!_owner || Time.deltaTime <= 0f)
            return;

        _owner.position = _transform.position;

        // Крен и стартовый наклон применяются только к визуальному корню AvatarFacade.
        // Collider, Rigidbody и камера продолжают использовать исходный поворот.
        float bankAngle = _controller != null ? _controller.FlightBankAngle : 0f;
        _bank = Mathf.SmoothDampAngle(
            _bank, bankAngle, ref _bankVelocity, BankSmoothTime, Mathf.Infinity, Time.deltaTime);
        float launchPitch = _controller != null ? _controller.DartLaunchPitch : 0f;
        _owner.rotation = _transform.rotation *
                          Quaternion.AngleAxis(launchPitch, Vector3.right) *
                          Quaternion.AngleAxis(_bank, Vector3.forward);
    }
}

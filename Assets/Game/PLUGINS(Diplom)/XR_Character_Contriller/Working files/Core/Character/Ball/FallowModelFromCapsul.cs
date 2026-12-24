using UnityEngine;
using Core.Character.Controllers;

public class FallowModelFromCapsul : MonoBehaviour
{
    [SerializeField]
    private RigBall _rigBall;

    private Transform _transform => _rigBall?.BallCenter ?? transform;
    private Transform _owner => _rigBall.Owner;
    private BallCharacterController _controller;

    private void Awake()
    {
        if (_rigBall != null)
            _controller = _rigBall.GetComponent<BallCharacterController>();
    }

    private void Update()
    {
        if (!_owner)
            return;

        _owner.position = _transform.position;

        // Крен применяется только к визуальному корню AvatarFacade.
        // Collider, Rigidbody и камера продолжают использовать исходный поворот.
        float bankAngle = _controller != null ? _controller.FlightBankAngle : 0f;
        _owner.rotation = _transform.rotation * Quaternion.AngleAxis(bankAngle, Vector3.forward);
    }
}

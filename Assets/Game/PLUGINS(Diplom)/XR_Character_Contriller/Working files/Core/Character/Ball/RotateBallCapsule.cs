using System;
using Core.Character.Controllers;
using UnityEngine;

// После KeepUpTheBall (-100) и до FallowModelFromCapsul (-40): модель копирует
// поворот этого же кадра, а не прошлого.
[DefaultExecutionOrder(-50)]
public class RotateBallCapsule : MonoBehaviour
{
    [SerializeField] 
    private BallCharacterController _ballController;

    [Tooltip("Скорость поворота в градусах в секунду")]
    private float _rotateSpeed = KnownVar.CamController.SpeedRotationCapsulFromOrientation;

    // За какое время корпус плавно опускает и поднимает нос при пикировании, сек.
    private const float PitchSmoothTime = 0.25f;

    // Разгон и остановка поворота корпуса. После бега корпус сначала смотрит по
    // инерции, а затем перескакивал к новому курсу на 75° за восемь кадров.
    private const float HeadingSmoothTime = 0.08f;
    private float _headingVelocity;

    private float _pitch;
    private float _pitchVelocity;

    private void Start()
    {
        // Если ссылка не задана в инспекторе, ищем в родителях (в корне PhisicsDriver)
        if (_ballController == null)
            _ballController = GetComponentInParent<BallCharacterController>();

        if (_ballController == null)
            Debug.LogError("[RotateBallCapsule] BallCharacterController не найден ни в инспекторе, ни в родительских объектах!", this);
    }


    // Направление корпуса меняется шагами физики. Как и положение шара, показываем
    // его с интерполяцией, иначе поворот дрожит и вместе с ним дрожит камера.
    private Vector3 _previousDirection;
    private Vector3 _currentDirection;
    private float _currentStepTime = -1f;
    private float _stepSpan;

    private void Update()
    {
        // На паузе SmoothDamp с нулевым шагом времени портит скорость (NaN).
        if (_ballController == null || Time.deltaTime <= 0f)
            return;

        if (!Mathf.Approximately(Time.fixedTime, _currentStepTime))
        {
            Vector3 direction = ResolveDirection();
            _stepSpan = Time.fixedTime - _currentStepTime;
            // Первый кадр или долгий простой: интерполировать не от чего.
            _previousDirection = _currentStepTime < 0f || _stepSpan > 0.2f ? direction : _currentDirection;
            _currentDirection = direction;
            _currentStepTime = Time.fixedTime;
        }

        float sinceStep = Time.time - Time.fixedTime;
        float blend = _stepSpan > 0.0001f
            ? Mathf.Clamp01((_stepSpan - Time.fixedDeltaTime + sinceStep) / _stepSpan)
            : 1f;
        Vector3 targetDirection = Vector3.Slerp(_previousDirection, _currentDirection, blend);

        // 2. Наклон считаем отдельно от поворота. Раньше после пикирования корпус
        // за пять кадров выпрямлялся на 56° вместе с поворотом по Y.
        float targetPitch = 0f;
        if (_ballController.IsDiving)
        {
            float flat = new Vector2(targetDirection.x, targetDirection.z).magnitude;
            targetPitch = -Mathf.Atan2(targetDirection.y, flat) * Mathf.Rad2Deg;
        }
        _pitch = Mathf.SmoothDampAngle(
            _pitch, targetPitch, ref _pitchVelocity, PitchSmoothTime, Mathf.Infinity, Time.deltaTime);
        targetDirection.y = 0f;

        // 3. Защита от нулевого вектора
        Quaternion heading = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        if (targetDirection.sqrMagnitude > 0.001f)
        {
            float targetYaw = Quaternion.LookRotation(targetDirection.normalized, Vector3.up).eulerAngles.y;
            if (_ballController.IsFirstPerson)
            {
                // От первого лица тело жёстко следует за взглядом.
                heading = Quaternion.Euler(0f, targetYaw, 0f);
                _headingVelocity = 0f;
            }
            else
            {
                // 4. Плавный поворот по курсу с учетом скорости _rotateSpeed
                heading = Quaternion.Euler(0f, Mathf.SmoothDampAngle(
                    heading.eulerAngles.y, targetYaw, ref _headingVelocity,
                    HeadingSmoothTime, _rotateSpeed, Time.deltaTime), 0f);
            }
        }

        transform.rotation = heading * Quaternion.Euler(_pitch, 0f, 0f);
    }

    private Vector3 ResolveDirection()
    {
        Vector3 orientation = _ballController.Orientation;
        // От первого лица и в режиме ходьбы модель смотрит строго по взгляду, а не
        // по скорости: тогда стрейф попадает в анимацию как боковое движение (MoveX).
        if (_ballController.IsFirstPerson || _ballController.WalkModeActive)
            return orientation.normalized;

        Vector3 velocity = _ballController.SpeedDriver.speedHorVector;
        Vector3 travel = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : orientation;

        // Нормализуем скорость в диапазоне [walkSpeed, 2*walkSpeed] → [0, 1]:
        // при низкой скорости корпус по Orientation, при высокой — по движению.
        float walkSpeed = Mathf.Max(0.01f, _ballController.Runtime.characterConfig.maxWalkSpeed);
        float speedRatio = Mathf.Clamp01((_ballController.SpeedDriver.SpeedHorMagnitude - walkSpeed) / walkSpeed);

        // Движение назад: модель не разворачивается лицом к камере — корпус остаётся
        // по взгляду. Влияние скорости гасим плавно: резкая граница на 90° заставляла
        // корпус перескакивать между взглядом и движением.
        speedRatio *= Mathf.SmoothStep(0f, 1f, Vector3.Dot(travel, orientation.normalized) * 2f);

        return Vector3.Lerp(orientation, travel, speedRatio).normalized;
    }
}

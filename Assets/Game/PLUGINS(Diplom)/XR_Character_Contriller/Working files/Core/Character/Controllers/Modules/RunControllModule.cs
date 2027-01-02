using Core.Character.Controllers;
using Core.Character.Spectator;
using UnityEngine;

public class RunControllModule :IControllModule
{

    public RunControllModule(BallCharacterController controller) => Controller = controller;

    public BallCharacterController Controller { get; }
    private float _walkSpeed => Controller.Runtime.characterConfig.maxWalkSpeed;
    private float _surfaceSpeed => Controller.IsBoosting ? 1f : Controller.SurfaceModule.EffectiveSpeedMultiplier;
    private float _surfaceAcceleration => Controller.IsBoosting ? 1f : Controller.SurfaceModule.EffectiveAccelerationMultiplier;
    private float _surfaceBraking => Controller.SurfaceModule.EffectiveBrakingMultiplier;
    private float _surfaceSteering => Controller.SurfaceModule.EffectiveSteeringMultiplier;
    private CharacterContext _context => Controller.Context;
    private SpeedStruct _speed => Controller.SpeedDriver;
    
    private Rigidbody _rb => Controller.Rigidbody;
    private GroundModule _groundMod => Controller.GroundMod;
    private Vector3 _lastPosition;
    private bool _hasLastPosition;

    /// <summary>
    /// Вызывается в кадры, когда модуль бега намеренно пропускается (подкат, полёт,
    /// вис, скольжение сцепления с землёй). Иначе на первом кадре после возврата
    /// _rb.position - _lastPosition содержит путь за весь подкат, и VR-компенсация
    /// одним скачком переносит Camera Offset (голову и контроллеры) на эту дистанцию.
    /// </summary>
    public void SyncPositionReference()
    {
        if (_rb != null)
        {
            _lastPosition = _rb.position;
            _hasLastPosition = true;
        }
    }

    public void Run(MovementIntent intent, float dt)
    {
        // Первый кадр — только точка отсчёта: мировая позиция тела не является его перемещением.
        if (!_hasLastPosition)
        {
            _lastPosition = _rb.position;
            _hasLastPosition = true;
        }

        // Ограничиваем только горизонталь. Множитель плавно спадает после Shift,
            // поэтому набранная скорость не обрезается в один кадр.
            float maxSpeed = Controller.Runtime.characterConfig.maxRunSpeed * Controller.Boost.SpeedMultiplier * _surfaceSpeed;
            if (_speed.SpeedHorMagnitude > maxSpeed)
            {
                Vector3 clampedHor = _speed.speedHorVector.normalized * maxSpeed;
                _rb.linearVelocity = new Vector3(clampedHor.x, _rb.linearVelocity.y, clampedHor.z);
            }


            //─── СЛОЙ 1: Позиционирование(низкие скорости) ───
            bool hasWalkInput = Controller.IsFirstPerson || intent.walkMode
                ? intent.moveWalk.sqrMagnitude > 0.0001f
                : Mathf.Abs(intent.moveWalk.z) > 0.01f;
            if (hasWalkInput)
            {
                Controller.Runtime.SetWalkMode();
                Vector3 worldMoveDir = Controller.IsFirstPerson || intent.walkMode
                    ? Quaternion.LookRotation(Controller.Orientation) * intent.moveWalk
                    : Controller.Orientation.normalized * Mathf.Clamp(intent.moveWalk.z, -1f, 1f);
                float blendForceSpeed;

                if (intent.walkMode)
                    blendForceSpeed = 1;
                else
                    blendForceSpeed = 1 - Mathf.Clamp01(_speed.SpeedHorMagnitude / Controller.Runtime.characterConfig.moveWalke);

                
                bool hasRunInput = intent.moveRun.sqrMagnitude > 0.0001f;
                Vector3 deltaWW;

                if (hasRunInput)
                {
                    deltaWW = worldMoveDir * (Controller.Runtime.characterConfig.maxWalkSpeed * dt * blendForceSpeed);
                    _rb.MovePosition(_rb.position + deltaWW);
                }
                else
                {
                    Vector3 currentHor = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
                    Vector3 walkVelocity = worldMoveDir * Controller.Runtime.characterConfig.maxWalkSpeed;
                    Vector3 newHor = Vector3.Lerp(currentHor, walkVelocity, blendForceSpeed);
                    _rb.linearVelocity = new Vector3(newHor.x, _rb.linearVelocity.y, newHor.z);
                    deltaWW = newHor * dt;
                }

                //для VR смещаем голову
                if (DeviceDetectUtility.VrIsAvailable()  & !intent.walkMode)
                {
                    bool isRun = intent.moveRun.sqrMagnitude > 0.0001f || _speed.SpeedHorSqrMagnitude > Controller.Runtime.characterConfig.maxWalkSpeed;
                    //если не бежим голова главная
                    if(!isRun)
                        deltaWW = _rb.position - _lastPosition;
                    // иначе голова следует за телом
                    deltaWW.y = 0;
                    _context.GetHead().parent.position += -deltaWW;
                }
            }

            // ─── СЛОЙ 2: Смешанное направление силы и рулевой поворот ───
            Vector3 control = intent.moveRun.sqrMagnitude > 0.0001f
                ? intent.moveRun
                : intent.moveWalk;
            float throttle = Mathf.Clamp(control.z, -1f, 1f);

            if (intent.walkMode)
            {
                // Режим ходьбы: только позиционный слой 1, физическая сила не нужна.
            }
            else if (Controller.IsFirstPerson)
            {
                // От первого лица — классический FPS: весь вектор ввода (стрейф + вперёд/назад)
                // создаёт силу в пространстве взгляда. Без рулевой модели и реверс-шага.
                if (control.sqrMagnitude > 0.0001f)
                {
                    Controller.Runtime.SetRunMode();

                    Vector3 forceDirection = DirectionUtility.GetMoveDirection(
                        Controller.Orientation,
                        control,
                        out float inputMagnitude,
                        allowReverse: true
                    );

                    if (forceDirection.sqrMagnitude > 0.0001f)
                    {
                        float speedAlongForce = Vector3.Dot(_speed.speedHorVector, forceDirection);
                        float startCurveRange = Controller.Runtime.characterConfig.maxWalkSpeed * 2f;
                        float forceMultiplier = 1f;

                        if (speedAlongForce > 0.5f && startCurveRange > 0.01f)
                        {
                            float normalizedProjectedSpeed = Mathf.Clamp01(speedAlongForce / startCurveRange);
                            forceMultiplier = Controller.Runtime.forceProfile.StartCurve.Evaluate(normalizedProjectedSpeed);
                        }

                        Vector3 force = forceDirection * (Controller.Runtime.characterConfig.acceleration * inputMagnitude * forceMultiplier * Controller.Boost.AccelerationMultiplier * _surfaceAcceleration);
                        _rb.AddForce(force, ForceMode.Acceleration);
                    }

                    // От первого лица назад ходим, а не бежим. Ограничиваем
                    // только компоненту назад, сохраняя текущий боковой импульс.
                    if (control.z < -0.01f && _groundMod.IsGrounded)
                    {
                        Vector3 backwardDirection = -Controller.Orientation.normalized;
                        Vector3 horizontalVelocity = new Vector3(
                            _rb.linearVelocity.x,
                            0f,
                            _rb.linearVelocity.z);
                        float backwardSpeed = Vector3.Dot(horizontalVelocity, backwardDirection);
                        if (backwardSpeed > _walkSpeed)
                        {
                            float newBackwardSpeed = Mathf.MoveTowards(
                                backwardSpeed,
                                _walkSpeed,
                                Controller.Runtime.characterConfig.reverseBrakeDecel * _surfaceBraking * dt);
                            horizontalVelocity += backwardDirection * (newBackwardSpeed - backwardSpeed);
                            _rb.linearVelocity = new Vector3(
                                horizontalVelocity.x,
                                _rb.linearVelocity.y,
                                horizontalVelocity.z);
                        }
                    }
                }
            }
            else if (throttle < -0.01f)
            {
                float forwardSpeed = Vector3.Dot(_speed.speedHorVector, Controller.Orientation.normalized);
                float reverseEngageSpeed = _walkSpeed * Controller.Runtime.characterConfig.reverseEngageSpeedMultiplier;

                if (forwardSpeed > reverseEngageSpeed)
                {
                    // честное физическое торможение против скорости.
                    Controller.Runtime.SetRunMode();

                    Vector3 horizontalVelocity = new Vector3(
                        _rb.linearVelocity.x,
                        0f,
                        _rb.linearVelocity.z
                    );

                    if (horizontalVelocity.sqrMagnitude > 0.0001f)
                    {
                        Vector3 brakeDirection = horizontalVelocity.normalized;
                        _rb.AddForce(
                            -brakeDirection * (Controller.Runtime.characterConfig.reverseBrakeDecel * _surfaceBraking * _rb.mass),
                            ForceMode.Force
                        );
                    }
                }
                else
                {
                    // Ниже двойной шаговой скорости — обычный реверс: шаг назад вдоль корпуса.
                    Controller.Runtime.SetWalkMode();

                    Vector3 currentHor = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
                    Vector3 backwardVelocity = -Controller.Orientation.normalized * (_walkSpeed * -throttle);

                    // На земле используем ту же надёжную установку скорости, что и
                    // в режиме C: гравитация на склоне не успевает погасить реверс.
                    // В воздухе сохраняем прежнее плавное доруливание.
                    Vector3 newHor = _groundMod.IsGrounded
                        ? backwardVelocity
                        : Vector3.MoveTowards(
                            currentHor,
                            backwardVelocity,
                            MovementUtil.coastDecel * dt
                        );
                    _rb.linearVelocity = new Vector3(newHor.x, _rb.linearVelocity.y, newHor.z);
                }
            }
            else if (throttle > 0.01f)
            {
                Controller.Runtime.SetRunMode();

                // Диагональ создаёт смешанную силу: персонаж меняет курс,
                // не дожидаясь мгновенного разворота корпуса.
                Vector3 forceDirection = DirectionUtility.GetMoveDirection(
                    Controller.Orientation,
                    control,
                    out float inputMagnitude
                );
                if (forceDirection.sqrMagnitude < 0.0001f)
                    forceDirection = Controller.Orientation.normalized;

                float forceThrottle = Mathf.Clamp01(control.z);
                float speedAlongForce = Vector3.Dot(_speed.speedHorVector, forceDirection);
                // Кривая разгона нормируется на скорость ходьбы, а не на maxRunSpeed:
                // старт всегда бодрый, сколь бы высокий максимум ни был задан.
                float startCurveRange = Controller.Runtime.characterConfig.maxWalkSpeed * 2f;
                float forceMultiplier = 1f;

                if (speedAlongForce > 0.5f && startCurveRange > 0.01f)
                {
                    float normalizedProjectedSpeed = Mathf.Clamp01(speedAlongForce / startCurveRange);
                    forceMultiplier = Controller.Runtime.forceProfile.StartCurve.Evaluate(normalizedProjectedSpeed);
                }

                Vector3 force = forceDirection * (Controller.Runtime.characterConfig.acceleration * forceThrottle * forceMultiplier * Controller.Boost.AccelerationMultiplier * _surfaceAcceleration);
                _rb.AddForce(force, ForceMode.Acceleration);
            }
            else if (!intent.walkMode && _groundMod.IsGrounded &&
                     Mathf.Abs(control.x) > 0.01f &&
                     _speed.SpeedHorMagnitude > _walkSpeed)
            {
                // Доруливание на скорости: боковая ось немного выставляет траекторию,
                // пока персонаж естественно теряет общую скорость в StopMovement.
                float sideInput = Mathf.Clamp(control.x, -1f, 1f);
                Vector3 travelDirection = _speed.speedHorVector.normalized;
                Vector3 sideDirection = Quaternion.AngleAxis(-90f, Vector3.up) * travelDirection;
                Vector3 desiredSide = sideDirection * sideInput;
                if (desiredSide.sqrMagnitude > 0.0001f)
                {
                    float lateralSpeedAlongDesired = Vector3.Dot(_speed.speedHorVector, desiredSide.normalized);
                    float availableLateralSpeed = Controller.Runtime.characterConfig.steeringCoastMaxLateralSpeed -
                                                  Mathf.Max(0f, lateralSpeedAlongDesired);
                    if (availableLateralSpeed > 0f)
                    {
                        float lateralAcceleration = Mathf.Min(
                            Controller.Runtime.characterConfig.steeringCoastLateralAcceleration * Mathf.Abs(sideInput),
                            availableLateralSpeed / dt
                        );
                        _rb.AddForce(desiredSide.normalized * (lateralAcceleration * _surfaceSteering), ForceMode.Acceleration);
                    }
                }
            }
            // Чистый A/D без инерции не создаёт силу перемещения.

            // физическая позиция, а не transform (при интерполяции transform — сглаженная, «кадровая»)
            _lastPosition = _rb.position;
    }
   
    
}
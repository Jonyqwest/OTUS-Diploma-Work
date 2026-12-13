using System;
using Core.Character.Animation;
using Core.Character.Events;
using Core.Character.States;
using Core.Input.Interfaces;
using UnityEngine;

namespace Core.Character.Controllers
{
    [RequireComponent(typeof(Rigidbody))]
    public class BallCharacterController : MonoBehaviour, IPossessable, IAnimationStateSource, ICharacterEvents
    {
        //[Header("runtime.characterConfig")]
        public RunTimeConfigurator Runtime;
        private CharacterContext _context;

        [Header("Facade / Camera")]
        [Tooltip("Точка слежения камеры (голова/центр). Если не назначена — камера следит за самим шаром.")]
        public Transform cameraAnchor;

        public Transform CameraTarget => cameraAnchor != null ? cameraAnchor : transform;

        public event Action JumpStarted;
        public event Action JumpEnded;
        
        public void OnPossessed()
        {
            enabled = true;
        }

        public void OnUnpossessed()
        {
            enabled = false;
            if (_rb != null)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
        }

        public enum CharacterState
        {
            Grounded,
            Running,
            Jumping,
            Slide,
            Flight,
            Dart
        }
        public CharacterState CurrentState = CharacterState.Grounded;

        public Vector3 Orientation = Vector3.forward;   // ← ТЕКУЩАЯ ОРИЕНТАЦИЯ ПЕРСОНАЖА
        [Tooltip("От первого лица — классический FPS-контрол (стрейфы A/D, силы в пространстве взгляда), без рулевой модели.")]
        public bool IsFirstPerson;
        [Tooltip("Активен ли сейчас режим ходьбы (C). Камера использует это, чтобы не доворачивать взгляд.")]
        public bool WalkModeActive { get; private set; }
        [Tooltip("Идёт ли движение назад (S) от третьего лица. Камера не должна разворачиваться к лицу.")]
        public bool IsReversingActive { get; private set; }
        /// <summary>
        /// Автоповорот камеры заблокирован: во время чистого реверса и ещё 0.5 сек
        /// после него. Иначе камера доворачивается уже после остановки.
        /// </summary>
        public bool ReverseLookBlock => IsReversingActive || _reverseLookTimer > 0f;
        private float _reverseLookTimer;
        private bool _wasReversing;
        private Vector3 _lastViewDirection = Vector3.forward;
        private bool _hasLastViewDirection;

        public bool IsGrounded => _groundMod != null && _groundMod.IsGrounded;
        public bool IsFlying => CurrentState == CharacterState.Flight || _isFlyState;

        public bool TryGetGrounded(out bool grounded)
        {
            grounded = IsGrounded;
            return true;
        }

        public bool TryGetFlying(out bool flying)
        {
            flying = IsFlying;
            return true;
        }

        public bool TryGetLocomotionDirection(out Vector3 worldDirection)
        {
            worldDirection = _locomotionWorldDirection;
            return worldDirection.sqrMagnitude > 0.0001f;
        }

        public SpeedStruct SpeedDriver => _speed;
        private SpeedStruct _speed;                     // ← СКОРОСТЬ

        
        
        [Header("Physics")] 
        // private Transform _rig;
        private Rigidbody _rb;
        private Vector3 _lastPosition;
        private SphereCollider _sphereCollider;

        private Vector3 _lockedOrientation;
        private bool _wasFreeLookLastFrame = false;

        private JumpModule _jumpMod;
        private GroundModule _groundMod;

        private int _jumpCount = 0;
        private bool _isGrounded;

        private Vector3 _controlDirection;

        private FlightState _flightState;
        private bool _isFlyState;
        private JumpProfile _currentJumpProfile;

        private Vector3 _lockedMoveDirection = Vector3.forward;  
        private bool _isDirectionLocked = false;
        private Vector3 _locomotionWorldDirection;
        private float _walkSpeed => Runtime.characterConfig.maxWalkSpeed;

        
        private void Awake()
        {
            // _rig = transform.parent;

            _context = new CharacterContext(transform);

            if (_rb is null)
            {
                _rb = _context.Ball.GetComponent<Rigidbody>();
            } 
            _rb.centerOfMass = Vector3.zero; // Центр масс строго в центре сферы!
            

            _lastPosition = _rb.position;

            if (!_sphereCollider) _sphereCollider = GetComponent<SphereCollider>();

            if (!Runtime) Runtime = GetComponent<RunTimeConfigurator>();
            if (!Runtime) {
                Debug.LogError("RunTime.characterConfigurator не найден!"); enabled = false; return;
            }
       
            
            _flightState = new FlightState(_rb, Runtime.characterConfig);
            _groundMod   = new GroundModule();
            _jumpMod     = new JumpModule(_rb);

            var groundSensor = GetComponent<BallGroundSensor>();
            if (groundSensor != null) groundSensor.Bind(_groundMod);
        }

        /// <summary>
        /// Задаёт конфиг извне (для рантайм-спавна PhysicsDriver).
        /// Пересоздаёт FlightState (он кэширует конфиг) и применяет настройки Rigidbody.
        /// </summary>
        public void SetConfig(BallCharacterConfig config)
        {
            if (config == null || Runtime == null) return;
            Runtime.characterConfig = config;
            _flightState = new FlightState(_rb, config);
            Runtime.ApplyRigidbodySettings();
        }

        /// <summary>
        /// Привязывает внешние сенсоры капсулы и перебиндивает GroundModule.
        /// Вызывается после рантайм-спавна, когда Awake уже отработал.
        /// </summary>
        public void SetGroundSensors(Transform front, Transform left, Transform right)
        {
            var sensor = GetComponent<BallGroundSensor>();
            if (sensor == null) return;
            sensor.frontSensor = front;
            sensor.leftSensor = left;
            sensor.rightSensor = right;
            sensor.Bind(_groundMod);
        }


        //// 🔑 Разруливает каждый кадр 
        public void ApplyMovement(ref MovementIntent intent, float dt)
        {
            WalkModeActive = intent.walkMode;

            Vector3 movementControl = intent.moveRun.sqrMagnitude > 0.0001f
                ? intent.moveRun
                : intent.moveWalk;
            // Автоповорот камеры убираем только при ЧИСТОМ беге назад (S без A/D).
            // S + A/D оставляет автоповорот, в режиме ходьбы его и так нет.
            IsReversingActive = !IsFirstPerson && !intent.walkMode &&
                                movementControl.z < -0.01f &&
                                Mathf.Abs(movementControl.x) <= 0.01f;

            // После реверса автоповорот камеры остаётся заблокированным
            // ещё 0.5 секунды — иначе камера доворачивается уже после остановки.
            if (IsReversingActive)
                _reverseLookTimer = 0.5f;
            else if (_reverseLookTimer > 0f)
                _reverseLookTimer -= dt;

            // Отпуск кнопки назад — мгновенная безынерционная остановка.
            bool reverseInput = !IsFirstPerson && movementControl.z < -0.01f;
            if (_wasReversing && !reverseInput)
            {
                _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y, 0f);
            }
            _wasReversing = reverseInput;

            // 0. Скорость
            CalculateSpeed();

            // 1. Ориентация
            UpdateOrientation(intent, dt);

            // Диагональный ввод задаёт направление бега, а не отдельный стрейф.
            Vector3 control = intent.moveRun.sqrMagnitude > 0.0001f
                ? intent.moveRun
                : intent.moveWalk;

            if (control.z > 0.01f)
            {
                Vector3 moveDirection = GetMoveDirection(
                    Orientation,
                    control,
                    out _
                );
                _locomotionWorldDirection = moveDirection * _speed.SpeedHorMagnitude;
            }
            else if (control.z < -0.01f)
            {
                // Пока прежняя скорость ещё не совпала с обратным ходом, анимация
                // следует за реальным движением и не переключается назад раньше времени.
                _locomotionWorldDirection = -Orientation.normalized * _walkSpeed;
                float speedAlongTarget = Vector3.Dot(_speed.speedHorVector, _locomotionWorldDirection.normalized);
                if (speedAlongTarget < _walkSpeed * 0.9f)
                    _locomotionWorldDirection = _speed.speedHorVector;
            }
            else
            {
                // Чистый A/D без газа не тянет тело: анимация идёт по остаточной инерции.
                _locomotionWorldDirection = _speed.speedHorVector;
            }
            _locomotionWorldDirection.y = 0f;

            // 2. Перемещение
            RunMovement(intent, dt);

            // 3. Остановка
            StopMovement(intent, dt);
            
            // 4. Прыжек
            Jump(ref intent, dt);
        }
        
        
        private bool _wasReverseInput;

        private void StopMovement(MovementIntent intent, float dt)
        {
            // Отпустили S — мгновенная остановка без инерции: реверс не должен
            // «докатываться», как обычное торможение с отпущенным газом.
            bool hasReverseNow = intent.moveRun.z < -0.01f || intent.moveWalk.z < -0.01f;
            if (_wasReverseInput && !hasReverseNow)
            {
                _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y, 0f);
            }
            _wasReverseInput = hasReverseNow;

            MovementUtil.StopMovement(ref _rb,_speed, Runtime, intent, dt, IsFirstPerson || intent.walkMode);
            return;
            
            if (intent.moveRun.sqrMagnitude > 0.0001f && _speed.SpeedHorMagnitude <= Runtime.characterConfig.maxWalkSpeed) return;
            
            if (_speed.SpeedHorMagnitude < _walkSpeed)
            {
                Runtime.SetWalkMode();
                //при шаге останавливаемся если отпущены кнопки перемешения
                if (intent.moveWalk.magnitude < 0.01f){
                    _rb.linearVelocity = new Vector3(0, _speed.speedVector.y, 0);
                }
            }
            else
            { 
                //при беге останавливаемся если не жмем вперед
                if (intent.moveRun.z > 0) return;
                
                _speed.speedHorVector = Vector3.Lerp(_speed.speedHorVector, _speed.speedHorVector.normalized * _walkSpeed, dt * 4f); // 4f = скорость "успокоения"
                _rb.linearVelocity = new Vector3(_speed.speedHorVector.x, _speed.speedVector.y, _speed.speedHorVector.z);
                _rb.angularVelocity = Vector3.Lerp(_rb.angularVelocity, Vector3.zero, dt * 10f);
            }
        }


        public void RunMovement(MovementIntent intent, float dt)
        {
            //ограничиваем по скорости (только горизонталь, вертикаль не трогаем — иначе подскоки/зависания)
            if (_speed.SpeedHorMagnitude > Runtime.characterConfig.maxRunSpeed)
            {
                Vector3 clampedHor = _speed.speedHorVector.normalized * Runtime.characterConfig.maxRunSpeed;
                _rb.linearVelocity = new Vector3(clampedHor.x, _rb.linearVelocity.y, clampedHor.z);
            }


            //─── СЛОЙ 1: Позиционирование(низкие скорости) ───
            bool hasWalkInput = IsFirstPerson || intent.walkMode
                ? intent.moveWalk.sqrMagnitude > 0.0001f
                : Mathf.Abs(intent.moveWalk.z) > 0.01f;
            if (hasWalkInput)
            {
                Runtime.SetWalkMode();
                Vector3 worldMoveDir = IsFirstPerson || intent.walkMode
                    ? Quaternion.LookRotation(Orientation) * intent.moveWalk
                    : Orientation.normalized * Mathf.Clamp(intent.moveWalk.z, -1f, 1f);
                float blendForceSpeed;

                if (intent.walkMode)
                    blendForceSpeed = 1;
                else
                    blendForceSpeed = 1 - Mathf.Clamp01(_speed.SpeedHorMagnitude / Runtime.characterConfig.moveWalke);

                
                bool hasRunInput = intent.moveRun.sqrMagnitude > 0.0001f;
                Vector3 deltaWW;

                if (hasRunInput)
                {
                    deltaWW = worldMoveDir * (Runtime.characterConfig.maxWalkSpeed * dt * blendForceSpeed);
                    _rb.MovePosition(_rb.position + deltaWW);
                }
                else
                {
                    Vector3 currentHor = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
                    Vector3 walkVelocity = worldMoveDir * Runtime.characterConfig.maxWalkSpeed;
                    Vector3 newHor = Vector3.Lerp(currentHor, walkVelocity, blendForceSpeed);
                    _rb.linearVelocity = new Vector3(newHor.x, _rb.linearVelocity.y, newHor.z);
                    deltaWW = newHor * dt;
                }

                //для VR смещаем голову
                if (DeviceDetectUtility.VrIsAvailable()  & !intent.walkMode)
                {
                    bool isRun = intent.moveRun.sqrMagnitude > 0.0001f || _speed.SpeedHorSqrMagnitude > Runtime.characterConfig.maxWalkSpeed;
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
            else if (IsFirstPerson)
            {
                // От первого лица — классический FPS: весь вектор ввода (стрейф + вперёд/назад)
                // создаёт силу в пространстве взгляда. Без рулевой модели и реверс-шага.
                if (control.sqrMagnitude > 0.0001f)
                {
                    Runtime.SetRunMode();

                    Vector3 forceDirection = GetMoveDirection(
                        Orientation,
                        control,
                        out float inputMagnitude,
                        allowReverse: true
                    );

                    if (forceDirection.sqrMagnitude > 0.0001f)
                    {
                        float speedAlongForce = Vector3.Dot(_speed.speedHorVector, forceDirection);
                        float startCurveRange = Runtime.characterConfig.maxWalkSpeed * 2f;
                        float forceMultiplier = 1f;

                        if (speedAlongForce > 0.5f && startCurveRange > 0.01f)
                        {
                            float normalizedProjectedSpeed = Mathf.Clamp01(speedAlongForce / startCurveRange);
                            forceMultiplier = Runtime.forceProfile.StartCurve.Evaluate(normalizedProjectedSpeed);
                        }

                        Vector3 force = forceDirection * (Runtime.characterConfig.acceleration * inputMagnitude * forceMultiplier);
                        _rb.AddForce(force, ForceMode.Acceleration);
                    }
                }
            }
            else if (throttle < -0.01f)
            {
                float forwardSpeed = Vector3.Dot(_speed.speedHorVector, Orientation.normalized);
                float reverseEngageSpeed = _walkSpeed * Runtime.characterConfig.reverseEngageSpeedMultiplier;

                if (forwardSpeed > reverseEngageSpeed)
                {
                    // S на большой скорости — честное физическое торможение против скорости.
                    Runtime.SetRunMode();

                    Vector3 horizontalVelocity = new Vector3(
                        _rb.linearVelocity.x,
                        0f,
                        _rb.linearVelocity.z
                    );

                    if (horizontalVelocity.sqrMagnitude > 0.0001f)
                    {
                        Vector3 brakeDirection = horizontalVelocity.normalized;
                        _rb.AddForce(
                            -brakeDirection * (Runtime.characterConfig.reverseBrakeDecel * _rb.mass),
                            ForceMode.Force
                        );
                    }
                }
                else
                {
                    // Ниже двойной шаговой скорости — обычный реверс: шаг назад вдоль корпуса.
                    Runtime.SetWalkMode();

                    Vector3 currentHor = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
                    Vector3 backwardVelocity = -Orientation.normalized * (_walkSpeed * -throttle);
                    Vector3 newHor = Vector3.MoveTowards(
                        currentHor,
                        backwardVelocity,
                        MovementUtil.coastDecel * dt
                    );
                    _rb.linearVelocity = new Vector3(newHor.x, _rb.linearVelocity.y, newHor.z);
                }
            }
            else if (throttle > 0.01f)
            {
                Runtime.SetRunMode();

                // Диагональ создаёт смешанную силу: персонаж меняет курс,
                // не дожидаясь мгновенного разворота корпуса.
                Vector3 forceDirection = GetMoveDirection(
                    Orientation,
                    control,
                    out float inputMagnitude
                );
                if (forceDirection.sqrMagnitude < 0.0001f)
                    forceDirection = Orientation.normalized;

                float forceThrottle = Mathf.Clamp01(control.z);
                float speedAlongForce = Vector3.Dot(_speed.speedHorVector, forceDirection);
                // Кривая разгона нормируется на скорость ходьбы, а не на maxRunSpeed:
                // старт всегда бодрый, сколь бы высокий максимум ни был задан.
                float startCurveRange = Runtime.characterConfig.maxWalkSpeed * 2f;
                float forceMultiplier = 1f;

                if (speedAlongForce > 0.5f && startCurveRange > 0.01f)
                {
                    float normalizedProjectedSpeed = Mathf.Clamp01(speedAlongForce / startCurveRange);
                    forceMultiplier = Runtime.forceProfile.StartCurve.Evaluate(normalizedProjectedSpeed);
                }

                Vector3 force = forceDirection * (Runtime.characterConfig.acceleration * forceThrottle * forceMultiplier);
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
                    float availableLateralSpeed = Runtime.characterConfig.steeringCoastMaxLateralSpeed -
                                                  Mathf.Max(0f, lateralSpeedAlongDesired);
                    if (availableLateralSpeed > 0f)
                    {
                        float lateralAcceleration = Mathf.Min(
                            Runtime.characterConfig.steeringCoastLateralAcceleration * Mathf.Abs(sideInput),
                            availableLateralSpeed / dt
                        );
                        _rb.AddForce(desiredSide.normalized * lateralAcceleration, ForceMode.Acceleration);
                    }
                }
            }
            // Чистый A/D без инерции не создаёт силу перемещения.

            // физическая позиция, а не transform (при интерполяции transform — сглаженная, «кадровая»)
            _lastPosition = _rb.position;
        }

        private void CalculateSpeed()
        {
            _speed.speedVector = _rb.linearVelocity;
            _speed.speedHorVector = new Vector3(_speed.speedVector.x, 0, _speed.speedVector.z);
        }

        public void Jump(ref MovementIntent intent, float dt)
        {
            //проверяем гроунд
            _groundMod.Tick();
            if (_groundMod.State.justLanded)
            {
                _jumpMod.OnGrounded();
                JumpEnded?.Invoke();
            }

            //прыжок - используем bump detection
            if (intent.JumpPressedDequeue()
                & _groundMod.CanJump())
            { 
                _jumpMod.OnGrounded();
                if (_speed.SpeedHorMagnitude < Runtime.characterConfig.moveWalke)
                {
                    //Debug.Log("прыжек Upp");
                    _currentJumpProfile = Runtime.jumpVerticalProfile;
                }
                else
                {
                    //Debug.Log("прыжек Forvard");
                    _currentJumpProfile = Runtime.jumpHorizontalProfile;
                }
                _jumpMod.TryStartJump(intent, Runtime.characterConfig.jumpForce, _currentJumpProfile);
                JumpStarted?.Invoke();
            }
            // Доруливание в прыжке идёт относительно взгляда (LookPivot),
            // а не корпуса: повернул голову — прыгаешь/летишь туда.
            Vector3 jumpLook = intent.viewDirection;
            jumpLook.y = 0f;
            if (jumpLook.sqrMagnitude < 0.0001f)
                jumpLook = Orientation;

            _jumpMod.Tick(
                intent,
                dt,
                jumpLook,
                Runtime.characterConfig.maxWalkSpeed,
                Runtime.characterConfig.airSteeringAuthority,
                Runtime.characterConfig.airControl
            );

        }
        
        

        //private void UpdateControlDirection(MovementIntent intent)
        //{ 
        //    // ─── Определяем целевое направление движения ───
        //    Vector3 targetDirection;

        //    if (intent.freeLook)
        //    {
        //        // 🔒 Free Look: фиксируем направление ПРИ ПЕРЕХОДЕ В РЕЖИМ
        //        if (!isDirectionLocked)
        //        {
        //            // Запоминаем текущее направление взгляда как направление движения
        //            lockedMoveDirection = intent.look.normalized;
        //            isDirectionLocked = true;
        //        }
        //        targetDirection = lockedMoveDirection;
        //    }
        //    else
        //    {
        //        // 🔓 Обычный режим: следуем за взглядом
        //        isDirectionLocked = false;
        //        targetDirection = intent.look.normalized;
        //    }

        //    // ─── ПЛАВНЫЙ ПОВОРОТ к целевому направлению ───
        //    // Важно: даже в Free Look поворот должен быть плавным (иначе рывок при входе)
        //    float turnSpeed = runtime.characterConfig.maxTurnSpeed;

        //    // На высоких скоростях поворот МЕДЛЕННЕЕ (сохраняем физику)
        //    float horizontalSpeed = new Vector3(rb.velocity.x, 0, rb.velocity.z).magnitude;
        //    float speedFactor = 1f - Mathf.Clamp01(horizontalSpeed / runtime.characterConfig.maxFlySpeed);
        //    turnSpeed *= Mathf.Lerp(runtime.characterConfig.minTurnSpeed, 1f, speedFactor);

        //    controlDirection = Vector3.RotateTowards(
        //        controlDirection,
        //        targetDirection,
        //        turnSpeed * Time.fixedDeltaTime,
        //        0f
        //    ).normalized;
        //}

        private void HandleJump(MovementIntent intent)
        {
           
            //if (!intent.jump) return;
            
            //if (intent.jump)
            //{
            //    TryJumpOrFlight();
            //}
        }

        //void TryStartJump(MovementIntent intent)
        //{
        //    if (jumpPhase != JumpPhase.Grounded)
        //        return;

        //    if (!intent.jumpPressed)
        //        return;

        //    jumpPhase = JumpPhase.Rising;
        //    jumpTime = 0f;
        //    jumpStartY = rb.position.y;

        //    // 🔒 фиксируем направление
        //    lockedAirDirection = rb.velocity;
        //    lockedAirDirection.y = 0f;

        //    rb.velocity = new Vector3(
        //        lockedAirDirection.x,
        //        0f,
        //        lockedAirDirection.z
        //    );
        //}

        private void TryJumpOrFlight()
        {
            if (_isGrounded)
            {
                // Первый прыжок
                _jumpCount = 1;
                _rb.AddForce(Vector3.up * Runtime.characterConfig.jumpForce, ForceMode.VelocityChange);
                CurrentState = CharacterState.Jumping;
                return;
            }

            if (
                !_isGrounded &&
                _jumpCount == 1)
            {
                // Второй прыжок → вход в полёт
                _jumpCount = 2;
                EnterFlightState();
            }
        }

        private void EnterFlightState()
        {
            CurrentState = CharacterState.Flight;

            _rb.linearDamping = Runtime.characterConfig.flightDrag;

            // вертикальную скорость НЕ трогаем
            // это важно для ощущения прыжка с обрыва
        }

        



        private void RotateVelocityWithSteering(Vector3 control, float steeringYaw)
        {
            // Только доруливание без газа: корпус уже меняет курс, поэтому
            // часть горизонтальной инерции плавно переносится вместе с ним.
            bool isSteeringCoast = _groundMod.IsGrounded &&
                                   Mathf.Abs(control.x) > 0.01f &&
                                   Mathf.Abs(control.z) <= 0.01f &&
                                   _speed.SpeedHorMagnitude > _walkSpeed;
            if (!isSteeringCoast || Mathf.Abs(steeringYaw) < 0.0001f)
                return;

            float runRange = Mathf.Max(0.01f, Runtime.characterConfig.maxRunSpeed - _walkSpeed);
            float speedRatio = Mathf.Clamp01((_speed.SpeedHorMagnitude - _walkSpeed) / runRange);
            float velocitySteerBlend = Mathf.Lerp(
                Runtime.characterConfig.velocitySteerMaxBlend,
                Runtime.characterConfig.velocitySteerMinBlend,
                speedRatio
            );

            Quaternion velocityRotation = Quaternion.AngleAxis(
                steeringYaw * velocitySteerBlend,
                Vector3.up
            );
            Vector3 horizontalVelocity = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
            horizontalVelocity = velocityRotation * horizontalVelocity;
            _rb.linearVelocity = new Vector3(
                horizontalVelocity.x,
                _rb.linearVelocity.y,
                horizontalVelocity.z
            );
        }

        private static Vector3 GetMoveDirection(Vector3 viewDirection, Vector3 control, out float inputMagnitude, bool allowReverse = false)
        {
            Vector3 forward = viewDirection;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
            forward.Normalize();

            float z = allowReverse ? Mathf.Clamp(control.z, -1f, 1f) : Mathf.Clamp01(control.z);
            Vector3 right = Quaternion.AngleAxis(90f, Vector3.up) * forward;
            Vector3 input = right * control.x + forward * z;
            input.y = 0f;

            float rawMagnitude = input.magnitude;
            inputMagnitude = Mathf.Clamp01(rawMagnitude);
            return rawMagnitude > 0.01f ? input / rawMagnitude : Vector3.zero;
        }

        private void UpdateOrientation(MovementIntent intent, float dt)
        {
            //защита от нулевого вектора
            if (Orientation.sqrMagnitude < 0.0001f)
                Orientation = Vector3.forward;

            Vector3 viewDirection = intent.viewDirection;
            viewDirection.y = 0f;
            if (viewDirection.sqrMagnitude < 0.0001f)
                viewDirection = Orientation;
            else
                viewDirection.Normalize();

            if (!_hasLastViewDirection)
                Orientation = viewDirection;

            // В обычном режиме MovementPivot — абсолютное направление газа.
            // Не накапливаем дельту мыши: иначе корпус расходится со стрелкой.
            // A/D ниже добавляет свой поворот, а во Free Look взгляд независим.
            bool directLook = intent.directViewControl && !intent.freeLook;
            if (_groundMod.IsGrounded && directLook)
                Orientation = viewDirection;

            _lastViewDirection = viewDirection;
            _hasLastViewDirection = true;

            // ─── РЕЖИМ 1: на земле   ───
            if (_groundMod.IsGrounded)
            {
                if (IsFirstPerson || intent.walkMode)
                {
                    // FPS и режим ходьбы: корпус жёстко следует за взглядом,
                    // A/D — стрейфы, рулевой поворот и автолук не нужны.
                    if (!intent.freeLook)
                        Orientation = viewDirection;
                    Orientation.y = 0f;
                    Orientation.Normalize();
                    return;
                }

                Vector3 control = intent.moveRun.sqrMagnitude > 0.0001f
                    ? intent.moveRun
                    : intent.moveWalk;

                float steering = Mathf.Clamp(control.x, -1f, 1f);
                bool isReversing = control.z < -0.01f;
                bool hasSteeringInput = Mathf.Abs(steering) > 0.01f;
                float runSpeedRatio = Mathf.Clamp01(_speed.SpeedHorMagnitude / Runtime.characterConfig.maxRunSpeed);
                float steeringSpeed = Mathf.Lerp(
                    Runtime.characterConfig.steeringSpeed,
                    Runtime.characterConfig.steeringSpeedAtMaxRun,
                    runSpeedRatio
                );
                float throttle = Mathf.Clamp01(control.z);
                float steeringBoost = Mathf.Lerp(
                    1f,
                    Runtime.characterConfig.steeringBoostNoGas,
                    1f - throttle
                );

                // Диагональная команда задаёт цель курса, а не отдельную боковую силу.
                Vector3 moveDirection = GetMoveDirection(
                    Orientation,
                    control,
                    out float inputMagnitude
                );
                bool hasForwardInput = control.z > 0.01f;

                if (!isReversing && hasSteeringInput && hasForwardInput && inputMagnitude > 0.01f)
                {
                    // Газ зажат: смешанная сила ведёт персонажа по диагонали, а корпус
                    // плавно догоняет этот курс. Чем меньше газа, тем сильнее роль поворота.
                    Orientation = Vector3.RotateTowards(
                        Orientation,
                        moveDirection,
                        steeringSpeed * steeringBoost * Mathf.Deg2Rad * dt,
                        0f
                    ).normalized;
                }
                else if (hasSteeringInput)
                {
                    // Чистый A/D — только поворот. S + A/D — тот же поворот
                    // во время обратного шага; чистый S корпус не вращает.
                    float steeringYaw = steering * steeringSpeed * steeringBoost * dt;
                    Orientation = Quaternion.AngleAxis(steeringYaw, Vector3.up) * Orientation;
                    RotateVelocityWithSteering(control, steeringYaw);
                }

                // Без прямого взгляда и ручного поворота автолук доворачивает
                // корпус по фактической скорости, не меняя саму скорость.
                if (!intent.directViewControl && !hasSteeringInput && !isReversing &&
                    _speed.SpeedHorMagnitude > _walkSpeed)
                {
                    Orientation = Vector3.RotateTowards(
                        Orientation,
                        _speed.speedHorVector.normalized,
                        Runtime.characterConfig.autoLookTurnSpeed * Mathf.Deg2Rad * dt,
                        0f
                    ).normalized;
                }

                Orientation.y = 0f;
                Orientation.Normalize();
            }
            // ─── РЕЖИМ 2: в полете   ───
            else
            {
                //// Ориентация = направление скорости (инерция доминирует)
                //Vector3 velocityDir = horizontalVelocity.normalized;

                //// НО: если игрок даёт команду (ввод != 0) — плавно поворачиваем К взгляду
                //if (intent.move.sqrMagnitude > 0.01f && !intent.freeLook)
                //{
                //    // Целевая ориентация = смесь скорости и взгляда
                //    // Чем выше скорость — тем сильнее инерция (медленнее поворот)
                //    float inertiaFactor = Mathf.Lerp(0.2f, 1f, speedRatio); // 0.2 = на макс. скорости почти не поворачиваемся

                //    Vector3 targetOrientation = Vector3.Slerp(
                //        velocityDir,
                //        intent.viewDirection,
                //        inertiaFactor * 0.5f // 50% влияния взгляда даже на скорости
                //    ).normalized;

                //    // Поворот ограничен физикой (медленно!)
                //    float turnSpeed = runtime.characterConfig.maxTurnSpeed;//* (1f - speedRatio * 0.5f);
                //    Orientation = Vector3.RotateTowards(
                //        Orientation,
                //        targetOrientation,
                //        turnSpeed * dt,
                //        0f
                //    ).normalized;
                //}
                //else
                //{
                //    //Без ввода — ориентация = скорость (чистая инерция)
                //    Orientation = velocityDir;
                //}
            }

            //// ─── FREE LOOK: фиксируем ориентацию независимо от всего ───
            //if (intent.freeLook)
            //{
            //    // При входе в freeLook — запоминаем текущую ориентацию
            //    if (!wasFreeLookLastFrame)
            //        lockedOrientation = Orientation;

            //    Orientation = lockedOrientation;
            //}

            //wasFreeLookLastFrame = intent.freeLook;
        }

        
    }
}

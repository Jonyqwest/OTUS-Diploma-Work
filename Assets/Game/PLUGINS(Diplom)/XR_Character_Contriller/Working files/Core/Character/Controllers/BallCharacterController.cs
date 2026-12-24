using System;
using Core.Character.Animation;
using Core.Character.Events;
using Core.Character.Spectator;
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
        public CharacterContext Context => _context;
        private CharacterContext _context;

        [Header("Facade / Camera")]
        [Tooltip("Точка слежения камеры (голова/центр). Если не назначена — камера следит за самим шаром.")]
        public Transform cameraAnchor;

        public Transform CameraTarget => cameraAnchor != null ? cameraAnchor : transform;

        public event Action JumpStarted;
        public event Action JumpEnded;
        public event Action SlideStarted;
        public event Action SlideEndRequested;
        public event Action SlideCancelled;

        internal void NotifySlideStarted() => SlideStarted?.Invoke();
        internal void NotifySlideEndRequested() => SlideEndRequested?.Invoke();
        internal void NotifySlideCancelled() => SlideCancelled?.Invoke();

        /// <summary>Текущая фаза прыжка (для аниматора: подъём/падение).</summary>
        public JumpPhase JumpPhase => _jumpMod != null ? _jumpMod.Phase : JumpPhase.Grounded;
        
        public void OnPossessed()
        {
            enabled = true;
        }

        public void OnUnpossessed()
        {
            enabled = false;
            if (_rb)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            if (CurrentState == CharacterState.Flight)
                ExitFlightState();
            _flightRequested = false;
            _wingFlapCooldown = 0f;
            _jumpCount = 0;
            _dartModule?.Reset();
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
        private float _pendingSteeringLookYaw;

        /// <summary>Поворот курса от A/D, который камера должна добавить к мышиному взгляду.</summary>
        public float ConsumeSteeringLookYaw()
        {
            float yaw = _pendingSteeringLookYaw;
            _pendingSteeringLookYaw = 0f;
            return yaw;
        }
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
        public bool IsDiving { get; private set; }
        public bool IsCrouching => _dartModule != null && _dartModule.IsCrouching;
        public bool IsSliding => _dartModule != null && _dartModule.IsSliding;
        // Диагональный walk-ввод физически достигает maxWalkSpeed * sqrt(2).
        // Учитываем его только в пороге выбора анимации, физику не меняя.
        public Core.Character.Animation.AnimationLocomotionMode LocomotionMode =>
            CurrentState == CharacterState.Dart &&
            _speed.SpeedHorMagnitude <= _walkSpeed * Mathf.Sqrt(2f)
                ? Core.Character.Animation.AnimationLocomotionMode.CrouchMove
                : Core.Character.Animation.AnimationLocomotionMode.Automatic;
        public float SlideElapsed => _dartModule != null ? _dartModule.SlideElapsed : 0f;
        public float SlideDuration => _dartModule != null ? _dartModule.SlideDuration : 0f;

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
        public Rigidbody Rigidbody => _rb;
        private Rigidbody _rb;

        
        
        private SphereCollider _sphereCollider;

        private Vector3 _lockedOrientation;
        private bool _wasFreeLookLastFrame = false;

        private JumpModule _jumpMod;
        public GroundModule GroundMod => _groundMod;
        private GroundModule _groundMod;

        private int _jumpCount = 0;
        private bool _isGrounded;
        private bool _flightRequested;
        private float _wingFlapCooldown;

        private Vector3 _controlDirection;

        private FlightState _flightState;
        private DartModule _dartModule;
        private bool _isFlyState;
        private JumpProfile _currentJumpProfile;

        private Vector3 _lockedMoveDirection = Vector3.forward;  
        private bool _isDirectionLocked = false;
        private Vector3 _locomotionWorldDirection;
        private float _walkSpeed => Runtime.characterConfig.maxWalkSpeed;

        private RunControllModule _runControll;
        private JumpControllModule _jumpControll;
        
        
        private void Awake()
        {
            //разворачиваем модули
            _runControll = new (this);
            _jumpControll = new(this);
            
            // _rig = transform.parent;

            _context = new CharacterContext(transform);

            if (_rb is null)
            {
                _rb = _context.Ball.GetComponent<Rigidbody>();
            } 
            _rb.centerOfMass = Vector3.zero; // Центр масс строго в центре сферы!

            if (!_sphereCollider) _sphereCollider = GetComponent<SphereCollider>();

            if (!Runtime) Runtime = GetComponent<RunTimeConfigurator>();
            if (!Runtime) {
                Debug.LogError("RunTime.characterConfigurator не найден!"); enabled = false; return;
            }
       
            
            _flightState = new FlightState(_rb, Runtime.characterConfig);
            _groundMod   = new GroundModule();
            _jumpMod     = new JumpModule(_rb);
            _dartModule  = new DartModule(this);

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

            // 0. Скорость и земной Dart. Во время подката обычный
            // модуль бега не меняет скорость, чтобы не бороться с его кривой.
            CalculateSpeed();
            bool dartHandledMovement = _dartModule != null && _dartModule.Tick(ref intent, dt);
            if (IsCrouching && !IsSliding)
            {
                WalkModeActive = true;
                IsReversingActive = false;
            }

            // 1. Ориентация
            UpdateOrientation(intent, dt);

            // Диагональный ввод задаёт направление бега, а не отдельный стрейф.
            Vector3 control = intent.moveRun.sqrMagnitude > 0.0001f
                ? intent.moveRun
                : intent.moveWalk;

            if (control.z > 0.01f)
            {
                Vector3 moveDirection = DirectionUtility.GetMoveDirection(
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

            if (CurrentState == CharacterState.Flight)
            {
                // 2. Свободное парение: отдельная модель движения, земные слои не нужны.
                RunFlight(intent, dt);
                _locomotionWorldDirection = _speed.speedHorVector;
            }
            else
            {
                if (!dartHandledMovement)
                {
                    // 2. Перемещение
                    RunMovement(intent, dt);

                    // 3. Остановка
                    StopMovement(intent, dt);
                }
            }
            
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
        }


        public void RunMovement(MovementIntent intent, float dt)
        {
            _runControll.Run(intent,dt);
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
            _wingFlapCooldown = Mathf.Max(0f, _wingFlapCooldown - dt);

            if (_groundMod.State.justLanded)
            {
                _jumpMod.OnGrounded();
                _jumpCount = 0;
                _flightRequested = false;
                _wingFlapCooldown = 0f;
                if (CurrentState == CharacterState.Flight)
                    ExitFlightState();
                Debug.Log($"[Jump] Landed posY={_rb.position.y:F2} vy={_rb.linearVelocity.y:F2}");
                JumpEnded?.Invoke();
            }

            if (intent.JumpPressedDequeue())
            {
                if (CurrentState == CharacterState.Flight)
                {
                    // Space в полёте — не выход, а очередной взмах крыльями.
                    TryWingFlap();
                }
                else if (_flightRequested)
                {
                    // Полёт уже запрошен: ждём вершину, повторные нажатия игнорируем.
                }
                else if (_jumpCount > 0)
                {
                    // Второй Space принимаем сразу после регистрации первого прыжка,
                    // даже во время анимационной задержки до физического отрыва.
                    _jumpCount++;
                    if (_jumpCount >= 2)
                        _flightRequested = true;
                }
                else if (_groundMod.CanJump() && _jumpCount == 0)
                {
                    // Обычный прыжок с земли: импульс выполняет JumpModule.
                    _jumpCount = 1;
                    _flightRequested = false;
                    _jumpMod.OnGrounded();
                    if (_speed.SpeedHorMagnitude < Runtime.characterConfig.moveWalke)
                    {
                        _currentJumpProfile = Runtime.jumpVerticalProfile;
                    }
                    else
                    {
                        _currentJumpProfile = Runtime.jumpHorizontalProfile;
                    }
                    _jumpMod.TryStartJump(intent,   Runtime.characterConfig.jumpForce , _currentJumpProfile);
                    JumpStarted?.Invoke();
                }
                else if (!_groundMod.CanJump())
                {
                    // После падения с края нужно два отдельных нажатия в воздухе.
                    _jumpCount++;
                    if (_jumpCount >= 2)
                        _flightRequested = true;
                }
            }

            // VR: после начатого прыжка раскрытые руки используют тот же
            // отложенный вход в парение, что и второй прыжок.
            if (intent.flight && _jumpCount > 0 && CurrentState != CharacterState.Flight)
                _flightRequested = true;

            bool wingFlapPressed = intent.WingFlapPressedDequeue();
            if (wingFlapPressed && CurrentState == CharacterState.Flight)
                TryWingFlap();

            if (_flightRequested && CurrentState != CharacterState.Flight)
            {
                // После двойного нажатия запрещаем jump cut: исходный прыжок
                // обязан отработать на максимум до включения планирования.
                intent.jumpHeld = true;
                if (!_groundMod.IsGrounded && _rb.linearVelocity.y <= 0f)
                    EnterFlightState(intent.viewDirection);
            }

            // Доруливание в прыжке идёт относительно взгляда (LookPivot),
            // а не корпуса: повернул голову — прыгаешь/летишь туда.
            Vector3 jumpLook = intent.viewDirection;
            jumpLook.y = 0f;
            if (jumpLook.sqrMagnitude < 0.0001f)
                jumpLook = Orientation;

            if (CurrentState != CharacterState.Flight)
            {
                _jumpMod.Tick(
                    intent,
                    dt,
                    jumpLook,
                    Runtime.characterConfig.maxWalkSpeed,
                    Runtime.characterConfig.airSteeringAuthority,
                    Runtime.characterConfig.airControl
                );
            }

        }
        
        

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
                // Второй прыжок запрашивает планирование на вершине.
                _jumpCount = 2;
                _flightRequested = true;
            }
        }

        private void EnterFlightState(Vector3 fallbackDirection)
        {
            _flightRequested = false;
            _wingFlapCooldown = 0f;
            IsDiving = false;
            CurrentState = CharacterState.Flight;
            _flightState.Enter(fallbackDirection);
        }

        private void ExitFlightState()
        {
            CurrentState = _groundMod != null && _groundMod.CanJump()
                ? CharacterState.Grounded
                : CharacterState.Jumping;
            _jumpCount = 0;
            _flightRequested = false;
            _wingFlapCooldown = 0f;
            IsDiving = false;
            Orientation.y = 0f;
            Orientation.Normalize();

            _rb.useGravity = true;
            Runtime.SetRunMode();
        }

        private void TryWingFlap()
        {
            BallCharacterConfig config = Runtime.characterConfig;
            if (_wingFlapCooldown > 0f || config.wingFlapFrequency <= 0f)
                return;

            _flightState.Flap(config.wingFlapImpulse);
            _wingFlapCooldown = 1f / config.wingFlapFrequency;
        }

        private void RunFlight(MovementIntent intent, float dt)
        {
            IsDiving = intent.slide;

            Vector3 control = intent.moveRun.sqrMagnitude > 0.0001f
                ? intent.moveRun
                : intent.moveWalk;

            Vector3 viewDirection = intent.viewDirection;
            if (viewDirection.sqrMagnitude < 0.0001f)
                viewDirection = Orientation;

            float gravityScale = intent.glideGravityScale ??
                                 Runtime.characterConfig.glideGravityScale;
            _flightState.Tick(control, viewDirection, gravityScale, IsDiving, dt);

            // Корпус следует за фактической траекторией, а взгляд остаётся
            // независимым и может использоваться для подруливания.
            Vector3 horizontalVelocity = new Vector3(
                _rb.linearVelocity.x,
                0f,
                _rb.linearVelocity.z);
            Vector3 flatHeading = horizontalVelocity.sqrMagnitude > 0.0001f
                ? horizontalVelocity.normalized
                : new Vector3(Orientation.x, 0f, Orientation.z).normalized;
            if (flatHeading.sqrMagnitude < 0.0001f)
                flatHeading = Vector3.forward;

            Vector3 targetOrientation = IsDiving
                ? (flatHeading + Vector3.down * 1.5f).normalized
                : flatHeading;

            if (horizontalVelocity.sqrMagnitude > 0.0001f || IsDiving)
            {
                Orientation = Vector3.RotateTowards(
                    Orientation,
                    targetOrientation,
                    Runtime.characterConfig.glideTurnSpeed * Mathf.Deg2Rad * dt,
                    0f).normalized;
            }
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
                Vector3 moveDirection = DirectionUtility.GetMoveDirection(
                    Orientation,
                    control,
                    out float inputMagnitude
                );
                bool hasForwardInput = control.z > 0.01f;
                Vector3 orientationBeforeSteering = Orientation;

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

                // Смешиваем мышь с ручным поворотом только без газа.
                // На W + A/D прежняя схема стабильнее и не даёт двойного сглаживания.
                if (!intent.freeLook && hasSteeringInput && !hasForwardInput)
                {
                    _pendingSteeringLookYaw += Vector3.SignedAngle(
                        orientationBeforeSteering,
                        Orientation,
                        Vector3.up
                    );
                }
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

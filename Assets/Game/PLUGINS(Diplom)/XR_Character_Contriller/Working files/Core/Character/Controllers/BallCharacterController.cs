using System;
using Core.Character.Animation;
using Core.Character.Boost;
using Core.Character.Combat;
using Core.Character.Events;
using Core.Character.Spectator;
using Core.Character.States;
using Core.Character.Surface;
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
        public event Action JumpOverStarted;
        public event Action<LandingKind> JumpEnded;
        public event Action SlideStarted;
        public event Action SlideEndRequested;
        public event Action SlideCancelled;
        public event Action WingFlapStarted;
        public event Action SlipStarted;
        public event Action SlipRecoveryStarted;
        public event Action SwimRequested;

        internal void NotifyJumpStarted() => JumpStarted?.Invoke();
        internal void NotifyJumpOverStarted() => JumpOverStarted?.Invoke();
        internal void NotifyJumpEnded(LandingKind kind) => JumpEnded?.Invoke(kind);
        internal void NotifySlideStarted() => SlideStarted?.Invoke();
        internal void NotifySlideEndRequested() => SlideEndRequested?.Invoke();
        internal void NotifySlideCancelled() => SlideCancelled?.Invoke();
        internal void NotifyWingFlapStarted() => WingFlapStarted?.Invoke();
        internal void NotifySlipStarted() => SlipStarted?.Invoke();
        internal void NotifySlipRecoveryStarted() => SlipRecoveryStarted?.Invoke();

        /// <summary>Запускает падение и последующий подъём с блокировкой управления.</summary>
        public void TriggerSlip() => _slipControll.Trigger();

        /// <summary>Текущая фаза прыжка (для аниматора: подъём/падение).</summary>
        public JumpPhase JumpPhase => _jumpControll != null ? _jumpControll.Phase : JumpPhase.Grounded;
        
        public void OnPossessed()
        {
            enabled = true;
            if (_boostFeedback == null && _boostModule != null)
            {
                GameObject feedbackObject = new GameObject("Boost Feedback");
                feedbackObject.transform.SetParent(transform, false);
                _boostFeedback = feedbackObject.AddComponent<BoostFeedback>();
                _boostFeedback.Init(this);
            }
            if (_shooter == null)
            {
                GameObject shooterObject = new GameObject("Player Shooter");
                shooterObject.transform.SetParent(transform, false);
                _shooter = shooterObject.AddComponent<PlayerShooter>();
                _shooter.Init(this);
            }
        }

        public void OnUnpossessed()
        {
            enabled = false;
            _boostModule?.ResetTransient();
            if (_boostFeedback != null)
            {
                Destroy(_boostFeedback.gameObject);
                _boostFeedback = null;
            }
            if (_shooter != null)
            {
                Destroy(_shooter.gameObject);
                _shooter = null;
            }
            _ledgeGrab?.Reset();
            if (_rb)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            if (CurrentState == CharacterState.Flight)
                _flyControll.Exit();
            _flyControll.ResetTransient();
            _jumpControll.Reset();
            _dartModule?.Reset();
            _slipControll.Reset();
            IsSlopeSliding = false;
        }

        /// <summary>
        /// Полный сброс состояния движения при постановке на старт (без отключения компонента
        /// и без удаления служебных объектов, как в OnUnpossessed).
        /// </summary>
        public void ResetMotionForStart(Vector3 startForward)
        {
            startForward.y = 0f;
            if (startForward.sqrMagnitude < 0.0001f)
                startForward = Vector3.ProjectOnPlane(Orientation, Vector3.up);
            startForward = startForward.sqrMagnitude > 0.0001f
                ? startForward.normalized
                : Vector3.forward;

            if (_boostModule != null)
                _boostModule.ResetTransient();
            _ledgeGrab?.Reset();
            if (CurrentState == CharacterState.Flight)
                _flyControll?.Exit();
            _flyControll?.ResetTransient();
            _jumpControll?.Reset();
            _dartModule?.Reset();
            _slipControll?.Reset();

            _isFlyState = false;
            IsSlopeSliding = false;
            WalkModeActive = false;
            IsReversingActive = false;
            _reverseLookTimer = 0f;
            _pendingSteeringLookYaw = 0f;

            Orientation = startForward;
            _lockedOrientation = startForward;
            _lockedMoveDirection = startForward;
            _isDirectionLocked = false;
            _controlDirection = Vector3.zero;
            _locomotionWorldDirection = Vector3.zero;
            _speed.speedVector = Vector3.zero;
            _speed.speedHorVector = Vector3.zero;
            CurrentState = CharacterState.Grounded;

            if (_rb != null)
            {
                _rb.useGravity = true;
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            _runControll?.SyncPositionReference();
        }

        public enum CharacterState
        {
            Grounded,
            Running,
            Jumping,
            Slide,
            Flight,
            Dart,
            Slipped,
            LedgeGrab,
            LedgeClimb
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

        // Камера проходит поворот от A/D плавно, поэтому взгляд в интенте немного
        // отстаёт от курса. Помним отставание на момент, когда взгляд был прочитан.
        private float _steeringLookTotal;
        private float _steeringLookApplied;
        private float _steeringLookAppliedAtRead;
        private int _steeringLagFrame = -10;

        /// <summary>Камера сообщает, какую часть поворота от A/D она ещё не прошла.</summary>
        public void ReportSteeringLookLag(float lag)
        {
            // Взгляд читается в Update, то есть до этого вызова в LateUpdate:
            // ближайший шаг физики увидит камеру в прошлом положении.
            bool wasReporting = Time.frameCount - _steeringLagFrame <= 1;
            float applied = _steeringLookTotal - _pendingSteeringLookYaw - lag;
            _steeringLookAppliedAtRead = wasReporting ? _steeringLookApplied : applied;
            _steeringLookApplied = applied;
            _steeringLagFrame = Time.frameCount;
        }

        private Vector3 AddMissingSteering(Vector3 viewDirection)
        {
            // Камера не сообщает отставание (VR, первое лицо) — взгляд уже точный.
            if (Time.frameCount - _steeringLagFrame > 1)
                return viewDirection;
            return Quaternion.AngleAxis(
                _steeringLookTotal - _steeringLookAppliedAtRead, Vector3.up) * viewDirection;
        }

        /// <summary>Добавляет поворот базы взгляда от A/D, как в рулевой модели бега.</summary>
        public void AddSteeringLookYaw(float yaw)
        {
            _pendingSteeringLookYaw += yaw;
            _steeringLookTotal += yaw;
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
        /// <summary>Тело соскальзывает с крутого склона, пока не разгонится до бега или не коснётся безопасной земли.</summary>
        public bool IsSlopeSliding { get; private set; }
        public bool IsFlying => CurrentState == CharacterState.Flight || _isFlyState;
        /// <summary>Полёт запрошен в воздухе и включится на вершине прыжка.</summary>
        public bool IsFlightPending => _flyControll != null && _flyControll.FlightRequested &&
                                       !IsFlying && !IsGrounded && JumpPhase != JumpPhase.Grounded;
        public bool IsDiving => _flyControll != null && _flyControll.IsDiving;
        public bool IsFlightBraking => IsFlying && _flyControll != null && _flyControll.IsBraking;
        public float FlightBankAngle => _flyControll != null ? _flyControll.FlightBankAngle : 0f;
        public bool IsCrouching => _dartModule != null && _dartModule.IsCrouching;
        public bool IsSliding => _dartModule != null && _dartModule.IsSliding;
        public bool IsDartLaunching => _dartModule != null && _dartModule.IsLaunching;
        public float DartLaunchPitch => _dartModule != null ? _dartModule.LaunchPitch : 0f;
        public bool IsSlipping => _slipControll != null && _slipControll.IsActive;
        public bool IsLedgeHanging => _ledgeGrab != null && _ledgeGrab.IsHanging;
        public bool IsLedgeClimbing => _ledgeGrab != null && _ledgeGrab.IsClimbing;
        public bool IsLedgeActive => _ledgeGrab != null && _ledgeGrab.IsActive;
        public float LedgeMoveInput => _ledgeGrab != null ? _ledgeGrab.MoveInput : 0f;
        public bool IsHeldLedgeCollider(Collider collider) =>
            _ledgeGrab != null && _ledgeGrab.IsHeldCollider(collider);
        // Диагональный walk-ввод физически достигает maxWalkSpeed * sqrt(2).
        // Учитываем его только в пороге выбора анимации, физику не меняя.
        public Core.Character.Animation.AnimationLocomotionMode LocomotionMode =>
            CurrentState == CharacterState.Dart &&
            JumpPhase == JumpPhase.Grounded && // замах прыжка не перебиваем приседом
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

        public GroundModule GroundMod => _groundMod;
        private GroundModule _groundMod;

        private Vector3 _controlDirection;

        private DartModule _dartModule;
        private LedgeGrabModule _ledgeGrab;
        private BoostModule _boostModule;
        private BoostFeedback _boostFeedback;
        private PlayerShooter _shooter;
        private bool _isFlyState;

        public BoostModule Boost => _boostModule;
        public bool IsBoosting => _boostModule != null && _boostModule.IsActive;

        [Header("Ledge Grab — захват края (E)")]
        [SerializeField] private LedgeGrabSettings _ledgeGrabSettings;
        public LedgeGrabSettings LedgeSettings => _ledgeGrabSettings;

        [Header("Surface")]
        [SerializeField] private SurfaceMovementProfile _surfaceMovementProfile;
        private SurfaceMovementModule _surfaceModule;
        internal SurfaceMovementModule SurfaceModule => _surfaceModule;
        internal SurfaceMovementProfile SurfaceProfile => _surfaceMovementProfile;
        public SurfaceSample CurrentSurfaceSample => _surfaceModule != null ? _surfaceModule.Current : SurfaceSample.Default;

        private Vector3 _lockedMoveDirection = Vector3.forward;  
        private bool _isDirectionLocked = false;
        private Vector3 _locomotionWorldDirection;
        private float _walkSpeed => Runtime.characterConfig.maxWalkSpeed;

        private RunControllModule _runControll;
        private JumpControllModule _jumpControll;
        private FlyControllModule _flyControll;
        private SlipControllModule _slipControll;
        internal FlyControllModule FlyControll => _flyControll;
        internal JumpControllModule JumpControl => _jumpControll;
        internal DartModule DartControl => _dartModule;
        
        
        private void Awake()
        {
            //разворачиваем модули
            _runControll = new (this);
            _jumpControll = new(this);
            _flyControll = new(this);
            _slipControll = new(this);
            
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

            _boostModule = new BoostModule(Runtime.characterConfig);
            _groundMod   = new GroundModule();
            _jumpControll.Initialize();
            _flyControll.Initialize();
            _dartModule  = new DartModule(this);
            _ledgeGrab = new LedgeGrabModule(this);
            var surfaceContacts = _rb.gameObject.GetComponent<SurfaceContactTracker>();
            if (surfaceContacts == null)
                surfaceContacts = _rb.gameObject.AddComponent<SurfaceContactTracker>();
            _surfaceModule = new SurfaceMovementModule(this, surfaceContacts);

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
            _flyControll.SetConfig();
            _boostModule?.SetConfig(config);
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
            _surfaceModule?.Tick(dt);
            UpdateSlopeSliding();

            Vector3 boostControl = intent.moveRun.sqrMagnitude > 0.0001f
                ? intent.moveRun
                : intent.moveWalk;
            // Boost — работа ног, а не постоянная тяга крыльев. Как только тело
            // оторвалось от земли, расход прекращается, а эффект камеры плавно
            // возвращается обратно; набранная горизонтальная инерция сохраняется.
            bool boostAllowed = IsGrounded &&
                                boostControl.z > 0.01f &&
                                !intent.walkMode &&
                                !intent.slide &&
                                !IsSliding &&
                                !IsCrouching &&
                                !IsSlopeSliding &&
                                !IsSlipping &&
                                !IsLedgeActive;
            _boostModule.Tick(intent.boostPressed, boostAllowed, dt);

            if (IsSliding)
                KnockDownOverlappedUnits();

            if (_slipControll.Tick(dt))
            {
                _runControll.SyncPositionReference();
                CalculateSpeed();
                return;
            }

            if (_ledgeGrab.Tick(ref intent, dt))
            {
                _runControll.SyncPositionReference();
                CalculateSpeed();
                _locomotionWorldDirection = Vector3.zero;
                WalkModeActive = false;
                IsReversingActive = false;
                return;
            }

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
            if (_wasReversing && !reverseInput &&
                (_surfaceModule == null || _surfaceModule.EffectiveBrakingMultiplier >= 0.99f))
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
                _runControll.SyncPositionReference();
                _flyControll.Run(intent, dt);
                _locomotionWorldDirection = _speed.speedHorVector;
            }
            else
            {
                if (!dartHandledMovement)
                {
                    if (IsSlopeSliding)
                    {
                        // На крутом склоне не возвращаем шар под голову и не тормозим его:
                        // гравитация и контакты ведут тело, а FirstPersonMode двигает VR-риг вслед.
                        _runControll.SyncPositionReference();
                        Runtime.SetRunMode();
                    }
                    else
                    {
                        // 2. Перемещение
                        RunMovement(intent, dt);

                        // 3. Остановка
                        StopMovement(intent, dt);
                    }
                }
                else
                {
                    _runControll.SyncPositionReference();
                }
            }
            
            // 4. Прыжек
            Jump(ref intent, dt);
        }
        
        
        private bool _wasReverseInput;

        private void UpdateSlopeSliding()
        {
            if (_groundMod == null || IsFlying || IsSlipping || IsLedgeActive)
            {
                IsSlopeSliding = false;
                return;
            }

            GroundState ground = _groundMod.State;
            bool steepSurfaceContact = _groundMod.IsContacted &&
                                       ground.slopeAngle > Runtime.characterConfig.slopeSlideAngle &&
                                       ground.slopeAngle < 90f;

            // Выходим только при уверенном беге, с небольшим запасом выше скорости шага.
            float runExitSpeed = Runtime.characterConfig.maxWalkSpeed *
                                 Runtime.characterConfig.slopeSlideExitSpeedMultiplier;
            if (_speed.SpeedHorMagnitude > runExitSpeed)
            {
                IsSlopeSliding = false;
                return;
            }

            if (steepSurfaceContact)
            {
                IsSlopeSliding = true;
                return;
            }

            // После отрыва от склона состояние сохраняется до касания безопасной земли.
            bool safeGroundContact = _groundMod.IsContacted && ground.contactType == ContactType.Ground;
            if (safeGroundContact)
                IsSlopeSliding = false;
        }

        private void StopMovement(MovementIntent intent, float dt)
        {
            // Отпустили S — мгновенная остановка без инерции: реверс не должен
            // «докатываться», как обычное торможение с отпущенным газом.
            bool hasReverseNow = intent.moveRun.z < -0.01f || intent.moveWalk.z < -0.01f;
            float brakingMultiplier = _surfaceModule != null
                ? _surfaceModule.EffectiveBrakingMultiplier
                : 1f;
            if (_wasReverseInput && !hasReverseNow && brakingMultiplier >= 0.99f)
            {
                _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y, 0f);
            }
            _wasReverseInput = hasReverseNow;

            MovementUtil.StopMovement(ref _rb,_speed, Runtime, intent, dt, IsFirstPerson || intent.walkMode, brakingMultiplier);
        }


        public void RunMovement(MovementIntent intent, float dt)
        {
            _runControll.Run(intent,dt);
        }

        internal bool TryEnterSurfaceFlight()
        {
            if (_flyControll == null || Runtime?.characterConfig == null ||
                Runtime.characterConfig.maxFlySpeed <= 0.01f ||
                IsFlying || !IsGrounded || IsSliding || IsSlopeSliding ||
                IsSlipping || IsLedgeActive || IsCrouching || JumpPhase != JumpPhase.Grounded)
            {
                return false;
            }

            Vector3 direction = new Vector3(Orientation.x, 0f, Orientation.z).normalized;
            if (direction.sqrMagnitude < 0.0001f)
                direction = Vector3.forward;

            _jumpControll.Reset();
            _flyControll.Enter(direction);
            return true;
        }

        internal void ExitSurfaceFlight()
        {
            if (IsFlying)
                _flyControll?.Exit();
        }

        internal void NotifySwimRequested() => SwimRequested?.Invoke();

        private void CalculateSpeed()
        {
            _speed.speedVector = _rb.linearVelocity;
            _speed.speedHorVector = new Vector3(_speed.speedVector.x, 0, _speed.speedVector.z);
        }

        public void Jump(ref MovementIntent intent, float dt)
        {
            _jumpControll.Run(ref intent, dt);
        }

        /// <summary>Таймер падения для NPC, у которых отключён обычный ввод контроллера.</summary>
        public void TickUncontrolled(float dt)
        {
            if (_slipControll.Tick(dt))
                CalculateSpeed();
        }

        [Header("Debug")]
        [Tooltip("Логировать физические контакты и успешные сбивания во время подката.")]
        [SerializeField] private bool _debugSlideHits = true;

        private void OnCollisionEnter(Collision collision)
        {
            _jumpControll?.ResolveWallContact(collision);

            if (IsSliding && _debugSlideHits)
            {
                Debug.Log(
                    $"[SlideHit] Физический контакт: {collision.collider.name}",
                    collision.collider);
            }
            TryKnockDownBySlide(collision);

            // Любой физический удар прерывает планирование: стена, земля,
            // препятствие или другой персонаж. Дальше работает обычное падение.
            if (CurrentState == CharacterState.Flight)
                _flyControll.Exit();
        }

        private void OnCollisionStay(Collision collision)
        {
            _jumpControll?.ResolveWallContact(collision);

            // Подкат может начаться уже рядом с юнитом, после первого кадра контакта.
            TryKnockDownBySlide(collision);
        }

        private void TryKnockDownBySlide(Collision collision)
        {
            if (IsSliding)
                TryKnockDownCollider(collision.collider);
        }

        private void TryKnockDownCollider(Collider hit)
        {
            if (hit == null)
                return;

            // Внешние NPC реализуют интерфейс сами: контроллеру не нужно знать
            // их конкретный класс или способ передвижения.
            ISlideKnockdownTarget knockdownTarget = hit.GetComponentInParent<ISlideKnockdownTarget>();
            if (knockdownTarget != null)
            {
                knockdownTarget.TryTriggerSlideKnockDown(this);
                return;
            }

            BallCharacterController target = hit.GetComponentInParent<BallCharacterController>();
            if (target == null)
            {
                AvatarFacade facade = hit.GetComponentInParent<AvatarFacade>();
                if (facade != null && facade.Driver is BallCharacterController npc)
                    target = npc;
            }

            if (target == null || target == this || target.IsSlipping)
                return;

            if (_debugSlideHits)
                Debug.Log($"[SlideHit] Подкат сбивает {target.name}.", target);
            target.TriggerSlip();
        }

        private static readonly Collider[] SlideHitBuffer = new Collider[16];

        private void KnockDownOverlappedUnits()
        {
            // Проверка ближних коллайдеров не зависит от CollisionEnter: она ловит
            // и быстрый подкат, и NPC, рядом с которым подкат уже начался.
            Vector3 center = _sphereCollider != null
                ? _sphereCollider.transform.TransformPoint(_sphereCollider.center)
                : transform.position;
            float radius = _sphereCollider != null ? _sphereCollider.radius : 0.5f;
            float scale = Mathf.Max(
                Mathf.Abs(transform.lossyScale.x),
                Mathf.Abs(transform.lossyScale.y),
                Mathf.Abs(transform.lossyScale.z));
            float contactRadius = radius * scale + 0.75f;

            int count = Physics.OverlapSphereNonAlloc(
                center, contactRadius, SlideHitBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                TryKnockDownCollider(SlideHitBuffer[i]);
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
                steeringYaw * velocitySteerBlend * (_surfaceModule != null ? _surfaceModule.EffectiveSteeringMultiplier : 1f),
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
                viewDirection = AddMissingSteering(viewDirection.normalized);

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
                ) * (_surfaceModule != null ? _surfaceModule.EffectiveSteeringMultiplier : 1f);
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
                    AddSteeringLookYaw(Vector3.SignedAngle(
                        orientationBeforeSteering,
                        Orientation,
                        Vector3.up
                    ));
                }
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

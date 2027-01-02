using System;
using System.Collections.Generic;
using Core.Character.Controllers;
using Cysharp.Threading.Tasks;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using TwinWings.Domains.Meta;
using TwinWings.Contracts;
using TwinWings.Domains.Track;
using TwinWings.Modes.Game.Race;
using TwinWings.Race;
using TwinWings.Systems;
using UnityEngine;

namespace TwinWings.App.Race
{
   // Живая сессия гонки на сцене трассы: обратный отсчёт → старт и бег с призраками → настоящий финиш
   // с наградой колечками и автосохранением записи. Рестарт не перезагружает сцену.
   // Бесшовность камеры обеспечивает наш единый ControllerFacade (Possess/ReturnToObserver).
   public sealed class RaceSessionRunner : MonoBehaviour
   {
      [SerializeField] private TrackDefinition _definition;
      [SerializeField] private RaceTrackRuntimeView _trackView;
      [SerializeField] private TrackInstance _trackInstance;

      [Header("Слоты и призраки")]
      public PlayerStartSlotMode playerSlotMode = PlayerStartSlotMode.RoundRobin;
      public int preferredPlayerSlot = 0;
      [Tooltip("Боты массовки ТОЛЬКО в задних рядах. Фронт всегда только из реальных записей.")]
      public bool spawnBackRowBots = true;
      public int backRowBotCount = 10;
      [Tooltip("Скорость ботов массовки: 1 — прежняя, 0.6 — примерно 60% прежней скорости, 0.45 — ещё спокойнее.")]
      public float backRowBotSpeedFactor = 0.6f;      public float countdownSeconds = 3f;
      [Header("Высадка из светящихся конусов")]
      public bool playSpawnSequence = true;
      public float spawnRevealStagger = 0.2f;
      public float spawnConeLead = 0.4f;
      public float spawnDropDuration = 1.05f;
      public float spawnDropHeight = 26f;      [Header("Выбегание и подбор")]
      [Tooltip("Синтетические боты временно выключены по решению автора — бегут только реальные записи.")]
      public bool useSyntheticGhosts = false;
      [Tooltip("Скорость сферы ниже этого значения (м/с) считается естественной остановкой выбегания.")]
      public float postFinishStopSpeed = 0.35f;
      [Tooltip("Максимум времени выбегания, после которого трек закрывается в любом случае.")]
      public float postFinishMaxSeconds = 12f;
      [Tooltip("Мягкое сопротивление инерционного выбегания (1/с): больше — короче пробег до остановки. 1.5 даёт ~3 с и несколько метров.")]
      public float postFinishCoastDrag = 1.5f;
      [Tooltip("Радиус проверки сбивания фантомов активным подкатом Хары (от центра сферы).")]
      public float playerSlideHitRadius = 3.2f;
      [Header("Влияние толпы и пружина фантомов")]
      [Tooltip("Физическое тело фантома не сбивает и не блокирует шар Хары. Подкаты и OverlapSphere по-прежнему находят фантомов.")]
      public bool ghostBodiesIgnorePlayerPhysics = true;
      [Tooltip("Радиус мягкого расступания фантомов от близкой Хары (м).")]
      public float playerPushRadius = 2.8f;
      [Tooltip("Сила бокового отталкивания фантомов от Хары (импульс в секунду контакта).")]
      public float playerPushStrengthPerSecond = 45f;
      [Tooltip("Сила мягкого ответного давления фантомов на Хару в мягком режиме (дельта скорости за секунду контакта). 0 — фантомы не давят, 5–8 — ощутимое взаимодействие.")]
      public float ghostPushOnPlayerPerSecond = 6f;
      [Tooltip("Предел СУММАРНОГО давления толпы на Хару (дельта скорости в секунду). Защищает от сноса десятью соперниками сразу.")]
      public float maxCrowdPushOnPlayerPerSecond = 6f;
      [Tooltip("Дистанция контакта, с которой фантомы оказывают мягкое давление на Хару.")]
      public float ghostContactRadius = 2.1f;
      [Tooltip("Жёсткость пружины возврата фантома к своей траектории. Больше — сильнее тянется обратно на рельс.")]
      public float ghostSpringStiffness = 10f;
      [Tooltip("Демпфирование пружины. Больше — меньше раскачивания и перелёта мимо цели.")]
      public float ghostSpringDamping = 5.2f;
      [Tooltip("Максимальное отклонение фантома от записанной траектории (поводок, метры).")]
      public float ghostSpringMaxOffset = 10f;
      [Tooltip("Предел скорости пружинного смещения фантома.")]
      public float ghostSpringMaxPushVelocity = 80f;
      [Header("Месево: подкаты фантомов")]
      [Tooltip("Разрешает ботам иногда начинать собственный подкат рядом с Харой. Записанные подкаты работают всегда.")]
      public bool enableGhostSlideAttacks = true;
      [Tooltip("Вероятность начала атаки в секунду для одного бота рядом с Харой.")]
      [Range(0f, 1f)] public float ghostSlideAttackChancePerSecond = 0.035f;
      public float ghostSlideAttackDuration = 0.8f;
      public float ghostSlideAttackCooldown = 7f;
      public float ghostSlideHitRadius = 3f;
      public float ghostPairSlideHitRadius = 2.4f;
      [Header("Награда за финиш (колечки)")]
      public int finishBaseReward = 10;
      public int winBonus = 15;
      public int podiumBonus = 5;

      [Header("Интерфейс и клавиши")]
      public bool showOverlay = true;
      public KeyCode restartKey = KeyCode.R;
      public KeyCode exitKey = KeyCode.H;

      public TrackDefinition Definition
      {
         get => _definition;
         set => _definition = value;
      }

      public RaceTrackRuntimeView TrackView
      {
         get => _trackView;
         set => _trackView = value;
      }

      public bool frameObserverCameraForShow = true;

      public IMetaProgress Wallet { get; set; }
      public RaceScenario Scenario { get; private set; }
      public IRaceTrackInput TrackInput => _input;
      public TrackRunAggregate TrackRun => _trackRun;
      public int PlayerSlotIndex { get; private set; }

      private readonly List<GhostRunnerActor> _ghosts = new();
      private readonly RaceTrackInput _input = new();
      private RingCompetition _ringCompetition;
      private TrackRunAggregate _trackRun;
      private PlayerStartSlotSelector _slotSelector;
      private GhostTrackFileStore _fileStore;
      private LocalPlayerGhostRecorder _recorder;
      private AvatarFacade _playerAvatar;
      private Rigidbody _playerRigidbody;
      private PlayerPostFinishCoast _postFinishCoast;
      private global::Core.Character.Controllers.BallCharacterController _playerBall;
      private InputRouter _playerInputRouter;
      private RigidbodyConstraints _playerOriginalConstraints;
      private Rigidbody _constraintsOwner;
      private ControllerFacade _controllerFacade;
      private Vector3 _slotPosition;
      private Quaternion _slotRotation;
      private bool _running;
      private bool _exiting;
      private bool _slotInitialized;
      private float _coastElapsed;
      private float _stopHoldTimer;
      private bool _lastRunTrackSaved;
      private float _raceClock;
      private Vector3 _finishAssistTarget;
      private readonly Dictionary<int, Vector3> _previousGhostPositions = new Dictionary<int, Vector3>();
      private readonly List<FinishCrossingCandidate> _crossingsThisStep = new List<FinishCrossingCandidate>();
      private Vector3 _previousPlayerPosition;
      private bool _finishTrackingInitialized;
      private bool _playerCrossedFinishLine;
      private float _playerFinishCrossingTime;
      private bool _ownsTrackInstance;

      private struct FinishCrossingCandidate
      {
         public GhostRunnerActor Ghost;
         public bool IsPlayer;
         public float Fraction;
      }
      private GUIStyle _bodyStyle;
      private GUIStyle _headerStyle;
      private GUIStyle _buttonStyle;
      private GUIStyle _bigStyle;
      private GUIStyle _titleStyle;

      private void Awake()
      {
         if (Wallet == null)
            Wallet = new MetaProgressAggregate(new SilentMetaEvents(), null);

         // На сцене-сборочном стенде трасса берётся из её разметки, а не из захардкоженного tutorial-ассета.
         // В игровой сцене Definition должен быть задан явно у сессии или передан запускающим кодом.
         if (_definition == null)
         {
            _definition = ResolveAuthoringDefinition();
            if (_definition != null)
               Debug.Log($"[RaceSession] TrackDefinition взят из TrackAuthoringRoot сцены: {_definition.trackId}.");
         }

         // Тестовый полигон и настоящая гоночная сессия не должны работать одновременно на одной сцене.
         foreach (GhostFlowBench bench in FindObjectsByType<GhostFlowBench>(FindObjectsSortMode.None))
         {
            if (bench == null || !bench.enabled)
               continue;
            bench.autoStart = false;
            bench.enabled = false;
            Debug.Log("[RaceSession] Тестовый GhostFlowBench на сцене отключён — работает полная петля гонки.");
         }
      }

      private void Start()
      {
         if (_definition == null)
         {
            Debug.LogError("[RaceSession] TrackDefinition не найден — сессия не запущена.");
            return;
         }
         StartGridRules.PopulateTrackSlots(_definition);

         Scenario = new RaceScenario(countdownSeconds, finishBaseReward, winBonus, podiumBonus);
         Scenario.RaceStarted += OnRaceStarted;
         Scenario.RaceFinished += OnRaceFinished;

         _slotSelector = new PlayerStartSlotSelector(playerSlotMode);
         _trackRun = new TrackRunAggregate();
         _ringCompetition = new RingCompetition();
         _fileStore = new GhostTrackFileStore();

         BeginRace();
      }

      public void BeginRace()
      {
         if (_definition == null || Scenario == null || _exiting)
            return;
         if (!EnsureTrackInstance())
         {
            _running = false;
            return;
         }

         FlushFinishedRecording();
         CleanupRunObjects();
         _coastElapsed = 0f;
         _stopHoldTimer = 0f;
         _lastRunTrackSaved = false;
         _raceClock = 0f;
         _input.Clear();
         Scenario.ResetToIdle();
         _trackRun.ResetForTrack(_definition);
         _ringCompetition.Reset();

         if (_trackView == null)
            _trackView = GetComponent<RaceTrackRuntimeView>();
         if (_trackView == null)
            _trackView = gameObject.AddComponent<RaceTrackRuntimeView>();

         List<int> frontSlots = StartGridRules.FrontRowSlots(_definition, _definition.slotsPerRow);
         int preferred = _slotInitialized ? PlayerSlotIndex : preferredPlayerSlot;
         PlayerSlotIndex = _slotSelector.SelectNextSlot(frontSlots, preferred);
         _slotInitialized = true;

         TrackSpawnSlot slot = ResolveSlot(PlayerSlotIndex);
         PlayerSlotIndex = slot.slotIndex;
         _slotPosition = slot.position;
         _slotRotation = slot.rotation;

         ReleasePlayerPreStartLock(restoreDrive: true);
         EnsurePlayerAvatar();
         _postFinishCoast?.RestoreDrive();
         if (_playerAvatar != null)
            PlacePlayerAtStart();
         PausePlayerPreStartDrive();

         if (_trackView != null)
         {
            _trackView.Definition = _definition;
            _trackView.TrackInstance = _trackInstance;
            _trackView.Build(_input, _playerRigidbody);
            _trackView.ApplyCheckpointProgress(_trackRun);
         }

         SpawnGhosts();
         _finishAssistTarget = TrackPointToWorld(_definition.finishPosition);
         ResetFinishLineTracking();
         _running = true;

         if (playSpawnSequence)
         {
            StartTeleportShow();
         }
         else
         {
            AttachAndCountdownAsync().Forget();
         }
      }

      private void Update()
      {
         if (!_running || Scenario == null || _exiting)
            return;

         if (Input.GetKeyDown(restartKey))
         {
            BeginRace();
            return;
         }
         if (Input.GetKeyDown(exitKey))
         {
            ExitToObserverOrHub();
            return;
         }

         float dt = Time.deltaTime;
         Scenario.Tick(dt);

         if (Scenario.Phase == RacePhase.Countdown)
         {
            // Тело уже заморожено на стабилизированной физической позиции. Каждый кадр его не телепортируем.
            return;
         }

         if (Scenario.Phase == RacePhase.Running)
         {
            _raceClock += dt;
            foreach (GhostRunnerActor ghost in _ghosts)
            {
               if (ghost != null)
                  ghost.TickActor(dt);
            }
            CheckGhostFinishAssist();
            CheckGhostAttackStarts(dt);
            CheckPlayerSlideAgainstGhosts();
            ApplyPlayerProximityPush(dt);
            CheckGhostSlidePairs();
            CheckGhostSlidesAgainstPlayer();
            _recorder?.Tick(dt);
            DrainTrackSignals();
            return;
         }

         if (Scenario.Phase == RacePhase.Finished)
         {
            // Управление с Хары уже снято: физика сама катит сферу до остановки, а мы пишем этот хвост до реального стопа.
            _raceClock += dt;
            foreach (GhostRunnerActor ghost in _ghosts)
            {
               if (ghost != null)
                  ghost.TickActor(dt);
            }
            CheckGhostFinishAssist();
            ProcessGhostFinishCrossings();

            if (_recorder != null && _recorder.IsRecording)
            {
               _recorder.Tick(dt);
               _coastElapsed += dt;

               Vector3 vel = _playerRigidbody != null ? _playerRigidbody.linearVelocity : Vector3.zero;
               vel.y = 0f;
               if (vel.magnitude <= postFinishStopSpeed)
                  _stopHoldTimer += dt;
               else
                  _stopHoldTimer = 0f;

               // Конец трека = момент естественной остановки тела (удерживаем порог 0.4 с против дрожания). Защитный предел сверху.
               if (_stopHoldTimer >= 0.4f || _coastElapsed >= postFinishMaxSeconds)
                  FlushFinishedRecording();
            }
         }
      }

      private void FixedUpdate()
      {
         if (_running && Scenario != null && Scenario.Phase == RacePhase.Running)
         {
            CheckFinishLineCrossings();
            ApplyGhostPressureOnPlayer(Time.fixedDeltaTime);
         }

         if (_postFinishCoast != null && _postFinishCoast.IsCoasting && Scenario != null && Scenario.Phase == RacePhase.Finished)
            _postFinishCoast.TickFixed(Time.fixedDeltaTime, postFinishCoastDrag);
      }

      private void OnGUI()
      {
         if (showOverlay && Scenario != null)
            DrawOverlay();
      }

      private void DrainTrackSignals()
      {
         while (_input.TryConsumeRingPickup(out RingPickupSignal signal))
         {
            _ringCompetition.RecordPickup(signal.RacerId, signal.RingId);
            if (signal.IsLocalPlayer)
               _trackRun.CollectRing(signal.RingId);
         }

         while (_input.TryConsumeRing(out int ringId))
         {
            _ringCompetition.RecordPickup(0, ringId);
            _trackRun.CollectRing(ringId);
         }

         while (_input.TryConsumeCheckpoint(out int order))
         {
            if (_trackRun.PassCheckpoint(order))
            {
               _trackView?.ApplyCheckpointProgress(_trackRun);
               Debug.Log($"[RaceSession] Чекпоинт {order} засчитан ({_trackRun.PassedCount}/{_trackRun.TotalCount}). " +
                         (_trackRun.AllCheckpointsPassed ? "Все чекпоинты собраны — ФИНИШ ОТКРЫТ." : "Открыт следующий чекпоинт."));
            }
         }

         ProcessGhostFinishCrossings();

         // Сигналы финиша читаем всегда (чтобы ранние не копились), но зачитываем только после всех чекпоинтов.
         bool finishSignal = _input.TryConsumeFinish();
         if (finishSignal && Scenario.Phase == RacePhase.Running && _trackRun.AllCheckpointsPassed)
         {
            int place = 1;
            float playerCrossingTime = _playerFinishCrossingTime > 0f ? _playerFinishCrossingTime : Time.time;
            foreach (GhostRunnerActor ghost in _ghosts)
            {
               // Сравниваем моменты фактического пересечения, а не очерёдность обработки сигналов в Update.
               if (ghost != null && ghost.HasCrossedFinishTrigger && ghost.FinishTriggerRaceTime <= playerCrossingTime + 0.0005f)
                  place++;
            }

            if (_recorder != null)
               _recorder.MarkFinishCrossing();

            if (Scenario.TryFinishPlayer(place, _ghosts.Count + 1, _trackRun.CollectedRings, null))
            {
               _coastElapsed = 0f;
               _stopHoldTimer = 0f;

               // ВАЖНО: не зовём Unpossess — он обнуляет скорость. Ставим на паузу ввод/контроллер, сохраняя инерцию и камеру на Харе.
               if (_postFinishCoast == null)
                  _postFinishCoast = new PlayerPostFinishCoast(_playerRigidbody);
               _postFinishCoast.BeginCoast();

               Debug.Log($"[RaceSession] Финиш по пересечению линии на {place} месте! Управление снято — тело выбегает по инерции до остановки, запись продолжается.");
            }
         }
      }

      // Прямая проверка подката Хары по фантомам в гонке: не зависит от буфера OverlapSphere на 16 слотов,
      // от плотности толпы и от разницы высот коллайдеров. Сработало — вызывается ISlideKnockdownTarget призрака.
      private void CheckPlayerSlideAgainstGhosts()
      {
         if (_playerBall == null || !_playerBall.IsSliding)
            return;

         Vector3 playerCenter = _playerRigidbody != null ? _playerRigidbody.position : _playerBall.transform.position;
         float radiusSqr = Mathf.Max(0.5f, playerSlideHitRadius);
         radiusSqr *= radiusSqr;

         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (ghost == null || ghost.Player == null || ghost.Player.IsPaused)
               continue;

            Vector3 d = ghost.transform.position - playerCenter;
            float horizontalSqr = d.x * d.x + d.z * d.z;
            if (horizontalSqr <= radiusSqr && Mathf.Abs(d.y) <= 2.6f)
               ghost.TryTriggerSlideKnockDown(_playerBall);
         }
      }

      private void CheckGhostAttackStarts(float dt)
      {
         if (!enableGhostSlideAttacks || _playerBall == null || _playerBall.IsSlipping || dt <= 0f)
            return;

         Vector3 playerCenter = _playerRigidbody != null ? _playerRigidbody.position : _playerBall.transform.position;
         float probability = 1f - Mathf.Exp(-Mathf.Max(0f, ghostSlideAttackChancePerSecond) * dt);
         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (ghost == null || ghost.HasCrossedFinishTrigger || !IsInSlideContact(ghost.transform.position, playerCenter, ghostSlideHitRadius))
               continue;
            if (UnityEngine.Random.value > probability)
               continue;

            ghost.TryStartSlideAttack(ghostSlideAttackDuration, ghostSlideAttackCooldown);
         }
      }

      private void CheckGhostSlidePairs()
      {
         for (int i = 0; i < _ghosts.Count; i++)
         {
            GhostRunnerActor a = _ghosts[i];
            if (a == null || a.HasCrossedFinishTrigger || a.Player == null || a.Player.IsPaused)
               continue;

            for (int j = i + 1; j < _ghosts.Count; j++)
            {
               GhostRunnerActor b = _ghosts[j];
               if (b == null || b.HasCrossedFinishTrigger || b.Player == null || b.Player.IsPaused)
                  continue;
               if (!a.IsSliding && !b.IsSliding)
                  continue;
               if (!IsInSlideContact(a.transform.position, b.transform.position, ghostPairSlideHitRadius))
                  continue;

               // Для пары фантомов равные скорости разыгрываются один раз случайно на это столкновение.
               bool aWinsTie = UnityEngine.Random.value < 0.5f;
               SlideMeleeResult result = SlideMeleeRules.Resolve(a.IsSliding, a.PlanarSpeed,
                  b.IsSliding, b.PlanarSpeed, aWinsTie);
               if (result == SlideMeleeResult.AttackerWins)
                  b.TryTriggerSlideKnockDown(a.transform.position, a.IsSliding, a.PlanarSpeed, aWinsTie);
               else if (result == SlideMeleeResult.VictimWins)
                  a.TryTriggerSlideKnockDown(b.transform.position, b.IsSliding, b.PlanarSpeed, !aWinsTie);
            }
         }
      }

      private void CheckGhostSlidesAgainstPlayer()
      {
         if (_playerBall == null || _playerBall.IsSlipping)
            return;

         Vector3 playerCenter = _playerRigidbody != null ? _playerRigidbody.position : _playerBall.transform.position;
         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (_playerBall.IsSlipping)
               break;
            if (ghost == null || !ghost.IsSliding || !ghost.CanContactPlayer || ghost.HasCrossedFinishTrigger)
               continue;
            if (!IsInSlideContact(ghost.transform.position, playerCenter, ghostSlideHitRadius))
               continue;

            Vector3 playerVelocity = _playerRigidbody != null ? _playerRigidbody.linearVelocity : Vector3.zero;
            float playerSpeed = SlideMeleeRules.PlanarSpeed(playerVelocity);
            // Случай source=фантом: false на ничьей означает победу victim=Хары.
            if (SlideMeleeRules.Resolve(true, ghost.PlanarSpeed, _playerBall.IsSliding, playerSpeed, false)
                != SlideMeleeResult.AttackerWins)
               continue;

            _playerBall.TriggerSlip();
            ghost.NotifyPlayerSlideContact(ghostSlideAttackCooldown);
            Debug.Log($"[SlideHit] Подкат фантома {ghost.DisplayName} сбил Хару " +
                      $"(скорости {ghost.PlanarSpeed:F1} против {playerSpeed:F1} м/с).");
         }
      }

      private static bool IsInSlideContact(Vector3 a, Vector3 b, float radius)
      {
         Vector3 d = a - b;
         float r = Mathf.Max(0.5f, radius);
         return d.x * d.x + d.z * d.z <= r * r && Mathf.Abs(d.y) <= 2.6f;
      }

      private void ResetFinishLineTracking()
      {
         _previousGhostPositions.Clear();
         _crossingsThisStep.Clear();
         _previousPlayerPosition = Vector3.zero;
         _finishTrackingInitialized = false;
         _playerCrossedFinishLine = false;
         _playerFinishCrossingTime = 0f;
      }

      // Непрерывная проверка по физическому шагу: отрезок движения пересекает плоскость в конкретной точке.
      // Поэтому скорость не может «протоннелировать» участника сквозь бокс между двумя физическими кадрами.
      private void CheckFinishLineCrossings()
      {
         if (_definition == null || _playerRigidbody == null)
            return;

         Vector3 playerNow = _playerRigidbody.position;
         Vector3 finishPosition = TrackPointToWorld(_definition.finishPosition);
         Quaternion finishRotation = TrackRotationToWorld(_definition.finishRotation);
         _crossingsThisStep.Clear();

         if (!_finishTrackingInitialized)
         {
            _previousPlayerPosition = playerNow;
            foreach (GhostRunnerActor ghost in _ghosts)
            {
               if (ghost != null)
                  _previousGhostPositions[ghost.RacerId] = ghost.transform.position;
            }
            _finishTrackingInitialized = true;
            return;
         }

         if (!_playerCrossedFinishLine && _trackRun.AllCheckpointsPassed &&
             FinishLineCrossingMath.TryGetCrossing(_previousPlayerPosition, playerNow,
                finishPosition, finishRotation, _definition.finishBoxSize, out Vector3 _, out float playerFraction))
         {
            _crossingsThisStep.Add(new FinishCrossingCandidate { IsPlayer = true, Fraction = playerFraction });
         }

         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (ghost == null)
               continue;
            Vector3 ghostNow = ghost.transform.position;
            Vector3 ghostPrevious = _previousGhostPositions.TryGetValue(ghost.RacerId, out Vector3 saved) ? saved : ghostNow;
            if (!ghost.HasCrossedFinishTrigger && FinishLineCrossingMath.TryGetCrossing(ghostPrevious, ghostNow,
                   finishPosition, finishRotation, _definition.finishBoxSize, out Vector3 _, out float ghostFraction))
            {
               _crossingsThisStep.Add(new FinishCrossingCandidate { Ghost = ghost, Fraction = ghostFraction });
            }
            _previousGhostPositions[ghost.RacerId] = ghostNow;
         }
         _previousPlayerPosition = playerNow;

         // Кто пересёк линию раньше внутри одного физического шага — тот и обрабатывается раньше.
         _crossingsThisStep.Sort((a, b) => a.Fraction.CompareTo(b.Fraction));
         foreach (FinishCrossingCandidate candidate in _crossingsThisStep)
         {
            float crossingTime = Time.time - Time.fixedDeltaTime + candidate.Fraction * Time.fixedDeltaTime;
            if (candidate.IsPlayer)
            {
               if (_playerCrossedFinishLine)
                  continue;
               _playerCrossedFinishLine = true;
               _playerFinishCrossingTime = crossingTime;
               _input.PushFinish();
            }
            else if (candidate.Ghost != null)
            {
               candidate.Ghost.NotifyFinishTriggerCrossed(crossingTime);
            }
         }
      }

      private void ProcessGhostFinishCrossings()
      {
         while (_input.TryConsumeFinishCrossing(out int racerId))
         {
            foreach (GhostRunnerActor ghost in _ghosts)
            {
               if (ghost != null && ghost.RacerId == racerId)
               {
                  ghost.NotifyFinishTriggerCrossed(Time.time);
                  break;
               }
            }
         }
      }

      private void CheckGhostFinishAssist()
      {
         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (ghost == null || ghost.HasCrossedFinishTrigger || ghost.FinishAssistActive || ghost.Player.IsPaused)
               continue;

            // Запись дошла до своего расчётного финиша, но физический триггер не сработал (бота вытолкнули) —
            // включаем принудительное плавное дотягивание до точки реального триггера.
            if (ghost.Player.CursorTime >= ghost.Player.FinishCursorTime - 0.06f)
               ghost.EnableFinishAssist(_finishAssistTarget);
         }
      }

      private void FlushFinishedRecording()
      {
         if (_recorder == null)
            return;

         if (_recorder.IsRecording)
         {
            bool officialFinish = Scenario != null &&
               Scenario.Phase == RacePhase.Finished && Scenario.LastResult != null &&
               _recorder.HasMarkedFinish;
            if (!officialFinish)
            {
               _recorder.Discard();
               Debug.Log("[RaceSession] Активная запись отброшена при сбросе/выходе: финиш не пересечён. Файл в базу не сохранён.");
               return;
            }

            string path = _recorder.CompleteAndSave();
            _lastRunTrackSaved = path != null;
         }
         else if (_recorder.LastCompletedRecord != null)
         {
            _lastRunTrackSaved = true;
         }

         if (_lastRunTrackSaved && Scenario != null && Scenario.LastResult != null && _recorder.LastCompletedRecord != null)
            Scenario.LastResult.PlayerRecord = _recorder.LastCompletedRecord;
      }

      private void OnRaceStarted()
      {
         ReleasePlayerPreStartLock(restoreDrive: true);
         if (_playerAvatar != null)
         {
            var go = new GameObject("RacePlayerTrackRecorder");
            go.transform.SetParent(transform, false);
            _recorder = go.AddComponent<LocalPlayerGhostRecorder>();
            _recorder.Begin(_definition, PlayerSlotIndex,
               new GhostRacerProfile { racerKey = "local-player", displayName = "Hara", avatarModelId = "hara" },
               _playerAvatar.transform, _fileStore, _playerBall, _slotPosition, _slotRotation);
         }
         Debug.Log("[RaceSession] СТАРТ! Запись трека игрока запущена с нуля.");
      }

      private void OnRaceFinished(RaceFinishResult result)
      {
         if (result.RewardRings > 0)
            Wallet.Add(result.RewardRings);

         Debug.Log($"[RaceSession] ФИНИШ! Место {result.Place} из {result.TotalRacers}, время {result.RaceTime:F2} с, " +
                   $"колечек на трассе {result.TrackRings}, награда +{result.RewardRings} колечек (баланс {Wallet.Balance}). " +
                   $"Трек пишется с выбеганием — сохранение в базу через несколько секунд после финиша.");
      }

      public void ExitToObserverOrHub()
      {
         if (_exiting)
            return;

         _exiting = true;
         ReleasePlayerPreStartLock(restoreDrive: false);
         FlushFinishedRecording();
         CleanupRunObjects();
         if (_trackView != null)
            _trackView.ClearGenerated();

         _postFinishCoast?.RestoreDrive();
         if (_controllerFacade != null)
            _controllerFacade.ReturnToObserver(true);

         _running = false;
         Scenario?.ResetToIdle();
         if (_ownsTrackInstance && _trackInstance != null)
         {
            Destroy(_trackInstance.gameObject);
            _trackInstance = null;
            _ownsTrackInstance = false;
         }
         Debug.Log("[RaceSession] Возврат к камере обзора выполнен. Сцены не выгружались — гонка работает на префабе.");
      }

      private async UniTaskVoid EstablishingShotAsync()
      {
         if (_definition == null || _definition.spawnSlots == null || _definition.spawnSlots.Count == 0)
            return;

         Vector3 center = Vector3.zero;
         int front = Mathf.Min(_definition.slotsPerRow > 0 ? _definition.slotsPerRow : 9, _definition.spawnSlots.Count);
         for (int i = 0; i < front; i++)
            center += ResolveSlot(_definition.spawnSlots[i].slotIndex).position;
         center /= front;

         Quaternion rot = ResolveSlot(_definition.spawnSlots[0].slotIndex).rotation;
         Vector3 targetPos = center + rot * new Vector3(0f, 24f, -48f);
         Vector3 lookPoint = center + rot * new Vector3(0f, 3f, 2f);
         Vector3 dir = lookPoint - targetPos;
         Quaternion targetRot = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : rot;

         EffectiveDirector.StopAllMotions();
         await EffectiveDirector.MoveToAsync(targetPos, targetRot, 2.2f);
      }

      private async UniTaskVoid AttachAndCountdownAsync()
      {
         EffectiveDirector.StopAllMotions();

         if (_controllerFacade != null && _playerAvatar != null)
            await EffectiveDirector.FollowUnitAsync(_playerAvatar, 1.1f);

         if (_exiting || Scenario == null || Scenario.Phase != RacePhase.Idle)
            return;

         FreezePlayerForCountdown();
         Scenario.BeginCountdown();
         Debug.Log($"[RaceSession] Камера долетела и встроена в Хару. Начинается отсчёт. Соперников {_ghosts.Count}, слот {PlayerSlotIndex}.");
      }

      private void StartTeleportShow()
      {
         if (_controllerFacade == null)
            _controllerFacade = FindAnyObjectByType<ControllerFacade>();

         // Плавный кинематографичный подлёт камеры к решётке через единый директор (камера отцепляется от рига на время шота).
         if (frameObserverCameraForShow)
            EstablishingShotAsync().Forget();

         var targets = new List<(Transform root, Vector3 pos, Quaternion rot)>();
         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (ghost != null)
               targets.Add((ghost.transform, ghost.transform.position, ghost.transform.rotation));
         }
         if (_playerAvatar != null)
            targets.Add((_playerAvatar.transform, _slotPosition, _slotRotation));

         _startSequence = RaceStartSequenceView.Create(transform, spawnDropDuration, spawnDropHeight, OnTeleportAllLanded);
         _startSequence.Begin(targets, spawnRevealStagger, spawnConeLead);
         Debug.Log($"[RaceSession] Запуск шоу высадки: участников {targets.Count}, конусы появляются в случайном порядке.");
      }

      private void OnTeleportAllLanded()
      {
         if (_exiting || Scenario == null || Scenario.Phase != RacePhase.Idle)
            return;

         // Камеру передаёт только директор. Отсчёт начнётся ПОСЛЕ того, как камера реально долетит до Хары.
         AttachAndCountdownAsync().Forget();
      }

      private void SpawnGhosts()
      {
         StartGridRules.PopulateTrackSlots(_definition);
         List<GhostTrackRecord> localRecords = _fileStore != null ? _fileStore.LoadAll(_definition.trackId) : new List<GhostTrackRecord>();
         float baseDuration = Mathf.Max(6f, EstimateRouteLength(_definition) / 28f);
         int frontRowWidth = _definition.slotsPerRow > 0 ? _definition.slotsPerRow : StartGridRules.DefaultSlotsPerRow;

         List<GhostSlotAssignment> roster = CrowdRosterBuilder.Build(_definition, localRecords, PlayerSlotIndex,
            frontRowWidth, spawnBackRowBots ? backRowBotCount : 0, baseDuration, Environment.TickCount,
            backRowBotSpeedFactor);

         int realCount = 0;
         int botCount = 0;
         foreach (GhostSlotAssignment item in roster)
         {
            TrackSpawnSlot slot = ResolveSlot(item.SlotIndex);
            GhostRunnerActor actor = GhostRunnerActor.Create(item.Record, item.RacerId, slot.position, slot.rotation,
               transform, ghostSpringStiffness, ghostSpringDamping, ghostSpringMaxOffset, ghostSpringMaxPushVelocity);
            _ghosts.Add(actor);
            if (item.Record != null && item.Record.profile != null && item.Record.profile.racerKey == "local-player")
               realCount++;
            else
               botCount++;
         }

         Debug.Log($"[RaceSession] Решётка: {trackGridInfo()}. На трассе соперников {_ghosts.Count} — реальных фантомов во фронте: {realCount}, " +
                   $"ботов массовки в задних рядах: {botCount}. Игрок стартует в слоте {PlayerSlotIndex} (первый ряд).");

         ApplyPlayerGhostCollisionPolicy();
      }

      private void ApplyPlayerGhostCollisionPolicy()
      {
         if (!ghostBodiesIgnorePlayerPhysics || _playerRigidbody == null)
            return;

         Collider[] playerColliders = _playerRigidbody.GetComponentsInChildren<Collider>(true);
         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (ghost == null)
               continue;
            Collider[] ghostColliders = ghost.GetComponentsInChildren<Collider>(true);
            foreach (Collider ghostCollider in ghostColliders)
            {
               if (ghostCollider == null || ghostCollider.isTrigger)
                  continue;
               foreach (Collider playerCollider in playerColliders)
               {
                  if (playerCollider != null && !playerCollider.isTrigger)
                     Physics.IgnoreCollision(ghostCollider, playerCollider, true);
               }
            }
         }
      }

      private void ApplyGhostPressureOnPlayer(float dt)
      {
         // В жёстком режиме (ghostBodiesIgnorePlayerPhysics=false) давление уже передаёт PhysX — дважды не добавляем.
         if (!ghostBodiesIgnorePlayerPhysics || _playerRigidbody == null || dt <= 0f || ghostPushOnPlayerPerSecond <= 0f)
            return;

         Vector3 playerCenter = _playerRigidbody.position;
         float radius = Mathf.Max(0.5f, ghostContactRadius);
         Vector3 accumulatedPush = Vector3.zero;
         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (ghost == null || ghost.Player == null || ghost.Player.IsPaused || ghost.HasCrossedFinishTrigger)
               continue;

            Vector3 direction = playerCenter - ghost.transform.position;
            direction.y = 0f;
            float distance = direction.magnitude;
            if (distance >= radius)
               continue;

            if (distance < 0.05f)
               direction = (ghost.RacerId % 2 == 0 ? Vector3.right : Vector3.left);
            direction.Normalize();
            float overlap = 1f - Mathf.Clamp01(distance / radius);
            accumulatedPush += direction * (overlap * ghostPushOnPlayerPerSecond * dt);
         }

         float maxDelta = Mathf.Max(0f, maxCrowdPushOnPlayerPerSecond) * dt;
         if (maxDelta > 0f && accumulatedPush.sqrMagnitude > maxDelta * maxDelta)
            accumulatedPush = accumulatedPush.normalized * maxDelta;

         Vector3 velocity = _playerRigidbody.linearVelocity;
         _playerRigidbody.linearVelocity = new Vector3(
            velocity.x + accumulatedPush.x, velocity.y, velocity.z + accumulatedPush.z);
      }

      private void ApplyPlayerProximityPush(float dt)
      {
         if (_playerRigidbody == null || dt <= 0f || playerPushStrengthPerSecond <= 0f)
            return;

         Vector3 playerCenter = _playerRigidbody.position;
         float radius = Mathf.Max(0.5f, playerPushRadius);
         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (ghost == null || ghost.Player == null || ghost.Player.IsPaused || ghost.HasCrossedFinishTrigger)
               continue;

            Vector3 away = ghost.transform.position - playerCenter;
            away.y = 0f;
            float distance = away.magnitude;
            if (distance >= radius)
               continue;

            if (distance < 0.05f)
               away = -ghost.transform.forward;
            away.y = 0f;
            away.Normalize();

            float strength = 1f - Mathf.Clamp01(distance / radius);
            ghost.Push(away * (playerPushStrengthPerSecond * strength * dt));
         }
      }

      private string trackGridInfo()
      {
         int slots = _definition != null && _definition.spawnSlots != null ? _definition.spawnSlots.Count : 0;
         return $"{slots} позиций от центра (ряд до {_definition.slotsPerRow} слотов)";
      }

      private void EnsurePlayerAvatar()
      {
         GameObject existing = GameObject.Find("Unit_Hara_PlayerSlot");
         _playerAvatar = existing != null ? existing.GetComponentInChildren<AvatarFacade>() : null;

         if (_playerAvatar == null)
         {
            GameObject prefab = Resources.Load<GameObject>("Prefabs/Units/Unit_Hara");
            if (prefab != null)
            {
               GameObject instance = Instantiate(prefab, _slotPosition, _slotRotation);
               instance.name = "Unit_Hara_PlayerSlot";
               _playerAvatar = instance.GetComponentInChildren<AvatarFacade>();
            }
         }

         if (_playerAvatar == null)
         {
            Debug.LogError("[RaceSession] Не удалось найти или создать AvatarFacade Хары.");
            return;
         }

         _playerRigidbody = ResolveRigidbody(_playerAvatar);
         if (_playerRigidbody != null)
            _playerBall = _playerRigidbody.GetComponent<global::Core.Character.Controllers.BallCharacterController>();
         if (_playerBall == null && _playerAvatar != null)
            _playerBall = _playerAvatar.GetComponentInChildren<global::Core.Character.Controllers.BallCharacterController>();
         if (_playerRigidbody != null)
         {
            RingCollectorBody.Setup(_playerRigidbody.gameObject, 0, true);
            _playerInputRouter = _playerRigidbody.GetComponent<InputRouter>();
            if (_playerInputRouter == null)
               _playerInputRouter = _playerRigidbody.GetComponentInParent<InputRouter>();
            if (_constraintsOwner != _playerRigidbody)
            {
               _constraintsOwner = _playerRigidbody;
               _playerOriginalConstraints = _playerRigidbody.constraints;
            }
         }

         if (_playerAvatar != null)
         {
            // Перелёт камеры не должен заканчиваться проваливанием в FirstPerson со скрытым телом.
            _playerAvatar.CurrentViewMode = global::Core.Camera.CameraViewMode.ThirdPerson;
            _playerAvatar.SetThirdPersonView();
         }

         if (_controllerFacade == null)
            _controllerFacade = FindAnyObjectByType<ControllerFacade>();
         if (_controllerFacade != null)
         {
            foreach (UnitManager um in FindObjectsByType<UnitManager>(FindObjectsSortMode.None))
               um.autoCycle = false;
         }
         else
         {
            Debug.LogWarning("[RaceSession] ControllerFacade на сцене не найден — Хара создана, но ввод не привязан.");
         }
      }

      private void PausePlayerPreStartDrive()
      {
         if (_playerInputRouter != null)
            _playerInputRouter.enabled = false;
         if (_playerBall != null)
            _playerBall.enabled = false;
      }

      private void FreezePlayerForCountdown()
      {
         PausePlayerPreStartDrive();
         if (_playerRigidbody == null)
            return;
         _playerRigidbody.linearVelocity = Vector3.zero;
         _playerRigidbody.angularVelocity = Vector3.zero;
         // Удерживаем именно текущую позицию физического тела, а не визуальный корень в слоте.
         _playerRigidbody.constraints = RigidbodyConstraints.FreezeAll;
      }

      private void ReleasePlayerPreStartLock(bool restoreDrive)
      {
         if (_playerRigidbody != null)
         {
            if (_constraintsOwner == _playerRigidbody)
               _playerRigidbody.constraints = _playerOriginalConstraints;
            _playerRigidbody.linearVelocity = Vector3.zero;
            _playerRigidbody.angularVelocity = Vector3.zero;
         }

         if (restoreDrive)
         {
            if (_playerInputRouter != null)
               _playerInputRouter.enabled = true;
            if (_playerBall != null)
               _playerBall.enabled = true;
         }
      }

      private void PlacePlayerAtStart()
      {
         if (_playerAvatar == null)
            return;

         _playerAvatar.transform.SetPositionAndRotation(_slotPosition, _slotRotation);
         if (_playerRigidbody != null)
         {
            _playerRigidbody.position = _slotPosition;
            _playerRigidbody.rotation = _slotRotation;
            _playerRigidbody.linearVelocity = Vector3.zero;
            _playerRigidbody.angularVelocity = Vector3.zero;
         }
         Physics.SyncTransforms();
      }

      private TrackSpawnSlot ResolveSlot(int slotIndex)
      {
         foreach (TrackSpawnSlot slot in _definition.spawnSlots)
         {
            if (slot.slotIndex == slotIndex)
               return SlotToWorld(slot);
         }
         return _definition.spawnSlots.Count > 0 ? SlotToWorld(_definition.spawnSlots[0]) : default;
      }

      private TrackSpawnSlot SlotToWorld(TrackSpawnSlot slot)
      {
         slot.position = TrackPointToWorld(slot.position);
         slot.rotation = TrackRotationToWorld(slot.rotation);
         return slot;
      }

      private Vector3 TrackPointToWorld(Vector3 position)
      {
         if (_trackInstance != null)
            return _trackInstance.ToWorld(position);
         return TrackCoordinateMath.ToWorld(_definition, position, Vector3.zero, Quaternion.identity);
      }

      private Quaternion TrackRotationToWorld(Quaternion rotation)
      {
         if (_trackInstance != null)
            return _trackInstance.ToWorldRotation(rotation);
         return TrackCoordinateMath.ToWorldRotation(_definition, rotation, Quaternion.identity);
      }

      private TrackDefinition ResolveAuthoringDefinition()
      {
         TrackAuthoringRoot found = null;
         foreach (TrackAuthoringRoot root in FindObjectsByType<TrackAuthoringRoot>(FindObjectsSortMode.None))
         {
            if (root == null || root.Definition == null)
               continue;
            if (found != null)
            {
               Debug.LogError("[RaceSession] На сцене несколько размеченных TrackAuthoringRoot. " +
                              "Укажи нужный TrackDefinition у RaceSessionRunner явно.");
               return null;
            }
            found = root;
         }
         return found != null ? found.Definition : null;
      }

      private bool EnsureTrackInstance()
      {
         if (_definition.coordinateSpace == TrackCoordinateSpace.World)
         {
            _trackInstance = null;
            return true;
         }

         if (_trackInstance != null && _trackInstance.Definition != null &&
             _trackInstance.Definition.trackId == _definition.trackId)
            return true;

         _trackInstance = TrackInstance.ResolveOrCreate(_definition, out bool created);
         _ownsTrackInstance |= created;
         return _trackInstance != null;
      }

      private float EvaluateWorldProgress(Vector3 worldPosition)
      {
         if (_trackInstance != null)
            return TrackRouteProgress.EvaluateWorld(_definition, worldPosition,
               _trackInstance.StartWorldPosition, _trackInstance.StartWorldRotation);
         return TrackRouteProgress.Evaluate(_definition, worldPosition);
      }

      private static Rigidbody ResolveRigidbody(AvatarFacade avatar)
      {
         Component driver = avatar.Driver != null ? avatar.Driver as Component : null;
         return driver != null ? driver.GetComponentInChildren<Rigidbody>() : avatar.GetComponentInChildren<Rigidbody>();
      }

      private static float EstimateRouteLength(TrackDefinition track)
      {
         float length = 0f;
         Vector3 prev = track.spawnSlots.Count > 0 ? track.spawnSlots[0].position : Vector3.zero;
         foreach (TrackCheckpoint cp in track.checkpoints)
         {
            length += Vector3.Distance(prev, cp.position);
            prev = cp.position;
         }
         if (track.finishPosition.sqrMagnitude > 0.01f)
            length += Vector3.Distance(prev, track.finishPosition);
         return length;
      }

      private void CleanupRunObjects()
      {
         if (_startSequence != null)
         {
            Destroy(_startSequence.gameObject);
            _startSequence = null;
         }

         if (_recorder != null)
         {
            _recorder.Discard();
            Destroy(_recorder.gameObject);
            _recorder = null;
         }

         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (ghost != null)
               Destroy(ghost.gameObject);
         }
         _ghosts.Clear();
      }

      private void DrawOverlay()
      {
         EnsureStyles();
         float w = 800f;
         float x = Screen.width * 0.5f - w * 0.5f;

         if (Scenario.Phase == RacePhase.Countdown)
         {
            Rect panel = new Rect(x, 20f, w, 195f);
            GUI.Box(panel, GUIContent.none);
            int number = Mathf.Max(1, Mathf.CeilToInt(Scenario.CountdownRemaining));
            GUI.Label(new Rect(panel.x, panel.y + 8f, w, 125f), number.ToString(), _bigStyle);
            GUI.Label(new Rect(panel.x, panel.y + 136f, w, 44f), $"Приготовься — стартовый слот {PlayerSlotIndex}", _titleStyle);
         }
         else if (Scenario.Phase == RacePhase.Running)
         {
            // Верх по центру занят компасом: игровую таблицу выносим вправо и ниже ленты.
            float rightX = Mathf.Max(16f, Screen.width - w - 24f);
            Rect panel = new Rect(rightX, 96f, w, 170f);
            GUI.Box(panel, GUIContent.none);
            float p = EvaluateWorldProgress(_playerAvatar != null ? _playerAvatar.transform.position : Vector3.zero);
            var opp = new List<float>();
            foreach (GhostRunnerActor g in _ghosts)
            {
               if (g == null) continue;
               // Кто уже прошёл реальный триггер — считается впереди независимо от текущего сдвига позиции.
               float gp = g.HasCrossedFinishTrigger ? 2f : EvaluateWorldProgress(g.transform.position);
               opp.Add(gp);
            }
            int place = RaceRules.ComputePlace(p, opp);

            GUI.Label(new Rect(panel.x + 20f, panel.y + 10f, w - 40f, 44f), $"ГОНКА  {Scenario.RaceTime:F1} с   —   Место {place} из {_ghosts.Count + 1}", _headerStyle);
            string slideTag = _playerBall != null && _playerBall.IsSliding ? "   [ПОДКАТ АКТИВЕН]" : "";
            GUI.Label(new Rect(panel.x + 20f, panel.y + 62f, w - 40f, 34f), $"Колечки: {_trackRun.CollectedRings}    Чекпоинты: {_trackRun.PassedCount}/{_trackRun.TotalCount}    Баланс: {Wallet.Balance}{slideTag}", _bodyStyle);
            string nextCheckpoint = _trackRun.TryGetNextCheckpointOrder(out int nextOrder)
               ? nextOrder.ToString()
               : "-";
            string objective = _trackRun.AllCheckpointsPassed
               ? "ФИНИШ ОТКРЫТ — пересеките финишную линию!"
               : (_definition.raceType == TrackRaceType.OrderedCheckpoints
                  ? $"Строго по порядку: открыт POINT {nextCheckpoint} ({_trackRun.PassedCount}/{_trackRun.TotalCount})"
                  : $"Все чекпоинты открыты — соберите в любом порядке ({_trackRun.PassedCount}/{_trackRun.TotalCount})");
            GUI.Label(new Rect(panel.x + 20f, panel.y + 98f, w - 40f, 30f), objective, _bodyStyle);
            GUI.Label(new Rect(panel.x + 20f, panel.y + 130f, w - 40f, 30f), $"{restartKey} — заново     {exitKey} — выход в обзор", _bodyStyle);
         }
         else if (Scenario.Phase == RacePhase.Finished && Scenario.LastResult != null)
         {
            RaceFinishResult r = Scenario.LastResult;
            Rect panel = new Rect(x, 22f, w, 420f);
            GUI.Box(panel, GUIContent.none);

            GUI.Label(new Rect(panel.x + 24f, panel.y + 16f, w - 48f, 60f), $"ФИНИШ — {r.Place} МЕСТО из {r.TotalRacers}!", _resultStyle());
            GUI.Label(new Rect(panel.x + 32f, panel.y + 88f, w - 64f, 42f), $"Время прохождения: {r.RaceTime:F2} с", _bodyStyle);
            GUI.Label(new Rect(panel.x + 32f, panel.y + 134f, w - 64f, 42f), $"Колечки на трассе: {r.TrackRings}     Награда: +{r.RewardRings}     Баланс: {Wallet.Balance}", _bodyStyle);

            string recLabel = _lastRunTrackSaved
               ? "Твой трек (с выбеганием до остановки) СОХРАНЁН и попадёт в призраки!"
               : $"Физический выбег после снятия управления... запись идёт ({_coastElapsed:F1} с)";
            GUI.Label(new Rect(panel.x + 32f, panel.y + 184f, w - 64f, 56f), recLabel, _bodyStyle);

            if (GUI.Button(new Rect(panel.x + 32f, panel.y + 262f, 350f, 92f), $"Ещё раз ({restartKey})", _buttonStyle))
               BeginRace();
            if (GUI.Button(new Rect(panel.x + 412f, panel.y + 262f, 356f, 92f), $"В обзор ({exitKey})", _buttonStyle))
               ExitToObserverOrHub();
         }
      }

      private GUIStyle _resultStyle()
      {
         if (_resultTextStyle == null)
            _resultTextStyle = new GUIStyle(GUI.skin.label) { fontSize = 42, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
         return _resultTextStyle;
      }

      private GUIStyle _resultTextStyle;
      private RaceStartSequenceView _startSequence;
      private ICameraDirector _ownedDirector;
      public ICameraDirector CameraDirector { get; set; }

      private ICameraDirector EffectiveDirector => CameraDirector ?? (_ownedDirector ??= new TwinWings.Bridges.CameraDirector());

      private void EnsureStyles()
      {
         if (_bigStyle == null)
            _bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 100, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
         if (_titleStyle == null)
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
         if (_headerStyle == null)
            _headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold };
         if (_bodyStyle == null)
            _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 27, wordWrap = true };
         if (_buttonStyle == null)
            _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 30, fontStyle = FontStyle.Bold };
      }

      private void OnDestroy()
      {
         ReleasePlayerPreStartLock(restoreDrive: false);
         if (Scenario != null)
         {
            Scenario.RaceStarted -= OnRaceStarted;
            Scenario.RaceFinished -= OnRaceFinished;
         }
      }

      private sealed class SilentMetaEvents : IMetaEvents
      {
         private static readonly IReadOnlyList<MetaChangedFact> Empty = Array.Empty<MetaChangedFact>();
         public IReadOnlyList<MetaChangedFact> Facts => Empty;
         public void Changed(int balance, int delta) { }
      }
   }
}

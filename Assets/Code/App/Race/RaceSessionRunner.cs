using System;
using System.Collections.Generic;
using Core.Character.Controllers;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using TwinWings.Domains.Meta;
using TwinWings.Domains.Track;
using TwinWings.Modes.Game.Race;
using TwinWings.Race;
using TwinWings.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TwinWings.App.Race
{
   // Живая сессия гонки на сцене трассы: обратный отсчёт → старт и бег с призраками → настоящий финиш
   // с наградой колечками и автосохранением записи. Рестарт не перезагружает сцену.
   // Бесшовность камеры обеспечивает наш единый ControllerFacade (Possess/ReturnToObserver).
   public sealed class RaceSessionRunner : MonoBehaviour
   {
      [SerializeField] private TrackDefinition _definition;
      [SerializeField] private RaceTrackRuntimeView _trackView;

      [Header("Слоты и призраки")]
      public PlayerStartSlotMode playerSlotMode = PlayerStartSlotMode.RoundRobin;
      public int preferredPlayerSlot = 0;
      public int desiredGhosts = 5;
      public float countdownSeconds = 3f;
      [Tooltip("Сколько секунд после пересечения финиша дописывать выбегание игрока для трека призрака.")]
      public float postFinishRecordSeconds = 6f;

      [Header("Награда за финиш (колечки)")]
      public int finishBaseReward = 10;
      public int winBonus = 15;
      public int podiumBonus = 5;

      [Header("Интерфейс и клавиши")]
      public bool showOverlay = true;
      public KeyCode restartKey = KeyCode.R;
      public KeyCode exitKey = KeyCode.H;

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
      private ControllerFacade _controllerFacade;
      private Vector3 _slotPosition;
      private Quaternion _slotRotation;
      private bool _running;
      private bool _exiting;
      private bool _slotInitialized;
      private float _coastRemaining;
      private bool _lastRunTrackSaved;
      private GUIStyle _bigStyle;
      private GUIStyle _titleStyle;

      private void Awake()
      {
         if (Wallet == null)
            Wallet = new MetaProgressAggregate(new SilentMetaEvents(), null);

         if (_definition == null)
            _definition = Resources.Load<TrackDefinition>("TrackDefinitions/paradise-tutorial-01");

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

         FlushFinishedRecording();
         CleanupRunObjects();
         _coastRemaining = 0f;
         _lastRunTrackSaved = false;
         _input.Clear();
         Scenario.ResetToIdle();
         _trackRun.ResetForTrack(_definition);
         _ringCompetition.Reset();

         if (_trackView == null)
            _trackView = GetComponent<RaceTrackRuntimeView>();
         if (_trackView == null)
            _trackView = gameObject.AddComponent<RaceTrackRuntimeView>();

         int preferred = _slotInitialized ? PlayerSlotIndex : preferredPlayerSlot;
         PlayerSlotIndex = _slotSelector.SelectNextSlot(_definition, preferred);
         _slotInitialized = true;

         TrackSpawnSlot slot = ResolveSlot(PlayerSlotIndex);
         PlayerSlotIndex = slot.slotIndex;
         _slotPosition = slot.position;
         _slotRotation = slot.rotation;

         EnsurePlayerAvatar();
         if (_playerAvatar != null)
         {
            PlacePlayerAtStart();
            if (_controllerFacade != null)
               _controllerFacade.Possess(_playerAvatar);
         }

         if (_trackView != null)
         {
            _trackView.Definition = _definition;
            _trackView.Build(_input, _playerRigidbody);
         }

         SpawnGhosts();
         _running = true;

         Scenario.BeginCountdown();
         Debug.Log($"[RaceSession] Гонка подготовлена: трасса {_definition.trackId} (v{_definition.trackVersion}), слот игрока {PlayerSlotIndex}, призраков {_ghosts.Count}. Отсчёт начался.");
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
            // До сигнала старта держим Хару на линии (камера уже встроена в неё).
            PlacePlayerAtStart();
            return;
         }

         if (Scenario.Phase == RacePhase.Finished)
         {
            // После финиша призраки и наша Хара продолжают выбегать и тормозить — хвост пишется в запись.
            foreach (GhostRunnerActor ghost in _ghosts)
            {
               if (ghost != null)
                  ghost.TickActor(dt);
            }

            if (_recorder != null && _recorder.IsRecording)
            {
               _recorder.Tick(dt);
               _coastRemaining -= dt;
               if (_coastRemaining <= 0f)
                  FlushFinishedRecording();
            }
            return;
         }

         if (Scenario.Phase != RacePhase.Running)
            return;

         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (ghost != null)
               ghost.TickActor(dt);
         }

         _recorder?.Tick(dt);
         DrainTrackSignals();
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
            _trackRun.PassCheckpoint(order);

         // Сигнал финиша фиксирует официальное время и место, но НЕ режет запись: дописываем выбегание за аркой.
         if (_input.TryConsumeFinish() && Scenario.Phase == RacePhase.Running)
         {
            float crossTime = _recorder != null ? _recorder.RaceTime : Scenario.RaceTime;
            int place = 1;
            foreach (GhostRunnerActor ghost in _ghosts)
            {
               // Место по официальным временам пересечения финиша — без сдвига пружины и точек остановки на линии.
               if (ghost != null && ghost.Player.HasCrossedFinish && ghost.Player.FinishedRaceTime < crossTime - 0.001f)
                  place++;
            }

            if (_recorder != null)
               _recorder.MarkFinishCrossing();

            if (Scenario.TryFinishPlayer(place, _ghosts.Count + 1, _trackRun.CollectedRings, null))
            {
               _coastRemaining = Mathf.Max(0.5f, postFinishRecordSeconds);
               Debug.Log($"[RaceSession] Финиш на {place} месте! Дописываем выбегание за аркой {_coastRemaining:F1} с — трек сохранится автоматически.");
            }
         }
      }

      private void FlushFinishedRecording()
      {
         if (_recorder == null)
            return;

         if (_recorder.IsRecording)
         {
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
         if (_playerAvatar != null)
         {
            var go = new GameObject("RacePlayerTrackRecorder");
            go.transform.SetParent(transform, false);
            _recorder = go.AddComponent<LocalPlayerGhostRecorder>();
            _recorder.Begin(_definition, PlayerSlotIndex,
               new GhostRacerProfile { racerKey = "local-player", displayName = "Hara", avatarModelId = "hara" },
               _playerAvatar.transform, _fileStore);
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
         FlushFinishedRecording();
         CleanupRunObjects();
         if (_trackView != null)
            _trackView.ClearGenerated();

         if (_controllerFacade != null)
            _controllerFacade.ReturnToObserver(true);

         Scene current = gameObject.scene;
         bool isAdditiveOverHub = SceneManager.sceneCount > 1 && current.name != "Main" && current.name != "Initialize";
         if (isAdditiveOverHub)
         {
            SceneManager.UnloadSceneAsync(current);
            _running = false;
         }
         else
         {
            _running = false;
            Scenario?.ResetToIdle();
            Debug.Log("[RaceSession] Возврат к камере обзора выполнен (отдельная сцена остаётся открытой).");
         }
      }

      private void SpawnGhosts()
      {
         // Приоритет — РЕАЛЬНЫЕ локальные записи соответствующего слота и версии; синтетика лишь добивает пустые слоты.
         List<GhostTrackRecord> localRecords = _fileStore != null ? _fileStore.LoadAll(_definition.trackId) : new List<GhostTrackRecord>();
         var available = new List<GhostTrackRecord>();
         var slotsWithReal = new HashSet<int>();

         foreach (TrackSpawnSlot slot in _definition.spawnSlots)
         {
            bool hasReal = false;
            foreach (GhostTrackRecord record in localRecords)
            {
               if (record != null && record.recordedSpawnSlotIndex == slot.slotIndex
                   && record.trackId == _definition.trackId
                   && record.trackVersion == _definition.trackVersion
                   && record.landscapeVersion == _definition.landscapeVersion
                   && record.finishTime > 0f && record.duration > 0.5f && record.frames != null && record.frames.Count >= 2)
               {
                  available.Add(record);
                  hasReal = true;
               }
            }
            if (hasReal)
               slotsWithReal.Add(slot.slotIndex);
         }

         float baseDuration = Mathf.Max(6f, EstimateRouteLength(_definition) / 28f);
         for (int i = 0; i < _definition.spawnSlots.Count; i++)
         {
            int slot = _definition.spawnSlots[i].slotIndex;
            if (slotsWithReal.Contains(slot) || slot == PlayerSlotIndex)
               continue;
            float tempo = 0.9f + (i % 4) * 0.08f;
            available.Add(SyntheticGhostTrackFactory.Create(_definition, slot, baseDuration * tempo, "Bot " + (i + 1), 1000));
         }

         int seed = Environment.TickCount;
         List<GhostSlotAssignment> roster = GhostRosterBuilder.Build(_definition, available, PlayerSlotIndex,
            desiredGhosts, null, baseDuration, seed);

         int realCount = 0;
         foreach (GhostSlotAssignment item in roster)
         {
            TrackSpawnSlot slot = ResolveSlot(item.SlotIndex);
            GhostRunnerActor actor = GhostRunnerActor.Create(item.Record, item.RacerId, slot.position, slot.rotation,
               transform, 10f, 5.2f, 10f, 80f);
            _ghosts.Add(actor);
            if (item.Record != null && item.Record.profile != null && item.Record.profile.racerKey == "local-player")
               realCount++;
         }

         Debug.Log($"[RaceSession] Призраки расставлены по слотам: всего {_ghosts.Count}, из реальных твоих записей — {realCount}.");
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
            RingCollectorBody.Setup(_playerRigidbody.gameObject, 0, true);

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
               return slot;
         }
         return _definition.spawnSlots.Count > 0 ? _definition.spawnSlots[0] : default;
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
         float w = 440f;
         Rect panel = new Rect(Screen.width * 0.5f - w * 0.5f, 14f, w, Scenario.Phase == RacePhase.Finished ? 215f : 92f);
         GUI.Box(panel, GUIContent.none);

         if (Scenario.Phase == RacePhase.Countdown)
         {
            int number = Mathf.Max(1, Mathf.CeilToInt(Scenario.CountdownRemaining));
            GUI.Label(new Rect(panel.x, panel.y + 4f, w, 60f), number.ToString(), _bigStyle);
            GUI.Label(new Rect(panel.x, panel.y + 62f, w, 24f), $"Приготовься — слот {PlayerSlotIndex}", _titleStyle);
         }
         else if (Scenario.Phase == RacePhase.Running)
         {
            float p = TrackRouteProgress.Evaluate(_definition, _playerAvatar != null ? _playerAvatar.transform.position : Vector3.zero);
            var opp = new List<float>();
            foreach (GhostRunnerActor g in _ghosts)
               if (g != null) opp.Add(TrackRouteProgress.Evaluate(_definition, g.transform.position));
            int place = RaceRules.ComputePlace(p, opp);

            GUI.Label(new Rect(panel.x + 14f, panel.y + 8f, w - 28f, 28f), $"ГОНКА  {Scenario.RaceTime:F2} с   |   Место {place}/{_ghosts.Count + 1}", _titleStyle);
            GUI.Label(new Rect(panel.x + 14f, panel.y + 42f, w - 28f, 26f), $"Колечки: {_trackRun.CollectedRings}   Чекпоинты: {_trackRun.PassedCount}/{_trackRun.TotalCount}   Баланс: {Wallet.Balance}", GUI.skin.label);
            GUI.Label(new Rect(panel.x + 14f, panel.y + 64f, w - 28f, 22f), $"{restartKey} — заново   {exitKey} — обзор/хаб", GUI.skin.label);
         }
         else if (Scenario.Phase == RacePhase.Finished && Scenario.LastResult != null)
         {
            RaceFinishResult r = Scenario.LastResult;
            GUI.Label(new Rect(panel.x + 16f, panel.y + 10f, w - 32f, 32f), $"ФИНИШ — {r.Place} МЕСТО!", _titleStyle);
            GUI.Label(new Rect(panel.x + 16f, panel.y + 46f, w - 32f, 26f), $"Время: {r.RaceTime:F2} с (участников {r.TotalRacers})", GUI.skin.label);
            GUI.Label(new Rect(panel.x + 16f, panel.y + 72f, w - 32f, 26f), $"Колечки на трассе: {r.TrackRings}   Награда: +{r.RewardRings}   Баланс: {Wallet.Balance}", GUI.skin.label);
            string recLabel = _lastRunTrackSaved
               ? "Запись с выбеганием сохранена в базу призраков!"
               : (_recorder != null && _recorder.IsRecording ? $"Дописываем выбегание... {Mathf.Max(0f, _coastRemaining):F1} с" : "Запись не сохранена.");
            GUI.Label(new Rect(panel.x + 16f, panel.y + 98f, w - 32f, 24f), recLabel, GUI.skin.label);

            if (GUI.Button(new Rect(panel.x + 16f, panel.y + 136f, 190f, 46f), $"Ещё раз ({restartKey})"))
               BeginRace();
            if (GUI.Button(new Rect(panel.x + 222f, panel.y + 136f, 200f, 46f), $"В обзор / хаб ({exitKey})"))
               ExitToObserverOrHub();
         }
      }

      private void EnsureStyles()
      {
         if (_bigStyle == null)
            _bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 52, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
         if (_titleStyle == null)
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
      }

      private void OnDestroy()
      {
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

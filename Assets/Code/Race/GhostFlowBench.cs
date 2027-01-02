using System;
using System.Collections.Generic;
using Core.Character.Controllers;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using TwinWings.Domains.Track;
using UnityEngine;

namespace TwinWings.Race
{
   public enum PlayerSlotSelectionMode
   {
      Fixed = 0,
      RoundRobin = 1,
      Random = 2,
   }

   // Тестовый полигон «потока призраков» (самодостаточный для проверки без запуска всей машины состояний):
   // строит трассы из TrackDefinition, спавнит призраков слот-в-слот, гоняет их плееры/пружины и показывает имена, статус и таблицу колец.
   // В боевом режиме ставится autoStart = false, а игроками управляет игровой сценарий через те же публичные методы Stun/Slow/Push.
   public sealed class GhostFlowBench : MonoBehaviour
   {
      [SerializeField] private TrackDefinition _definition;
      [SerializeField] private RaceTrackRuntimeView _trackView;

      [Header("Старт и состав соперников")]
      public bool autoStart = true;
      public int desiredGhosts = 5;
      public int playerSlotIndex = 0;
      [Tooltip("Fixed — всегда слот playerSlotIndex; RoundRobin — каждый новый заезд (R) следующий слот для набора базы; Random — случайный слот.")]
      public PlayerSlotSelectionMode playerSlotMode = PlayerSlotSelectionMode.RoundRobin;
      public int randomSeed = -1;

      [Header("Отладка и толкания")]
      public bool enableTestHotkeys = true;
      public bool enablePackBumping = true;
      public float packPushRadius = 4.5f;
      public bool showDebugOverlay = true;
      public bool spawnDebugCameraIfMissing = true;

      [Header("Запись трека живого игрока")]
      public bool recordLocalPlayer = true;
      public bool loadLocalRecordingAsGhost = true;
      public bool spawnHaraIfMissing = true;
      public GameObject haraPrefab;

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

      private static readonly string[] Names =
      {
         "Aurelius", "Seraphina", "Kassiel", "Zadkiel", "Mikael", "Raphael", "Gabriel", "Uriel"
      };
      private static readonly int[] SkillRatings = { 1280, 1150, 1090, 1210, 1040, 1310, 1170, 1125 };
      private static readonly float[] TempoMultipliers = { 0.88f, 1.02f, 1.13f, 0.95f, 1.06f, 0.92f, 1.18f, 1.0f };

      private readonly List<GhostRunnerActor> _ghosts = new();
      private RaceTrackInput _trackInput;
      private TrackRunAggregate _trackRun;
      private RingCompetition _ringCompetition;
      private bool _running;
      private bool _debugPausedAll;
      private float _raceTime;
      private Camera _debugCamera;
      private LocalPlayerGhostRecorder _playerRecorder;
      private GhostTrackFileStore _fileStore;
      private int _startCounter;
      private Rigidbody _playerRigidbody;
      private Transform _fallbackPlayerTarget;
      private TrackInstance _trackInstance;

      private void Start()
      {
         EnsureCameraIfNeeded();
         if (autoStart)
            StartTestRace();
      }

      private void EnsureCameraIfNeeded()
      {
         if (!spawnDebugCameraIfMissing)
            return;

         Camera existing = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
         if (existing != null)
            return;

         Vector3 startPos = Vector3.zero;
         if (_definition != null && _definition.spawnSlots.Count > 0)
         {
            TrackInstance instance = TrackInstance.Find(_definition);
            startPos = instance != null
               ? instance.ToWorld(_definition.spawnSlots[0].position)
               : TrackCoordinateMath.ToWorld(_definition, _definition.spawnSlots[0].position, Vector3.zero, Quaternion.identity);
         }

         var camGo = new GameObject("DebugFlowCamera (тестовая камера полигона)");
         camGo.tag = "MainCamera";
         _debugCamera = camGo.AddComponent<Camera>();
         _debugCamera.clearFlags = CameraClearFlags.Skybox;
         _debugCamera.fieldOfView = 65f;
         _debugCamera.farClipPlane = 5000f;
         camGo.transform.position = startPos + new Vector3(0f, 16f, -38f);
         camGo.transform.LookAt(startPos + Vector3.forward * 25f);
      }

      private void LateUpdate()
      {
         if (_debugCamera == null)
            return;

         if (_fallbackPlayerTarget != null)
         {
            Vector3 followPos = _fallbackPlayerTarget.position + new Vector3(0f, 14f, -30f);
            _debugCamera.transform.position = Vector3.Lerp(_debugCamera.transform.position, followPos, Time.deltaTime * 4f);
            _debugCamera.transform.LookAt(_fallbackPlayerTarget.position + new Vector3(0f, 2f, 8f));
            return;
         }

         if (_ghosts.Count == 0)
            return;

         Vector3 sum = Vector3.zero;
         int count = 0;
         foreach (GhostRunnerActor g in _ghosts)
         {
            if (g != null)
            {
               sum += g.transform.position;
               count++;
            }
         }

         if (count == 0)
            return;

         Vector3 center = sum / count;
         Vector3 targetPos = center + new Vector3(0f, 15f, -34f);
         _debugCamera.transform.position = Vector3.Lerp(_debugCamera.transform.position, targetPos, Time.deltaTime * 3.5f);
         _debugCamera.transform.LookAt(center + new Vector3(0f, 1f, 10f));
      }

      public void StartTestRace()
      {
         ClearGhosts();

         if (_definition == null)
            _definition = Resources.Load<TrackDefinition>("TrackDefinitions/paradise-tutorial-01");

         if (_definition == null)
         {
            Debug.LogError("[GhostFlowBench] TrackDefinition не найден (ни в ссылке, ни в Resources/TrackDefinitions/paradise-tutorial-01).");
            return;
         }

         if (_definition.spawnSlots != null && _definition.spawnSlots.Count > 0)
         {
            if (_startCounter > 0 && playerSlotMode == PlayerSlotSelectionMode.RoundRobin)
            {
               int currentListIndex = 0;
               for (int i = 0; i < _definition.spawnSlots.Count; i++)
               {
                  if (_definition.spawnSlots[i].slotIndex == playerSlotIndex)
                  {
                     currentListIndex = i;
                     break;
                  }
               }
               playerSlotIndex = _definition.spawnSlots[(currentListIndex + 1) % _definition.spawnSlots.Count].slotIndex;
            }
            else if (_startCounter > 0 && playerSlotMode == PlayerSlotSelectionMode.Random)
            {
               playerSlotIndex = _definition.spawnSlots[UnityEngine.Random.Range(0, _definition.spawnSlots.Count)].slotIndex;
            }
            _startCounter++;
            Debug.Log($"[GhostFlowBench] Стартовый слот игрока на этот заезд: {playerSlotIndex} (режим {playerSlotMode}).");
         }

         if (_trackView == null)
            _trackView = FindAnyObjectByType<RaceTrackRuntimeView>();
         if (_trackView != null)
            _definition = _trackView.Definition != null ? _trackView.Definition : _definition;

         _trackInstance = TrackInstance.ResolveOrCreate(_definition, out bool _);
         if (_definition.coordinateSpace == TrackCoordinateSpace.StartLocal && _trackInstance == null)
            return;

         _trackInput = new RaceTrackInput();
         _trackRun = new TrackRunAggregate();
         _trackRun.ResetForTrack(_definition);
         _ringCompetition = new RingCompetition();
         _ringCompetition.Reset();
         _debugPausedAll = false;
         _raceTime = 0f;

         // Тело локальной Хары, если она уже стоит на сцене — получает метку игрока для сбора колец.
         Rigidbody playerRigidbody = null;
         _fallbackPlayerTarget = null;

         AvatarFacade playerAvatar = null;
         GameObject existingSlotAvatar = GameObject.Find("Unit_Hara_PlayerSlot");
         if (existingSlotAvatar != null)
            playerAvatar = existingSlotAvatar.GetComponentInChildren<AvatarFacade>();

         if (playerAvatar == null && spawnHaraIfMissing)
         {
            GameObject prefab = haraPrefab != null ? haraPrefab : Resources.Load<GameObject>("Prefabs/Units/Unit_Hara");
            if (prefab != null)
            {
               Vector3 spawnPos = Vector3.up * 300f;
               Quaternion spawnRot = Quaternion.identity;
               foreach (TrackSpawnSlot slot in _definition.spawnSlots)
               {
                  if (slot.slotIndex == playerSlotIndex)
                  {
                     spawnPos = TrackPointToWorld(slot.position);
                     spawnRot = TrackRotationToWorld(slot.rotation);
                     break;
                  }
               }

               GameObject instance = Instantiate(prefab, spawnPos, spawnRot);
               instance.name = "Unit_Hara_PlayerSlot";
               playerAvatar = instance.GetComponentInChildren<AvatarFacade>();
               Debug.Log($"[GhostFlowBench] Спавн Хары в слот {playerSlotIndex}: {spawnPos}");
            }
            else
            {
               Debug.LogWarning("[GhostFlowBench] Префаб Prefabs/Units/Unit_Hara не найден в Resources — рекордер игрока не стартует.");
            }
         }

         if (playerAvatar != null)
         {
            // Гонка всегда отдаёт управление конкретному юниту напрямую через фасад контроллера, минуя переключатель по индексам.
            ControllerFacade facade = FindAnyObjectByType<ControllerFacade>();
            if (facade != null)
            {
               foreach (UnitManager unitManager in FindObjectsByType<UnitManager>(FindObjectsSortMode.None))
                  unitManager.autoCycle = false;

               facade.Possess(playerAvatar);
               Debug.Log($"[GhostFlowBench] Хара привязана к контроллеру ({facade.name}), автоцикл юнитов выключен.");
            }
            else
            {
               _fallbackPlayerTarget = playerAvatar.transform;
               Debug.LogWarning("[GhostFlowBench] ControllerFacade на сцене не найден — Хара без роутера ввода (нужен ControllerFacade для ручного управления).");
            }

            playerRigidbody = ResolveRigidbody(playerAvatar);
            if (playerRigidbody != null)
               RingCollectorBody.Setup(playerRigidbody.gameObject, 0, true);
         }

         if (playerAvatar != null && playerRigidbody != null)
         {
            foreach (TrackSpawnSlot slot in _definition.spawnSlots)
            {
               if (slot.slotIndex != playerSlotIndex)
                  continue;
               Vector3 worldPosition = TrackPointToWorld(slot.position);
               Quaternion worldRotation = TrackRotationToWorld(slot.rotation);
               playerAvatar.transform.SetPositionAndRotation(worldPosition, worldRotation);
               playerRigidbody.position = worldPosition;
               playerRigidbody.rotation = worldRotation;
               playerRigidbody.linearVelocity = Vector3.zero;
               playerRigidbody.angularVelocity = Vector3.zero;
               break;
            }
            Physics.SyncTransforms();
         }

         if (_playerRecorder != null)
         {
            _playerRecorder.Discard();
            Destroy(_playerRecorder.gameObject);
            _playerRecorder = null;
         }

         if (recordLocalPlayer && playerRigidbody != null)
         {
            Vector3 spawnOriginPosition = playerAvatar.transform.position;
            Quaternion spawnOriginRotation = playerAvatar.transform.rotation;
            foreach (TrackSpawnSlot slot in _definition.spawnSlots)
            {
               if (slot.slotIndex != playerSlotIndex)
                  continue;
               spawnOriginPosition = TrackPointToWorld(slot.position);
               spawnOriginRotation = TrackRotationToWorld(slot.rotation);
               break;
            }

            var recorderGo = new GameObject("LocalPlayerGhostRecorder");
            recorderGo.transform.SetParent(transform, false);
            _playerRecorder = recorderGo.AddComponent<LocalPlayerGhostRecorder>();
            _playerRecorder.Begin(_definition, playerSlotIndex,
               new GhostRacerProfile { racerKey = "local-player", displayName = "Hara", avatarModelId = "hara" },
               playerAvatar.transform, null, null, spawnOriginPosition, spawnOriginRotation);
            Debug.Log("[GhostFlowBench] Запись трека Хары начата: 20 Гц + ключи событий. F9 — завершить и сохранить JSON.");
         }

         _playerRigidbody = playerRigidbody;

         if (_trackView != null)
         {
            _trackView.TrackInstance = _trackInstance;
            _trackView.Build(_trackInput, playerRigidbody);
            _trackView.ApplyCheckpointProgress(_trackRun);
         }

         // Синтетические эталонные записи, каждая изначально построена под СВОЙ слот (для тестового полигона).
         var availableRecords = new List<GhostTrackRecord>();
         float baseDuration = EstimateBaseDuration(_definition);
         for (int i = 0; i < _definition.spawnSlots.Count && i < Names.Length; i++)
         {
            int slot = _definition.spawnSlots[i].slotIndex;
            float duration = baseDuration * TempoMultipliers[i];
            availableRecords.Add(SyntheticGhostTrackFactory.Create(_definition, slot, duration, Names[i], SkillRatings[i]));
         }

         int seed = randomSeed >= 0 ? randomSeed : Environment.TickCount;
         List<GhostSlotAssignment> roster = GhostRosterBuilder.Build(_definition, availableRecords, playerSlotIndex,
            desiredGhosts, null, baseDuration, seed);

         if (loadLocalRecordingAsGhost)
         {
            _fileStore ??= new GhostTrackFileStore();
            GhostTrackRecord localRecord = _fileStore.LoadLatest(_definition.trackId);
            if (IsCompatibleLocalRecord(localRecord))
            {
               bool sameSlotAsPlayer = localRecord.recordedSpawnSlotIndex == playerSlotIndex;
               int nextRacerId = 0;
               for (int i = 0; i < roster.Count; i++)
                  nextRacerId = Mathf.Max(nextRacerId, roster[i].RacerId);
               nextRacerId++;

               if (!sameSlotAsPlayer)
               {
                  for (int i = roster.Count - 1; i >= 0; i--)
                  {
                     if (roster[i].SlotIndex == localRecord.recordedSpawnSlotIndex)
                        roster.RemoveAt(i);
                  }
               }

               roster.Add(new GhostSlotAssignment
               {
                  Record = localRecord,
                  SlotIndex = localRecord.recordedSpawnSlotIndex,
                  RacerId = nextRacerId,
               });
               Debug.Log($"[GhostFlowBench] Подключена ТВОЯ реальная запись как фантом: слот {localRecord.recordedSpawnSlotIndex}, " +
                         $"{localRecord.duration:F2} с, {localRecord.frames.Count} кадров. " +
                         (sameSlotAsPlayer ? "Старт вместе с тобой из одного слота (личный призрак)." : "Заменила синтетического бота в этом слоте."));
            }
         }

         foreach (GhostSlotAssignment item in roster)
         {
            int slot = item.SlotIndex;
            Vector3 pos = Vector3.zero;
            Quaternion rot = Quaternion.identity;
            foreach (TrackSpawnSlot s in _definition.spawnSlots)
            {
               if (s.slotIndex == slot)
               {
                  pos = TrackPointToWorld(s.position);
                  rot = TrackRotationToWorld(s.rotation);
                  break;
               }
            }

            var actor = GhostRunnerActor.Create(item.Record, item.RacerId, pos, rot, transform,
               10f, 5.2f, 10f, 80f);
            _ghosts.Add(actor);
         }

         _running = true;
         Debug.Log($"[GhostFlowBench] Старт потока: призраков {_ghosts.Count} (слоты в журнале объектов Ghost_*), игрок в слоте {playerSlotIndex}.");
      }

      private void Update()
      {
         if (!_running || _ghosts.Count == 0)
            return;

         float dt = Time.deltaTime;
         _raceTime += dt;

         foreach (GhostRunnerActor ghost in _ghosts)
         {
            if (ghost != null)
               ghost.TickActor(dt);
         }

         if (enablePackBumping)
            ApplyPackBumping(dt);

         DrainTrackSignals();
         _trackRun.Tick(dt);
         _playerRecorder?.Tick(dt);

         if (enableTestHotkeys)
            HandleHotkeys();
      }

      // Публичные методы для будущей системы оружия/толкания (стан, замедление, ускорение, импульс).
      public bool StunGhost(int racerId, float seconds)
      {
         GhostRunnerActor g = FindGhost(racerId);
         if (g == null) return false;
         g.Stun(seconds);
         return true;
      }

      public bool SlowGhost(int racerId, float rateMultiplier, float seconds)
      {
         GhostRunnerActor g = FindGhost(racerId);
         if (g == null) return false;
         g.Slow(rateMultiplier, seconds);
         return true;
      }

      public bool PushGhost(int racerId, Vector3 impulse)
      {
         GhostRunnerActor g = FindGhost(racerId);
         if (g == null) return false;
         g.Push(impulse);
         return true;
      }

      private GhostRunnerActor FindGhost(int racerId)
      {
         foreach (GhostRunnerActor g in _ghosts)
         {
            if (g != null && g.RacerId == racerId)
               return g;
         }
         return null;
      }

      private void HandleHotkeys()
      {
         if (Input.GetKeyDown(KeyCode.P))
         {
            _debugPausedAll = !_debugPausedAll;
            foreach (GhostRunnerActor g in _ghosts)
            {
               if (_debugPausedAll)
                  g.Stun(3600f);
               else
                  g.ClearStun();
            }
         }

         GhostRunnerActor target = FindLeaderNotFinished();
         if (Input.GetKeyDown(KeyCode.K) && target != null)
            target.Slow(0.35f, 3.5f);

         if (Input.GetKeyDown(KeyCode.U) && target != null)
            target.Haste(1.8f, 3.5f);

         if (Input.GetKeyDown(KeyCode.G) || Input.GetKeyDown(KeyCode.Space))
         {
            GhostRunnerActor victim = _ghosts[UnityEngine.Random.Range(0, _ghosts.Count)];
            if (victim != null)
            {
               Vector3 right = victim.transform.right;
               victim.Push(right * 22f);
            }
         }

         if (Input.GetKeyDown(KeyCode.F9) && _playerRecorder != null)
            _playerRecorder.CompleteAndSave(allowWithoutFinish: true); // Только ручной отладочный срез на тестовом полигоне.

         if (Input.GetKeyDown(KeyCode.R))
            StartTestRace();
      }

      private GhostRunnerActor FindLeaderNotFinished()
      {
         GhostRunnerActor best = null;
         float bestCursor = -1f;
         foreach (GhostRunnerActor g in _ghosts)
         {
            if (g != null && !g.Player.IsFinished && g.Player.CursorTime > bestCursor)
            {
               bestCursor = g.Player.CursorTime;
               best = g;
            }
         }
         return best != null ? best : (_ghosts.Count > 0 ? _ghosts[0] : null);
      }

      private void ApplyPackBumping(float dt)
      {
         for (int i = 0; i < _ghosts.Count; i++)
         {
            if (_ghosts[i] == null) continue;
            for (int j = i + 1; j < _ghosts.Count; j++)
            {
               if (_ghosts[j] == null) continue;
               Vector3 delta = _ghosts[i].transform.position - _ghosts[j].transform.position;
               float dist = delta.magnitude;
               if (dist < packPushRadius && dist > 0.01f)
               {
                  float strength = (packPushRadius - dist) / packPushRadius;
                  Vector3 impulse = delta / dist * (22f * strength * dt);
                  _ghosts[i].Push(impulse);
                  _ghosts[j].Push(-impulse);
               }
            }
         }

         // Близкий контакт Хары с фантомом выталкивает фантома в сторону (сфера при этом ещё и физически упирается).
         if (_playerRigidbody != null)
         {
            Vector3 playerPos = _playerRigidbody.position;
            foreach (GhostRunnerActor ghost in _ghosts)
            {
               if (ghost == null) continue;
               Vector3 away = ghost.transform.position - playerPos;
               away.y = 0f;
               float dist = away.magnitude;
               if (dist < packPushRadius && dist > 0.01f)
               {
                  float strength = (packPushRadius - dist) / packPushRadius;
                  Vector3 impulse = away / dist * (65f * strength * dt);
                  ghost.Push(impulse);
               }
            }
         }
      }

      private void DrainTrackSignals()
      {
         if (_trackInput == null)
            return;

         while (_trackInput.TryConsumeRingPickup(out RingPickupSignal signal))
         {
            _ringCompetition.RecordPickup(signal.RacerId, signal.RingId);
            if (signal.IsLocalPlayer)
               _trackRun.CollectRing(signal.RingId);
         }

         while (_trackInput.TryConsumeRing(out int ringId))
         {
            _ringCompetition.RecordPickup(0, ringId);
            _trackRun.CollectRing(ringId);
         }

         while (_trackInput.TryConsumeCheckpoint(out int order))
         {
            if (_trackRun.PassCheckpoint(order))
               _trackView?.ApplyCheckpointProgress(_trackRun);
         }
      }

      private bool IsCompatibleLocalRecord(GhostTrackRecord record)
      {
         return record != null
            && record.trackId == _definition.trackId
            && record.trackVersion == _definition.trackVersion
            && record.landscapeVersion == _definition.landscapeVersion
            && record.raceType == _definition.raceType
            && record.duration > 0.1f
            && record.frames != null
            && record.frames.Count >= 2;
      }

      private Rigidbody FindLocalPlayerRigidbody()
      {
         var avatars = FindObjectsByType<AvatarFacade>(FindObjectsSortMode.None);
         foreach (AvatarFacade avatar in avatars)
         {
            if (avatar == null) continue;
            Rigidbody rb = ResolveRigidbody(avatar);
            if (rb != null)
            {
               RingCollectorBody.Setup(rb.gameObject, 0, true);
               return rb;
            }
         }
         return null;
      }

      private static Rigidbody ResolveRigidbody(AvatarFacade avatar)
      {
         Component driver = avatar.Driver != null ? avatar.Driver as Component : null;
         return driver != null ? driver.GetComponentInChildren<Rigidbody>() : avatar.GetComponentInChildren<Rigidbody>();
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

      private static float EstimateBaseDuration(TrackDefinition track)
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

         return Mathf.Max(6f, length / 28f);
      }

      private void ClearGhosts()
      {
         if (_playerRecorder != null)
         {
            _playerRecorder.Discard();
            Destroy(_playerRecorder.gameObject);
            _playerRecorder = null;
         }

         foreach (GhostRunnerActor g in _ghosts)
         {
            if (g != null)
               Destroy(g.gameObject);
         }
         _ghosts.Clear();

         if (_trackView != null)
            _trackView.ClearGenerated();
      }

      private void OnDestroy() => ClearGhosts();

      private void OnGUI()
      {
         if (!showDebugOverlay || !_running)
            return;

         float w = 420f;
         float h = 210f + _ghosts.Count * 20f;
         GUILayout.BeginArea(new Rect(12f, 12f, w, h), GUI.skin.box);
         GUILayout.Label($"<b>Поток призраков</b> | время гонки {_raceTime:F1} с | твои кольца: {_trackRun.CollectedRings}");
         GUILayout.Label("Клавиши: [P] пауза/пуск всех  [K] тормоз лидеру  [U] рывок  [G/Пробел] толчок  [R] рестарт");

         foreach (GhostRunnerActor g in _ghosts)
         {
            if (g == null) continue;
            g.TryGetStatus(out string status);
            float pct = g.Player.Duration > 0f ? Mathf.Clamp01(g.Player.CursorTime / g.Player.Duration) * 100f : 0f;
            int rings = _ringCompetition != null ? _ringCompetition.GetCount(g.RacerId) : 0;
            GUILayout.Label($"{g.DisplayName} [#{g.RacerId}] — {status} | трек {pct:F0}% | колечки: {rings}");
         }

         GUILayout.Label($"Пройдено чекпоинтов игрока: {_trackRun.PassedCount}/{_trackRun.TotalCount}");
         GUILayout.EndArea();

         // Плавающие имена призраков в мировом пространстве (если есть активная камера на сцене).
         Camera cam = Camera.main;
         if (cam == null)
            return;

         foreach (GhostRunnerActor g in _ghosts)
         {
            if (g == null) continue;
            Vector3 sp = cam.WorldToScreenPoint(g.transform.position + Vector3.up * 2.7f);
            if (sp.z > 0f)
               GUI.Label(new Rect(sp.x - 45f, Screen.height - sp.y - 12f, 150f, 24f), g.DisplayName);
         }
      }
   }
}

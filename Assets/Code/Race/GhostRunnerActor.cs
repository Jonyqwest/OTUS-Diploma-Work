using Core.Character.Animation;
using Core.Character.Controllers;
using Core.Character.Events;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using UnityEngine;

namespace TwinWings.Race
{
   // Живой агент фантома на сцене: плеер записи + пружина толкания + сбор колец + визуал с нимбом.
   public sealed class GhostRunnerActor : MonoBehaviour, ISlideKnockdownTarget, IStunnable
   {
      private static readonly int SlideStartHash = Animator.StringToHash(GhostAnimIds.SlideStart);
      private static readonly int SlideEndHash = Animator.StringToHash(GhostAnimIds.SlideEnd);

      private Rigidbody _body;
      private SphereCollider _collider;
      private AvatarAnimationBridge _animBridge;
      private Animator _animator;
      private bool _visualPaused;
      private bool _visualSliding;
      private Vector3 _prevRailPos;
      private bool _assistToFinish;
      private Vector3 _assistTarget;
      private float _assistCoastSpeed;
      private float _attackSlideRemaining;
      private float _attackCooldownRemaining;
      private float _playerContactCooldownRemaining;
      private Vector3 _playbackOriginPosition;
      private Quaternion _playbackOriginRotation = Quaternion.identity;
      private float _animatorLiftFromVisualContainer;

      public bool HasCrossedFinishTrigger { get; private set; }
      public float FinishTriggerRaceTime { get; private set; }
      public bool FinishAssistActive => _assistToFinish && !HasCrossedFinishTrigger;
      public bool IsSliding => Player != null && !Player.IsPaused && (Player.IsSliding || _attackSlideRemaining > 0f);
      public float PlanarSpeed { get; private set; }
      public bool CanContactPlayer => _playerContactCooldownRemaining <= 0f;
      public float finishAssistSpeed = 14f;

      [Header("Сбивание и толкание")]
      public float slideKnockdownSeconds = 1.4f;
      public float slideKnockbackVelocity = 12f;

      public ITrackPlaybackPlayer Player { get; private set; }
      public IRailSpringModel Spring { get; private set; }
      public GhostTrackRecord Record { get; private set; }
      public int RacerId { get; private set; }
      public string DisplayName => Record != null && Record.profile != null ? Record.profile.displayName : ("Ghost " + RacerId);

      public static GhostRunnerActor Create(GhostTrackRecord record, int racerId, Vector3 position, Quaternion rotation,
         Transform parent, float stiffness, float damping, float maxOffset, float maxPushVelocity)
      {
         var go = new GameObject($"Ghost_{racerId}_{(record != null && record.profile != null ? record.profile.displayName : racerId.ToString())}");
         if (parent != null)
            go.transform.SetParent(parent, true);
         go.transform.SetPositionAndRotation(position, rotation);

         var body = go.AddComponent<Rigidbody>();
         body.isKinematic = true;
         body.useGravity = false;
         body.interpolation = RigidbodyInterpolation.Interpolate;

         var col = go.AddComponent<SphereCollider>();
         // Не триггер: подкат использует Physics.OverlapSphere с QueryTriggerInteraction.Ignore,
         // а физический контакт со сферой игрока не даёт проходить сквозь фантома.
         col.isTrigger = false;
         col.radius = 1.05f;
         col.center = new Vector3(0f, 1f, 0f);

         RingCollectorBody.Setup(go, racerId, false);

         GhostRunnerActor actor = go.AddComponent<GhostRunnerActor>();
         actor._body = body;
         actor._collider = col;
         actor.Initialize(record, racerId, stiffness, damping, maxOffset, maxPushVelocity, position, rotation);
         actor.BuildVisual();
         return actor;
      }

      private void Initialize(GhostTrackRecord record, int racerId, float k, float c, float maxOffset, float maxPushVel,
         Vector3 position, Quaternion rotation)
      {
         Record = record;
         RacerId = racerId;
         Player = new TrackPlaybackPlayer(record);
         Spring = new RailSpringModel(k, c, maxOffset, maxPushVel);
         _playbackOriginPosition = position;
         _playbackOriginRotation = rotation;
         _prevRailPos = position;
         transform.SetPositionAndRotation(position, rotation);
      }

      public void TickActor(float raceDeltaTime)
      {
         if (Player == null || Spring == null || Record == null)
            return;

         float dt = Mathf.Max(0f, raceDeltaTime);
         Vector3 positionBeforeTick = transform.position;
         _attackCooldownRemaining = Mathf.Max(0f, _attackCooldownRemaining - dt);
         _playerContactCooldownRemaining = Mathf.Max(0f, _playerContactCooldownRemaining - dt);
         _attackSlideRemaining = Mathf.Max(0f, _attackSlideRemaining - dt);
         Player.Tick(dt);

         // Как у NPC-прототипа с UncontrolledWanderTest: на подсечке тело стоит (velocity 0),
         // а мост проигрывает SlipFall, затем SlipRecovery — без поворота от кувыркающейся сферы.
         bool pausedNow = Player.IsPaused;
         if (pausedNow && !_visualPaused)
         {
            _visualPaused = true;
            SetSlideVisual(false);
            _animBridge?.PlaySlipFall();
         }
         else if (!pausedNow && _visualPaused)
         {
            _visualPaused = false;
            SetSlideVisual(IsSliding);
            // Подъём имеет приоритет над возобновившимся окном подката и не даёт резко переключить позу.
            _animBridge?.PlaySlipRecovery();
         }

         // Стан/фриз/падение: фантом стоит на месте и НЕ подтягивается пружиной к линии!
         if (pausedNow)
         {
            PlanarSpeed = 0f;
            return;
         }

         SetSlideVisual(IsSliding);

         if (_assistToFinish)
         {
            TickFinishAssist(dt);
            MeasurePlanarSpeed(positionBeforeTick, dt);
            return;
         }

         if (Player.SamplePose(out Vector3 recordedPosition, out Quaternion recordedRotation))
         {
            // Промежуточные треки хранили корень аватара; пересчитываем их в якорь Animator до проигрывания.
            if (Record.coordinateSpace == GhostCoordinateSpace.SpawnLocal &&
                Record.positionRelativeToSlot && !Record.positionUsesAnimationRoot &&
                Record.profile != null && Record.profile.racerKey == "local-player")
            {
               recordedPosition -= Vector3.up * _animatorLiftFromVisualContainer;
            }

            GhostTrackPoseMath.ToWorld(Record.coordinateSpace, recordedPosition, recordedRotation,
               _playbackOriginPosition, _playbackOriginRotation, out Vector3 railPos, out Quaternion _);
            Spring.Tick(dt);
            Vector3 pos = Spring.ComposePosition(railPos);

            // Поворот вычисляется из горизонтального движения рельса (как у NPC), а не из углов записанного драйвера.
            Vector3 flatDelta = new Vector3(railPos.x - _prevRailPos.x, 0f, railPos.z - _prevRailPos.z);
            _prevRailPos = railPos;

            Quaternion rot = transform.rotation;
            if (flatDelta.sqrMagnitude > 0.00001f)
            {
               Quaternion targetRot = Quaternion.LookRotation(flatDelta.normalized, Vector3.up);
               rot = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(10f * dt));
            }

            if (_body != null)
            {
               _body.position = pos;
               _body.rotation = rot;
            }
            transform.SetPositionAndRotation(pos, rot);
         }

         MeasurePlanarSpeed(positionBeforeTick, dt);
      }

      private void MeasurePlanarSpeed(Vector3 previousPosition, float dt)
      {
         if (dt <= 0.000001f)
         {
            PlanarSpeed = 0f;
            return;
         }

         Vector3 delta = transform.position - previousPosition;
         PlanarSpeed = SlideMeleeRules.PlanarSpeed(delta) / dt;
      }

      public void SetVisualsVisible(bool visible)
      {
         foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
         {
            if (r != null)
               r.enabled = visible;
         }
      }

      public void EnableFinishAssist(Vector3 finishTarget)
      {
         if (_assistToFinish || HasCrossedFinishTrigger)
            return;
         _assistToFinish = true;
         _assistTarget = finishTarget;
         _assistCoastSpeed = finishAssistSpeed;
         Debug.Log($"[Ghost] {DisplayName}: дотягивание до реального триггера финиша (запись дошла до конца, но в триггер не попал).");
      }

      public void NotifyFinishTriggerCrossed(float raceTime)
      {
         if (HasCrossedFinishTrigger)
            return;
         HasCrossedFinishTrigger = true;
         FinishTriggerRaceTime = raceTime;
         if (_assistToFinish)
            _assistCoastSpeed = Mathf.Max(8f, _assistCoastSpeed);
         Debug.Log($"[Ghost] {DisplayName}: финишная линия пересечена (метка времени {raceTime:F2}).");
      }

      private void TickFinishAssist(float dt)
      {
         Vector3 current = transform.position;
         Vector3 target = _assistTarget;
         Vector3 pos;
         Quaternion rot = transform.rotation;

         if (!HasCrossedFinishTrigger)
         {
            Vector3 toTarget = target - current;
            Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
            float dist = toTarget.magnitude;
            if (dist < 0.05f)
               pos = target;
            else
               pos = Vector3.MoveTowards(current, target, Mathf.Min(dist, finishAssistSpeed * dt));

            if (flat.sqrMagnitude > 0.0001f)
               rot = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat.normalized, Vector3.up), Mathf.Clamp01(12f * dt));
         }
         else
         {
            // После реального пересечения мягко выбегаем по направлению вперёд и тормозим.
            _assistCoastSpeed = Mathf.MoveTowards(_assistCoastSpeed, 0f, 5f * dt);
            Vector3 forward = transform.forward;
            pos = current + forward * (_assistCoastSpeed * dt);
         }

         if (_body != null)
         {
            _body.position = pos;
            _body.rotation = rot;
         }
         transform.SetPositionAndRotation(pos, rot);
      }

      public bool TryStartSlideAttack(float duration, float cooldown)
      {
         if (Player == null || Player.IsPaused || Player.IsFinished || HasCrossedFinishTrigger ||
             IsSliding || _attackCooldownRemaining > 0f)
            return false;

         _attackSlideRemaining = Mathf.Max(0.1f, duration);
         _attackCooldownRemaining = Mathf.Max(_attackSlideRemaining, cooldown);
         return true;
      }

      public void NotifyPlayerSlideContact(float cooldown)
      {
         _playerContactCooldownRemaining = Mathf.Max(0f, cooldown);
      }

      private void SetSlideVisual(bool active)
      {
         if (_visualSliding == active)
            return;

         _visualSliding = active;
         if (_animator == null)
            return;

         if (active)
         {
            _animator.ResetTrigger(SlideEndHash);
            _animator.SetTrigger(SlideStartHash);
         }
         else
         {
            _animator.ResetTrigger(SlideStartHash);
            _animator.SetTrigger(SlideEndHash);
         }
      }

      public bool TryTriggerSlideKnockDown(BallCharacterController source)
      {
         Vector3 sourcePosition = source != null ? source.transform.position : transform.position - transform.forward;
         Vector3 sourceVelocity = source != null && source.Rigidbody != null ? source.Rigidbody.linearVelocity : Vector3.zero;
         // Этот интерфейс вызывается контроллером локальной Хары: при равенстве приоритет у игрока.
         return TryTriggerSlideKnockDown(sourcePosition, source != null && source.IsSliding,
            SlideMeleeRules.PlanarSpeed(sourceVelocity), true);
      }

      public bool TryTriggerSlideKnockDown(Vector3 sourcePosition, bool sourceSliding, float sourceSpeed, bool sourceWinsTie)
      {
         if (Player == null || Player.IsPaused || Spring == null || HasCrossedFinishTrigger)
            return false;

         bool victimSliding = IsSliding;
         float victimSpeed = PlanarSpeed;
         if (SlideMeleeRules.Resolve(sourceSliding, sourceSpeed, victimSliding, victimSpeed, sourceWinsTie)
             != SlideMeleeResult.AttackerWins)
            return false;

         Vector3 away = transform.position - sourcePosition;
         away.y = 0f;
         if (away.sqrMagnitude < 0.0001f)
            away = -transform.forward;
         away.Normalize();

         Stun(slideKnockdownSeconds);
         // Импульс сохранится в пружине на время стана и вытолкнет фантома, когда он начнёт вставать.
         Push(away * slideKnockbackVelocity);
         Debug.Log($"[SlideHit] Подкат сбил фантома {DisplayName} — стан {slideKnockdownSeconds:F2} с и отброс " +
                   $"(скорости {sourceSpeed:F1} против {victimSpeed:F1} м/с).");
         return true;
      }

      public void Stun(float seconds)
      {
         _attackSlideRemaining = 0f;
         Player?.AddPauseEffect("stun_" + RacerId, seconds);
      }

      // Оглушение снарядом: не подкат, поэтому правила сравнения скоростей не применяются.
      public void ApplyStun(Vector3 sourcePosition, float durationSeconds)
      {
         if (Player == null || Player.IsPaused || HasCrossedFinishTrigger)
            return;
         Stun(durationSeconds);
      }

      public void ClearStun() => Player?.RemoveEffect("stun_" + RacerId);

      public void Slow(float rateMultiplier, float seconds) => Player?.AddTimeScaleEffect("slow_" + RacerId, rateMultiplier, seconds);

      public void Haste(float rateMultiplier, float seconds) => Player?.AddTimeScaleEffect("haste_" + RacerId, rateMultiplier, seconds);

      public void Push(Vector3 velocityDelta) => Spring?.ApplyPush(velocityDelta);

      public bool TryGetStatus(out string status)
      {
         status = "ПОЛЁТ";
         if (Player == null)
            return false;
         if (Player.IsFinished)
            status = "ФИНИШ";
         else if (Player.IsPaused)
            status = "СТАН";
         else if (Player.IsUnfreezeRamping)
            status = "РАЗГОН";
         else if (Player.EffectivePlaybackRate < 0.95f)
            status = "ТОРМОЗ";
         else if (Player.EffectivePlaybackRate > 1.05f)
            status = "РЫВОК";
         return true;
      }

      private void BuildVisual()
      {
         GameObject visualPrefab = Resources.Load<GameObject>("Prefabs/Ghosts/GhostAngelVisual");
         bool modelLoaded = visualPrefab != null;
         GameObject model = null;

         if (modelLoaded)
         {
            // Только чистый визуальный префаб: без AvatarFacade, физического драйвера и лишних коллайдеров.
            model = Instantiate(visualPrefab, transform, false);
            model.name = "AngelVisual";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            foreach (AvatarAnimationBridge nestedBridge in model.GetComponentsInChildren<AvatarAnimationBridge>(true))
               nestedBridge.enabled = false;

            Animator animator = model.GetComponentInChildren<Animator>();
            if (animator != null)
            {
               _animator = animator;
               // Мост в режиме NPC сам считает скорость по перемещению модели: стойка/ходьба/бег без ключей.
               _animBridge = gameObject.AddComponent<AvatarAnimationBridge>();
               _animBridge.AutoDetectJumpLand = false;
               _animBridge.SetAnimator(animator);
               AlignAnimatorToActorRoot(model);
            }
         }
         else
         {
            // Запасной простой силуэт, если префаб модели не найден в Resources.
            GameObject bodyGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bodyGo.name = "VisualBody";
            Destroy(bodyGo.GetComponent<Collider>());
            bodyGo.transform.SetParent(transform, false);
            bodyGo.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            bodyGo.transform.localScale = new Vector3(0.85f, 1.35f, 0.85f);
            SetUnlitColor(bodyGo, new Color(0.55f, 0.9f, 1f, 1f));
            CreateWing(-0.65f, 22f);
            CreateWing(0.65f, -22f);
            Debug.LogWarning("[GhostRunnerActor] GhostAngelVisual.prefab не найден — использован запасной капсульный визуал.");
         }

         // Золотой нимб над головой ангела (сохраняем наш фирменный маркер призрака).
         var haloGo = new GameObject("Halo");
         haloGo.transform.SetParent(transform, false);
         haloGo.transform.localPosition = new Vector3(0f, modelLoaded ? ComputeHaloHeight(model) : 1.85f, 0f);
         var line = haloGo.AddComponent<LineRenderer>();
         line.useWorldSpace = false;
         line.loop = true;
         line.positionCount = 24;
         line.startWidth = 0.12f;
         line.endWidth = 0.12f;
         Shader sh = Shader.Find("Sprites/Default");
         if (sh == null)
            sh = Shader.Find("Universal Render Pipeline/Unlit");
         line.material = new Material(sh) { color = new Color(1f, 0.85f, 0.25f, 1f) };
         for (int i = 0; i < 24; i++)
         {
            float a = i * Mathf.PI * 2f / 24f;
            line.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.55f, 0f, Mathf.Sin(a) * 0.55f));
         }
      }

      // В позиции записи и на фантоме используется один и тот же смысловой узел — Transform компонента Animator.
      // Сдвигаем внешний контейнер модели так, чтобы именно этот узел совпадал с рельсовой позицией актора.
      private void AlignAnimatorToActorRoot(GameObject model)
      {
         if (_animator == null || model == null)
            return;
         Vector3 animatorOffsetInModel = model.transform.InverseTransformPoint(_animator.transform.position);
         _animatorLiftFromVisualContainer = Mathf.Max(0f, -animatorOffsetInModel.y);
         model.transform.localPosition -= animatorOffsetInModel;
      }

      private float ComputeHaloHeight(GameObject model)
      {
         float topWorldY = float.NegativeInfinity;
         foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
         {
            if (renderer is ParticleSystemRenderer || renderer is LineRenderer || renderer is TrailRenderer)
               continue;
            topWorldY = Mathf.Max(topWorldY, renderer.bounds.max.y);
         }
         return float.IsNegativeInfinity(topWorldY) ? 1.85f : (topWorldY - transform.position.y) + 0.25f;
      }

      private void CreateWing(float xOffset, float zAngle)
      {
         GameObject wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
         wing.name = "Wing";
         Destroy(wing.GetComponent<Collider>());
         wing.transform.SetParent(transform, false);
         wing.transform.localPosition = new Vector3(xOffset, 0.2f, -0.25f);
         wing.transform.localRotation = Quaternion.Euler(0f, xOffset > 0 ? -25f : 25f, zAngle);
         wing.transform.localScale = new Vector3(0.12f, 0.75f, 0.55f);
         SetUnlitColor(wing, new Color(1f, 0.92f, 0.65f, 1f));
      }

      private static void SetUnlitColor(GameObject go, Color color)
      {
         var renderer = go.GetComponent<MeshRenderer>();
         if (renderer == null)
            return;

         Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
         if (sh == null)
            sh = Shader.Find("Sprites/Default");
         var mat = new Material(sh);
         if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", color);
         mat.color = color;
         renderer.material = mat;
      }
   }
}

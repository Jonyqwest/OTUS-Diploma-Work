using TwinWings.Contracts;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Bridges
{
   // Адаптер к контроллеру крыльев. Апгрейды применяются только к рантайм-клону BallCharacterConfig,
   // чтобы не изменять общий ассет в проекте и не переносить уровни между заездами напрямую.
   public sealed class WingsFlightBridge : MonoBehaviour, IWingsFlightBridge
   {
      [SerializeField] private AvatarFacade _avatar;

      private RunTimeConfigurator _configurator;
      private BallCharacterConfig _runtimeConfig;
      private Rigidbody _body;
      private WingTuningData _baseTuning;
      private bool _controlEnabled = true;

      private void Awake()
      {
         EnsureRuntimeConfig();
      }

      private void OnDestroy()
      {
         if (_runtimeConfig != null)
            Object.Destroy(_runtimeConfig);
      }

      public void BindAvatar(AvatarFacade avatar)
      {
         _avatar = avatar;
         EnsureRuntimeConfig();
      }

      public Vector3 Position => Body != null ? Body.position : (_avatar != null ? _avatar.transform.position : transform.position);

      public Quaternion Rotation => Body != null ? Body.rotation : (_avatar != null ? _avatar.transform.rotation : transform.rotation);

      public float Speed => Body != null ? Body.linearVelocity.magnitude : 0f;

      public WingTuningData BaseTuning
      {
         get
         {
            EnsureRuntimeConfig();
            return _baseTuning != null ? _baseTuning : new WingTuningData();
         }
      }

      public void ApplyTuning(WingTuningData tuning)
      {
         if (tuning == null)
            return;

         EnsureRuntimeConfig();
         if (_runtimeConfig == null)
            return;

         _runtimeConfig.maxRunSpeed = tuning.MaxRunSpeed;
         _runtimeConfig.maxFlySpeed = tuning.MaxFlySpeed;
         _runtimeConfig.flightTimeToMaxSpeed = tuning.FlightTimeToMaxSpeed;
         _runtimeConfig.steeringSpeed = tuning.SteeringSpeed;

         if (_configurator != null)
            _configurator.ApplyRigidbodySettings();
      }

      public void SetControlEnabled(bool enabled)
      {
         _controlEnabled = enabled;
         Component driver = GetDriver();
         if (driver == null)
            return;

         InputRouter router = driver.GetComponent<InputRouter>();
         if (router != null)
            router.enabled = enabled;
      }

      public void Teleport(Vector3 position, Quaternion rotation)
      {
         if (Body != null)
         {
            Body.position = position;
            Body.rotation = rotation;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
         }

         Transform target = GetDriver() != null ? GetDriver().transform : (_avatar != null ? _avatar.transform : transform);
         target.SetPositionAndRotation(position, rotation);
      }

      private Rigidbody Body
      {
         get
         {
            Component driver = GetDriver();
            if (driver != null)
            {
               Rigidbody found = driver.GetComponentInChildren<Rigidbody>();
               if (found != null)
                  _body = found;
            }

            return _body;
         }
      }

      private Component GetDriver() => _avatar != null && _avatar.Driver != null ? _avatar.Driver as Component : null;

      private void EnsureRuntimeConfig()
      {
         Component driver = GetDriver();
         if (driver == null)
            return;

         RunTimeConfigurator cfg = driver.GetComponent<RunTimeConfigurator>();
         if (cfg == null || cfg.characterConfig == null)
            return;

         // Если у нас уже клон этого источника — повторно его не клонируем и базу не перезаписываем.
         if (ReferenceEquals(_configurator, cfg) && _runtimeConfig != null && ReferenceEquals(cfg.characterConfig, _runtimeConfig))
            return;

         _configurator = cfg;
         _baseTuning = new WingTuningData
         {
            MaxRunSpeed = cfg.characterConfig.maxRunSpeed,
            MaxFlySpeed = cfg.characterConfig.maxFlySpeed,
            FlightTimeToMaxSpeed = cfg.characterConfig.flightTimeToMaxSpeed,
            SteeringSpeed = cfg.characterConfig.steeringSpeed,
         };

         if (_runtimeConfig != null)
            Object.Destroy(_runtimeConfig);

         _runtimeConfig = Instantiate(cfg.characterConfig);
         cfg.characterConfig = _runtimeConfig;
         ApplyTuning(_baseTuning);
      }
   }
}

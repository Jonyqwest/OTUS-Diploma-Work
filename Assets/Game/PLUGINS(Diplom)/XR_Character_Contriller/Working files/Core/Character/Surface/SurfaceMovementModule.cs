using Core.Character.Controllers;
using UnityEngine;

namespace Core.Character.Surface
{
   internal sealed class SurfaceMovementModule
   {
      private struct SurfaceResolution
      {
         public SurfaceType Type;
         public bool IsEnvironment;
      }

      private readonly BallCharacterController _controller;
      private readonly SurfaceContactTracker _contacts;
      private SurfaceMovementProfile _profile;
      private SurfaceSample _current = SurfaceSample.Default;
      private SurfaceResolution _resolved;
      private float _sampleTimer;
      private bool _influenceActive;
      private bool _wasInEnvironment;
      private Collider _reactionGroundCollider;
      private bool _groundReactionPending;
      private bool _surfaceFlightActive;

      public SurfaceMovementModule(BallCharacterController controller, SurfaceContactTracker contacts)
      {
         _controller = controller;
         _contacts = contacts;
      }

      public SurfaceSample Current => _current;
      public float EffectiveSpeedMultiplier => _influenceActive ? _current.SpeedMultiplier : 1f;
      public float EffectiveAccelerationMultiplier => _influenceActive ? _current.AccelerationMultiplier : 1f;
      public float EffectiveBrakingMultiplier => _influenceActive ? _current.BrakingMultiplier : 1f;
      public float EffectiveSteeringMultiplier => _influenceActive ? _current.SteeringMultiplier : 1f;

      public void Tick(float dt)
      {
         _profile = _controller.SurfaceProfile;
         float interval = _profile != null ? Mathf.Max(0.02f, _profile.SampleInterval) : 0.1f;
         _sampleTimer -= dt;
         if (_sampleTimer <= 0f)
         {
            _sampleTimer = interval;
            _resolved = Resolve();
         }

         if (!_controller.IsFlying)
         {
            _surfaceFlightActive = false;
         }
         else if (_surfaceFlightActive)
         {
            bool touchesGround = _controller.IsGrounded ||
                                 (_contacts != null && _contacts.GroundCollider != null);
            if (touchesGround && Resolve(true).Type != SurfaceType.Cloud)
            {
               _controller.ExitSurfaceFlight();
               _surfaceFlightActive = false;
            }
         }

         bool groundContact = _controller.IsGrounded && !_controller.IsFlying;
         Collider groundCollider = groundContact && _contacts != null
            ? _contacts.GroundCollider
            : null;

         if (groundCollider != _reactionGroundCollider)
         {
            _reactionGroundCollider = groundCollider;
            _groundReactionPending = groundCollider != null;
            if (_groundReactionPending)
            {
               // Приземление и переход между плитами без отрыва обрабатываем сразу.
               _resolved = Resolve();
               _sampleTimer = interval;
            }
         }

         // В первый кадр приземления JumpPhase ещё может быть Falling: обычный
         // вход в полёт тогда отклоняется. Повторяем реакцию на этом же контакте,
         // пока контроллер не завершит приземление и не примет её.
         if (_groundReactionPending && TryReact(_resolved.Type))
            _groundReactionPending = false;

         if (_resolved.IsEnvironment && !_wasInEnvironment)
            TryReact(_resolved.Type);
         _wasInEnvironment = _resolved.IsEnvironment;

         SurfaceMovementRule rule = _profile != null
            ? _profile.GetRule(_resolved.Type)
            : SurfaceMovementRule.CreateDefault(_resolved.Type);

         bool applyInfluence = groundContact || _resolved.IsEnvironment;
         _influenceActive = applyInfluence;
         SurfaceMovementRule target = applyInfluence
            ? rule
            : SurfaceMovementRule.CreateDefault(SurfaceType.Unknown);

         float smoothTime = _profile != null ? Mathf.Max(0.01f, _profile.MultiplierSmoothTime) : 0.2f;
         float blend = 1f - Mathf.Exp(-Mathf.Max(0f, dt) / smoothTime);
         _current = new SurfaceSample(
            _resolved.Type,
            Mathf.Max(0f, Mathf.Lerp(_current.SpeedMultiplier, target.SpeedMultiplier, blend)),
            Mathf.Max(0f, Mathf.Lerp(_current.AccelerationMultiplier, target.AccelerationMultiplier, blend)),
            Mathf.Max(0f, Mathf.Lerp(_current.BrakingMultiplier, target.BrakingMultiplier, blend)),
            Mathf.Max(0f, Mathf.Lerp(_current.SteeringMultiplier, target.SteeringMultiplier, blend)));
      }

      private SurfaceResolution Resolve(bool includeFlyingGroundContact = false)
      {
         Vector3 position = _controller.Rigidbody != null
            ? _controller.Rigidbody.position
            : _controller.transform.position;

         SurfaceZone bestZone = null;
         var zones = SurfaceZone.Active;
         for (int i = 0; i < zones.Count; i++)
         {
            SurfaceZone zone = zones[i];
            if (zone != null && zone.Contains(position) &&
                (bestZone == null || zone.Priority > bestZone.Priority))
            {
               bestZone = zone;
            }
         }

         if (bestZone != null)
            return new SurfaceResolution { Type = bestZone.Type, IsEnvironment = bestZone.IsEnvironmentVolume };

         Collider groundCollider = (includeFlyingGroundContact || _controller.IsGrounded) && _contacts != null
            ? _contacts.GroundCollider
            : null;
         if (groundCollider != null)
         {
            SurfaceTag tag = groundCollider.GetComponentInParent<SurfaceTag>();
            if (tag != null)
               return new SurfaceResolution { Type = tag.Type, IsEnvironment = false };
         }

         if (SurfaceMapStore.TrySample(position, out SurfaceType mapType))
            return new SurfaceResolution { Type = mapType, IsEnvironment = false };

         return new SurfaceResolution { Type = SurfaceType.Unknown, IsEnvironment = false };
      }

      private bool TryReact(SurfaceType type)
      {
         SurfaceReaction reaction = _profile != null
            ? _profile.GetRule(type).Reaction
            : SurfaceMovementRule.CreateDefault(type).Reaction;

         switch (reaction)
         {
            case SurfaceReaction.EnterFlight:
               if (!_controller.TryEnterSurfaceFlight())
                  return false;
               _surfaceFlightActive = true;
               return true;
            case SurfaceReaction.EnterSwim:
               _controller.NotifySwimRequested();
               return true;
            default:
               return true;
         }
      }
   }
}

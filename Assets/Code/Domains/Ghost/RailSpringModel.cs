using UnityEngine;

namespace TwinWings.Domains.Ghost
{
   public interface IRailSpringModel
   {
      Vector3 Offset { get; }
      Vector3 OffsetVelocity { get; }

      void ApplyPush(Vector3 pushVelocityDelta);
      void Tick(float raceDeltaTime);
      void Reset();
      Vector3 ComposePosition(Vector3 railPosition);
   }

   // Пружинно-демпферная модель отклонения от линии плеера (рельса):
   // F = -k * offset - c * velocity. Чем больше отклонение, тем сильнее тяга обратно на рельс.
   // Рельс движется независимо (плеером), а отклонение интегрируется отдельно и ограничено поводком maxOffset.
   public sealed class RailSpringModel : IRailSpringModel
   {
      private const float MaxIntegrationSubstep = 0.02f;

      private readonly float _stiffness;
      private readonly float _damping;
      private readonly float _maxOffset;
      private readonly float _maxVelocity;

      public Vector3 Offset { get; private set; }
      public Vector3 OffsetVelocity { get; private set; }

      public RailSpringModel(float stiffness, float damping, float maxOffset, float maxVelocity = 80f)
      {
         _stiffness = Mathf.Max(0.01f, stiffness);
         _damping = Mathf.Max(0f, damping);
         _maxOffset = Mathf.Max(0.1f, maxOffset);
         _maxVelocity = Mathf.Max(1f, maxVelocity);
      }

      public void ApplyPush(Vector3 pushVelocityDelta)
      {
         OffsetVelocity += pushVelocityDelta;
         float mag = OffsetVelocity.magnitude;
         if (mag > _maxVelocity)
            OffsetVelocity = OffsetVelocity * (_maxVelocity / mag);
      }

      public void Tick(float raceDeltaTime)
      {
         if (raceDeltaTime <= 0f)
            return;

         // Подшаги интегрирования гарантируют устойчивость пружины даже на длинном кадре (лаге).
         int steps = Mathf.CeilToInt(raceDeltaTime / MaxIntegrationSubstep);
         if (steps < 1)
            steps = 1;
         float dt = raceDeltaTime / steps;

         Vector3 offset = Offset;
         Vector3 velocity = OffsetVelocity;

         for (int i = 0; i < steps; i++)
         {
            Vector3 accel = -_stiffness * offset - _damping * velocity;
            velocity += accel * dt;
            offset += velocity * dt;

            // Поводок: отклонение от линии записи не может быть больше maxOffset.
            float mag = offset.magnitude;
            if (mag > _maxOffset)
            {
               Vector3 dir = offset / mag;
               offset = dir * _maxOffset;
               // Гасим составляющую скорости, которая тянет ещё дальше от рельса.
               float outwardSpeed = Vector3.Dot(velocity, dir);
               if (outwardSpeed > 0f)
                  velocity -= dir * outwardSpeed;
            }
         }

         Offset = offset;
         OffsetVelocity = velocity;
      }

      public void Reset()
      {
         Offset = Vector3.zero;
         OffsetVelocity = Vector3.zero;
      }

      public Vector3 ComposePosition(Vector3 railPosition) => railPosition + Offset;
   }
}

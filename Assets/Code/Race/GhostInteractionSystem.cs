using System.Collections.Generic;
using Core.Character.Controllers;
using TwinWings.Domains.Ghost;
using UnityEngine;

namespace TwinWings.Race
{
   // Настройки копируются из Inspector-секции RaceSessionRunner перед каждым проходом:
   // поведение при изменении параметров во время игры не отличается от прежнего.
   public struct GhostInteractionSettings
   {
      public bool ghostBodiesIgnorePlayerPhysics;
      public float playerPushRadius;
      public float playerPushStrengthPerSecond;
      public float ghostPushOnPlayerPerSecond;
      public float maxCrowdPushOnPlayerPerSecond;
      public float ghostContactRadius;
      public bool enableGhostSlideAttacks;
      public float ghostSlideAttackChancePerSecond;
      public float ghostSlideAttackDuration;
      public float ghostSlideAttackCooldown;
      public float ghostSlideHitRadius;
      public float ghostPairSlideHitRadius;
      public float playerSlideHitRadius;
   }

   // Взаимодействия толпы: подкаты игрока и фантомов, сравнение скоростей и мягкое взаимное давление.
   // Класс не хранит состояние кадра и не зависит от жизненного цикла RaceSessionRunner.
   public sealed class GhostInteractionSystem
   {
      public void TickRunning(float dt, in GhostInteractionSettings settings,
         IReadOnlyList<GhostRunnerActor> ghosts, Rigidbody playerRigidbody, BallCharacterController playerBall)
      {
         CheckGhostAttackStarts(dt, settings, ghosts, playerBall, playerRigidbody);
         CheckPlayerSlideAgainstGhosts(settings, ghosts, playerBall, playerRigidbody);
         ApplyPlayerProximityPush(dt, settings, ghosts, playerRigidbody);
         CheckGhostSlidePairs(settings, ghosts);
         CheckGhostSlidesAgainstPlayer(settings, ghosts, playerBall, playerRigidbody);
      }

      public void ApplyPressureOnPlayer(float dt, in GhostInteractionSettings settings,
         IReadOnlyList<GhostRunnerActor> ghosts, Rigidbody playerRigidbody)
      {
         // В жёстком режиме (ghostBodiesIgnorePlayerPhysics=false) давление уже передаёт PhysX — дважды не добавляем.
         if (!settings.ghostBodiesIgnorePlayerPhysics || playerRigidbody == null || dt <= 0f ||
             settings.ghostPushOnPlayerPerSecond <= 0f)
            return;

         Vector3 playerCenter = playerRigidbody.position;
         float radius = Mathf.Max(0.5f, settings.ghostContactRadius);
         Vector3 accumulatedPush = Vector3.zero;
         foreach (GhostRunnerActor ghost in ghosts)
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
            accumulatedPush += direction * (overlap * settings.ghostPushOnPlayerPerSecond * dt);
         }

         float maxDelta = Mathf.Max(0f, settings.maxCrowdPushOnPlayerPerSecond) * dt;
         if (maxDelta > 0f && accumulatedPush.sqrMagnitude > maxDelta * maxDelta)
            accumulatedPush = accumulatedPush.normalized * maxDelta;

         Vector3 velocity = playerRigidbody.linearVelocity;
         playerRigidbody.linearVelocity = new Vector3(
            velocity.x + accumulatedPush.x, velocity.y, velocity.z + accumulatedPush.z);
      }

      private static void CheckPlayerSlideAgainstGhosts(in GhostInteractionSettings settings,
         IReadOnlyList<GhostRunnerActor> ghosts, BallCharacterController playerBall, Rigidbody playerRigidbody)
      {
         if (playerBall == null || !playerBall.IsSliding)
            return;

         Vector3 playerCenter = playerRigidbody != null ? playerRigidbody.position : playerBall.transform.position;
         float radiusSqr = Mathf.Max(0.5f, settings.playerSlideHitRadius);
         radiusSqr *= radiusSqr;

         foreach (GhostRunnerActor ghost in ghosts)
         {
            if (ghost == null || ghost.Player == null || ghost.Player.IsPaused)
               continue;

            Vector3 d = ghost.transform.position - playerCenter;
            float horizontalSqr = d.x * d.x + d.z * d.z;
            if (horizontalSqr <= radiusSqr && Mathf.Abs(d.y) <= 2.6f)
               ghost.TryTriggerSlideKnockDown(playerBall);
         }
      }

      private static void CheckGhostAttackStarts(float dt, in GhostInteractionSettings settings,
         IReadOnlyList<GhostRunnerActor> ghosts, BallCharacterController playerBall, Rigidbody playerRigidbody)
      {
         if (!settings.enableGhostSlideAttacks || playerBall == null || playerBall.IsSlipping || dt <= 0f)
            return;

         Vector3 playerCenter = playerRigidbody != null ? playerRigidbody.position : playerBall.transform.position;
         float probability = 1f - Mathf.Exp(-Mathf.Max(0f, settings.ghostSlideAttackChancePerSecond) * dt);
         foreach (GhostRunnerActor ghost in ghosts)
         {
            if (ghost == null || ghost.HasCrossedFinishTrigger ||
                !IsInSlideContact(ghost.transform.position, playerCenter, settings.ghostSlideHitRadius))
               continue;
            if (Random.value > probability)
               continue;

            ghost.TryStartSlideAttack(settings.ghostSlideAttackDuration, settings.ghostSlideAttackCooldown);
         }
      }

      private static void CheckGhostSlidePairs(in GhostInteractionSettings settings,
         IReadOnlyList<GhostRunnerActor> ghosts)
      {
         for (int i = 0; i < ghosts.Count; i++)
         {
            GhostRunnerActor a = ghosts[i];
            if (a == null || a.HasCrossedFinishTrigger || a.Player == null || a.Player.IsPaused)
               continue;

            for (int j = i + 1; j < ghosts.Count; j++)
            {
               GhostRunnerActor b = ghosts[j];
               if (b == null || b.HasCrossedFinishTrigger || b.Player == null || b.Player.IsPaused)
                  continue;
               if (!a.IsSliding && !b.IsSliding)
                  continue;
               if (!IsInSlideContact(a.transform.position, b.transform.position, settings.ghostPairSlideHitRadius))
                  continue;

               // Для пары фантомов равные скорости разыгрываются один раз случайно на это столкновение.
               bool aWinsTie = Random.value < 0.5f;
               SlideMeleeResult result = SlideMeleeRules.Resolve(a.IsSliding, a.PlanarSpeed,
                  b.IsSliding, b.PlanarSpeed, aWinsTie);
               if (result == SlideMeleeResult.AttackerWins)
                  b.TryTriggerSlideKnockDown(a.transform.position, a.IsSliding, a.PlanarSpeed, aWinsTie);
               else if (result == SlideMeleeResult.VictimWins)
                  a.TryTriggerSlideKnockDown(b.transform.position, b.IsSliding, b.PlanarSpeed, !aWinsTie);
            }
         }
      }

      private static void CheckGhostSlidesAgainstPlayer(in GhostInteractionSettings settings,
         IReadOnlyList<GhostRunnerActor> ghosts, BallCharacterController playerBall, Rigidbody playerRigidbody)
      {
         if (playerBall == null || playerBall.IsSlipping)
            return;

         Vector3 playerCenter = playerRigidbody != null ? playerRigidbody.position : playerBall.transform.position;
         foreach (GhostRunnerActor ghost in ghosts)
         {
            if (playerBall.IsSlipping)
               break;
            if (ghost == null || !ghost.IsSliding || !ghost.CanContactPlayer || ghost.HasCrossedFinishTrigger)
               continue;
            if (!IsInSlideContact(ghost.transform.position, playerCenter, settings.ghostSlideHitRadius))
               continue;

            Vector3 playerVelocity = playerRigidbody != null ? playerRigidbody.linearVelocity : Vector3.zero;
            float playerSpeed = SlideMeleeRules.PlanarSpeed(playerVelocity);
            // Случай source=фантом: false на ничьей означает победу victim=Хары.
            if (SlideMeleeRules.Resolve(true, ghost.PlanarSpeed, playerBall.IsSliding, playerSpeed, false)
                != SlideMeleeResult.AttackerWins)
               continue;

            playerBall.TriggerSlip();
            ghost.NotifyPlayerSlideContact(settings.ghostSlideAttackCooldown);
            Debug.Log($"[SlideHit] Подкат фантома {ghost.DisplayName} сбил Хару " +
                      $"(скорости {ghost.PlanarSpeed:F1} против {playerSpeed:F1} м/с).");
         }
      }

      private static void ApplyPlayerProximityPush(float dt, in GhostInteractionSettings settings,
         IReadOnlyList<GhostRunnerActor> ghosts, Rigidbody playerRigidbody)
      {
         if (playerRigidbody == null || dt <= 0f || settings.playerPushStrengthPerSecond <= 0f)
            return;

         Vector3 playerCenter = playerRigidbody.position;
         float radius = Mathf.Max(0.5f, settings.playerPushRadius);
         foreach (GhostRunnerActor ghost in ghosts)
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
            ghost.Push(away * (settings.playerPushStrengthPerSecond * strength * dt));
         }
      }

      private static bool IsInSlideContact(Vector3 a, Vector3 b, float radius)
      {
         Vector3 d = a - b;
         float r = Mathf.Max(0.5f, radius);
         return d.x * d.x + d.z * d.z <= r * r && Mathf.Abs(d.y) <= 2.6f;
      }
   }
}

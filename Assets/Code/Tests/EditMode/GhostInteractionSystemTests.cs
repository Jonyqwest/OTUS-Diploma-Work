using System.Collections.Generic;
using NUnit.Framework;
using TwinWings.Data;
using TwinWings.Domains.Ghost;
using TwinWings.Race;
using UnityEngine;

namespace TwinWings.Tests.EditMode
{
   public sealed class GhostInteractionSystemTests
   {
      [Test]
      public void SoftCrowdPressureIsCappedAndDisabledByPhysicsMode()
      {
         var playerGo = new GameObject("PlayerBodyForCrowdTest");
         Rigidbody body = playerGo.AddComponent<Rigidbody>();
         body.useGravity = false;
         var ghosts = new List<GhostRunnerActor>();
         try
         {
            for (int i = 0; i < 4; i++)
            {
               var record = new GhostTrackRecord
               {
                  duration = 2f,
                  frames =
                  {
                     new TrackPoseKey { time = 0f, position = Vector3.zero },
                     new TrackPoseKey { time = 2f, position = Vector3.forward }
                  }
               };
               GhostRunnerActor ghost = GhostRunnerActor.Create(record, i + 1, new Vector3(0.2f + i * 0.1f, 0f, 0f),
                  Quaternion.identity, null, 10f, 5f, 10f, 80f);
               ghosts.Add(ghost);
            }

            var settings = new GhostInteractionSettings
            {
               ghostBodiesIgnorePlayerPhysics = true,
               ghostPushOnPlayerPerSecond = 6f,
               maxCrowdPushOnPlayerPerSecond = 2f,
               ghostContactRadius = 2.1f,
            };

            var system = new GhostInteractionSystem();
            system.ApplyPressureOnPlayer(1f, settings, ghosts, body);

            Assert.That(body.linearVelocity.magnitude, Is.GreaterThan(0f));
            Assert.That(body.linearVelocity.magnitude, Is.LessThanOrEqualTo(2.0001f),
               "Суммарное давление толпы ограничено maxCrowdPushOnPlayerPerSecond");

            body.linearVelocity = Vector3.zero;
            settings.ghostBodiesIgnorePlayerPhysics = false;
            system.ApplyPressureOnPlayer(1f, settings, ghosts, body);
            Assert.That(body.linearVelocity, Is.EqualTo(Vector3.zero),
               "В физическом режиме мягкое давление не добавляется поверх PhysX");
         }
         finally
         {
            foreach (GhostRunnerActor ghost in ghosts)
               if (ghost != null) Object.DestroyImmediate(ghost.gameObject);
            Object.DestroyImmediate(playerGo);
         }
      }
   }
}

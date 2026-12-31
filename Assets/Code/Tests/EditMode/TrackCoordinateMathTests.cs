using NUnit.Framework;
using TwinWings.Data;
using TwinWings.Race;
using UnityEngine;

namespace TwinWings.Tests.EditMode
{
   public sealed class TrackCoordinateMathTests
   {
      [Test]
        public void StartLocalTrackMovesWithInstanceWithoutChangingAsset()
      {
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         track.coordinateSpace = TrackCoordinateSpace.StartLocal;
         track.trackId = "movable-test";
         track.checkpoints.Add(new TrackCheckpoint { order = 1, position = new Vector3(2f, 3f, 40f) });
         track.startGridPosition = Vector3.zero;
         track.startGridRotation = Quaternion.identity;
         track.startPositionInEnvironment = new Vector3(5f, 2f, -10f);
         track.startRotationInEnvironment = Quaternion.Euler(0f, 30f, 0f);

         // Префаб содержит только статическое окружение; START существует здесь только как данные ассета.
         var root = new GameObject("StaticEnvironment");
         root.transform.position = new Vector3(100f, 300f, -50f);
         TrackInstance instance = root.AddComponent<TrackInstance>();
         instance.Configure(track);

         Vector3 localPoint = track.checkpoints[0].position;
         Vector3 worldPoint = instance.ToWorld(localPoint);
         Vector3 expected = root.transform.position + track.startPositionInEnvironment +
            track.startRotationInEnvironment * localPoint;

         Assert.That(Vector3.Distance(worldPoint, expected), Is.LessThan(0.001f));
         Assert.That(Vector3.Distance(instance.ToLocal(worldPoint), localPoint), Is.LessThan(0.001f));
         Assert.That(track.checkpoints[0].position, Is.EqualTo(localPoint), "Экземпляр не должен переписывать ассет мировыми координатами");
         Assert.That(track.startGridPosition, Is.EqualTo(Vector3.zero));

         Object.DestroyImmediate(root);
         Object.DestroyImmediate(track);
      }

      [Test]
      public void LegacyWorldTrackIgnoresStartTransform()
      {
         var track = ScriptableObject.CreateInstance<TrackDefinition>();
         track.coordinateSpace = TrackCoordinateSpace.World;
         Vector3 storedWorldPoint = new Vector3(10f, 300f, 80f);

         Vector3 result = TrackCoordinateMath.ToWorld(track, storedWorldPoint,
            new Vector3(500f, 500f, 500f), Quaternion.Euler(0f, 75f, 0f));

         Assert.That(result, Is.EqualTo(storedWorldPoint));
         Object.DestroyImmediate(track);
      }
   }
}

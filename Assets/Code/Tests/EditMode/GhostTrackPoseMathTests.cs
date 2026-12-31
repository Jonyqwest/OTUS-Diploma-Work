using NUnit.Framework;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Tests.EditMode
{
   public sealed class GhostTrackPoseMathTests
   {
      [Test]
      public void SpawnLocalMakesOriginFrameZeroAndRoundTripsPose()
      {
         Vector3 originPosition = new Vector3(120f, 300f, -40f);
         Quaternion originRotation = Quaternion.Euler(0f, 37f, 0f);
         Vector3 worldPosition = originPosition + originRotation * new Vector3(3f, 2f, 25f);
         Quaternion worldRotation = originRotation * Quaternion.Euler(0f, -12f, 0f);

         GhostTrackPoseMath.ToLocal(GhostCoordinateSpace.SpawnLocal,
            originPosition, originRotation, originPosition, originRotation,
            out Vector3 firstPosition, out Quaternion firstRotation);
         GhostTrackPoseMath.ToLocal(GhostCoordinateSpace.SpawnLocal,
            worldPosition, worldRotation, originPosition, originRotation,
            out Vector3 localPosition, out Quaternion localRotation);
         GhostTrackPoseMath.ToWorld(GhostCoordinateSpace.SpawnLocal,
            localPosition, localRotation, originPosition, originRotation,
            out Vector3 restoredPosition, out Quaternion restoredRotation);

         Assert.That(firstPosition, Is.EqualTo(Vector3.zero));
         Assert.That(Quaternion.Angle(firstRotation, Quaternion.identity), Is.LessThan(0.001f));
         Assert.That(Vector3.Distance(restoredPosition, worldPosition), Is.LessThan(0.001f));
         Assert.That(Quaternion.Angle(restoredRotation, worldRotation), Is.LessThan(0.001f));
      }

      [Test]
      public void LegacyWorldPoseIsNeverTransformed()
      {
         Vector3 position = new Vector3(8f, 300f, 100f);
         Quaternion rotation = Quaternion.Euler(0f, 25f, 0f);

         GhostTrackPoseMath.ToWorld(GhostCoordinateSpace.World, position, rotation,
            new Vector3(999f, 999f, 999f), Quaternion.Euler(0f, 80f, 0f),
            out Vector3 worldPosition, out Quaternion worldRotation);

         Assert.That(worldPosition, Is.EqualTo(position));
         Assert.That(worldRotation, Is.EqualTo(rotation));
      }

      [Test]
      public void OldJsonWithoutCoordinateSpaceRemainsWorld()
      {
         const string oldJson = "{\"schemaVersion\":2,\"trackId\":\"legacy\",\"frames\":[]}";
         GhostTrackRecord record = JsonUtility.FromJson<GhostTrackRecord>(oldJson);
         Assert.That(record.coordinateSpace, Is.EqualTo(GhostCoordinateSpace.World));
      }
   }
}

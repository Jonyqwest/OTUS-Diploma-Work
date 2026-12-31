using UnityEngine;

namespace TwinWings.Data
{
   // Ассет трассы не знает, где стоит её экземпляр на Main.
   // Перевод в мир выполняется от мировых позиции и yaw конкретного START.
   public static class TrackCoordinateMath
   {
      public static Vector3 ToWorld(TrackDefinition track, Vector3 position,
         Vector3 startWorldPosition, Quaternion startWorldRotation)
      {
         if (track == null || track.coordinateSpace == TrackCoordinateSpace.World)
            return position;
         return startWorldPosition + startWorldRotation * position;
      }

      public static Quaternion ToWorldRotation(TrackDefinition track, Quaternion rotation,
         Quaternion startWorldRotation)
      {
         if (track == null || track.coordinateSpace == TrackCoordinateSpace.World)
            return rotation;
         return startWorldRotation * rotation;
      }

      public static Vector3 ToLocal(TrackDefinition track, Vector3 worldPosition,
         Vector3 startWorldPosition, Quaternion startWorldRotation)
      {
         if (track == null || track.coordinateSpace == TrackCoordinateSpace.World)
            return worldPosition;
         return Quaternion.Inverse(startWorldRotation) * (worldPosition - startWorldPosition);
      }

      public static Quaternion ToLocalRotation(TrackDefinition track, Quaternion worldRotation,
         Quaternion startWorldRotation)
      {
         if (track == null || track.coordinateSpace == TrackCoordinateSpace.World)
            return worldRotation;
         return Quaternion.Inverse(startWorldRotation) * worldRotation;
      }
   }
}

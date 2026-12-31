using UnityEngine;

namespace TwinWings.Data
{
   // Единое преобразование записи ↔ мир. World сохраняет старые файлы как есть,
   // SpawnLocal делает первый кадр нулём и позволяет переносить префаб трассы целиком.
   public static class GhostTrackPoseMath
   {
      public static void ToLocal(GhostCoordinateSpace space,
         Vector3 worldPosition, Quaternion worldRotation,
         Vector3 originPosition, Quaternion originRotation,
         out Vector3 localPosition, out Quaternion localRotation)
      {
         if (space == GhostCoordinateSpace.World)
         {
            localPosition = worldPosition;
            localRotation = worldRotation;
            return;
         }

         Quaternion inverseOrigin = Quaternion.Inverse(originRotation);
         localPosition = inverseOrigin * (worldPosition - originPosition);
         localRotation = inverseOrigin * worldRotation;
      }

      public static void ToWorld(GhostCoordinateSpace space,
         Vector3 localPosition, Quaternion localRotation,
         Vector3 originPosition, Quaternion originRotation,
         out Vector3 worldPosition, out Quaternion worldRotation)
      {
         if (space == GhostCoordinateSpace.World)
         {
            worldPosition = localPosition;
            worldRotation = localRotation;
            return;
         }

         worldPosition = originPosition + originRotation * localPosition;
         worldRotation = originRotation * localRotation;
      }
   }
}

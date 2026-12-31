using UnityEngine;

namespace TwinWings.Race
{
   // Непрерывная проверка пересечения финишной линии: отрезок за физический тик не может «проскочить» бокс.
   // Направление зачёта — из отрицательной половины локальной Z в положительную (по forward маркера).
   public static class FinishLineCrossingMath
   {
      public static bool TryGetCrossing(Vector3 previousPosition, Vector3 currentPosition,
         Vector3 finishPosition, Quaternion finishRotation, Vector3 finishBoxSize,
         out Vector3 crossingPoint, out float fraction)
      {
         crossingPoint = currentPosition;
         fraction = 0f;
         if (finishBoxSize.x <= 0f || finishBoxSize.y <= 0f || finishBoxSize.z <= 0f)
            return false;

         Quaternion inverseRotation = Quaternion.Inverse(finishRotation);
         Vector3 previousLocal = inverseRotation * (previousPosition - finishPosition);
         Vector3 currentLocal = inverseRotation * (currentPosition - finishPosition);

         if (previousLocal.z >= 0f || currentLocal.z < 0f)
            return false;

         float deltaZ = currentLocal.z - previousLocal.z;
         if (deltaZ <= 0.000001f)
            return false;

         fraction = Mathf.Clamp01(-previousLocal.z / deltaZ);
         Vector3 atCrossingLocal = Vector3.Lerp(previousLocal, currentLocal, fraction);
         float halfWidth = finishBoxSize.x * 0.5f;
         float halfHeight = finishBoxSize.y * 0.5f;

         if (Mathf.Abs(atCrossingLocal.x) > halfWidth || Mathf.Abs(atCrossingLocal.y) > halfHeight)
            return false;

         atCrossingLocal.z = 0f;
         crossingPoint = finishPosition + finishRotation * atCrossingLocal;
         return true;
      }
   }
}

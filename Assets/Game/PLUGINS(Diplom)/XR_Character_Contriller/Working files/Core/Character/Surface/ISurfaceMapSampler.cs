using UnityEngine;

namespace Core.Character.Surface
{
   public interface ISurfaceMapSampler
   {
      bool TrySampleType(Vector3 position, out SurfaceType type);
   }
}

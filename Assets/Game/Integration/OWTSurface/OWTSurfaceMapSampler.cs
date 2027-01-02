using Core.Character.Surface;
using UnityEngine;

namespace WorldTile.Surface
{
   public sealed class OWTSurfaceMapSampler : ISurfaceMapSampler
   {
      public bool TrySampleType(Vector3 position, out SurfaceType type)
      {
         byte zoom = TileStat.BaseZoom;
         WorldPosition wp = new WorldPosition().FromUnityPosition(position, zoom);

         int tileCount = 1 << zoom;
         int wrappedX = ((wp.tileX % tileCount) + tileCount) % tileCount;
         float uEast = Mathf.Clamp01(wp.localOffset.x);
         float vFromNorth = Mathf.Clamp01(1f - wp.localOffset.y);

         return SurfaceMapStore.TryReadTile(
            zoom,
            wrappedX,
            wp.tileY,
            uEast,
            vFromNorth,
            out type);
      }
   }

   public static class OWTSurfaceBootstrap
   {
      [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
      private static void Initialize()
      {
         SurfaceMapStore.SetSampler(new OWTSurfaceMapSampler());
      }
   }
}

using System.Collections.Generic;
using UnityEngine;

namespace Core.Character.Surface
{
   public static class SurfaceMapStore
   {
      private static readonly Dictionary<(int Zoom, int X, int Y), SurfaceTileData> Tiles =
         new Dictionary<(int Zoom, int X, int Y), SurfaceTileData>();

      private static ISurfaceMapSampler _sampler;

      public static void RegisterTile(SurfaceTileData data)
      {
         if (data != null)
            Tiles[(data.Zoom, data.X, data.Y)] = data;
      }

      public static bool RemoveTile(int zoom, int x, int y) =>
         Tiles.Remove((zoom, x, y));

      public static void SetSampler(ISurfaceMapSampler sampler) => _sampler = sampler;

      public static void ClearSampler(ISurfaceMapSampler sampler)
      {
         if (ReferenceEquals(_sampler, sampler))
            _sampler = null;
      }

      [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
      public static void ResetForNewSession()
      {
         Tiles.Clear();
         _sampler = null;
      }

      internal static bool TrySample(Vector3 position, out SurfaceType type)
      {
         if (_sampler != null)
            return _sampler.TrySampleType(position, out type);

         type = SurfaceType.Unknown;
         return false;
      }

      public static bool TryReadTile(
         int zoom,
         int x,
         int y,
         float uEast,
         float vFromNorth,
         out SurfaceType type)
      {
         if (Tiles.TryGetValue((zoom, x, y), out SurfaceTileData tile))
         {
            int ix = Mathf.Clamp(Mathf.FloorToInt(uEast * tile.Resolution), 0, tile.Resolution - 1);
            int iy = Mathf.Clamp(Mathf.FloorToInt(vFromNorth * tile.Resolution), 0, tile.Resolution - 1);
            type = tile.Types[iy * tile.Resolution + ix];
            return true;
         }

         type = SurfaceType.Unknown;
         return false;
      }
   }
}

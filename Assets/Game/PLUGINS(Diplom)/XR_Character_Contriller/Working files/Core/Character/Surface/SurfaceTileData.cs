using System;

namespace Core.Character.Surface
{
   public sealed class SurfaceTileData
   {
      public readonly int Zoom;
      public readonly int X;
      public readonly int Y;
      public readonly int Resolution;
      public readonly SurfaceType[] Types;

      public SurfaceTileData(int zoom, int x, int y, int resolution, SurfaceType[] types)
      {
         if (resolution <= 0)
            throw new ArgumentOutOfRangeException(nameof(resolution));
         if (types == null || types.Length != resolution * resolution)
            throw new ArgumentException("Surface type array size must match resolution squared.", nameof(types));

         Zoom = zoom;
         X = x;
         Y = y;
         Resolution = resolution;
         Types = types;
      }
   }
}

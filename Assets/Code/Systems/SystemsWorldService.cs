using System.Collections.Generic;

namespace TwinWings.Systems
{
   public interface IFrameClearable
   {
      void ClearFrame();
      void ClearAll();
   }

   public interface ISystemsWorldService
   {
      void Register(IFrameClearable clearable);
      void ClearFrame();
      void ClearAll();
   }

   // Замена ECS-мира: реестр шин, чьи факты живут один кадр.
   // ClearFrame вызывается на этапе Cleanup, ClearAll — при уничтожении фичи режима.
   public sealed class SystemsWorldService : ISystemsWorldService
   {
      private readonly List<IFrameClearable> _clearables = new();

      public void Register(IFrameClearable clearable)
      {
         if (!_clearables.Contains(clearable))
            _clearables.Add(clearable);
      }

      public void ClearFrame()
      {
         foreach (IFrameClearable clearable in _clearables)
            clearable.ClearFrame();
      }

      public void ClearAll()
      {
         foreach (IFrameClearable clearable in _clearables)
            clearable.ClearAll();
      }
   }
}

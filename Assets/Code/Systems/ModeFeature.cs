using System.Collections.Generic;
using Zenject;

namespace TwinWings.Systems
{
   // Корень режима: набор обычных C#-систем, тикаемых по этапам FrameStage.
   // Внешний ECS не используется; контракт жизненного цикла — как в каноне (Init/Tick/Destroy).
   public abstract class ModeFeature
   {
      private readonly ISystemsWorldService _world;
      private readonly IInstantiator _instantiator;
      private readonly List<Entry> _systems = new();
      private int _order;
      private bool _initialized;

      private struct Entry
      {
         public int Stage;
         public int Order;
         public IModeSystem System;
      }

      protected ModeFeature(ISystemsWorldService world, IInstantiator instantiator)
      {
         _world = world;
         _instantiator = instantiator;
      }

      protected abstract void Compose();

      public void AddSystem<T>(int stage) where T : class, IModeSystem
      {
         T system = _instantiator.Instantiate<T>();
         _systems.Add(new Entry { Stage = stage, Order = _order++, System = system });
      }

      public void AddModule<T>() where T : class, IFeatureModule
      {
         T module = _instantiator.Instantiate<T>();
         module.Install(this);
      }

      public void Init()
      {
         if (!_initialized)
         {
            Compose();
            // Сортировка по этапу, внутри этапа — в порядке добавления.
            _systems.Sort((a, b) => a.Stage != b.Stage ? a.Stage.CompareTo(b.Stage) : a.Order.CompareTo(b.Order));
            _initialized = true;
         }

         foreach (Entry entry in _systems)
            entry.System.Init();
      }

      public void Tick()
      {
         foreach (Entry entry in _systems)
            entry.System.Run();
      }

      public void Destroy()
      {
         for (int i = _systems.Count - 1; i >= 0; i--)
            _systems[i].System.Destroy();

         _systems.Clear();
         _initialized = false;
         _world.ClearAll();
      }
   }
}

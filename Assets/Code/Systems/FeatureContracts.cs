namespace TwinWings.Systems
{
   public interface IFeatureModule
   {
      void Install(ModeFeature feature);
   }

   public interface IModeSystem
   {
      void Init();
      void Run();
      void Destroy();
   }

   public abstract class ModeSystem : IModeSystem
   {
      public virtual void Init()
      {
      }

      public abstract void Run();

      public virtual void Destroy()
      {
      }
   }
}

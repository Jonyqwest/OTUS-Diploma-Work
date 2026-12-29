using TwinWings.Data;
using Cysharp.Threading.Tasks;

namespace TwinWings.Contracts
{
   public interface ISceneLoader
   {
      UniTask LoadAsync(string sceneName);
   }

   public interface ICurtainService
   {
      bool IsShown { get; }

      void Show();
      void Hide();
   }

   public interface IConfigService
   {
      GameConfig Game { get; }

      void Load();
   }

   public interface IProgressService
   {
      GameProgress Progress { get; set; }
   }

   public interface ISaveParticipant
   {
      void LoadProgress(GameProgress progress);
      void UpdateProgress(GameProgress progress);
   }

   public interface ISaveLoadService
   {
      bool HasSave { get; }

      void Load();
      void Save();
   }

   public interface IUIPresenter
   {
   }
}

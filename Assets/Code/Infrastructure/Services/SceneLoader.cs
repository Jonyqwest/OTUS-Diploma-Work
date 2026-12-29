using TwinWings.Contracts;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;

namespace TwinWings.Infrastructure
{
   public sealed class SceneLoader : ISceneLoader
   {
      public async UniTask LoadAsync(string sceneName)
      {
         await SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single).ToUniTask();
      }
   }
}

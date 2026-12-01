using Cysharp.Threading.Tasks;

namespace Multiplayer
{
    public interface IUnityServicesInitializer
    {
        UniTask EnsureInitializedAsync();
        bool IsReady();
    }
}
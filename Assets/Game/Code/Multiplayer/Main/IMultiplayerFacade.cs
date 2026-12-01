
using Cysharp.Threading.Tasks;

namespace Multiplayer
{
    public interface IMultiplayerFacade
    {
        string SessionCode { get; }

        bool IsInSession { get; }

        UniTask StartHostAsync();
        UniTask StartClientAsync(string sessionCode);
        UniTask LeaveAsync();
    }
}
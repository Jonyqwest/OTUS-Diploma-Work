using Cysharp.Threading.Tasks;
using System;

namespace Multiplayer
{
    public interface IUnityServicesInitializer
    {
        event Action OnInit;

        bool IsReady();
    }
}
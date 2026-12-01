using TMPro;
using Unity.Netcode;
using UnityEngine;
using Zenject;

namespace Multiplayer
{
    public class MultiplayerInstaller : MonoInstaller
    {
        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private NetworkObject _playerPrefab;
        [SerializeField] private LoggerView _loggerView;

        public override void InstallBindings()
        {
            Container.Bind<LoggerView>().FromInstance(_loggerView).AsSingle();
            Container.Bind<NetworkManager>().FromInstance(_networkManager).AsSingle();

            Container.Bind<NetworkObject>().WithId(KnownValues.ZenjectIds.Player).FromInstance(_playerPrefab).AsSingle();

            Container.Bind<IMultiplayerFacade>().To<MultiplayerFacade>().AsSingle();
            Container.BindInterfacesAndSelfTo<UnityServicesInitializer>().AsSingle();

            Container.BindInterfacesAndSelfTo<PlayerSpawnService>().AsSingle();
            Container.BindInterfacesAndSelfTo<InputService>().AsSingle();
        }
    }
}
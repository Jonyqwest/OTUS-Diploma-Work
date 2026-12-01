using System;
using Unity.Netcode;
using UnityEngine;
using Zenject;

namespace Multiplayer
{
    public class PlayerSpawnService : IInitializable, IDisposable
    {
        private NetworkObject _playerPrefab;
        private NetworkManager _manager;
        private DiContainer _container;
        private LoggerView _loggerView;

        public PlayerSpawnService(NetworkManager manager, [Inject(Id = KnownValues.ZenjectIds.Player)] NetworkObject playerPrefab, DiContainer container, LoggerView loggerView)
        {
            _manager = manager;
            _playerPrefab = playerPrefab;
            _container = container;
            _loggerView = loggerView;
        }

        public void Initialize()
        {
            _manager.PrefabHandler.AddHandler(_playerPrefab, new ZenjectNetworkPrefabHandler(_container, _playerPrefab));
            _manager.OnClientConnectedCallback += ClientConnect;
        }

        private void ClientConnect(ulong id)
        {
            CreatePlayer(id);
        }

        private void CreatePlayer(ulong clientID)
        {
            if (!_manager.IsServer) return;

            NetworkObject clone = GameObject.Instantiate(_playerPrefab);
            clone.SpawnAsPlayerObject(clientID);

            _container.InjectGameObject(clone.gameObject);

            _loggerView.SetMessage("Игрок создан");
        }

        public void Dispose()
        {
            _manager.PrefabHandler.RemoveHandler(_playerPrefab);
            _manager.OnClientConnectedCallback -= ClientConnect;
        }
    }
}
using System;
using Unity.Netcode;
using UnityEngine;
using Zenject;

namespace Multiplayer
{
    public class MultiplayerConnectService : IInitializable, IDisposable
    {
        private NetworkObject _playerPrefab;
        private NetworkManager _manager;
        private DiContainer _container;

        public MultiplayerConnectService(NetworkManager manager, [Inject(Id = KnownValues.ZenjectIds.Player)] NetworkObject playerPrefab, DiContainer container)
        {
            _manager = manager;
            _playerPrefab = playerPrefab;
            _container = container;
        }

        public void Initialize()
        {
            _manager.PrefabHandler.AddHandler(_playerPrefab, new InstantiateDIPrefabService(_container, _playerPrefab));
            _manager.OnClientConnectedCallback += ClientConnect;
        }

        private void ClientConnect(ulong id)
        {
            CreatePlayer(id);
        }

        private void CreatePlayer(ulong clientID)
        {
            if (!_manager.IsServer) return;

            var clone = GameObject.Instantiate(_playerPrefab);
            clone.SpawnAsPlayerObject(clientID);

            _container.InjectGameObject(clone.gameObject);

            Debug.Log("ИГРОК СОЗДАН");
        }

        public void Dispose()
        {
            _manager.PrefabHandler.RemoveHandler(_playerPrefab);
            _manager.OnClientConnectedCallback -= ClientConnect;
        }
    }
}
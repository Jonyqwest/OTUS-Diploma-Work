using Unity.Netcode;
using UnityEngine;
using Zenject;

namespace Multiplayer
{
    public class ZenjectNetworkPrefabHandler : INetworkPrefabInstanceHandler
    {
        private DiContainer _container;
        private NetworkObject _prefab;

        public ZenjectNetworkPrefabHandler(DiContainer container, NetworkObject prefab)
        {
            _container = container;
            _prefab = prefab;
        }

        public NetworkObject Instantiate(ulong ownerClientId, Vector3 position, Quaternion rotation)
        {
            var clone = GameObject.Instantiate(_prefab, position, rotation, null);
            _container.InjectGameObject(clone.gameObject);
            return clone;
        }

        public void Destroy(NetworkObject networkObject) =>
            GameObject.Destroy(networkObject.gameObject);
    }
}
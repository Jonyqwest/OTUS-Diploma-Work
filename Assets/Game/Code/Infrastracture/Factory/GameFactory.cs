using Code.Infrastracture.AssetManagment;
using UnityEngine;

namespace Code.Infrastracture.Factory
{
    public class GameFactory : IGameFactory
    {
        private readonly IAssets _assetProvider;

        public GameFactory(IAssets assetProvider)
        {
            _assetProvider = assetProvider;
        }

        public GameObject CreateHero()
        {
            Vector3 spawnPosition = ResolveInitialSpawnPosition();
            return CreateHero(spawnPosition);
        }

        public GameObject CreateHero(Vector3 at)
        {
            var prefab = _assetProvider.GetHeroPefab();
            if (prefab == null)
            {
                Debug.LogError("[GameFactory] Не удалось загрузить HeroPrefab!");
                return null;
            }

            return Object.Instantiate(prefab, at, Quaternion.identity);
        }

        private Vector3 ResolveInitialSpawnPosition()
        {
            // 1. Ищем объект PlayerINITPoint по имени на сцене
            GameObject initPoint = GameObject.Find("PlayerINITPoint") ?? GameObject.Find("InitialPoint");
            if (initPoint != null)
            {
                return initPoint.transform.position;
            }

            // 2. Если объект не найден — безопасный дефолт в центре
            return Vector3.zero;
        }
    }
}
using System;
using System.Threading;
using Core.Character.Spectator;
using Cysharp.Threading.Tasks;
using UnityEngine;
using WorldTile;

namespace Plugins.OpenWorldTile
{
    /// <summary>
    /// Главный фасад плагина Open World Tile.
    /// Вешается на корень префаба OWT_Facade рядом с WorldStartPosition.
    /// Управляет географической точкой старта, сообщает о готовности первого кольца мира (меши/высоты),
    /// вычисляет безопасную высоту спавна и транслирует координаты игрока для стриминга тайлов.
    /// </summary>
    [RequireComponent(typeof(WorldStartPosition))]
    public class OWTFacade : MonoBehaviour
    {
        public static OWTFacade Instance { get; private set; }

        [Header("References")]
        [SerializeField] private WorldStartPosition _startPosition;

        [Header("Target Tracking")]
        [Tooltip("Объект, за которым следит стриминг тайлов (персонаж или камера).")]
        [SerializeField] private Transform _trackedTarget;

        [Header("Spawn Settings")]
        [Tooltip("Слои земли для определения высоты спавна")]
        [SerializeField] private LayerMask _groundLayer = ~0;

        [Header("Status")]
        [SerializeField] private bool _isWorldReady = false;
        public bool IsWorldReady => _isWorldReady;

        public event Action OnWorldReady;

        private UniTaskCompletionSource _readyCompletionSource = new();

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            if (_startPosition == null)
            {
                _startPosition = GetComponent<WorldStartPosition>();
            }

            WorldEventHub.OnAllTileReady += HandleAllTilesReady;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            WorldEventHub.OnAllTileReady -= HandleAllTilesReady;
        }

        private void HandleAllTilesReady()
        {
            if (!_isWorldReady)
            {
                _isWorldReady = true;
                _readyCompletionSource.TrySetResult();
                OnWorldReady?.Invoke();
                Debug.Log("[OWTFacade] 🌍 Мир успешно сгенерирован и готов к старту гонки!");
            }
        }

        /// <summary>
        /// Позволяет задать географическую координату старта (широта, долгота) до старта генерации.
        /// Например: "-21.259158, 55.302866"
        /// </summary>
        public void SetGeoCoordinate(string geoCoord)
        {
            if (_startPosition != null && !string.IsNullOrWhiteSpace(geoCoord))
            {
                _startPosition.GeoCoord = geoCoord;
                _startPosition.isStartingGeoCoord = true;
            }
        }

        /// <summary>
        /// Текущие географические координаты стартовой точки.
        /// </summary>
        public string GetGeoCoordinate() => _startPosition != null ? _startPosition.GeoCoord : string.Empty;

        /// <summary>
        /// Асинхронное ожидание готовности стартовых тайлов мира (для мини-игры и стейт-машины).
        /// </summary>
        public async UniTask WaitUntilReadyAsync(CancellationToken ct = default)
        {
            if (_isWorldReady) return;
            await _readyCompletionSource.Task.AttachExternalCancellation(ct);
        }

        /// <summary>
        /// Возвращает стартовую точку спавна в центре мира (0, 0) с учетом высоты сгенерированного рельефа.
        /// </summary>
        public Vector3 GetSpawnPosition(float altitudeOffset = 1.0f)
        {
            float groundY = GroundHeightService.GetHeight(Vector3.zero, _groundLayer);
            return new Vector3(0f, groundY + altitudeOffset, 0f);
        }

        /// <summary>
        /// Назначает объект (персонаж / камеру), чьи координаты передаются в OWT для стриминга тайлов.
        /// </summary>
        public void SetTrackedTarget(Transform target)
        {
            _trackedTarget = target;
        }

        private void Update()
        {
            // Если цель не задана руками — пробуем взять активную камеру
            if (_trackedTarget == null)
            {
                if (UnityEngine.Camera.main != null && UnityEngine.Camera.main.isActiveAndEnabled)
                    _trackedTarget = UnityEngine.Camera.main.transform;
            }

            // Передаем координаты в OWT для стриминга тайлов вокруг игрока/камеры
            if (_trackedTarget != null)
            {
                OWT_PlayerPositionStatic.ChangePlayerWorldPosition(_trackedTarget.position);
            }
        }
    }
}
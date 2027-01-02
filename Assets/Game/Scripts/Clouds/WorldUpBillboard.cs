using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Game.Clouds
{
    /// <summary>
    /// Статический билборд для облачной картинки: смотрит на камеру, но сохраняет мировой верх
    /// и не повторяет крен HMD. Работает и в Play Mode, и в режиме редактирования сцены.
    /// </summary>
    [ExecuteAlways]
    public sealed class WorldUpBillboard : MonoBehaviour
    {
        [SerializeField] private Camera overrideCamera;
        [SerializeField] private float farDistance = 60f;
        [SerializeField] private float farUpdateInterval = 0.15f;

        private Renderer _renderer;
        private Camera _camera;
        private Vector3 _lastCameraPosition;
        private float _nextUpdateTime;
        private bool _forceUpdate = true;

        private void OnEnable()
        {
            _renderer = GetComponent<Renderer>();
            _forceUpdate = true;
        }

        private void LateUpdate()
        {
            if (_renderer == null)
                _renderer = GetComponent<Renderer>();

            // LODGroup управляет enabled самого Renderer: невидимые уровни пропускаем полностью.
            if (_renderer != null && !_renderer.enabled)
            {
                _forceUpdate = true;
                return;
            }

            Camera targetCamera = ResolveCamera();
            if (targetCamera == null)
                return;

            Vector3 cameraPosition = targetCamera.transform.position;
            Vector3 offsetFromCamera = cameraPosition - transform.position;
            if (offsetFromCamera.sqrMagnitude < 0.000001f)
                return;

            float now = Time.realtimeSinceStartup;
            bool cameraMoved = (cameraPosition - _lastCameraPosition).sqrMagnitude > 0.0001f;
            if (!_forceUpdate && !cameraMoved)
                return;

            float farDistanceSqr = Mathf.Max(0f, farDistance) * Mathf.Max(0f, farDistance);
            bool isFar = offsetFromCamera.sqrMagnitude > farDistanceSqr;
            if (isFar && !_forceUpdate && now < _nextUpdateTime)
                return;

            Quaternion targetRotation = Quaternion.LookRotation(-offsetFromCamera, Vector3.up);
            if (Quaternion.Angle(transform.rotation, targetRotation) > 0.01f)
                transform.rotation = targetRotation;

            _lastCameraPosition = cameraPosition;
            _nextUpdateTime = now + (isFar ? Mathf.Max(0.05f, farUpdateInterval) : 0f);
            _forceUpdate = false;
        }

        private Camera ResolveCamera()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                SceneView sceneView = SceneView.lastActiveSceneView;
                if (sceneView != null && sceneView.camera != null)
                    return sceneView.camera;
            }
#endif
            if (overrideCamera != null && overrideCamera.isActiveAndEnabled)
                return overrideCamera;

            if (_camera == null || !_camera.isActiveAndEnabled)
                _camera = Camera.main;
            return _camera;
        }
    }
}

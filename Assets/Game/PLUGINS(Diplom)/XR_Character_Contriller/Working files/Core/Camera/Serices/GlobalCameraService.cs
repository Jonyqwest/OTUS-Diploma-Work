using UnityEngine;

namespace Services.CameraService
{
    /// <summary>
    /// Вечный компонент глобальной камеры (DontDestroyOnLoad).
    /// Содержит физические камеры (Mono, VR, Stereo) и обеспечивает непрерывный рендеринг.
    /// </summary>
    public class GlobalCameraService : MonoBehaviour, ICameraService
    {
        public static GlobalCameraService Instance { get; private set; }

        [Header("Cameras")]
        [Tooltip("Основная моно-камера для ПК и мобильных устройств.")]
        [SerializeField] private Camera _cameraMono;

        [Tooltip("Камера для VR (OpenXR).")]
        [SerializeField] private Camera _cameraVR;

        [Tooltip("Стерео-камеры (для 3D-дисплеев).")]
        [SerializeField] private Camera _cameraStereoL;
        [SerializeField] private Camera _cameraStereoR;

        private ActiveDisplayMode _displayMode;
        private Camera _activeCamera;

        public Camera ActiveCamera => _activeCamera;
        public ActiveDisplayMode DisplayMode => _displayMode;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                InitializeDisplay();
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void InitializeDisplay()
        {
            // Определяем режим отображения по доступности оборудования
            if (DeviceDetectUtility.VrIsAvailable())
            {
                _displayMode = ActiveDisplayMode.VirtualReality;
                EnableOnlyCamera(_cameraVR);
                Debug.Log("[GlobalCameraService] 🥽 Инициализирован VR режим.");
            }
            else
            {
                _displayMode = ActiveDisplayMode.DesktopMono;
                EnableOnlyCamera(_cameraMono);
                Debug.Log("[GlobalCameraService] 🖥️ Инициализирован Desktop/Mobile Mono режим.");
            }
        }

        private void EnableOnlyCamera(Camera targetCamera)
        {
            _activeCamera = targetCamera;

            if (_cameraMono != null) _cameraMono.gameObject.SetActive(_cameraMono == targetCamera);
            if (_cameraVR != null) _cameraVR.gameObject.SetActive(_cameraVR == targetCamera);
            if (_cameraStereoL != null) _cameraStereoL.gameObject.SetActive(_cameraStereoL == targetCamera);
            if (_cameraStereoR != null) _cameraStereoR.gameObject.SetActive(_cameraStereoR == targetCamera);

            // Гарантируем тег MainCamera на активной камере для совместимости с Unity API
            if (_activeCamera != null)
            {
                _activeCamera.tag = "MainCamera";
            }
        }

        public void AttachTo(Transform parent, bool resetLocalTransform = true)
        {
            if (parent == null) return;

            transform.SetParent(parent);

            if (resetLocalTransform)
            {
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
                transform.localScale = Vector3.one;
            }
        }

        public void Detach()
        {
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }

        public void SetWorldTransform(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }
    }
}
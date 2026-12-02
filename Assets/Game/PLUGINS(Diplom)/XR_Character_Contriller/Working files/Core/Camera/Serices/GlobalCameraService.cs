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

        [Tooltip("Корневой объект VR-рига (XR_Interaction_Rig / XR Origin). Включает в себя камеру и контроллеры рук.")]
        [SerializeField] private GameObject _xrRigRoot;

        [Tooltip("Камера для VR (OpenXR CenterEye).")]
        [SerializeField] private Camera _cameraVR;

        [Tooltip("Стерео-камеры (для 3D-дисплеев).")]
        [SerializeField] private Camera _cameraStereoL;
        [SerializeField] private Camera _cameraStereoR;

        [SerializeField] private GameObject _vrRigPrefab;
        private CameraType _cameraType;
            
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
                ResolveReferences();
                InitializeDisplay();
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void ResolveReferences()
        {
            // Автопоиск CameraMono если не назначена
            if (_cameraMono == null)
            {
                foreach (var cam in GetComponentsInChildren<Camera>(true))
                {
                    if (cam.name.Contains("Mono"))
                    {
                        _cameraMono = cam;
                        break;
                    }
                }
            }

            // Автопоиск XR Rig и VR Camera
            if (_xrRigRoot == null)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.Contains("XR") || t.name.Contains("Origin"))
                    {
                        _xrRigRoot = t.gameObject;
                        break;
                    }
                }
            }

            if (_cameraVR == null && _xrRigRoot != null)
            {
                _cameraVR = _xrRigRoot.GetComponentInChildren<Camera>(true);
            }
        }

        private void InitializeDisplay()
        {
            // Определяем режим отображения по доступности оборудования
            if (DeviceDetectUtility.VrIsAvailable())
            {
                _displayMode = ActiveDisplayMode.VirtualReality;
                CreateVrCamera();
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

            bool isVR = (_displayMode == ActiveDisplayMode.VirtualReality);

            if (_cameraMono != null) _cameraMono.gameObject.SetActive(!isVR);
            
            // Включаем/выключаем весь XR Rig целиком (включая руки и интеракторы)
            if (_xrRigRoot != null)
            {
                _xrRigRoot.SetActive(isVR);
            }
            else if (_cameraVR != null)
            {
                _cameraVR.gameObject.SetActive(isVR);
            }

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
        
        
        private void CreateVrCamera(){
            // ШАГ 2: Создаем и регистрируем устройство ввода (Desktop или VR)
            if (DeviceDetectUtility.VrIsAvailable())
            {
                _cameraType = CameraType.Vr;

                // Если VR-риг еще не заспавнен и есть префаб — инстанциируем его под HeadPivot/Arm!
                if (_cameraVR == null && _vrRigPrefab != null)
                {
                    var vrRigInstance = Instantiate(_vrRigPrefab);
                    vrRigInstance.transform.SetParent(transform);
                    vrRigInstance.SetActive(true);
                    _cameraVR = vrRigInstance.GetComponentInChildren<Camera>();
                }
            }
        }
    }
}
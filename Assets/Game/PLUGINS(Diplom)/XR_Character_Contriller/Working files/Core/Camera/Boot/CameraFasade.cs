using System.Collections;
using Services.CameraService;
using Core.Camera;
using Core.Character.Capsule;
using UnityEngine;

public class CameraFasade : MonoBehaviour
{
    public Transform playerHead;
    public CameraRig rig;
    public CamConfigurator camConfigurator;
    
    CameraSystem cam;
    private CameraType _cameraType;
    DesktopCameraDevice desktop;
    OpenXRCameraDevice vrDevice;

    public bool IsThirdPerson => isThirdPerson;
    bool isThirdPerson;
    private bool _isInitialized = false;
    private Coroutine _transitionCoroutine;
    private IControllable _currentUnit;

    [Header("Optional VR Module")]
    [Tooltip("Префаб XR Rig (интеракторы, контроллеры рук, VR-камера). Спавнится ТОЛЬКО если обнаружен VR-шлем!")]
    [SerializeField] private GameObject _vrRigPrefab;
    
    void Awake()
    {
        EnsureInitialized();
    }

    void Start()
    {
        EnsureInitialized();
    }

    public void EnsureInitialized()
    {
        if (_isInitialized && cam != null) return;
        _isInitialized = true;

        if (rig == null)
        {
            Debug.LogError("[CameraFasade] rig не назначен!");
            return;
        }

        cam = new CameraSystem(rig);

        // ШАГ 1: Подключаем вечную глобальную камеру к нашей оптической точке rig.Arm!
        var globalCamera = GlobalCameraService.Instance ?? FindAnyObjectByType<GlobalCameraService>();
        if (globalCamera != null && rig.Arm != null)
        {
            globalCamera.AttachTo(rig.Arm, resetLocalTransform: true);

            // Передаем ссылку на активную камеру в CameraRig
            if (globalCamera.DisplayMode == ActiveDisplayMode.VirtualReality)
                rig.CameraVR = globalCamera.ActiveCamera;
            else
                rig.CameraMono = globalCamera.ActiveCamera;

            Debug.Log("[CameraFasade] 🎥 Глобальная камера успешно подключена к контроллереру!");
        }
        
        // ШАГ 2: Создаем и регистрируем устройство ввода (Desktop или VR)
        if (DeviceDetectUtility.VrIsAvailable())
        {
            _cameraType = CameraType.Vr;

            // Если VR-риг еще не заспавнен и есть префаб — инстанциируем его под HeadPivot/Arm!
            if (rig.CameraVR == null && _vrRigPrefab != null)
            {
                var vrRigInstance = Instantiate(_vrRigPrefab, rig.headPivot);
                rig.CameraVR = vrRigInstance.GetComponentInChildren<Camera>();
            }

            if (rig.CameraVR != null)
            {
                vrDevice = new OpenXRCameraDevice(rig.CameraVR.transform);
                cam.SetDevice(vrDevice);
                rig.MovementPivot.GetComponent<MovementPivotController>().SetDevice(vrDevice);
            }
        }
        else
        {
            // Чистый Desktop-режим без создания каких-либо VR-объектов!
            _cameraType = CameraType.Desktop;
            desktop = new DesktopCameraDevice();
            cam.SetDevice(desktop);
            rig.MovementPivot.GetComponent<MovementPivotController>().SetDevice(desktop);
        }

        // ШАГ 3: Передаем конфигурацию настроек
        cam.InitConfig(camConfigurator);

        // ШАГ 4: Теперь включаем режим камеры (все настройки и девайсы уже готовы!)
        if (_cameraType == CameraType.Vr)
        {
            SetViewMode(CameraViewMode.FirstPerson);
        }
        else
        {
            SetViewMode(CameraViewMode.ThirdPerson);
        }

        CheckCamerasEnabled(_cameraType);
    }
    
    /// <summary>
    /// Перенацеливает камеру на юнит с поддержкой кинематографичного перелета и запоминанием режима.
    /// </summary>
    public void SwitchUnitTarget(IControllable unit, float flightDuration = 0.8f)
    {
        EnsureInitialized();
        if (unit == null || cam == null) return;

        _currentUnit = unit;
        Transform target = unit.CameraTarget;
        CameraViewMode savedMode = unit.CurrentViewMode;

        if (_transitionCoroutine != null)
        {
            StopCoroutine(_transitionCoroutine);
            _transitionCoroutine = null;
        }

        _transitionCoroutine = StartCoroutine(TransitionToTargetCoroutine(target, savedMode, flightDuration));
    }

    private IEnumerator TransitionToTargetCoroutine(Transform target, CameraViewMode finalMode, float flightDuration)
    {
        playerHead = target;

        // Включаем 3-е лицо для красивого подлета сверху/сзади
        SetViewMode(CameraViewMode.ThirdPerson);

        if (finalMode == CameraViewMode.FirstPerson)
        {
            yield return new WaitForSeconds(flightDuration);

            // Мягко ныряем в вид от первого лица
            SetViewMode(CameraViewMode.FirstPerson);
        }

        _transitionCoroutine = null;
    }

    /// <summary>
    /// Прямая установка режима камеры.
    /// </summary>
    public void SetViewMode(CameraViewMode mode)
    {
        EnsureInitialized();
        isThirdPerson = (mode == CameraViewMode.ThirdPerson);

        ICameraMode camMode = isThirdPerson ? (ICameraMode)new ThirdPersonMode() : new FirstPersonMode();
        cam.SetMode(camMode, playerHead);

        if (_currentUnit != null)
        {
            _currentUnit.CurrentViewMode = mode;
        }
    }

    public void SetTarget(Transform newTarget, bool smooth = false, float duration = 1f)
    {
        EnsureInitialized();
        if (newTarget == null || cam == null) return;

        playerHead = newTarget;
        ICameraMode nextMode = isThirdPerson ? (ICameraMode)new ThirdPersonMode() : new FirstPersonMode();
        cam.SetMode(nextMode, playerHead);
    }

    void Update()
    {
        if (cam == null) return;

        cam.Tick(Time.deltaTime); 
        
        // Переключение вида по клавише V
        if (Input.GetKeyDown(KeyCode.V))
        {
            CameraViewMode newMode = isThirdPerson ? CameraViewMode.FirstPerson : CameraViewMode.ThirdPerson;
            SetViewMode(newMode);
        }
    }

    private void CheckCamerasEnabled(CameraType type)
    {
        if (type == CameraType.Desktop)
        {
            if (rig.CameraMono != null) rig.CameraMono.gameObject.SetActive(true);
            if (rig.CameraVR != null && rig.CameraVR.transform.parent != null && rig.CameraVR.transform.parent.parent != null)
                rig.CameraVR.transform.parent.parent.gameObject.SetActive(false);
            if (rig.CameraStereoL != null) rig.CameraStereoL.gameObject.SetActive(false);
            if (rig.CameraStereoR != null) rig.CameraStereoR.gameObject.SetActive(false);
        }
        if (type == CameraType.Vr)
        {
            if (rig.CameraMono != null) rig.CameraMono.gameObject.SetActive(false);
            if (rig.CameraVR != null && rig.CameraVR.transform.parent != null && rig.CameraVR.transform.parent.parent != null)
                rig.CameraVR.transform.parent.parent.gameObject.SetActive(true);
            if (rig.CameraStereoL != null) rig.CameraStereoL.gameObject.SetActive(false);
            if (rig.CameraStereoR != null) rig.CameraStereoR.gameObject.SetActive(false);
        }
        rig.Arm.gameObject.SetActive(true);
    }
    private void OnDestroy()
    {
        // При выгрузке сцены или уничтожении контроллера бережно открепляем вечную камеру в корень
        if (GlobalCameraService.Instance != null && rig != null && rig.Arm != null)
        {
            if (GlobalCameraService.Instance.transform.parent == rig.Arm)
            {
                GlobalCameraService.Instance.Detach();
            }
        }
    }
}
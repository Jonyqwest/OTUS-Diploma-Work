using System.Collections;
using Services.CameraService;
using Core.Camera;
using Core.Character.Capsule;
using UnityEngine;
using UnityEngine.XR;

public class CameraFasade : MonoBehaviour
{
    public Transform playerHead;
    public CameraRig rig;
    public CamConfigurator camConfigurator;
    
    CameraSystem cam;
    private CameraType _cameraType;
    DesktopCameraDevice desktop;
    OpenXRCameraDevice vrDevice;
    private readonly Core.Character.Boost.BoostCameraFeedback _boostCameraFeedback = new();

    public bool IsThirdPerson => isThirdPerson;
    bool isThirdPerson;
    private bool _isInitialized = false;
    private Coroutine _transitionCoroutine;
    private IControllable _currentUnit;
    private InputDevice _rightController;
    private bool _wasRightViewButtonHeld;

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

            if (rig.CameraVR != null)
            {
                vrDevice = new OpenXRCameraDevice(rig.CameraVR.transform);
                cam.SetDevice(vrDevice);
                rig.MovementPivot.GetComponent<MovementPivotController>().SetDevice(vrDevice);
                Debug.Log("[CameraFasade] Using VR Camera Device: " + rig.CameraVR.name);
            }
            else
            {
                Debug.LogWarning("[CameraFasade] VR доступен, но rig.CameraVR не назначен в GlobalCameraService!");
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

            // Движение от 1-го лица — классический FPS, от 3-го — рулевая модель.
            if (_currentUnit is AvatarFacade avatar &&
                avatar.Driver is Core.Character.Controllers.BallCharacterController driver)
            {
                driver.IsFirstPerson = mode == CameraViewMode.FirstPerson;
            }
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

    // Камера тикает в LateUpdate: к этому моменту шар (интерполированный Rigidbody)
    // и капсула/модель (Update) уже стоят на своих местах в этом кадре.
    void LateUpdate()
    {
        if (cam == null) return;

        var character = _currentUnit?.Driver as Core.Character.Controllers.BallCharacterController;
        bool desktop = _cameraType == CameraType.Desktop;
        float boostDistanceMultiplier = _boostCameraFeedback.GetDistanceMultiplier(
            character,
            desktop);
        cam.Tick(Time.deltaTime, boostDistanceMultiplier);

        // FOV применяем в самом конце кадрового обновления камеры, непосредственно
        // перед рендером, и именно к активной камере, а не к старой ссылке на ссылке.
        if (desktop)
        {
            _boostCameraFeedback.Tick(
                character,
                ResolveDesktopCamera(),
                true,
                Time.deltaTime);
        }
        else
        {
            _boostCameraFeedback.Reset();
        }
    }

    private Camera ResolveDesktopCamera()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera != null && mainCamera.isActiveAndEnabled && !mainCamera.orthographic)
            return mainCamera;

        GlobalCameraService globalCamera = GlobalCameraService.Instance;
        if (globalCamera != null &&
            globalCamera.ActiveCamera != null &&
            globalCamera.ActiveCamera.isActiveAndEnabled)
        {
            return globalCamera.ActiveCamera;
        }

        return rig != null && rig.CameraMono != null && rig.CameraMono.isActiveAndEnabled
            ? rig.CameraMono
            : null;
    }

    void Update()
    {
        if (cam == null) return;

        bool toggleViewPressed = Input.GetKeyDown(KeyCode.V);

        if (_cameraType == CameraType.Vr)
        {
            if (!_rightController.isValid)
                _rightController = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

            bool rightViewHeld = _rightController.isValid &&
                                 _rightController.TryGetFeatureValue(CommonUsages.secondaryButton, out bool pressed) &&
                                 pressed;
            toggleViewPressed |= rightViewHeld && !_wasRightViewButtonHeld;
            _wasRightViewButtonHeld = rightViewHeld;
        }

        if (toggleViewPressed)
        {
            CameraViewMode newMode = isThirdPerson ? CameraViewMode.FirstPerson : CameraViewMode.ThirdPerson;
            SetViewMode(newMode);
        }
    }

    private void CheckCamerasEnabled(CameraType type)
    {
        // Если подключена глобальная служба, она сама уже включила нужную камеру
        if (GlobalCameraService.Instance != null)
        {
            if (rig.Arm != null) rig.Arm.gameObject.SetActive(true);
            return;
        }

        if (type == CameraType.Desktop)
        {
            if (rig.CameraMono != null) rig.CameraMono.gameObject.SetActive(true);
            if (rig.CameraVR != null) rig.CameraVR.gameObject.SetActive(false);
            if (rig.CameraStereoL != null) rig.CameraStereoL.gameObject.SetActive(false);
            if (rig.CameraStereoR != null) rig.CameraStereoR.gameObject.SetActive(false);
        }
        if (type == CameraType.Vr)
        {
            if (rig.CameraMono != null) rig.CameraMono.gameObject.SetActive(false);
            if (rig.CameraVR != null) rig.CameraVR.gameObject.SetActive(true);
            if (rig.CameraStereoL != null) rig.CameraStereoL.gameObject.SetActive(false);
            if (rig.CameraStereoR != null) rig.CameraStereoR.gameObject.SetActive(false);
        }
        if (rig.Arm != null) rig.Arm.gameObject.SetActive(true);
    }
    private void OnDestroy()
    {
        _boostCameraFeedback.Reset();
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
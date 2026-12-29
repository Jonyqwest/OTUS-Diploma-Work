using System.Collections.Generic;
using Core.Character.Animation;
using Core.Character.Capsule;
using Core.Character.Controllers;
using Core.Input.Interfaces;
using UnityEngine;
using Core.Camera;

public class AvatarFacade : MonoBehaviour, IControllable, IViewModeSwitchable
{
    // public Transform Model3D => model3D;
    // [SerializeField] private Transform model3D;
    public bool isUnderControl   => _isUnderControl;
    public void MarkAsUnderControl(bool value) => _isUnderControl =  value;
    private bool _isUnderControl;

    [Header("Camera Mode Preference")]
    [Tooltip("Текущий сохраненный режим камеры (1-е или 3-е лицо). Запоминается при переключениях на клавишу V.")]
    [SerializeField] private CameraViewMode _currentViewMode = CameraViewMode.FirstPerson;
    public CameraViewMode CurrentViewMode
    {
        get => _currentViewMode;
        set => _currentViewMode = value;
    }
    public string DriverPrefabPath => _driverPrefabPath;
    private const string DefaultDriverPrefabPath = "Prefab/PhisicsDriver";
    private string _driverPrefabPath = DefaultDriverPrefabPath;
    public IPossessable Driver => _driver;
    private IPossessable _driver;
    public Transform CameraTarget => _cameraTarget;
    private Transform _cameraTarget;
  

    [Header("Layer Settings")]
    [Tooltip("Слой юнита и его драйвера (например Hero). При значении 0 (Default) используется слой самого объекта.")]
    public int UnitLayer => _unitLayer;
    [Layer] [SerializeField] private int _unitLayer = 0;
   

    [Header("Physics Settings")]
    [Tooltip("Конфиг физики шара (ScriptableObject). Если не назначен — используется дефолтный конфиг из префаба драйвера.")]
    public BallCharacterConfig CharacterConfig => _characterConfig;
    [SerializeField] private BallCharacterConfig _characterConfig;

    [Header("Visual Settings")]
    [Tooltip("Показывать PhisicsDriver для отладки независимо от вида камеры и устройства")]
    [UnityEngine.Serialization.FormerlySerializedAs("_showDriverCapsule")]
    [SerializeField] private bool DebugShowBall = false;

    [Tooltip("Рендереры/меши, которые скрываются при виде от 1-го лица (например: голова, шлем, тело)")]
    [SerializeField] private List<GameObject> _hideInFirstPerson = new List<GameObject>();

    [Tooltip("Объекты, которые скрываются при виде от 3-го лица (например: руки или оружие 1-го лица)")]
    [SerializeField] private List<GameObject> _hideInThirdPerson = new List<GameObject>();

    private AvatarConstructor _avatarConstructor;
    public AvatarVisuals AvatarPartsVisuals => _avatarPartsVisuals;
    private AvatarVisuals _avatarPartsVisuals;
    
    private Transform _capsuleTransform;

    

    private void Awake()
    {
        _avatarConstructor = new AvatarConstructor(this);
        var ballController = _avatarConstructor.CreateDriver();
        _driver = ballController;
        _cameraTarget = _driver.CameraTarget;

        BindAnimationBridge(ballController);

        if (_characterConfig != null && ballController != null)
            ballController.SetConfig(_characterConfig);

        // Применяем слой и отключаем самостолкновения внутри юнита (устраняет дерганье)
        AvatarCollisionResolver.Setup(gameObject, _avatarConstructor.BallDriver, _unitLayer);
        //Создаем модуль скрывающий/показывающий необходимые части авататара в зависимости от вида;
        _avatarPartsVisuals = new AvatarVisuals( _avatarConstructor.BallDriver, DebugShowBall, _hideInFirstPerson, _hideInThirdPerson);
    }

    public void SetFirstPersonView() => _avatarPartsVisuals?.SetFirstPersonView();
    public void SetThirdPersonView() => _avatarPartsVisuals?.SetThirdPersonView();

    private void FixedUpdate()
    {
        // У NPC BallCharacterController выключен, пока им не управляет игрок.
        // Поэтому таймер падения обновляет фасад, а не ждёт пользовательский ввод.
        if (_driver is BallCharacterController ball && !ball.isActiveAndEnabled && ball.IsSlipping)
            ball.TickUncontrolled(Time.fixedDeltaTime);
    }
    
    public void SetDriverCapsuleVisible(bool isVisible)
    {
        DebugShowBall = isVisible;
        _avatarPartsVisuals?.SetDriverCapsuleVisible(isVisible);
    }

    private void BindAnimationBridge(BallCharacterController ballController)
    {
        AvatarAnimationBridge bridge = GetComponent<AvatarAnimationBridge>();
        if (bridge == null)
            bridge = gameObject.AddComponent<AvatarAnimationBridge>();

        bridge.BindAnimatorFromChildren();

        if (ballController != null)
        {
            bridge.SetStateSource(ballController);
            // Подписываем мост на JumpStarted/JumpEnded контроллера — иначе
            // триггеры Jump/Land в аниматоре никогда не выставляются.
            bridge.SetEventSource(ballController);
            // События — единственный источник прыжка/приземления, автодетект
            // по скорости отключаем, чтобы триггеры не дублировались.
            bridge.AutoDetectJumpLand = false;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // В Play Mode галочка применяется сразу, без пересоздания аватара.
        if (Application.isPlaying)
            _avatarPartsVisuals?.SetDriverCapsuleVisible(DebugShowBall);
    }
#endif
    
// #if UNITY_EDITOR
//     private void OnValidate()
//     {
//         if (Application.isPlaying && _avatarPartsVisuals != null)
//         {
//             _avatarPartsVisuals.SetDriverCapsuleVisible(DebugShowBall);
//         }
//
//         if (Application.isPlaying && _driver is BallCharacterController controller && _characterConfig != null)
//         {
//             controller.SetConfig(_characterConfig);
//         }
//
//         if (Application.isPlaying && _avatarConstructor != null)
//         {
//             AvatarCollisionResolver.Setup(gameObject, _avatarConstructor.BallDriver, _unitLayer);
//         }
//     }
// #endif
}

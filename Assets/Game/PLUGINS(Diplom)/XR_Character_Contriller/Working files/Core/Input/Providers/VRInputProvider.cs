using System.Collections.Generic;
using Core.Character.Controllers;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevice = UnityEngine.InputSystem.InputDevice;

public class VRInputProvider : MonoBehaviour,  IInputProvider
{
    [Header("Head")]
    [SerializeField] 
    private Transform _header;
    [Header("Контроллеры")]
    [SerializeField] 
    private Transform _left;
    [SerializeField] 
    private Transform _right;
    [Header("Body")]
    [SerializeField]
    private Transform _body;

    [Header("Парение крыльями")]
    [Tooltip("Горизонтальное расстояние между руками, при котором коэффициент гравитации равен 1.")]
    [SerializeField] private float gatheredHandsDistance = 0.25f;
    [Tooltip("Горизонтальное расстояние между руками, при котором коэффициент гравитации равен 0.")]
    [SerializeField] private float spreadHandsDistance = 0.8f;
    [Tooltip("Скорость поднятия обеих рук для взведения взмаха, м/с.")]
    [SerializeField] private float handFlapRaiseVelocity = 0.4f;
    [Tooltip("Скорость опускания обеих рук, которая запускает импульс, м/с.")]
    [SerializeField] private float handFlapDownVelocity = 1.2f;
    [Tooltip("Минимальная высота рук относительно головы для взмаха, метры.")]
    [SerializeField] private float handFlapMinHeadOffset = -0.35f;

    private Vector3 previousLeftHandPosition;
    private Vector3 previousRightHandPosition;
    private bool hasPreviousHandPositions;
    private bool handFlapArmed;

    private BallCharacterController _bodyСontroller;
    // private Transform _bobyRig;
    
    [SerializeField] private MovementPivotController movementPivot;
    private LookPivotController lookPivot;
    
    [Header("Input Actions")]
    [SerializeField] private InputActionAsset _inputActionAsset;
    
    [Header("Jump detection")]
    public float minUpVelocity = 0.5f;          // м/с — начало прыжка
    public float maxIntentSampleTime = 1f;      // макс. длительность намерения
    public float minHeightDelta = 0.1f;        // минимальный прыжок
    public float maxHeightDelta = 0.3f;         // полный прыжок

    [Header("Intent mapping")]
    public float minHoldTime = 0.2f;
    public float maxHoldTime = 1f;

    private float _maxDistanceBetweenHeadBodyMagnitude = 2f;
    private bool _waitingForInitialHeadSync = true;
    
    // состояние
    private float prevHeadY;
    private Vector3 prevHeadPosition;
    private float jumpStartY;
    private float maxHeadY;

    private float intentTimer;
    private float holdTimer;
    private float targetHoldTime;

    private bool samplingJump;
    private bool holdingJump;
    private bool _headJumpStart;
    private bool _headJumpHeld;
    private Vector3 lastBodyRigPosition;
    private Vector3 lastHeadLocalPosition;
    private Vector3 accumulateDelta;
    

    [Header("⚙️Руки над головой")]
    [Tooltip("Сколько метров выше головы должны быть руки для срабатывания")]
    public float threshold = -0.1f;
    [Tooltip("Если true: сработает 1 раз за поднятие. Если false: будет true всё время, пока руки подняты")]
    public bool triggerOncePerRaise = true;
    // Состояние детектора
    public bool IsHandsAboveHead { get; private set; }
    private bool wasAboveHead = false;
    private string _debugText;
    
    private InputAction _moveAction;
    private InputAction _selectAction;
    private bool _wasRightJumpButtonHeld;
    private bool _wasLeftGrabButtonHeld;
    private bool _wasRightGrabButtonHeld;
    
    private void Awake()
    {
        if(_bodyСontroller is null) 
            _bodyСontroller = FindObjectOfType<BallCharacterController>();
        
        if(_body is null)
            _body = _bodyСontroller?.transform;
        
        // _bobyRig = _body.parent;
       
        if(_header is null)
        {
            Camera cam = Camera.main;
            if (cam != null)
                _header = cam.transform;
        }

        if (movementPivot is null)
        {
            movementPivot = FindObjectOfType<MovementPivotController>();
        }

        if (lookPivot is null)
        {
            lookPivot = FindObjectOfType<LookPivotController>();
        }

        // lastBodyRigPosition = _bobyRig.position;
        if (_header)
            lastHeadLocalPosition = _header.localPosition;
        
        //if (_inputActionAsset && DeviceDetectUtility.VrIsAvailable())
        {
            // Найти Move action (Left thumbstick)
            _moveAction = _inputActionAsset.FindAction("Move");
            
            // Включить action
            if (_moveAction != null)
                _moveAction.Enable();
            
            // Найти Select  (Left)
            _selectAction = _inputActionAsset.FindAction("Select");
        }
    }

    /// <summary>
    /// Задаёт голову игрока извне (например, при рантайм-спавне юнитом).
    /// </summary>
    public void SetHead(Transform head)
    {
        _header = head;
        _waitingForInitialHeadSync = true;
        if (_header)
            lastHeadLocalPosition = _header.localPosition;
    }
    private void OnDestroy()
    {
        if (_moveAction != null)
            _moveAction.Disable();
    }
    
    //🧠 ФОРМИРУЕМ НАМЕРЕНИЯ
    public MovementIntent ReadIntent()
    {
        //VR TEST
        //GameObject.Find("декорации").SetActive(false);
        _debugText = "start debug - ";
        MovementIntent intent = new MovementIntent
        {
            interactHoldToMaintain = true
        };
        
        float dt = Time.deltaTime;
        if (_header is null || _body is null)
        {
            _debugText += "n/[VRInputProvider] No head or body!";
            Debug.LogError("[VRInputProvider] No head or body!");
            return intent;
        }
        
        
        if (movementPivot is null)
        {
            Debug.LogError("[VRInputProvider] No movement pivot!");
            return intent;
        }
        
        //Направление взгляда: LookPivot — конечная истина (мгновенно учитывает
        // snap-turn), MovementPivot со сглаживанием — только fallback.
        Vector3 fwd = lookPivot != null ? lookPivot.Forward : movementPivot.transform.forward;
        fwd.y = 0;
        intent.viewDirection = fwd.normalized;// куда смотрит MovementPivot там и перед
        intent.directViewControl = true;
        
        //Режим ходьбы
        if (_selectAction.IsPressed())
            intent.walkMode = true;
        
        //Перемещение
        Vector2 stickInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
        bool hasStickInput = stickInput.magnitude > 0.01f;

        // При инерционном докате и соскальзывании тело ведущее, голова едет с ним.
        // Не превращаем возникающую дельту «голова−тело» обратно в команду ходьбы,
        // иначе контроллер тормозит падение и возвращает шар под голову.
        float bodySpeed = _bodyСontroller != null ? _bodyСontroller.SpeedDriver.SpeedHorMagnitude : 0f;
        float walkSpeed = _bodyСontroller != null ? _bodyСontroller.Runtime.characterConfig.maxWalkSpeed : 4.4f;
        bool slopeSliding = _bodyСontroller != null && _bodyСontroller.IsSlopeSliding;
        bool coastingWithoutInput = slopeSliding ||
                                    (!hasStickInput && bodySpeed > walkSpeed);

        Vector3 walkDeltaWorld = _header.position - _body.position;
        walkDeltaWorld.y = 0;

        // Во время стартового перелёта большая разница координат — не шаг игрока.
        // Ждём первой синхронизации, после неё обычная roomscale-ходьба не ограничивается.
        float syncRadius = Mathf.Max(0.01f, _maxDistanceBetweenHeadBodyMagnitude);
        bool headWithinSyncRadius = walkDeltaWorld.sqrMagnitude <= syncRadius * syncRadius;
        if (_waitingForInitialHeadSync && headWithinSyncRadius)
            _waitingForInitialHeadSync = false;

        if (!_waitingForInitialHeadSync && !coastingWithoutInput && walkDeltaWorld.sqrMagnitude > 0.0001f)
        {
            //Переводим в пространство ориентации
            Vector3 moveRelative = VectorUtility.WorldToOrientationSpace(walkDeltaWorld, fwd);
            moveRelative.y = 0;
            if (moveRelative.sqrMagnitude < 1)
                intent.moveWalk = moveRelative;
            else
                intent.moveWalk = moveRelative.normalized;
        }
        else
            intent.moveWalk = Vector3.zero;

        
        
        // Компенсация смещения
        // --- вычисляем какое было смещение рига-тела за кадр ---
        // var deltaBodyPosition = _bobyRig.position - lastBodyRigPosition;
        
        // var deltaBodyPosition = BallStaticOffset.Value;
        var deltaBodyPosition = Vector3.zero;
        deltaBodyPosition.y = 0;
        _debugText = "deltaBodyPosition = " + deltaBodyPosition;
        // ставим голову на место двигая родителя противоположно смещению
        
        //очень плохо делать это сдесь: но когда я придумаю куда вынести персчет головы я переделаю
        _header.parent.position -= deltaBodyPosition; 
        
        //плохо очень плохо, но давай тут плавно подвигать голову к телу если тело очень далеко
        // if ((_header.position - _body.position).magnitude > _maxDistanceBetweenHeadBodyMagnitude)
        //     _header.position = Vector3.Lerp(_header.position, _body.position, 0.01f);
        // --- moveRun: thumbstick ---
        // float h = Input.GetAxisRaw("Horizontal");
        // float v = Input.GetAxisRaw("Vertical");
        // Vector3 stickMove = new Vector3(h, 0f, v).normalized;
        // intent.moveRun = stickMove;
        
        // --- viewDirection: head forward ---
        // Vector3 fwd = _head.forward;
        // fwd.y = 0;
        // intent.viewDirection = fwd.normalized;

        // --- jump ---
        float headY = _header.localPosition.y - lastHeadLocalPosition.y;
        float velocityY = (headY - prevHeadY) / dt;

        _headJumpStart = false;
        _headJumpHeld = false;

        // -------------------------------
        // 1️⃣ старт прыжка
        // -------------------------------
        if (!samplingJump && !holdingJump && velocityY > minUpVelocity)
        {
            samplingJump = true;
            intentTimer = 0f;

            jumpStartY = headY;
            maxHeadY = headY;
            
            _headJumpStart = true;
        }

        // -------------------------------
        // 2️⃣ замер амплитуды
        // -------------------------------
        if (samplingJump)
        {
            intentTimer += dt;
            maxHeadY = Mathf.Max(maxHeadY, headY);

            bool headStoppedRising = velocityY <= 0f;
            bool timeExpired = intentTimer >= maxIntentSampleTime;

            if (headStoppedRising || timeExpired)
            {
                float heightDelta = maxHeadY - jumpStartY;

                if (heightDelta >= minHeightDelta)
                {
                    float t = Mathf.InverseLerp(
                        minHeightDelta,
                        maxHeightDelta,
                        heightDelta
                    );

                    targetHoldTime = Mathf.Lerp(
                        minHoldTime,
                        maxHoldTime,
                        t
                    );

                    holdingJump = true;
                    holdTimer = 0f;
                }

                samplingJump = false;
            }
        }

        // -------------------------------
        // 3️⃣ удержание намерения
        // -------------------------------
        if (holdingJump)
        {
            holdTimer += dt;
            _headJumpHeld = true;

            if (holdTimer >= targetHoldTime)
            {
                holdingJump = false;
            }
        }

        prevHeadY = headY;
        prevHeadPosition = _header.position;
        //////
        
        // Прыжок по голове, Пробелу или кнопке A правого контроллера:
        // чем дольше держим — тем выше (как Пробел на ПК). Кнопка B переключает вид.
        var rightController = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool rightJumpHeld = false;
        if (rightController.isValid)
            rightController.TryGetFeatureValue(CommonUsages.primaryButton, out rightJumpHeld);
        bool rightJumpPressed = rightJumpHeld && !_wasRightJumpButtonHeld;
        _wasRightJumpButtonHeld = rightJumpHeld;

        if(_headJumpStart || Input.GetKeyDown(KeyCode.Space) || rightJumpPressed)
            intent.SetjumpPressed(true);

        if (_headJumpHeld || Input.GetKey(KeyCode.Space) || rightJumpHeld)
            intent.jumpHeld = true;

        // Dart: курок Activate левого контроллера; Ctrl остаётся для теста на ПК.
        bool vrDartHeld = false;
        var leftController = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        if (leftController.isValid)
            leftController.TryGetFeatureValue(CommonUsages.triggerButton, out vrDartHeld);
        intent.slide = vrDartHeld || Input.GetKey(KeyCode.LeftControl);

        // L3 (нажатие левого стика) — удерживаемый аналог Shift на ПК.
        // Движение по-прежнему задаётся наклоном того же стика вперёд.
        bool vrBoostHeld = false;
        if (leftController.isValid)
            leftController.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out vrBoostHeld);
        intent.boostPressed = vrBoostHeld || Input.GetKey(KeyCode.LeftShift);

        // Захват края: grip любого контроллера. Вис сохраняется, пока зажат
        // хотя бы один grip; когда отпущены оба — персонаж отцепляется.
        bool leftGrabHeld = false;
        bool rightGrabHeld = false;
        if (leftController.isValid)
            leftController.TryGetFeatureValue(CommonUsages.gripButton, out leftGrabHeld);
        if (rightController.isValid)
            rightController.TryGetFeatureValue(CommonUsages.gripButton, out rightGrabHeld);

        // E остаётся доступен для проверки захвата края в редакторе с VR-ригом.
        bool keyboardInteractHeld = Input.GetKey(KeyCode.E);
        intent.interactHeld = leftGrabHeld || rightGrabHeld || keyboardInteractHeld;
        intent.SetInteractPressed(
            (leftGrabHeld && !_wasLeftGrabButtonHeld) ||
            (rightGrabHeld && !_wasRightGrabButtonHeld) ||
            Input.GetKeyDown(KeyCode.E));
        _wasLeftGrabButtonHeld = leftGrabHeld;
        _wasRightGrabButtonHeld = rightGrabHeld;

        //Бег
        if (hasStickInput)
        {
             if(intent.walkMode)
                 intent.moveWalk += new Vector3(stickInput.x, 0f, stickInput.y);
             else
                intent.moveRun = new Vector3(stickInput.x, 0f, stickInput.y);
        }
        // Чтение thumbstick через Gamepad
        var gamepad = Gamepad.current;
        if (gamepad != null)
        {
            Vector2 leftStick = gamepad.leftStick.ReadValue();
            if (leftStick.magnitude > 0.1f)
            {
                // Движение
                // intent.moveRun = new Vector3(leftStick.x, 0f, leftStick.y);
                // _debugText = "VR геймпад moveRun = "+intent.moveRun;
                // Тест - скрыть декорации
                //GameObject.Find("декорации").SetActive(false);
            }
        }
        
        // lastBodyRigPosition = _bobyRig.position;
        lastHeadLocalPosition = _header.localPosition;


        LefRighrController();
        ReadWingInput(ref intent, dt);
        
        return intent;
    }
    
    
    
    
    
    
    
    
    private void ReadWingInput(ref MovementIntent intent, float dt)
    {
        if (_left is null || _right is null || _header is null)
        {
            hasPreviousHandPositions = false;
            handFlapArmed = false;
            return;
        }

        Vector3 leftToRight = _right.position - _left.position;
        leftToRight.y = 0f;
        float handsDistance = leftToRight.magnitude;
        float minDistance = Mathf.Min(gatheredHandsDistance, spreadHandsDistance);
        float maxDistance = Mathf.Max(gatheredHandsDistance, spreadHandsDistance);
        float distanceRange = maxDistance - minDistance;

        intent.glideGravityScale = distanceRange > 0.001f
            ? 1f - Mathf.InverseLerp(minDistance, maxDistance, handsDistance)
            : (handsDistance >= maxDistance ? 0f : 1f);

        // Полностью разведённые руки запрашивают парение после прыжка.
        // Контроллер сам проверит, что прыжок начался, и включит полёт на вершине.
        intent.flight = handsDistance >= maxDistance;

        if (hasPreviousHandPositions && dt > 0.0001f)
        {
            float leftVelocityY = (_left.position.y - previousLeftHandPosition.y) / dt;
            float rightVelocityY = (_right.position.y - previousRightHandPosition.y) / dt;

            if (leftVelocityY > Mathf.Abs(handFlapRaiseVelocity) &&
                rightVelocityY > Mathf.Abs(handFlapRaiseVelocity))
            {
                handFlapArmed = true;
            }

            bool handsHighEnough =
                _left.position.y >= _header.position.y + handFlapMinHeadOffset &&
                _right.position.y >= _header.position.y + handFlapMinHeadOffset;
            bool downwardFlap =
                leftVelocityY < -Mathf.Abs(handFlapDownVelocity) &&
                rightVelocityY < -Mathf.Abs(handFlapDownVelocity);

            if (handFlapArmed && handsHighEnough && downwardFlap)
            {
                intent.SetWingFlapPressed(true);
                handFlapArmed = false;
            }
        }

        previousLeftHandPosition = _left.position;
        previousRightHandPosition = _right.position;
        hasPreviousHandPositions = true;
    }

    void LefRighrController()
    {
        if (_left is null || _right is null || _header is null) return;

        float headY = _header.position.y;
        float leftY = _left.position.y;
        float rightY = _right.position.y;

        bool nowAbove = (leftY > headY + threshold) && (rightY > headY + threshold);

        // Защита от дребезга + логика однократного/постоянного триггера
        if (triggerOncePerRaise)
        {
            if (nowAbove && !wasAboveHead)
            {
                OnHandsRaised();
            }
        }
        
        IsHandsAboveHead = nowAbove;
        wasAboveHead = nowAbove;

        // 🔍 Визуальная отладка (видно в Scene View)
#if UNITY_EDITOR
        Color col = nowAbove ? Color.green : Color.red;
        Debug.DrawLine(_header.position, _left.position, col);
        Debug.DrawLine(_header.position, _right.position, col);
#endif
    }

    void OnHandsRaised()
    {
        Debug.Log("🙌 ОБЕ РУКИ ВЫШЕ ГОЛОВЫ!");
        // ▼ ВАШ КОД ЗДЕСЬ ▼
        // SpawnObject();
        // PlayAnimation();
        // TriggerEvent?.Invoke();
    }
    // Добавить метод для проверки разных CommonUsage
    private Vector2 TryReadThumbstick(XRNode node, InputFeatureUsage<Vector2> usage)
    {
        var device = InputDevices.GetDeviceAtXRNode(node);
        if (device.TryGetFeatureValue(usage, out Vector2 value))
            return value;
        return Vector2.zero;
    }
    
    //public string GetDebugInfo()
    //{
        // var sb = new System.Text.StringBuilder();
        // sb.AppendLine("=== ------ ===");
        //  
        // // Найти все Vector2 feature values
        // var device = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        // var characteristics = device.characteristics;
        // // Попробовать стандартные Vector2 usages
        // Vector2[] testValues = new Vector2[4];
        // device.TryGetFeatureValue(CommonUsages.primary2DAxis, out testValues[0]);
        // device.TryGetFeatureValue(CommonUsages.secondary2DAxis, out testValues[1]);
        // // и т.д.
        // foreach (var value in testValues)
        // {
        //     sb.AppendLine(value.ToString());
        // }
        // return sb.ToString();
    //}

    private void OnGUI()
    {
        // //Показывать только если что-то происходит
        // var style = new GUIStyle(GUI.skin.label);
        // style.fontSize = 24;
        // style.normal.textColor = Color.red;
        //
        // GUI.Label(new Rect(400, 400, 1000, 1000),
        //     _debugText+
        //     "\n"+
        //     GetDebugInfo(),
        //     style
        // );
    }
}

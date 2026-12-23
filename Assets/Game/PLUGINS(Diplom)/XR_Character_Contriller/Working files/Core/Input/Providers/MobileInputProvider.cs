using Core.Input.Interfaces;
using UnityEngine;

public class MobileInputProvider : MonoBehaviour, IInputProvider
{
    [Header("Virtual Controls (UI)")]
    [Tooltip("Ссылка на UI джойстик из пакета Joystick Pack. Если не назначен — ищется на сцене автоматически.")]
    public Joystick joystick;

    [Header("Mobile UI Root (Auto-Hide on PC)")]
    [Tooltip("Корневой объект Canvas/панель мобильного интерфейса (джойстик и кнопки). Будет автоматически скрыт в ПК-билдах!")]
    [SerializeField] private GameObject _mobileUIRoot;

    [Tooltip("Показывать ли мобильный UI в окне Unity Editor во время тестов?")]
    [SerializeField] private bool _showInEditor = true;

    [Header("Dependencies")]
    [Tooltip("Объект, указывающий направление камеры. Если не назначен — ищет MovementPivotController.")]
    public Transform movementPivot;

    [Header("Hybrid Input (Editor & Testing)")]
    [Tooltip("Если включено, при неактивном джойстике читает клавиши WASD и Пробел с клавиатуры.")]
    public bool enableKeyboardFallback = true;

    // Состояния экранных кнопок (вызываются из UI EventTrigger или кнопок)
    private bool _virtualJumpPressed;
    private bool _virtualJumpHeld;
    private bool _virtualSlideHeld;

    private void Awake()
    {
        // Управляем видимостью мобильного UI:
        // В ПК-билде (Windows/Mac/Linux) — ВСЕГДА ВЫКЛЮЧЕНО.
        // На Android/iOS — ВСЕГДА ВКЛЮЧЕНО.
        // В Editor — зависит от галочки _showInEditor.
        bool shouldShow = false;

#if UNITY_EDITOR
        shouldShow = _showInEditor;
#elif UNITY_ANDROID || UNITY_IOS
        shouldShow = true;
#else
        shouldShow = false;
#endif

        if (_mobileUIRoot != null)
        {
            _mobileUIRoot.SetActive(shouldShow);
        }

        // Автопоиск джойстика на сцене (если он не назначен руками)
        if (joystick == null)
            joystick = FindAnyObjectByType<Joystick>();

        // Если джойстик найден, а _mobileUIRoot не был назначен — берем родителя джойстика
        if (_mobileUIRoot == null && joystick != null)
        {
            _mobileUIRoot = joystick.gameObject;
            _mobileUIRoot.SetActive(shouldShow);
        }

        // Автопоиск пивота камеры
        if (movementPivot == null)
        {
            var pivotController = FindAnyObjectByType<MovementPivotController>();
            if (pivotController != null)
                movementPivot = pivotController.transform;
        }
    }

    public MovementIntent ReadIntent()
    {
        MovementIntent intent = new MovementIntent();

        // 1. Читаем вектор движения с джойстика
        Vector2 stickInput = Vector2.zero;

        if (joystick != null && joystick.gameObject.activeInHierarchy)
        {
            stickInput = new Vector2(joystick.Horizontal, joystick.Vertical);
        }

        // 2. Если джойстик не трогают, но включен fallback (для тестов на ПК/Editor)
        if (stickInput.sqrMagnitude < 0.001f && enableKeyboardFallback)
        {
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            stickInput = new Vector2(h, v);
        }

        // Сохраняем аналоговые значения осей для независимого газа и поворота.
        Vector3 move = new Vector3(stickInput.x, 0f, stickInput.y);
        intent.walkMode = enableKeyboardFallback && Input.GetKey(KeyCode.C);
        if (intent.walkMode)
            intent.moveWalk = move;
        else
            intent.moveRun = move;

        // 3. Направление взгляда относительно камеры
        if (movementPivot != null)
        {
            Vector3 fwd = movementPivot.forward;
            fwd.y = 0;
            intent.viewDirection = fwd.normalized;
        }
        else if (Camera.main != null)
        {
            Vector3 fwd = Camera.main.transform.forward;
            fwd.y = 0;
            intent.viewDirection = fwd.normalized;
        }

        // 4. Прыжок (Экранная кнопка + клавиша Пробел)
        bool jumpKeyDown = enableKeyboardFallback && Input.GetKeyDown(KeyCode.Space);
        bool jumpKeyHeld = enableKeyboardFallback && Input.GetKey(KeyCode.Space);

        intent.SetjumpPressed(_virtualJumpPressed || jumpKeyDown);
        intent.jumpHeld = _virtualJumpHeld || jumpKeyHeld;

        // 5. Скольжение/пикирование (экранная кнопка + левый Ctrl)
        bool slideKey = enableKeyboardFallback && Input.GetKey(KeyCode.LeftControl);
        intent.slide = _virtualSlideHeld || slideKey;

        // Сбрасываем разовый импульс нажатия в конце кадра
        _virtualJumpPressed = false;

        return intent;
    }

    // --- Публичные методы для привязки к экранным UI кнопкам (Button / EventTrigger) ---

    public void OnVirtualJumpDown()
    {
        _virtualJumpPressed = true;
        _virtualJumpHeld = true;
    }

    public void OnVirtualJumpUp()
    {
        _virtualJumpHeld = false;
    }

    public void OnVirtualSlideDown()
    {
        _virtualSlideHeld = true;
    }

    public void OnVirtualSlideUp()
    {
        _virtualSlideHeld = false;
    }
}
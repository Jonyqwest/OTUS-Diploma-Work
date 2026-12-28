using System.Collections.Generic;
using UnityEngine;


public class PCInputProvider : MonoBehaviour, IInputProvider
{
    
    [Header("Dependencies")]
    [Tooltip("Основная камера игрока. Если не назначена — будет искать камеру с тегом 'MainCamera'")]
   
    public Transform movementPivot; //← Назначьте в инспекторе так надежнее!
    private LookPivotController lookPivot;

    [System.Obsolete]
    private void Awake()
    {
        // Автоматический поиск, если не назначена в инспекторе
        if (!movementPivot)
        {
            movementPivot = FindObjectOfType<MovementPivotController>().transform;
            if (!movementPivot)
                Debug.LogWarning("[PCInputProvider] В системе камер Не найден MovementPivot! Он указывает направление в сложной системе камер, по нему выбирается направление вперед.");
        }
        if (lookPivot == null)
            lookPivot = FindObjectOfType<LookPivotController>();
    }
    public MovementIntent ReadIntent()
    {
        MovementIntent intent = new MovementIntent();

        //1. перемещение
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");

        // Оси не нормализуем: газ и поворот должны работать независимо.
        Vector3 move = new Vector3(h, 0f, v);
        
        intent.walkMode = Input.GetKey(KeyCode.C);
        if (intent.walkMode)
            intent.moveWalk = move;
        else
            intent.moveRun = move;

        // 2. Взгляд = LookPivot, общий источник направления для бега и полёта.
        Vector3 fwd = lookPivot != null ? lookPivot.Forward : movementPivot.forward;
        fwd.y = 0;
        intent.viewDirection = fwd.normalized;
        // Любой поворот мышью управляет корпусом, если не включён Free Look.
        intent.directViewControl = Mathf.Abs(Input.GetAxis("Mouse X")) > 0.0001f ||
                                   Mathf.Abs(Input.GetAxis("Mouse Y")) > 0.0001f;


        // 3. Free Look = ПКМ
        intent.freeLook = Input.GetKey(KeyCode.Mouse2);// ПКМ = свободный взгляд
        // intent.freeLook = Input.GetKey(KeyCode.Numlock);

        intent.SetjumpPressed(Input.GetKeyDown(KeyCode.Space)); 
        intent.jumpHeld = Input.GetKey(KeyCode.Space);

        intent.interactHeld = Input.GetKey(KeyCode.E);
        intent.SetInteractPressed(Input.GetKeyDown(KeyCode.E));
        intent.slide = Input.GetKey(KeyCode.LeftControl);
        intent.boostPressed = Input.GetKey(KeyCode.LeftShift);
        return intent;
    }
}

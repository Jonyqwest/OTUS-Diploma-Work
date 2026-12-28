using System.Collections.Generic;
using UnityEngine;

public struct MovementIntent
{
    /// <summary>
    /// Унифицированное намерение игрока.
    /// Только "что хочу", без логики и физики.
    /// </summary>
    ///

    // ─── направление ВЗГЛЯДА ─────────────────────────────────────────
    public Vector3 viewDirection;
    // true, когда взглядом управляют напрямую (мышь/голова), а не автолук.
    public bool directViewControl;
    // ─── направление ДВИЖЕНИЯ ─────────────────────────────────────────
    public Vector3 moveDirection;

    public Vector3 moveRun;        // движение wasd(XZ)
    public Vector3 moveWalk;        // движение wasd(XZ)
    
    public bool freeLook;       // если true фиксируем направление движения

    public bool jumpHeld;       // кнопка зажата
    private bool jumpPressed;    // момент нажатия
    private bool wingFlapPressed; // физический взмах руками в VR
    // public float jumpDuration;

    // null — использовать коэффициент из конфига персонажа.
    // VR задаёт здесь значение от 0 (руки разведены) до 1 (руки сведены).
    public float? glideGravityScale;

    public bool walkMode;       // ходьба shift
    public bool interactHeld;   // удержание E или grip
    // ПК: повторное нажатие отцепляет. VR: отцепление по отпусканию grip.
    public bool interactHoldToMaintain;
    private bool interactPressed; // момент нажатия E или grip
    public bool slide;          // подкат
    public bool flight; 
    public bool dart;
    public bool boostPressed;  // готовность нитро

    public void Update(MovementIntent intent)
    {
        var previousJumpPressed = jumpPressed;
        var previousWingFlapPressed = wingFlapPressed;
        var previousInteractPressed = interactPressed;
        this = intent;
        if (previousJumpPressed)
            jumpPressed = true;
        if (previousWingFlapPressed)
            wingFlapPressed = true;
        if (previousInteractPressed)
            interactPressed = true;
    }
    
    public void ClearTransient()
    {
        jumpHeld = false;     
        jumpPressed = false;
        wingFlapPressed = false;
        interactPressed = false;
        slide = false;
        flight = false;
        dart = false;
    }

    public void SetjumpPressed(bool pressed)
    {
        if (pressed && !jumpPressed)
            jumpPressed = true;
    }

    public bool JumpPressedDequeue()
    {   var pressed = jumpPressed;
        jumpPressed = false;
        return pressed;
    }
    public bool ReadjumpPressed()
    {
        return jumpPressed;
    }

    public void SetInteractPressed(bool pressed)
    {
        if (pressed)
            interactPressed = true;
    }

    public bool ConsumeInteractPressed()
    {
        bool pressed = interactPressed;
        interactPressed = false;
        return pressed;
    }

    public void SetWingFlapPressed(bool pressed)
    {
        if (pressed)
            wingFlapPressed = true;
    }

    public bool WingFlapPressedDequeue()
    {
        bool pressed = wingFlapPressed;
        wingFlapPressed = false;
        return pressed;
    }
}
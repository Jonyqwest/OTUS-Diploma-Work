using Core.Input.Interfaces;
using UnityEngine;

public class InputRouter : MonoBehaviour
{
    [Header("PC Input")]
    public PCInputProvider pcInputProvider;
    
    [Header("VR Input")]
    public VRInputProvider vrInputProvider;

    [Header("Mobile Input")]
    public MobileInputProvider mobileInputProvider;

    private IInputProvider inputProvider;
    private MovementIntent intent;
    private IPossessable currentTarget;
    
    private void Awake()
    {
        // 1. Если подключен VR-шлем
        if (DeviceDetectUtility.VrIsAvailable() && vrInputProvider != null)
        {
            Debug.Log("[InputRouter] Using VRInputProvider");
            inputProvider = vrInputProvider;
        }
        // 2. Если назначен мобильный провайдер (гибридный джойстик + клавиатура)
        else if (mobileInputProvider != null)
        {
            Debug.Log("[InputRouter] Using MobileInputProvider (Hybrid Joystick + PC)");
            inputProvider = mobileInputProvider;
        }
        // 3. Дефолтный PC Input
        else
        {
            inputProvider = pcInputProvider;
        }
    }

    public void SetTarget(IPossessable target)
    {
        if (currentTarget != null)
        {
            currentTarget.OnUnpossessed();
        }

        currentTarget = target;

        if (currentTarget != null)
        {
            currentTarget.OnPossessed();
        }
    }

    public IPossessable GetCurrentTarget() => currentTarget;

    private void Update()
    {
        if (inputProvider != null)
            intent.Update(inputProvider.ReadIntent());
    }

    /// <summary>
    /// Сбрасывает накопленный импульс ввода (удержанный подкат, прыжок, рывок назад),
    /// чтобы после переноса на старт персонаж не выполнял старое действие.
    /// </summary>
    public void ResetMotionIntent(Vector3 viewForward)
    {
        intent = new MovementIntent
        {
            viewDirection = viewForward
        };
    }

    private void FixedUpdate()
    {
        if (currentTarget != null)
            currentTarget.ApplyMovement(ref intent, Time.fixedDeltaTime);
    }
}
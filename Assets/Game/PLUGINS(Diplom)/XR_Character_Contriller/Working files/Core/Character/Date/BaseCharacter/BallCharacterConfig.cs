using UnityEngine;

[CreateAssetMenu(fileName = "BallCharacterConfig", menuName = "Character/BallCharacterConfig")]
public class BallCharacterConfig : ScriptableObject
{
    [Header("Main — настройки геймдизайнера")]
    [Tooltip("Максимальная скорость шага, м/с.")]
    public float maxWalkSpeed = 2f;            // скорость шага
    [Tooltip("Максимальная скорость бега, м/с.")]
    public float maxRunSpeed = 15f;             // скорость бега
    [Tooltip("Длительность подката Dart, секунды.")]
    public float dartSlideDuration = 1.5f;
    [Tooltip("За сколько секунд до конца физики запустить анимацию вставания.")]
    public float dartSlideEndLeadTime = 0.733f;
    [Tooltip("Сила ускорения, м/с².")]
    public float acceleration = 10f;            // сила ускорения

    [Header("Dart — присед и подкат")]
    [Tooltip("Доля скорости шага при передвижении в приседе.")]
    [Range(0f, 1f)] public float dartCrouchSpeedMultiplier = 0.5f;
    [Tooltip("Минимальная скорость входа в подкат, м/с.")]
    public float dartSlideMinSpeed = 5f;
    [Tooltip("Насколько опускается камера в приседе и подкате, метры.")]
    public float dartCameraDrop = 0.65f;
    [Tooltip("Высота капсулы в приседе и подкате, метры.")]
    public float dartCrouchCapsuleHeight = 1.1f;
    [Tooltip("Плавность изменения высоты, секунды.")]
    public float dartHeightSmoothTime = 0.12f;
    [Tooltip("Физическое торможение кнопкой S на скорости, м/с².")]
    public float reverseBrakeDecel = 33.3f;
    [Tooltip("Манёвренность: скорость поворота корпуса на месте, градусов/сек при полном отклонении стика.")]
    public float steeringSpeed = 35f;
    [Tooltip("Манёвренность: скорость поворота корпуса на максимальной скорости, градусов/сек.")]
    public float steeringSpeedAtMaxRun = 17.5f;
    [Tooltip("Доруливание в прыжке: плавность перетекания скорости к вводу, 0–1.")]
    [Range(0f, 1f)]
    public float airControl = 1f;

    [Header("Flight — планирование")]
    [Tooltip("Гравитация при планировании: 0 — отсутствует, 1 — обычная.")]
    [Range(0f, 1f)]
    public float glideGravityScale = 0f;
    [Tooltip("Максимальная горизонтальная скорость планирования, м/с.")]
    public float maxFlySpeed = 40f;
    [Tooltip("Базовая скорость планирования. При входе на большей скорости инерция сохраняется, м/с.")]
    public float glideSpeed = 12f;
    [Tooltip("Плавность набора или сброса горизонтальной скорости, м/с².")]
    public float glideAcceleration = 12f;
    [Tooltip("Скорость подруливания, градусов/сек.")]
    public float glideTurnSpeed = 120f;
    [Tooltip("Скорость потери высоты при парении с нулевым коэффициентом гравитации, м/с.")]
    public float glideSinkSpeed = 2f;
    [Tooltip("Плавность перехода вертикальной скорости к снижению, м/с².")]
    public float glideVerticalAcceleration = 18f;
    [Tooltip("Целевая вертикальная скорость пикирования по кнопке Dart, м/с.")]
    public float glideDiveSpeed = 30f;
    [Tooltip("Ускорение перехода в пикирование, м/с².")]
    public float glideDiveAcceleration = 45f;
    [Tooltip("Вертикальный импульс одного взмаха крыльями, м/с.")]
    public float wingFlapImpulse = 6f;
    [Tooltip("Максимальная частота взмахов крыльями, взмахов/сек. 0 отключает взмахи.")]
    public float wingFlapFrequency = 1f;

    [Header("Advanced — тонкая настройка")]
    // public float maxStopSpeed = 0.5f;            // скорость покоя

    public float moveWalke = 3f;                // скорость шага
    // public float moveWalkThreshold = 3f;        // предел Шага для смешивания
    // public float moveStanding = 0.1f;           // скорость покоя

    [Tooltip("Скорость поворота персонажа за взглядом юзера (VR).")]
    public float maxTurnSpeed = 30f;

    [Tooltip("Во сколько раз растёт рулевой поворот при полностью отпущенном газе.")]
    public float steeringBoostNoGas = 2.25f;
    [Tooltip("Множитель инерционного торможения при удержании боковой оси без газа.")]
    public float steeringCoastDecelMultiplier = 1f;
    [Tooltip("Боковое ускорение при доруливании на скорости, м/с².")]
    public float steeringCoastLateralAcceleration = 6f;
    [Tooltip("Максимальная наращиваемая боковая скорость при доруливании, м/с.")]
    public float steeringCoastMaxLateralSpeed = 4f;
    [Tooltip("Минимальная доля поворота скорости вместе с корпусом на высокой скорости.")]
    public float velocitySteerMinBlend = 0.35f;
    [Tooltip("Максимальная доля поворота скорости вместе с корпусом около шаговой скорости.")]
    public float velocitySteerMaxBlend = 1f;
    [Tooltip("Скорость автоматического доворота корпуса по движению, градусов/сек.")]
    public float autoLookTurnSpeed = 45f;
    [Tooltip("Реверс включается только когда скорость вперёд ниже этого множителя от шаговой.")]
    public float reverseEngageSpeedMultiplier = 3f;
    [Tooltip("Степень доруливания в прыжке: 0 — никакого управления в полёте, 1 — полное.")]
    [Range(0f, 1f)]
    public float airSteeringAuthority = 1f;
    // public float minTurnSpeed = 0.1f;   // скорость поворота персонажа за взлдядом юзера на большой скорости

    [Header("Jump / Boost")]
    public float jumpForce = 10f;                   // обычный прыжок
    public float boostMultiplier = 2f;             // усиление при Boost / рывке
    public float verticalBoostMultiplier = 1.5f;   // вертикальный взлёт с места

    [Header("Boost / Nitro")]
    public float boostCooldown = 1f;   // кулдаун между Boost
    public float boostDuration = 0.5f; // длительность расхода Boost

    [Header("силы/ dist / тормоза")]
    // убираем лишнее торможение
    // public float groundCheckDistance = 1.0f;
    public float flightLift = 2f;
    public float flightForwardForce = 4f;

    [Header("Rigidbody Physics")]
    public float mass = 30f;
    public float massFly = 0.001f;

    public float walkeDrag = 1f;
    public float groundDrag = 0.1f;
    public float flightDrag = 0f;

    public float angularDrag = 0.05f;
    public float angularDragWalke = 100f;
}

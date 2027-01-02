using UnityEngine;

[CreateAssetMenu(fileName = "BallCharacterConfig", menuName = "Character/BallCharacterConfig")]
public class BallCharacterConfig : ScriptableObject
{
    [Header("Main — настройки геймдизайнера")]
    [Tooltip("Максимальная скорость шага, м/с.")]
    public float maxWalkSpeed = 2f;            // скорость шага
    [Tooltip("Максимальная скорость бега, м/с.")]
    public float maxRunSpeed = 15f;             // скорость бега
    [Tooltip("Полная длительность импульса и подката, секунды. За это время пройденная дистанция равна идеальному обычному разгону.")]
    [Min(0.1f)]
    public float dartSlideDuration = 1.5f;
    [Tooltip("Длительность стартового рывка с наклоном корпуса до начала анимации подката, секунды.")]
    [Min(0f)]
    public float dartLaunchDuration = 0.18f;
    [Tooltip("Наклон визуальной модели вперёд в начале рывка, градусы. На физическое тело и камеру не влияет.")]
    [Range(0f, 80f)]
    public float dartLaunchLeanAngle = 45f;
    [Tooltip("За сколько секунд до конца физики запустить анимацию вставания.")]
    public float dartSlideEndLeadTime = 0.733f;
    [Tooltip("Сила ускорения, м/с².")]
    public float acceleration = 10f;            // сила ускорения
    [Tooltip("Угол склона, после которого тело соскальзывает под действием физики и увлекает камеру. 50° — ещё можно идти, 60° — уже скольжение.")]
    [Range(0f, 89f)]
    public float slopeSlideAngle = 55f;
    [Tooltip("Порог выхода из соскальзывания в обычный бег: множитель скорости шага. 1.2 — на 20% быстрее шага.")]
    [Min(1f)]
    public float slopeSlideExitSpeedMultiplier = 1.2f;

    [Header("Dart — пригибание, подкат и пикирование")]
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
    [Tooltip("Время постепенного выхода на максимальную скорость с нуля, секунды.")]
    public float flightTimeToMaxSpeed = 40f;
    [Tooltip("Доля максимальной скорости от прогресса разгона: 0 — вход в полёт, 1 — время максимума.")]
    public AnimationCurve flightSpeedOverTime = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.5f, 0.45f),
        new Keyframe(1f, 1f));
    [Tooltip("Скорость доворота корпуса за фактической траекторией на малой скорости, градусов/сек.")]
    public float glideTurnSpeed = 120f;
    [Tooltip("Скорость разворота траектории и корпуса на максимальной скорости, градусов/сек.")]
    public float glideTurnSpeedAtMaxSpeed = 35f;
    [Tooltip("Манёвренность по скорости: X — доля максимальной скорости, Y — переход от поворота на малой скорости к повороту на максимальной.")]
    public AnimationCurve flightTurnSpeedBySpeed = new AnimationCurve(
        new Keyframe(0f, 0f),
        new Keyframe(0.5f, 0.25f),
        new Keyframe(1f, 1f));
    [Tooltip("Время удержания A/D для выхода на полную силу поворота, секунды.")]
    public float flightSteeringTimeToMax = 1.5f;
    [Tooltip("Накопление силы поворота: X — доля времени удержания, Y — доля текущей скорости поворота.")]
    public AnimationCurve flightSteeringPowerOverHoldTime = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("Сколько секунд после остановки мыши полёт продолжает доворачиваться к её курсу.")]
    public float flightLookControlHoldTime = 3f;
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
    [Tooltip("Потеря горизонтальной скорости за один взмах, м/с.")]
    public float wingFlapSpeedLoss = 1.5f;
    [Tooltip("Максимальная частота взмахов крыльями, взмахов/сек. 0 отключает взмахи.")]
    public float wingFlapFrequency = 1f;

    [Tooltip("Время проигрывания падения перед началом подъёма, секунды.")]
    public float slipFallDuration = 0.4f;
    [Tooltip("Время подъёма после поскальзывания с заблокированным управлением, секунды.")]
    public float slipRecoveryDuration = 1f;

    [Header("Flight — обмен скорости на высоту")]
    [Tooltip("Минимальная горизонтальная скорость, на которой можно поднять нос, м/с.")]
    public float pullUpMinSpeed = 18f;
    [Tooltip("Ускорение вертикального подъёма при поднятии носа, м/с².")]
    public float pullUpAcceleration = 12f;
    [Tooltip("Максимальная вертикальная скорость подъёма носом, м/с.")]
    public float pullUpVerticalSpeed = 5f;
    [Tooltip("Потеря горизонтальной скорости при поднятии носа, м/с².")]
    public float pullUpSpeedCost = 8f;

    [Header("Flight — торможение кнопкой назад")]
    [Tooltip("Начальное торможение при удержании назад, м/с².")]
    public float flightBrakeDeceleration = 6f;
    [Tooltip("Максимальное торможение после полного удержания назад, м/с².")]
    public float flightBrakeMaxDeceleration = 24f;
    [Tooltip("Время нарастания торможения и снижения до максимума, секунды.")]
    public float flightBrakeRampTime = 2.5f;
    [Tooltip("Максимальная скорость снижения при удержании назад, м/с.")]
    public float flightBrakeMaxSinkSpeed = 8f;

    [Header("Flight — визуальный крен модели")]
    [Tooltip("Максимальный крен визуальной модели при боковом подруливании, градусы.")]
    public float flightMaxBankAngle = 20f;
    [Tooltip("Плавность входа в крен и возврата из него.")]
    public float flightBankSmooth = 6f;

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
    [Tooltip("Множитель силы разгона во время ускорения.")]
    [Min(1f)]
    public float boostAccelerationMultiplier = 2f;
    [Tooltip("Максимальный запас энергии ускорения.")]
    [Min(0.0001f)]
    public float boostMaxEnergy = 100f;
    [Tooltip("Расход энергии в секунду при активном ускорении.")]
    [Min(0f)]
    public float boostEnergyPerSecond = 25f;
    [Tooltip("Автоматическое восстановление энергии в секунду.")]
    [Min(0f)]
    public float boostEnergyRegenPerSecond = 4.5f;
    [Tooltip("Пауза перед восстановлением после ускорения, секунды.")]
    [Min(0f)]
    public float boostRegenDelay = 0.65f;
    [Tooltip("Минимальный запас для нового включения. После полного расхода отпустите Shift для повторного запуска.")]
    [Min(0f)]
    public float boostMinActivationEnergy = 15f;
    [Tooltip("Время плавного набора и сброса дополнительной скорости, секунды.")]
    [Min(0.01f)]
    public float boostTransitionDuration = 0.5f;

    [Header("Boost / Feedback")]
    [Tooltip("Множитель обычного FOV на пике ускорения. Чем выше значение, тем сильнее искривление пространства.")]
    [Range(1f, 1.8f)]
    public float boostFovMultiplier = 1.5f;
    [Tooltip("Доля обычной дистанции камеры от третьего лица на пике ускорения. 0.6 приближает камеру на 40 %. Только десктоп.")]
    [Range(0.4f, 1f)]
    public float boostCameraDistanceMultiplier = 0.6f;
    [Tooltip("Множитель времени следования камеры на пике ускорения. Меньше — камера быстрее догоняет персонажа: 0.25 — в 4 раза быстрее.")]
    [Range(0.1f, 1f)]
    public float boostCameraFollowSmoothMultiplier = 0.25f;
    [Tooltip("Плавность изменения FOV камеры, секунды.")]
    [Min(0.01f)]
    public float boostCameraSmoothTime = 0.18f;
    [Tooltip("Громкость звуков начала и завершения ускорения.")]
    [Range(0f, 1f)]
    public float boostSoundVolume = 0.85f;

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

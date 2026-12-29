using UnityEngine;

namespace Core.Character.Controllers
{
    /// <summary>Допуски захвата края. Все расстояния указаны в метрах.</summary>
    [CreateAssetMenu(fileName = "LedgeGrabSettings", menuName = "Character/Ledge Grab Settings")]
    public sealed class LedgeGrabSettings : ScriptableObject
    {
        [Tooltip("Включить захват краёв для этого персонажа.")]
        public bool isEnabled = true;
        [Tooltip("Слои платформ, за которые можно хвататься.")]
        public LayerMask ledgeMask = 1;

        [Header("Обнаружение")]
        [Tooltip("Дальность поиска стены перед персонажем.")]
        [Min(0.1f)] public float grabDistance = 2.5f;
        [Tooltip("Минимальная высота верхней грани относительно центра физического тела.")]
        public float minLedgeHeight = 0.2f;
        [Tooltip("Максимальная высота верхней грани относительно центра физического тела.")]
        public float maxLedgeHeight = 3f;
        [Tooltip("Нижняя точка поиска вертикальной стены относительно тела.")]
        public float minWallCheckHeight = 0.05f;
        [Tooltip("Верхняя точка поиска вертикальной стены относительно тела.")]
        public float maxWallCheckHeight = 1.3f;
        [Tooltip("Насколько луч заглубляется за найденную стену для поиска верхней грани.")]
        [Min(0.05f)] public float topProbeInset = 0.45f;
        [Tooltip("Максимальный наклон поверхности, на которую можно встать после подъёма.")]
        [Range(0f, 60f)] public float maxTopSlopeAngle = 45f;

        [Header("Положение на краю")]
        [Tooltip("Насколько центр тела находится ниже верхней грани при висе.")]
        [Min(0.2f)] public float hangBodyDrop = 1.25f;
        [Tooltip("Расстояние от центра тела до стены при висе.")]
        [Min(0.2f)] public float hangWallOffset = 2.48f;
        [Tooltip("Время плавного притягивания к найденной точке захвата, секунды.")]
        [Min(0f)] public float grabSnapDuration = 0.12f;

        [Header("Перемещение и подъём")]
        [Tooltip("Скорость перемещения вдоль края, м/с.")]
        [Min(0f)] public float shimmySpeed = 1.1f;
        [Tooltip("Полная длительность подъёма и шага на платформу, секунды.")]
        [Min(0.1f)] public float climbDuration = 1f;
        [Tooltip("Перемещение вглубь платформы во время подъёма и заключительного шага.")]
        [Min(0.2f)] public float climbForwardDistance = 0.75f;
        [Tooltip("Высота центра физического шара над платформой после подъёма.")]
        [Min(0f)] public float landingBodyHeight = 0.55f;
        [Tooltip("Радиус проверки свободного места над платформой.")]
        [Min(0.1f)] public float clearanceRadius = 0.35f;
        [Tooltip("Высота проверки свободного места над платформой.")]
        [Min(0.5f)] public float clearanceHeight = 1.6f;

        [Header("Прыжок от стены")]
        [Tooltip("Скорость отталкивания от стены в горизонтальном направлении, м/с.")]
        [Min(0f)] public float wallJumpOutSpeed = 6f;
        [Tooltip("Множитель обычной вертикальной скорости прыжка этого персонажа.")]
        [Min(0f)] public float wallJumpUpMultiplier = 1f;

        [Header("Debug")]
        [Tooltip("Показывать лучи поиска края в Scene View.")]
        public bool debugDraw;
    }
}

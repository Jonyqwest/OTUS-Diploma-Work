using UnityEngine;

namespace Core.Character.Events
{
    /// <summary>
    /// Цель, которую можно оглушить дальнобойным воздействием (снарядом).
    /// Отделено от ISlideKnockdownTarget: выстрел не является подкатом и
    /// не участвует в правилах сравнения скоростей ближнего боя.
    /// </summary>
    public interface IStunnable
    {
        void ApplyStun(Vector3 sourcePosition, float durationSeconds);
    }
}

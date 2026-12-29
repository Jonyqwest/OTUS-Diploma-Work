using Core.Character.Controllers;

namespace Core.Character.Events
{
    /// <summary>Объект, который может быть сбит с ног подкатом персонажа.</summary>
    public interface ISlideKnockdownTarget
    {
        bool TryTriggerSlideKnockDown(BallCharacterController source);
    }
}

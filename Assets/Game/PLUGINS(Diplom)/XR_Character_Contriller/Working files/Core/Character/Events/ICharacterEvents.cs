using System;

namespace Core.Character.Events
{
    public interface ICharacterEvents
    {
        event Action JumpStarted;
        event Action JumpEnded;

    }
}
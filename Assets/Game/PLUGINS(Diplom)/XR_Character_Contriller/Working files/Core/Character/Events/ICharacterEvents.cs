using System;

namespace Core.Character.Events
{
    public interface ICharacterEvents
    {
        event Action JumpStarted;
        event Action JumpOverStarted;
        event Action JumpEnded;
        event Action SlideStarted;
        event Action SlideEndRequested;
        event Action SlideCancelled;
        event Action WingFlapStarted;

    }
}
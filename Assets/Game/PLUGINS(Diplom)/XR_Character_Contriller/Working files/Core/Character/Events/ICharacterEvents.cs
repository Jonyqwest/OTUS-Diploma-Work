using System;

namespace Core.Character.Events
{
    public enum LandingKind
    {
        Normal,
        JumpOver,
        DartDive
    }

    public interface ICharacterEvents
    {
        event Action JumpStarted;
        event Action JumpOverStarted;
        event Action<LandingKind> JumpEnded;
        event Action SlideStarted;
        event Action SlideEndRequested;
        event Action SlideCancelled;
        event Action WingFlapStarted;
        event Action SlipStarted;
        event Action SlipRecoveryStarted;

    }
}
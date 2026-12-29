using TwinWings.Contracts;
using TwinWings.Core;

namespace TwinWings.Modes.Game
{
   public interface IGameHudInput
   {
      void PushBack();
      bool TryConsumeBack();
      void Clear();
   }

   public sealed class GameHudInput : IGameHudInput
   {
      private readonly InputChannel<Signal> _back = new();

      public void PushBack() => _back.Publish(default);
      public bool TryConsumeBack() => _back.TryConsume(out _);
      public void Clear() => _back.Clear();
   }

   public interface IGameHudPresenter : IUIPresenter
   {
      void OnBackClicked();
   }

   public sealed class GameHudPresenter : IGameHudPresenter
   {
      private readonly IGameHudInput _input;

      public GameHudPresenter(IGameHudInput input)
      {
         _input = input;
      }

      public void OnBackClicked() => _input.PushBack();
   }
}

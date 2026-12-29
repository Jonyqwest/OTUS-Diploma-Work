using TwinWings.Contracts;
using TwinWings.Core;

namespace TwinWings.Modes.Menu
{
   public interface IMenuInput
   {
      void PushPlay();
      bool TryConsumePlay();
      void Clear();
   }

   public sealed class MenuInput : IMenuInput
   {
      private readonly InputChannel<Signal> _play = new();

      public void PushPlay() => _play.Publish(default);
      public bool TryConsumePlay() => _play.TryConsume(out _);
      public void Clear() => _play.Clear();
   }

   public interface IMenuPresenter : IUIPresenter
   {
      void OnPlayClicked();
   }

   public sealed class MenuPresenter : IMenuPresenter
   {
      private readonly IMenuInput _input;

      public MenuPresenter(IMenuInput input)
      {
         _input = input;
      }

      public void OnPlayClicked() => _input.PushPlay();
   }
}

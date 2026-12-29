using UnityEngine;
using Zenject;

namespace TwinWings.Modes.Game
{
   public sealed class GameHudView : MonoBehaviour
   {
      private IGameHudPresenter _presenter;

      [Inject]
      public void Construct(IGameHudPresenter presenter)
      {
         _presenter = presenter;
      }

      private void OnGUI()
      {
         if (_presenter == null)
            return;

         GUILayout.BeginArea(new Rect(Screen.width - 180f, 20f, 160f, 60f), GUI.skin.box);
         if (GUILayout.Button("To menu"))
            _presenter.OnBackClicked();
         GUILayout.EndArea();
      }
   }
}

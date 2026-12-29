using UnityEngine;
using Zenject;

namespace TwinWings.Modes.Menu
{
   public sealed class MenuView : MonoBehaviour
   {
      private IMenuPresenter _presenter;

      [Inject]
      public void Construct(IMenuPresenter presenter)
      {
         _presenter = presenter;
      }

      private void OnGUI()
      {
         if (_presenter == null)
            return;

         GUILayout.BeginArea(new Rect(20f, 20f, 260f, 100f), GUI.skin.box);
         GUILayout.Label("Main menu");
         if (GUILayout.Button("Play"))
            _presenter.OnPlayClicked();
         GUILayout.EndArea();
      }
   }
}

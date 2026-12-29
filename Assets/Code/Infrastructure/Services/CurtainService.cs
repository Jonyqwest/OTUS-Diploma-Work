using TwinWings.Contracts;
using UnityEngine;

namespace TwinWings.Infrastructure
{
   public sealed class CurtainService : ICurtainService
   {
      private CurtainView _view;

      public bool IsShown => _view != null && _view.enabled;

      public void Show() => View().enabled = true;

      public void Hide()
      {
         if (_view != null)
            _view.enabled = false;
      }

      private CurtainView View()
      {
         if (_view != null)
            return _view;

         var go = new GameObject("[Curtain]");
         Object.DontDestroyOnLoad(go);
         _view = go.AddComponent<CurtainView>();
         return _view;
      }
   }
}

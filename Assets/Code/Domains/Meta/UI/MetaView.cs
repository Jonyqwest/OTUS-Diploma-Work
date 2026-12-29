using UnityEngine;
using Zenject;

namespace TwinWings.Domains.Meta
{
   public sealed class MetaView : MonoBehaviour
   {
      private IMetaPresenter _presenter;
      private int _balance;

      [Inject]
      public void Construct(IMetaPresenter presenter)
      {
         _presenter = presenter;
         _presenter.BalanceChanged += OnBalanceChanged;
         _presenter.Register();
      }

      private void OnDestroy()
      {
         if (_presenter != null)
            _presenter.BalanceChanged -= OnBalanceChanged;
      }

      private void OnBalanceChanged(int balance) => _balance = balance;

      private void OnGUI()
      {
         if (_presenter == null)
            return;

         GUILayout.BeginArea(new Rect(20f, 20f, 260f, 140f), GUI.skin.box);
         GUILayout.Label($"Колечки: {_balance}");
         if (GUILayout.Button("+10 колечек (тест)"))
            _presenter.OnAddClicked();
         if (GUILayout.Button("Тратить колечки (тест)"))
            _presenter.OnSpendClicked();
         GUILayout.EndArea();
      }
   }
}

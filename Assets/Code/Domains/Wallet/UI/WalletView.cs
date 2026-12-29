using UnityEngine;
using Zenject;

namespace TwinWings.Domains.Wallet
{
   public sealed class WalletView : MonoBehaviour
   {
      private IWalletPresenter _presenter;
      private int _balance;

      [Inject]
      public void Construct(IWalletPresenter presenter)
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
         GUILayout.Label($"Balance: {_balance}");
         if (GUILayout.Button("Earn"))
            _presenter.OnAddClicked();
         if (GUILayout.Button("Spend"))
            _presenter.OnSpendClicked();
         GUILayout.EndArea();
      }
   }
}

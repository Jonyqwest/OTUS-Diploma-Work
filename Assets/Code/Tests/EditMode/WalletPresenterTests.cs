using TwinWings.Domains.Wallet;
using NUnit.Framework;

namespace TwinWings.Tests
{
   public sealed class WalletPresenterTests
   {
      [Test]
      public void LateSubscriberGetsLastBalanceOnRegister()
      {
         var presenter = new WalletPresenter(new WalletInput());
         presenter.ShowBalance(30);

         int received = -1;
         presenter.BalanceChanged += balance => received = balance;
         presenter.Register();

         Assert.That(received, Is.EqualTo(30));
      }

      [Test]
      public void ClickBecomesIntentInChannel()
      {
         var input = new WalletInput();
         var presenter = new WalletPresenter(input);

         presenter.OnAddClicked();

         Assert.That(input.TryConsumeAdd(), Is.True);
         Assert.That(input.TryConsumeAdd(), Is.False);
      }
   }
}

using TwinWings.Domains.Meta;
using NUnit.Framework;

namespace TwinWings.Tests
{
   public sealed class MetaPresenterTests
   {
      [Test]
      public void LateSubscriberGetsLastBalanceOnRegister()
      {
         var presenter = new MetaPresenter(new MetaInput());
         presenter.ShowBalance(30);

         int received = -1;
         presenter.BalanceChanged += balance => received = balance;
         presenter.Register();

         Assert.That(received, Is.EqualTo(30));
      }

      [Test]
      public void ClickBecomesIntentInChannel()
      {
         var input = new MetaInput();
         var presenter = new MetaPresenter(input);

         presenter.OnAddClicked();

         Assert.That(input.TryConsumeAdd(), Is.True);
         Assert.That(input.TryConsumeAdd(), Is.False);
      }
   }
}

using TwinWings.Core;
using NUnit.Framework;

namespace TwinWings.Tests
{
   public sealed class InputChannelTests
   {
      [Test]
      public void LastPublishWinsAndConsumeClears()
      {
         var channel = new InputChannel<int>();
         channel.Publish(1);
         channel.Publish(2);

         Assert.That(channel.TryConsume(out int value), Is.True);
         Assert.That(value, Is.EqualTo(2));
         Assert.That(channel.TryConsume(out _), Is.False);
      }

      [Test]
      public void TryGetKeepsPayload()
      {
         var channel = new InputChannel<int>();
         channel.Publish(5);

         Assert.That(channel.TryGet(out _), Is.True);
         Assert.That(channel.TryGet(out int value), Is.True);
         Assert.That(value, Is.EqualTo(5));
      }
   }
}

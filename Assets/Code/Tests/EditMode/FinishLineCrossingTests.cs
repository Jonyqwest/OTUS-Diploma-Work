using NUnit.Framework;
using TwinWings.Race;
using UnityEngine;

namespace TwinWings.Tests
{
   public sealed class FinishLineCrossingTests
   {
      [Test]
      public void CrossingReturnsExactFractionAndPointOnLine()
      {
         bool hit = FinishLineCrossingMath.TryGetCrossing(
            new Vector3(2f, 1f, -10f), new Vector3(6f, 3f, 30f),
            Vector3.zero, Quaternion.identity, new Vector3(24f, 20f, 6f),
            out Vector3 point, out float fraction);

         Assert.That(hit, Is.True);
         Assert.That(fraction, Is.EqualTo(0.25f).Within(0.0001f));
         Assert.That(point.z, Is.EqualTo(0f).Within(0.0001f));
         Assert.That(point.x, Is.EqualTo(3f).Within(0.0001f));
      }

      [Test]
      public void HighSpeedJumpThroughWholeBoxStillCounts()
      {
         bool hit = FinishLineCrossingMath.TryGetCrossing(
            new Vector3(0f, 0f, -2f), new Vector3(0f, 0f, 200f),
            Vector3.zero, Quaternion.identity, new Vector3(20f, 10f, 1f),
            out Vector3 _, out float _);

         Assert.That(hit, Is.True);
      }

      [TestCase(15f, 0f, TestName = "OutsideWidthDoesNotCount")]
      [TestCase(0f, 12f, TestName = "OutsideHeightDoesNotCount")]
      public void OutsideRectangleDoesNotCount(float lateralX, float heightY)
      {
         bool hit = FinishLineCrossingMath.TryGetCrossing(
            new Vector3(lateralX, heightY, -5f), new Vector3(lateralX, heightY, 5f),
            Vector3.zero, Quaternion.identity, new Vector3(24f, 20f, 6f),
            out Vector3 _, out float _);

         Assert.That(hit, Is.False);
      }

      [Test]
      public void BackwardCrossingDoesNotCount()
      {
         bool hit = FinishLineCrossingMath.TryGetCrossing(
            new Vector3(0f, 0f, 4f), new Vector3(0f, 0f, -4f),
            Vector3.zero, Quaternion.identity, new Vector3(24f, 20f, 6f),
            out Vector3 _, out float _);

         Assert.That(hit, Is.False);
      }

      [Test]
      public void RotatedFinishUsesItsOwnWidthHeightAndDirection()
      {
         Vector3 center = new Vector3(100f, 50f, -30f);
         Quaternion rotation = Quaternion.Euler(0f, 90f, 0f);
         Vector3 previous = center + rotation * new Vector3(2f, 1f, -20f);
         Vector3 current = center + rotation * new Vector3(2f, 1f, 30f);

         bool hit = FinishLineCrossingMath.TryGetCrossing(previous, current, center, rotation,
            new Vector3(10f, 8f, 4f), out Vector3 point, out float fraction);

         Assert.That(hit, Is.True);
         Vector3 local = Quaternion.Inverse(rotation) * (point - center);
         Assert.That(local.x, Is.EqualTo(2f).Within(0.0001f));
         Assert.That(local.y, Is.EqualTo(1f).Within(0.0001f));
         Assert.That(local.z, Is.EqualTo(0f).Within(0.0001f));
         Assert.That(fraction, Is.EqualTo(0.4f).Within(0.0001f));
      }
   }
}

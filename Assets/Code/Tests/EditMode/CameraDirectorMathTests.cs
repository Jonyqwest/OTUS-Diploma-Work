using NUnit.Framework;
using TwinWings.Contracts;
using UnityEngine;

namespace TwinWings.Tests.EditMode
{
   public sealed class CameraDirectorMathTests
   {
      [Test]
      public void SmoothStepStartsAtZeroAndEndsAtOne()
      {
         Assert.That(CameraDirectorMath.Smooth01(0f), Is.EqualTo(0f));
         Assert.That(CameraDirectorMath.Smooth01(1f), Is.EqualTo(1f));
         Assert.That(CameraDirectorMath.Smooth01(0.5f), Is.EqualTo(0.5f).Within(0.001f));
         Assert.That(CameraDirectorMath.Smooth01(0.25f), Is.LessThan(0.25f));
      }

      [Test]
      public void PositionInterpolatesMonotonicallyTowardsTarget()
      {
         Vector3 a = Vector3.zero;
         Vector3 b = new Vector3(10f, 20f, -30f);
         Vector3 p0 = CameraDirectorMath.EvaluatePosition(a, b, 0f, 2f);
         Vector3 p1 = CameraDirectorMath.EvaluatePosition(a, b, 1f, 2f);
         Vector3 p2 = CameraDirectorMath.EvaluatePosition(a, b, 2f, 2f);

         Assert.That(p0, Is.EqualTo(a));
         Assert.That(p2, Is.EqualTo(b));
         Assert.That(Vector3.Distance(p1, a), Is.GreaterThan(Vector3.Distance(p0, a)));
         Assert.That(Vector3.Distance(p1, b), Is.GreaterThan(Vector3.Distance(p2, b)));
      }

      [Test]
      public void SafeLookRotationPointsForwardAtLookTarget()
      {
         Vector3 from = new Vector3(0f, 10f, 0f);
         Quaternion rot = CameraDirectorMath.SafeLookRotation(from, new Vector3(0f, 10f, 10f), Quaternion.identity);
         Vector3 forward = rot * Vector3.forward;
         Assert.That(forward.z, Is.GreaterThan(0.99f));
      }
   }
}

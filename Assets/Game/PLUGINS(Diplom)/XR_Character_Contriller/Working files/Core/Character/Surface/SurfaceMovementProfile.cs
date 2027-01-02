using System;
using System.Collections.Generic;
using UnityEngine;

namespace Core.Character.Surface
{
   [Serializable]
   public sealed class SurfaceMovementRule
   {
      public SurfaceType Type;
      [Min(0f)] public float SpeedMultiplier = 1f;
      [Min(0f)] public float AccelerationMultiplier = 1f;
      [Min(0f)] public float BrakingMultiplier = 1f;
      [Min(0f)] public float SteeringMultiplier = 1f;
      public SurfaceReaction Reaction;

      public static SurfaceMovementRule CreateDefault(SurfaceType type)
      {
         switch (type)
         {
            case SurfaceType.Road:
               return Create(type, 1.1f, 1f, 1f, 1f, SurfaceReaction.None);
            case SurfaceType.Grass:
               return Create(type, 0.85f, 0.9f, 0.95f, 0.9f, SurfaceReaction.None);
            case SurfaceType.Dirt:
               return Create(type, 0.75f, 0.8f, 0.85f, 0.85f, SurfaceReaction.None);
            case SurfaceType.Water:
               return Create(type, 0.45f, 0.55f, 0.6f, 0.65f, SurfaceReaction.None);
            case SurfaceType.Cloud:
               return Create(type, 1f, 1f, 1f, 1f, SurfaceReaction.EnterFlight);
            case SurfaceType.Snow:
               return Create(type, 0.75f, 0.65f, 0.85f, 0.8f, SurfaceReaction.None);
            case SurfaceType.Ice:
               return Create(type, 1f, 0.3f, 0.12f, 0.25f, SurfaceReaction.None);
            case SurfaceType.Underwater:
               return Create(type, 0.6f, 0.7f, 0.8f, 0.65f, SurfaceReaction.EnterSwim);
            default:
               return Create(SurfaceType.Unknown, 1f, 1f, 1f, 1f, SurfaceReaction.None);
         }
      }

      private static SurfaceMovementRule Create(
         SurfaceType type,
         float speed,
         float acceleration,
         float braking,
         float steering,
         SurfaceReaction reaction) =>
         new SurfaceMovementRule
         {
            Type = type,
            SpeedMultiplier = speed,
            AccelerationMultiplier = acceleration,
            BrakingMultiplier = braking,
            SteeringMultiplier = steering,
            Reaction = reaction
         };
   }

   [CreateAssetMenu(fileName = "SurfaceMovementProfile", menuName = "Character/Surface Movement Profile")]
   public sealed class SurfaceMovementProfile : ScriptableObject
   {
      public List<SurfaceMovementRule> Rules = new List<SurfaceMovementRule>();
      [Min(0.01f)] public float MultiplierSmoothTime = 0.2f;
      [Min(0.02f)] public float SampleInterval = 0.1f;

      public SurfaceMovementRule GetRule(SurfaceType type)
      {
         for (int i = 0; i < Rules.Count; i++)
         {
            if (Rules[i] != null && Rules[i].Type == type)
               return Rules[i];
         }

         return SurfaceMovementRule.CreateDefault(type);
      }
   }
}

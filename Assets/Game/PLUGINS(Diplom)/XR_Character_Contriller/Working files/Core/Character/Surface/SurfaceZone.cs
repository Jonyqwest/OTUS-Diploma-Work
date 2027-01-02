using System.Collections.Generic;
using UnityEngine;

namespace Core.Character.Surface
{
   [RequireComponent(typeof(BoxCollider))]
   public sealed class SurfaceZone : MonoBehaviour
   {
      private static readonly List<SurfaceZone> ActiveZones = new List<SurfaceZone>();

      public SurfaceType Type = SurfaceType.Road;
      [Tooltip("Большее значение имеет приоритет над остальными пересекающимися зонами.")]
      public int Priority = 100;
      [Tooltip("Применять тип, даже если персонаж не стоит на земле. Для Underwater включается автоматически.")]
      public bool AppliesInAir;

      private BoxCollider _box;

      internal static IReadOnlyList<SurfaceZone> Active => ActiveZones;
      internal bool IsEnvironmentVolume => AppliesInAir || Type == SurfaceType.Underwater;

      [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
      private static void ResetStatic() => ActiveZones.Clear();

      private void Awake()
      {
         _box = GetComponent<BoxCollider>();
         _box.isTrigger = true;
      }

      private void OnEnable()
      {
         _box = GetComponent<BoxCollider>();
         if (!ActiveZones.Contains(this))
            ActiveZones.Add(this);
      }

      private void OnDisable() => ActiveZones.Remove(this);

      internal bool Contains(Vector3 point)
      {
         if (_box == null || !_box.enabled)
            return false;

         Vector3 local = transform.InverseTransformPoint(point) - _box.center;
         Vector3 half = _box.size * 0.5f;
         return Mathf.Abs(local.x) <= half.x &&
                Mathf.Abs(local.y) <= half.y &&
                Mathf.Abs(local.z) <= half.z;
      }
   }
}

using UnityEngine;

namespace Core.Character.Surface
{
   public sealed class SurfaceTag : MonoBehaviour
   {
      [Tooltip("Поверхность, которую получит персонаж при контакте с этим коллайдером.")]
      public SurfaceType Type = SurfaceType.Grass;
   }
}

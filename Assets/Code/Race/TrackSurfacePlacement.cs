using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace TwinWings.Race
{
   // Разовая расстановочная операция. Никакого постоянного слежения за рельефом после приземления не включается.
   public static class TrackSurfacePlacement
   {
      public static bool SnapToSurface(Transform target)
      {
         if (target == null)
            return false;

         Vector3 position = target.position;
         Vector3 origin = position + Vector3.up * 1000f;
         RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 2500f,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);
         Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

         foreach (RaycastHit hit in hits)
         {
            Collider collider = hit.collider;
            if (collider == null || collider.transform.IsChildOf(target))
               continue;
            // Все объекты редактора предпросмотра имеют HideAndDontSave и не являются рельефом.
            if ((collider.gameObject.hideFlags & HideFlags.HideAndDontSave) != 0)
               continue;
            // Не приземляем маркер на персонажей, фантомов и другие физические тела.
            if (collider.attachedRigidbody != null)
               continue;

#if UNITY_EDITOR
            Undo.RecordObject(target, "Приземлить маркер трассы");
#endif
            float groundY = hit.point.y;
            target.position = new Vector3(position.x, groundY, position.z);

            // У префаба FINISH pivot не совпадает с нижним краем декоративной платформы:
            // поднимаем маркер так, чтобы нижний край видимого превью лёг на поверхность.
            if (target.GetComponent<TrackFinishMarker>() != null)
               target.position = AlignFinishVisualBottom(target, groundY);

#if UNITY_EDITOR
            if (target.gameObject.scene.IsValid())
               EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
#endif
            return true;
         }
         return false;
      }

      private static Vector3 AlignFinishVisualBottom(Transform target, float groundY)
      {
         Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
         float lowestVisualY = float.MaxValue;
         foreach (Renderer renderer in renderers)
         {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
               continue;
            lowestVisualY = Mathf.Min(lowestVisualY, renderer.bounds.min.y);
         }

         if (lowestVisualY >= float.MaxValue)
            return target.position;
         return target.position + Vector3.up * (groundY - lowestVisualY);
      }
   }
}

using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TwinWings.Contracts;
using TwinWings.Data;
using TwinWings.Race;
using UnityEngine;
using Zenject;

namespace TwinWings.Bridges
{
   // Удобная проверка ICameraDirector прямо в сцене: панель кнопок и горячие клавиши (по умолчанию панель видна, клавиши выключены).
   // Кнопки: свободная камера, вернуть на риг, перелёт к Харе, мини-катсцена из 3 шотов вокруг старта.
   public sealed class CameraDirectorDebugPanel : MonoBehaviour
   {
      public ICameraDirector Director { get; set; }

      public bool showPanel = true;
      public bool enableHotkeys = false;
      public KeyCode freeModeKey = KeyCode.F6;
      public KeyCode attachRigKey = KeyCode.F7;
      public KeyCode demoShotsKey = KeyCode.F8;

      [Inject(Optional = true)]
      public void InjectDirector(ICameraDirector director)
      {
         if (director != null)
            Director = director;
      }

      private ICameraDirector EffectiveDirector
      {
         get
         {
            if (Director == null)
               Director = new CameraDirector();
            return Director;
         }
      }

      private void Update()
      {
         if (!enableHotkeys)
            return;

         if (Input.GetKeyDown(freeModeKey))
            EffectiveDirector.DetachToFreeAsync().Forget();
         if (Input.GetKeyDown(attachRigKey))
            EffectiveDirector.AttachToRigAsync().Forget();
         if (Input.GetKeyDown(demoShotsKey))
            PlayDemoShotsAsync();
      }

      private void OnGUI()
      {
         if (!showPanel)
            return;

         GUIStyle style = new GUIStyle(GUI.skin.button) { fontSize = 18 };
         GUILayout.BeginArea(new Rect(14f, 20f, 340f, 240f), GUI.skin.box);
         GUILayout.Label("Камера — директор (режим: " + EffectiveDirector.Mode + ")");

         if (GUILayout.Button("Отвязать — свободная камера (F6)", style, GUILayout.Height(38f)))
            EffectiveDirector.DetachToFreeAsync().Forget();

         if (GUILayout.Button("Привязать к ригу контроллера (F7)", style, GUILayout.Height(38f)))
            EffectiveDirector.AttachToRigAsync().Forget();

         if (GUILayout.Button("Шот: общий план решётки", style, GUILayout.Height(38f)))
            EffectiveDirector.PlayShotAsync(BuildOverviewShot(), ResolveDemoAnchor()).Forget();

         if (GUILayout.Button("Мини-катсцена: 3 шота вокруг старта (F8)", style, GUILayout.Height(38f)))
            PlayDemoShotsAsync();

         GUILayout.EndArea();
      }

      private Transform _demoAnchor;

      private Transform ResolveDemoAnchor()
      {
         if (_demoAnchor == null)
         {
            _demoAnchor = new GameObject("CameraDirectorDemoAnchor").transform;
            TrackDefinition track = Resources.Load<TrackDefinition>("TrackDefinitions/paradise-tutorial-01");
            if (track != null && track.spawnSlots != null && track.spawnSlots.Count > 0)
            {
               Vector3 sum = Vector3.zero;
               int n = Mathf.Min(9, track.spawnSlots.Count);
               for (int i = 0; i < n; i++) sum += track.spawnSlots[i].position;
               Vector3 localCenter = sum / n;
               TrackInstance instance = TrackInstance.Find(track);
               _demoAnchor.position = instance != null
                  ? instance.ToWorld(localCenter)
                  : TrackCoordinateMath.ToWorld(track, localCenter, Vector3.zero, Quaternion.identity);
               _demoAnchor.rotation = instance != null
                  ? instance.ToWorldRotation(track.spawnSlots[0].rotation)
                  : track.spawnSlots[0].rotation;
            }
         }
         return _demoAnchor;
      }

      private static CameraShot BuildOverviewShot() => new CameraShot
      {
         shotName = "Overview",
         moveDuration = 1.8f,
         holdDuration = 1.0f,
         positionOffset = new Vector3(0f, 22f, -42f),
         lookAtOffset = new Vector3(0f, 2f, 0f),
      };

      private void PlayDemoShotsAsync()
      {
         var shots = new List<CameraShot>
         {
            new CameraShot { shotName = "LeftSweep", moveDuration = 1.2f, holdDuration = 0.5f, positionOffset = new Vector3(-28f, 14f, -20f), lookAtOffset = new Vector3(0f, 3f, 4f) },
            new CameraShot { shotName = "RightSweep", moveDuration = 1.2f, holdDuration = 0.5f, positionOffset = new Vector3(28f, 14f, -20f), lookAtOffset = new Vector3(0f, 3f, 4f) },
            new CameraShot { shotName = "CenterHero", moveDuration = 1.3f, holdDuration = 1.0f, positionOffset = new Vector3(0f, 20f, -40f), lookAtOffset = new Vector3(0f, 2f, 0f) },
         };
         EffectiveDirector.PlayShotsAsync(shots, ResolveDemoAnchor()).Forget();
      }
   }
}

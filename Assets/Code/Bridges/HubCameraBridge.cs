using System.Threading;
using Core.Character.Controllers;
using Cysharp.Threading.Tasks;
using TwinWings.Contracts;
using UnityEngine;

namespace TwinWings.Bridges
{
   // Бесшовный переход хаб ↔ Хара через вечную камеру ControllerFacade:
   // единственная камера остаётся на месте, переключается только её цель управления.
   public sealed class HubCameraBridge : IHubCameraBridge
   {
      private readonly ControllerFacade _controller;
      private readonly GameObject _haraPrefab;
      private readonly WingsFlightBridge _wingsBridge;

      private GameObject _haraInstance;
      private AvatarFacade _haraAvatar;

      public HubCameraBridge(ControllerFacade controller, GameObject haraPrefab, WingsFlightBridge wingsBridge)
      {
         _controller = controller;
         _haraPrefab = haraPrefab;
         _wingsBridge = wingsBridge;
      }

      public async UniTask PossessHaraAsync(Vector3 spawnPosition, Quaternion spawnRotation, CancellationToken ct)
      {
         if (_controller == null || _haraPrefab == null)
         {
            Debug.LogError("[HubCameraBridge] Controller или Hara prefab не назначены в BridgeInstaller.");
            return;
         }

         if (_haraInstance == null)
         {
            _haraInstance = Object.Instantiate(_haraPrefab, spawnPosition, spawnRotation);
            _haraAvatar = _haraInstance.GetComponentInChildren<AvatarFacade>();
         }
         else
         {
            _haraInstance.transform.position = spawnPosition;
            _haraInstance.transform.rotation = spawnRotation;
         }

         if (_haraAvatar == null)
         {
            Debug.LogError("[HubCameraBridge] На префабе Хары не найден AvatarFacade.");
            return;
         }

         _haraAvatar.transform.SetPositionAndRotation(spawnPosition, spawnRotation);
         if (_wingsBridge != null)
            _wingsBridge.BindAvatar(_haraAvatar);

         // Подсовываем юниту нашу вечную камеру: сама камера не пересоздаётся.
         _controller.Possess(_haraAvatar);
         await UniTask.Yield(ct);
      }

      public async UniTask ReturnToHubOverviewAsync()
      {
         if (_controller != null)
            _controller.ReturnToObserver(placeAboveCurrentUnit: true);

         await UniTask.Yield();
      }
   }
}

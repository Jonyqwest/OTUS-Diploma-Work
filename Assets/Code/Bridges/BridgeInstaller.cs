using Core.Character.Controllers;
using TwinWings.Contracts;
using UnityEngine;
using Zenject;

namespace TwinWings.Bridges
{
   // Вешается на SceneContext сцены заезда/хаба (либо добавляется в её Installers).
   // Ничего не бросает в InstallBindings — при пустых ссылках пишет предупреждение.
   public sealed class BridgeInstaller : MonoInstaller
   {
      [SerializeField] private WingsFlightBridge _wingsBridge;
      [SerializeField] private ControllerFacade _controller;
      [SerializeField] private GameObject _haraPrefab;

      public override void InstallBindings()
      {
         // Единый инструмент управления вечной камерой — один экземпляр на контейнер.
         Container.Bind<ICameraDirector>().To<CameraDirector>().AsSingle();

         if (_wingsBridge != null)
         {
            Container.Bind<IWingsFlightBridge>().FromInstance(_wingsBridge).AsSingle();
            Container.Bind<WingsFlightBridge>().FromInstance(_wingsBridge).AsSingle();
         }
         else
         {
            Debug.LogWarning("[BridgeInstaller] WingsFlightBridge не назначен.");
         }

         if (_controller != null && _wingsBridge != null && _haraPrefab != null)
         {
            var cameraBridge = new HubCameraBridge(_controller, _haraPrefab, _wingsBridge);
            Container.Bind<IHubCameraBridge>().FromInstance(cameraBridge).AsSingle();
         }
         else
         {
            Debug.LogWarning("[BridgeInstaller] Для IHubCameraBridge нужны ControllerFacade, WingsFlightBridge и префаб Хары.");
         }
      }
   }
}

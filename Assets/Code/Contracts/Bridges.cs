using System.Threading;
using Cysharp.Threading.Tasks;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Contracts
{
   // Мост к контроллеру крыльев: только данные и простые команды, без типов плагина.
   public interface IWingsFlightBridge
   {
      Vector3 Position { get; }
      Quaternion Rotation { get; }
      float Speed { get; }
      WingTuningData BaseTuning { get; }

      void ApplyTuning(WingTuningData tuning);
      void SetControlEnabled(bool enabled);
      void Teleport(Vector3 position, Quaternion rotation);
   }

   // Мост бесшовной камеры: посадка в Хару и возврат в обзорного наблюдателя хаба.
   public interface IHubCameraBridge
   {
      UniTask PossessHaraAsync(Vector3 spawnPosition, Quaternion spawnRotation, CancellationToken ct);
      UniTask ReturnToHubOverviewAsync();
   }
}

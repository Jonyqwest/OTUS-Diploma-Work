using TwinWings.Contracts;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Infrastructure
{
   public sealed class ConfigService : IConfigService
   {
      public GameConfig Game { get; private set; }

      public void Load()
      {
         Game = Resources.Load<GameConfig>(GameConfig.ResourcePath);
         if (Game != null)
            return;

         Debug.LogWarning($"[Configs] Resources/{GameConfig.ResourcePath} not found, using defaults.");
         Game = ScriptableObject.CreateInstance<GameConfig>();
      }
   }
}

using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Race
{
   // Корень «сцены-сборочного стенда» трассы: маркеры-дети собираются в TrackDefinition.
   public sealed class TrackAuthoringRoot : MonoBehaviour
   {
      public string trackId = "paradise-tutorial-01";
      public int trackVersion = 1;
      public int landscapeVersion = 1;
      public string sceneName = "Race_ParadiseTutorial";

      [SerializeField] private TrackDefinition _definition;
      public TrackDefinition Definition => _definition;

      public void SetDefinition(TrackDefinition definition) => _definition = definition;
   }
}

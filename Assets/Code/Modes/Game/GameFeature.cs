using TwinWings.Contracts;
using TwinWings.Core;
using TwinWings.Domains.Meta;
using TwinWings.Systems;
using TwinWings.Modes.Flow;
using TwinWings.Race;
using UnityEngine;
using Zenject;

namespace TwinWings.Modes.Game
{
   public sealed class GameFeature : ModeFeature
   {
      public GameFeature(ISystemsWorldService ecs, IInstantiator instantiator) : base(ecs, instantiator)
      {
      }

      protected override void Compose()
      {
         AddModule<FlowModule>();
         AddModule<RaceTrackModule>();
         AddSystem<GameWalletSystem>(FrameStage.Domains);
         AddSystem<GameBackSystem>(FrameStage.Scenario);
         AddModule<MetaUiModule>();
      }
   }

   public sealed class GameWalletSystem : ModeSystem
   {
      private readonly IMetaInput _input;
      private readonly IMetaProgress _wallet;
      private readonly IConfigService _configs;

      public GameWalletSystem(IMetaInput input, IMetaProgress wallet, IConfigService configs)
      {
         _input = input;
         _wallet = wallet;
         _configs = configs;
      }

      public override void Run()
      {
         if (_input.TryConsumeAdd())
            _wallet.Add(_configs.Game.RewardStep);

         if (_input.TryConsumeSpend() && !_wallet.TrySpend(_configs.Game.SpendStep))
            Debug.Log("[Game] Not enough funds.");
      }
   }

   public sealed class GameBackSystem : ModeSystem
   {
      private readonly IGameHudInput _input;
      private readonly IChangeStateCommand _changeState;

      public GameBackSystem(IGameHudInput input, IChangeStateCommand changeState)
      {
         _input = input;
         _changeState = changeState;
      }

      public override void Run()
      {
         if (_input.TryConsumeBack())
            _changeState.Menu();
      }
   }
}

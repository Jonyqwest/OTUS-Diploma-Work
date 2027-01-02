using NUnit.Framework;
using TwinWings.Contracts;
using TwinWings.Core;
using TwinWings.Data;
using TwinWings.Domains.Meta;
using TwinWings.Modes.Game.Race;

namespace TwinWings.Tests.EditMode
{
   public sealed class RaceRewardServiceTests
   {
      [Test]
      public void FinishRewardUpdatesWalletAndSavesSharedProgressOnce()
      {
         var wallet = new FakeWallet(100);
         var saves = new FakeSaveLoad();
         var service = new RaceRewardService(wallet, saves);

         bool granted = service.GrantAndSave(new RaceFinishResult(1, 8, 42f, 12, 25, null));

         Assert.That(granted, Is.True);
         Assert.That(wallet.Balance, Is.EqualTo(125));
         Assert.That(wallet.AddCalls, Is.EqualTo(1));
         Assert.That(saves.SaveCalls, Is.EqualTo(1));
      }

      [Test]
      public void EmptyRewardDoesNotTouchWalletOrWriteSave()
      {
         var wallet = new FakeWallet(100);
         var saves = new FakeSaveLoad();
         var service = new RaceRewardService(wallet, saves);

         bool granted = service.GrantAndSave(new RaceFinishResult(4, 8, 42f, 0, 0, null));

         Assert.That(granted, Is.False);
         Assert.That(wallet.Balance, Is.EqualTo(100));
         Assert.That(wallet.AddCalls, Is.EqualTo(0));
         Assert.That(saves.SaveCalls, Is.EqualTo(0));
      }

      private sealed class FakeSaveLoad : ISaveLoadService
      {
         public int SaveCalls { get; private set; }
         public bool HasSave => SaveCalls > 0;
         public void Load() { }
         public void Save() => SaveCalls++;
      }

      private sealed class FakeWallet : IMetaProgress
      {
         public FakeWallet(int balance) => Balance = balance;
         public int Balance { get; private set; }
         public int AddCalls { get; private set; }
         public int CompletedMissions => 0;
         public void Add(int amount) { AddCalls++; Balance += amount; }
         public bool TrySpend(int amount) => false;
         public int GetLevel(WingUpgradeId id) => 0;
         public int GetPrice(WingUpgradeId id) => 0;
         public bool TryBuyUpgrade(WingUpgradeId id) => false;
         public void RegisterMissionCompleted() { }
         public WingTuningData BuildTuning(WingTuningData baseTuning) => baseTuning;
      }
   }
}

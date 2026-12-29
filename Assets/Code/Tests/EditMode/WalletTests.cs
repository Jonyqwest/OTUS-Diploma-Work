using System.Collections.Generic;
using TwinWings.Contracts;
using TwinWings.Data;
using TwinWings.Domains.Wallet;
using TwinWings.Systems;
using NUnit.Framework;
using UnityEngine;

namespace TwinWings.Tests
{
   public sealed class WalletTests
   {
      private sealed class FakeEvents : IWalletEvents
      {
         public readonly List<(int Balance, int Delta)> Published = new();
         private readonly List<WalletChangedFact> _facts = new();

         public IReadOnlyList<WalletChangedFact> Facts => _facts;

         public void Changed(int balance, int delta)
         {
            Published.Add((balance, delta));
            _facts.Add(new WalletChangedFact(balance, delta));
         }
      }

      private sealed class FakeConfigs : IConfigService
      {
         public GameConfig Game { get; } = ScriptableObject.CreateInstance<GameConfig>();

         public void Load()
         {
         }
      }

      private FakeEvents _events;
      private FakeConfigs _configs;
      private WalletAggregate _wallet;

      [SetUp]
      public void SetUp()
      {
         _events = new FakeEvents();
         _configs = new FakeConfigs();
         _wallet = new WalletAggregate(_events, _configs);
      }

      [TearDown]
      public void TearDown() => Object.DestroyImmediate(_configs.Game);

      [Test]
      public void NewGameStartsWithConfigBalanceWithoutFacts()
      {
         _configs.Game.StartBalance = 40;

         _wallet.LoadProgress(new GameProgress());

         Assert.That(_wallet.Balance, Is.EqualTo(40));
         Assert.That(_events.Published, Is.Empty);
      }

      [Test]
      public void AddPublishesFact()
      {
         _wallet.LoadProgress(new GameProgress { Wallet = new WalletData { Balance = 10 } });

         _wallet.Add(5);

         Assert.That(_wallet.Balance, Is.EqualTo(15));
         Assert.That(_events.Published, Is.EqualTo(new[] { (15, 5) }));
      }

      [Test]
      public void SpendOverBalanceIsRefusedSilently()
      {
         _wallet.LoadProgress(new GameProgress { Wallet = new WalletData { Balance = 10 } });

         Assert.That(_wallet.TrySpend(11), Is.False);
         Assert.That(_wallet.Balance, Is.EqualTo(10));
         Assert.That(_events.Published, Is.Empty);
      }

      [Test]
      public void UpdateProgressWritesBalance()
      {
         var progress = new GameProgress { Wallet = new WalletData { Balance = 10 } };
         _wallet.LoadProgress(progress);
         _wallet.Add(7);

         _wallet.UpdateProgress(progress);

         Assert.That(progress.Wallet.Balance, Is.EqualTo(17));
      }
   }
}

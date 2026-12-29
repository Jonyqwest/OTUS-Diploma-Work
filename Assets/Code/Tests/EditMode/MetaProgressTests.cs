using System.Collections.Generic;
using TwinWings.Contracts;
using TwinWings.Data;
using TwinWings.Domains.Meta;
using TwinWings.Systems;
using NUnit.Framework;
using UnityEngine;

namespace TwinWings.Tests
{
   public sealed class MetaProgressTests
   {
      private sealed class FakeEvents : IMetaEvents
      {
         public readonly List<(int Balance, int Delta)> Published = new();
         private readonly List<MetaChangedFact> _facts = new();

         public IReadOnlyList<MetaChangedFact> Facts => _facts;

         public void Changed(int balance, int delta)
         {
            Published.Add((balance, delta));
            _facts.Add(new MetaChangedFact(balance, delta));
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
      private MetaProgressAggregate _wallet;

      [SetUp]
      public void SetUp()
      {
         _events = new FakeEvents();
         _configs = new FakeConfigs();
         _wallet = new MetaProgressAggregate(_events, _configs);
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
         _wallet.LoadProgress(new GameProgress { MetaProgress = new MetaProgressData { Balance = 10 } });

         _wallet.Add(5);

         Assert.That(_wallet.Balance, Is.EqualTo(15));
         Assert.That(_events.Published, Is.EqualTo(new[] { (15, 5) }));
      }

      [Test]
      public void SpendOverBalanceIsRefusedSilently()
      {
         _wallet.LoadProgress(new GameProgress { MetaProgress = new MetaProgressData { Balance = 10 } });

         Assert.That(_wallet.TrySpend(11), Is.False);
         Assert.That(_wallet.Balance, Is.EqualTo(10));
         Assert.That(_events.Published, Is.Empty);
      }

      [Test]
      public void UpdateProgressWritesBalance()
      {
         var progress = new GameProgress { MetaProgress = new MetaProgressData { Balance = 10 } };
         _wallet.LoadProgress(progress);
         _wallet.Add(7);

         _wallet.UpdateProgress(progress);

         Assert.That(progress.MetaProgress.Balance, Is.EqualTo(17));
      }
   }
}

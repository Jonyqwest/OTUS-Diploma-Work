using System;
using System.Collections.Generic;
using TwinWings.Data;

namespace TwinWings.Modes.Game.Race
{
   public enum PlayerStartSlotMode
   {
      Fixed = 0,
      RoundRobin = 1,
      Random = 2,
   }

   // Выбирает стартовый слот самого игрока. При записи собственных фантомов RoundRobin равномерно
   // наполняет базу по всем слотам трассы (каждая запись потом бежит строго из своего слота).
   public sealed class PlayerStartSlotSelector
   {
      private readonly PlayerStartSlotMode _mode;
      private readonly Random _rng;
      private int _lastSlot = -1;
      private bool _hasSelected;

      public PlayerStartSlotSelector(PlayerStartSlotMode mode, int seed = 12345)
      {
         _mode = mode;
         _rng = new Random(seed);
      }

      public int SelectNextSlot(TrackDefinition track, int preferredSlotIndex)
      {
         if (track == null || track.spawnSlots == null || track.spawnSlots.Count == 0)
            return preferredSlotIndex;

         if (!ContainsSlot(track.spawnSlots, preferredSlotIndex))
            preferredSlotIndex = track.spawnSlots[0].slotIndex;

         if (!_hasSelected || _mode == PlayerStartSlotMode.Fixed)
         {
            _hasSelected = true;
            _lastSlot = preferredSlotIndex;
            return _lastSlot;
         }

         int result = preferredSlotIndex;
         if (_mode == PlayerStartSlotMode.RoundRobin)
         {
            int currentIndex = IndexOfSlot(track.spawnSlots, _lastSlot);
            result = track.spawnSlots[(currentIndex + 1) % track.spawnSlots.Count].slotIndex;
         }
         else if (_mode == PlayerStartSlotMode.Random)
         {
            int currentIndex = IndexOfSlot(track.spawnSlots, _lastSlot);
            int nextIndex = track.spawnSlots.Count == 1
               ? currentIndex
               : (currentIndex + 1 + _rng.Next(track.spawnSlots.Count - 1)) % track.spawnSlots.Count;
            result = track.spawnSlots[nextIndex].slotIndex;
         }

         _lastSlot = result;
         return result;
      }

      // Выбор только из разрешённого набора слотов (например, первый ряд решётки — игрок никогда не попадает в задние ряды).
      public int SelectNextSlot(IReadOnlyList<int> candidateSlots, int preferredSlot)
      {
         if (candidateSlots == null || candidateSlots.Count == 0)
            return preferredSlot;

         int first = ContainsInt(candidateSlots, preferredSlot) ? preferredSlot : candidateSlots[0];
         if (!_hasSelected || _mode == PlayerStartSlotMode.Fixed)
         {
            _hasSelected = true;
            _lastSlot = first;
            return _lastSlot;
         }

         int currentIndex = IndexOfInt(candidateSlots, _lastSlot);
         if (currentIndex < 0) currentIndex = 0;

         int result = first;
         if (_mode == PlayerStartSlotMode.RoundRobin)
         {
            result = candidateSlots[(currentIndex + 1) % candidateSlots.Count];
         }
         else if (_mode == PlayerStartSlotMode.Random && candidateSlots.Count > 1)
         {
            result = candidateSlots[(currentIndex + 1 + _rng.Next(candidateSlots.Count - 1)) % candidateSlots.Count];
         }

         _lastSlot = result;
         return result;
      }

      private static bool ContainsInt(IReadOnlyList<int> list, int value)
      {
         for (int i = 0; i < list.Count; i++) if (list[i] == value) return true;
         return false;
      }

      private static int IndexOfInt(IReadOnlyList<int> list, int value)
      {
         for (int i = 0; i < list.Count; i++) if (list[i] == value) return i;
         return -1;
      }

      private static bool ContainsSlot(List<TrackSpawnSlot> slots, int slotIndex)
      {
         for (int i = 0; i < slots.Count; i++)
         {
            if (slots[i].slotIndex == slotIndex)
               return true;
         }
         return false;
      }

      private static int IndexOfSlot(List<TrackSpawnSlot> slots, int slotIndex)
      {
         for (int i = 0; i < slots.Count; i++)
         {
            if (slots[i].slotIndex == slotIndex)
               return i;
         }
         return 0;
      }
   }
}

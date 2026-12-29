using System;
using System.Collections.Generic;
using TwinWings.Contracts;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Infrastructure
{
   public sealed class SaveLoadService : ISaveLoadService
   {
      public const string FileName = "progress.json";

      private readonly IProgressService _progress;
      private readonly ISaveFileStorage _storage;
      private readonly List<ISaveParticipant> _participants;

      public bool HasSave { get; private set; }

      public SaveLoadService(IProgressService progress, ISaveFileStorage storage, List<ISaveParticipant> participants)
      {
         _progress = progress;
         _storage = storage;
         _participants = participants;
      }

      public void Load()
      {
         GameProgress progress = ReadOrNew();
         _progress.Progress = progress;
         foreach (ISaveParticipant participant in _participants)
            participant.LoadProgress(progress);
      }

      public void Save()
      {
         GameProgress progress = _progress.Progress;
         foreach (ISaveParticipant participant in _participants)
            participant.UpdateProgress(progress);

         progress.Version = GameProgress.CurrentVersion;
         _storage.Write(FileName, JsonUtility.ToJson(progress, true));
         HasSave = true;
      }

      private GameProgress ReadOrNew()
      {
         string json = _storage.ReadOrNull(FileName);
         if (string.IsNullOrEmpty(json))
         {
            HasSave = false;
            return new GameProgress();
         }

         try
         {
            GameProgress progress = JsonUtility.FromJson<GameProgress>(json) ?? new GameProgress();
            if (progress.Version > GameProgress.CurrentVersion)
               Debug.LogWarning($"[Save] Save v{progress.Version} is newer than the build (v{GameProgress.CurrentVersion}), reading known fields.");

            HasSave = true;
            return progress;
         }
         catch (Exception e)
         {
            Debug.LogError($"[Save] {FileName} is broken, starting a new game: {e.Message}");
            HasSave = false;
            return new GameProgress();
         }
      }
   }
}

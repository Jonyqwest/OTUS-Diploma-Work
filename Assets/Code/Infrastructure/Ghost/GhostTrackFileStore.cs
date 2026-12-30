using System;
using System.Collections.Generic;
using System.IO;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Infrastructure.Ghost
{
   // Локальное файловое хранилище завершённых записей. Позже прячется за IGhostTrackRepository,
   // а отправка на сервер идёт отдельной очередью, не блокируя гонку.
   public sealed class GhostTrackFileStore
   {
      private readonly string _rootDirectory;

      public GhostTrackFileStore(string rootDirectory = null)
      {
         _rootDirectory = string.IsNullOrEmpty(rootDirectory)
            ? Path.Combine(Application.persistentDataPath, "GhostTracks")
            : rootDirectory;
      }

      public string Save(GhostTrackRecord record)
      {
         if (record == null)
            throw new ArgumentNullException(nameof(record));
         if (string.IsNullOrEmpty(record.recordId))
            throw new ArgumentException("Запись без recordId нельзя сохранить.", nameof(record));

         string directory = Path.Combine(_rootDirectory, Sanitize(record.trackId));
         Directory.CreateDirectory(directory);

         string path = Path.Combine(directory, record.recordId + ".json");
         File.WriteAllText(path, JsonUtility.ToJson(record, true));
         return path;
      }

      public List<GhostTrackRecord> LoadAll(string trackId)
      {
         var result = new List<GhostTrackRecord>();
         string directory = Path.Combine(_rootDirectory, Sanitize(trackId));
         if (!Directory.Exists(directory))
            return result;

         foreach (string path in Directory.GetFiles(directory, "*.json"))
         {
            try
            {
               GhostTrackRecord record = JsonUtility.FromJson<GhostTrackRecord>(File.ReadAllText(path));
               if (record != null && record.frames != null && record.frames.Count > 0)
                  result.Add(record);
            }
            catch (Exception e)
            {
               Debug.LogWarning($"[GhostTrackFileStore] Пропущен повреждённый файл {path}: {e.Message}");
            }
         }

         return result;
      }

      private static string Sanitize(string value)
      {
         if (string.IsNullOrEmpty(value))
            return "unknown-track";

         foreach (char c in Path.GetInvalidFileNameChars())
            value = value.Replace(c, '_');

         return value;
      }
   }
}

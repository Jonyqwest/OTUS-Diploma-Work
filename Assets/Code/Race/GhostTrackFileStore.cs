using System;
using System.Collections.Generic;
using System.IO;
using TwinWings.Data;
using UnityEngine;

namespace TwinWings.Race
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
         foreach (string path in GetFilesNewestFirst(trackId))
         {
            GhostTrackRecord record = TryRead(path);
            if (record != null)
               result.Add(record);
         }
         return result;
      }

      // Последняя по времени записи на диске запись для этой трассы (для режима «погоняй себя сам»).
      public GhostTrackRecord LoadLatest(string trackId)
      {
         foreach (string path in GetFilesNewestFirst(trackId))
         {
            GhostTrackRecord record = TryRead(path);
            if (record != null)
               return record;
         }
         return null;
      }

      public int CountFilesForTrack(string trackId)
      {
         if (string.IsNullOrWhiteSpace(trackId))
            return 0;
         string directory = Path.Combine(_rootDirectory, Sanitize(trackId));
         return Directory.Exists(directory) ? Directory.GetFiles(directory, "*.json", SearchOption.TopDirectoryOnly).Length : 0;
      }

      // Удаляет все версии записей одной трассы (по trackId), независимо от trackVersion внутри JSON.
      public int DeleteAllForTrack(string trackId)
      {
         if (string.IsNullOrWhiteSpace(trackId))
            return 0;

         string directory = Path.Combine(_rootDirectory, Sanitize(trackId));
         if (!Directory.Exists(directory))
            return 0;

         int deleted = 0;
         foreach (string path in Directory.GetFiles(directory, "*.json", SearchOption.TopDirectoryOnly))
         {
            try
            {
               File.Delete(path);
               deleted++;
            }
            catch (Exception e)
            {
               Debug.LogWarning($"[GhostTrackFileStore] Не удалось удалить {path}: {e.Message}");
            }
         }
         return deleted;
      }

      private IEnumerable<string> GetFilesNewestFirst(string trackId)
      {
         string directory = Path.Combine(_rootDirectory, Sanitize(trackId));
         if (!Directory.Exists(directory))
            return Array.Empty<string>();

         var files = new List<string>(Directory.GetFiles(directory, "*.json"));
         files.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
         return files;
      }

      private static GhostTrackRecord TryRead(string path)
      {
         try
         {
            GhostTrackRecord record = JsonUtility.FromJson<GhostTrackRecord>(File.ReadAllText(path));
            if (record != null && record.frames != null && record.frames.Count >= 2)
               return record;
         }
         catch (Exception e)
         {
            Debug.LogWarning($"[GhostTrackFileStore] Пропущен повреждённый файл {path}: {e.Message}");
         }
         return null;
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

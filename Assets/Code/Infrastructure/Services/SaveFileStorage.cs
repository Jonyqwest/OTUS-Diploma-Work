using System.IO;
using UnityEngine;

namespace TwinWings.Infrastructure
{
   public interface ISaveFileStorage
   {
      string ReadOrNull(string fileName);
      void Write(string fileName, string content);
   }

   public sealed class SaveFileStorage : ISaveFileStorage
   {
      private readonly string _folder = Path.Combine(Application.persistentDataPath, "Saves");

      public string ReadOrNull(string fileName)
      {
         string path = Path.Combine(_folder, fileName);
         return File.Exists(path) ? File.ReadAllText(path) : null;
      }

      public void Write(string fileName, string content)
      {
         Directory.CreateDirectory(_folder);
         string path = Path.Combine(_folder, fileName);
         string temp = path + ".tmp";
         File.WriteAllText(temp, content);
         if (File.Exists(path))
            File.Replace(temp, path, path + ".bak");
         else
            File.Move(temp, path);
      }
   }
}

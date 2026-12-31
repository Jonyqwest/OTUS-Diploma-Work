using System.IO;
using NUnit.Framework;
using TwinWings.Race;

namespace TwinWings.Tests.EditMode
{
   public sealed class GhostTrackFileStoreTests
   {
      [Test]
      public void DeleteAllForTrackRemovesAllVersionsOnlyForSelectedTrack()
      {
         string root = Path.Combine(Path.GetTempPath(), "GhostTrackFileStoreTests-" + System.Guid.NewGuid().ToString("N"));
         try
         {
            string firstTrack = Path.Combine(root, "track-a");
            string secondTrack = Path.Combine(root, "track-b");
            Directory.CreateDirectory(firstTrack);
            Directory.CreateDirectory(secondTrack);
            File.WriteAllText(Path.Combine(firstTrack, "version-1.json"), "{}");
            File.WriteAllText(Path.Combine(firstTrack, "version-2.json"), "{}");
            File.WriteAllText(Path.Combine(secondTrack, "other-track.json"), "{}");

            var store = new GhostTrackFileStore(root);
            Assert.That(store.CountFilesForTrack("track-a"), Is.EqualTo(2));

            int deleted = store.DeleteAllForTrack("track-a");

            Assert.That(deleted, Is.EqualTo(2));
            Assert.That(store.CountFilesForTrack("track-a"), Is.EqualTo(0));
            Assert.That(File.Exists(Path.Combine(secondTrack, "other-track.json")), Is.True);
         }
         finally
         {
            if (Directory.Exists(root))
               Directory.Delete(root, true);
         }
      }
   }
}

using TwinWings.Contracts;
using TwinWings.Data;

namespace TwinWings.Infrastructure
{
   public sealed class ProgressService : IProgressService
   {
      public GameProgress Progress { get; set; } = new();
   }
}

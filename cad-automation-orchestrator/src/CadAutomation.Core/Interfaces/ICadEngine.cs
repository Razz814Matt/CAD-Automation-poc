using CadAutomation.Core.Models;

namespace CadAutomation.Core.Interfaces;

/// <summary>
/// Does the CAD work for one job. Calls are made one at a time, always from the same STA thread,
/// which is what Inventor's COM API requires.
/// </summary>
public interface ICadEngine : IDisposable
{
  string Name { get; }

  void Execute(CadJobContext job, CancellationToken cancellationToken);
}

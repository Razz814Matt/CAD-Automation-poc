using CadAutomation.Core;
using CadAutomation.Core.Interfaces;
using CadAutomation.Core.Models;
using Microsoft.Extensions.Options;

namespace CadAutomation.Services.Engines;

/// <summary>Stands in for Inventor so the API can run and be tested without a CAD license.</summary>
public sealed class MockCadEngine : ICadEngine
{
  private readonly IOptions<CadAutomationOptions> _options;

  public MockCadEngine(IOptions<CadAutomationOptions> options)
  {
    _options = options;
  }

  public string Name => "Mock";

  public void Execute(CadJobContext job, CancellationToken cancellationToken)
  {
    // Simulate the time a real open/update/export takes. Returns early if canceled.
    cancellationToken.WaitHandle.WaitOne(_options.Value.MockDelayMs);
    cancellationToken.ThrowIfCancellationRequested();
  }

  public void Dispose()
  {
  }
}

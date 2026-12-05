using CadAutomation.Core.Models;

namespace CadAutomation.Core.Interfaces;

/// <summary>Accepts automation jobs and tracks them through the CAD engine.</summary>
public interface ICadOrchestrator
{
  /// <summary>Queues a job and waits for its result.</summary>
  Task<AutomationResponseDto> ProcessJobAsync(AutomationRequestDto request, CancellationToken cancellationToken = default);

  /// <summary>Queues a job and returns immediately.</summary>
  JobStatusDto Enqueue(AutomationRequestDto request);

  JobStatusDto? GetJob(string jobId);
}

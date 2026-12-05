namespace CadAutomation.Core.Models;

public enum JobState { Queued, Running, Succeeded, Failed, Canceled }

public record JobStatusDto
{
  public string JobId { get; init; } = string.Empty;
  public JobState State { get; init; }
  public DateTimeOffset CreatedAt { get; init; }
  public DateTimeOffset? CompletedAt { get; init; }

  /// <summary>Set once the job has finished.</summary>
  public AutomationResponseDto? Result { get; init; }
}

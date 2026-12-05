namespace CadAutomation.Core.Models;

public record AutomationResponseDto
{
  public string JobId { get; init; } = string.Empty;
  public bool IsSuccess { get; init; }
  public string OutputFilePath { get; init; } = string.Empty;
  public string? ErrorMessage { get; init; }
  public long ExecutionTimeMs { get; init; }
}

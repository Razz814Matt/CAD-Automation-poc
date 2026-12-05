namespace CadAutomation.Core;

/// <summary>The request was rejected before it reached the CAD engine.</summary>
public sealed class JobValidationException(string field, string message) : Exception(message)
{
  public string Field { get; } = field;
}

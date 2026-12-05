using System.ComponentModel.DataAnnotations;

namespace CadAutomation.Core.Models;

/// <summary>A request to open a CAD template, drive its parameters, and export the result.</summary>
public record AutomationRequestDto
{
  /// <summary>Caller-supplied or generated id. Also used as the export file name, so it is restricted to safe characters.</summary>
  [RegularExpression("^[A-Za-z0-9_-]{1,64}$", ErrorMessage = "JobId may only contain letters, digits, '-' and '_' (max 64).")]
  public string JobId { get; init; } = Guid.NewGuid().ToString("N");

  /// <summary>Absolute path to the Inventor template (.ipt / .iam / .idw).</summary>
  [Required]
  public string BaseTemplatePath { get; init; } = string.Empty;

  /// <summary>Parameter name to value, in each parameter's own units (e.g. "Width": 120 for a mm parameter).</summary>
  public Dictionary<string, double> ParametricOverrides { get; init; } = new();

  /// <summary>One of STEP, IGES, STL, DWG, PDF.</summary>
  public string ExportFormat { get; init; } = "STEP";
}

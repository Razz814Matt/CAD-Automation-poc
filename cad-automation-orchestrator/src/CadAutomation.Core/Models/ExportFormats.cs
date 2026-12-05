namespace CadAutomation.Core.Models;

public static class ExportFormats
{
  public static readonly IReadOnlySet<string> Supported =
    new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "STEP", "IGES", "STL", "DWG", "PDF" };

  public static bool IsSupported(string? format) => format is not null && Supported.Contains(format);

  /// <summary>File extension for a format; Inventor picks its translator from this.</summary>
  public static string ExtensionFor(string format) => format.ToLowerInvariant();
}

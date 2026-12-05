namespace CadAutomation.Core;

/// <summary>Bound from the "CadAutomation" section of appsettings.json.</summary>
public sealed class CadAutomationOptions
{
  public const string SectionName = "CadAutomation";

  /// <summary>"Mock" (no CAD needed) or "Inventor" (drives a local Autodesk Inventor install).</summary>
  public string Engine { get; set; } = "Mock";

  /// <summary>Folder that export files are written to.</summary>
  public string OutputRoot { get; set; } = @"C:\exports";

  /// <summary>Simulated work time for the mock engine.</summary>
  public int MockDelayMs { get; set; } = 1200;

  /// <summary>Show the Inventor window while jobs run (useful when debugging).</summary>
  public bool InventorVisible { get; set; }
}

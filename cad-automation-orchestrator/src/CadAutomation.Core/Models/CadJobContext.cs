namespace CadAutomation.Core.Models;

/// <summary>A validated job, with every path resolved, as handed to a CAD engine.</summary>
public sealed record CadJobContext(
  string JobId,
  string TemplatePath,
  string OutputPath,
  IReadOnlyDictionary<string, double> ParametricOverrides,
  string ExportFormat);

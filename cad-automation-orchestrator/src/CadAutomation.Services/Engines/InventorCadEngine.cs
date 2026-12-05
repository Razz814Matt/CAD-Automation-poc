using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using CadAutomation.Core;
using CadAutomation.Core.Interfaces;
using CadAutomation.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CadAutomation.Services.Engines;

/// <summary>
/// Drives a local Autodesk Inventor install through its COM API.
/// Uses late binding (dynamic), so the project builds on machines without Inventor's interop assembly.
/// One hidden Inventor instance is started on first use and reused for later jobs.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class InventorCadEngine : ICadEngine
{
  private readonly IOptions<CadAutomationOptions> _options;
  private readonly ILogger<InventorCadEngine> _logger;
  private dynamic? _app;

  public InventorCadEngine(IOptions<CadAutomationOptions> options, ILogger<InventorCadEngine> logger)
  {
    _options = options;
    _logger = logger;
  }

  public string Name => "Inventor";

  public void Execute(CadJobContext job, CancellationToken cancellationToken)
  {
    if (!File.Exists(job.TemplatePath))
      throw new FileNotFoundException($"Template not found: {job.TemplatePath}", job.TemplatePath);

    Directory.CreateDirectory(Path.GetDirectoryName(job.OutputPath)!);
    if (File.Exists(job.OutputPath))
      File.Delete(job.OutputPath);

    dynamic app = GetApplication();
    dynamic? documents = null;
    dynamic? document = null;

    try
    {
      documents = app.Documents;
      document = documents.Open(job.TemplatePath, false); // false = don't show a window
      cancellationToken.ThrowIfCancellationRequested();

      ApplyOverrides(document, job.ParametricOverrides);
      document.Update();
      cancellationToken.ThrowIfCancellationRequested();

      // SaveAs with SaveCopyAs = true picks the translator (STEP, IGES, ...) from the file extension
      // and leaves the template itself untouched.
      document.SaveAs(job.OutputPath, true);

      if (!File.Exists(job.OutputPath))
        throw new InvalidOperationException($"Inventor did not produce {job.OutputPath}.");
    }
    finally
    {
      if (document is not null)
      {
        try { document.Close(true); } // true = skip saving
        catch (COMException ex) { _logger.LogWarning(ex, "Could not close {Template}", job.TemplatePath); }
      }

      ComMemoryCleaner.Release((object?)document);
      ComMemoryCleaner.Release((object?)documents);
    }
  }

  private static void ApplyOverrides(dynamic document, IReadOnlyDictionary<string, double> overrides)
  {
    if (overrides.Count == 0)
      return;

    dynamic? definition = null;
    dynamic? parameters = null;
    try
    {
      definition = document.ComponentDefinition; // parts and assemblies; drawings have none
      parameters = definition.Parameters;

      foreach (var (name, value) in overrides)
      {
        dynamic? parameter = null;
        try
        {
          try { parameter = parameters.Item(name); }
          catch (COMException) { throw new KeyNotFoundException($"Parameter '{name}' was not found in the template."); }

          // A unitless expression is read in the parameter's own units (mm, deg, ...).
          parameter.Expression = value.ToString(CultureInfo.InvariantCulture);
        }
        finally
        {
          ComMemoryCleaner.Release((object?)parameter);
        }
      }
    }
    finally
    {
      ComMemoryCleaner.Release((object?)parameters);
      ComMemoryCleaner.Release((object?)definition);
    }
  }

  private dynamic GetApplication()
  {
    if (_app is not null)
    {
      try
      {
        _ = _app.SoftwareVersion; // cheap call to check the instance is still alive
        return _app;
      }
      catch (COMException)
      {
        _logger.LogWarning("Inventor instance stopped responding; starting a new one");
        ComMemoryCleaner.Release((object?)_app);
        _app = null;
      }
    }

    var type = Type.GetTypeFromProgID("Inventor.Application")
      ?? throw new InvalidOperationException("Autodesk Inventor is not installed on this machine.");

    _logger.LogInformation("Starting Inventor");
    dynamic app = Activator.CreateInstance(type)!;
    app.SilentOperation = true; // suppress dialogs that would block an unattended job
    app.Visible = _options.Value.InventorVisible;

    _app = app;
    return app;
  }

  public void Dispose()
  {
    if (_app is null)
      return;

    try { _app.Quit(); }
    catch (COMException) { /* already gone */ }

    ComMemoryCleaner.Release((object?)_app);
    _app = null;
  }
}

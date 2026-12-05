using CadAutomation.Core;
using CadAutomation.Core.Interfaces;
using CadAutomation.Services.Engines;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CadAutomation.Services;

public static class ServiceCollectionExtensions
{
  /// <summary>Registers the orchestrator, the background worker, and the engine chosen in configuration.</summary>
  public static IServiceCollection AddCadAutomation(this IServiceCollection services, IConfiguration configuration)
  {
    services.Configure<CadAutomationOptions>(configuration.GetSection(CadAutomationOptions.SectionName));

    services.AddSingleton<CadOrchestrator>();
    services.AddSingleton<ICadOrchestrator>(sp => sp.GetRequiredService<CadOrchestrator>());
    services.AddSingleton<ICadEngine>(CreateEngine);
    services.AddHostedService<CadWorkerService>();

    return services;
  }

  private static ICadEngine CreateEngine(IServiceProvider sp)
  {
    var options = sp.GetRequiredService<IOptions<CadAutomationOptions>>();

    return options.Value.Engine.ToLowerInvariant() switch
    {
      "mock" => new MockCadEngine(options),
      "inventor" when OperatingSystem.IsWindows() =>
        new InventorCadEngine(options, sp.GetRequiredService<ILogger<InventorCadEngine>>()),
      "inventor" => throw new PlatformNotSupportedException("The Inventor engine only runs on Windows."),
      var other => throw new InvalidOperationException($"Unknown CadAutomation:Engine '{other}'. Use 'Mock' or 'Inventor'.")
    };
  }
}

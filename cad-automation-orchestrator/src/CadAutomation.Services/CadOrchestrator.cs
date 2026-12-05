using System.Collections.Concurrent;
using System.Threading.Channels;
using CadAutomation.Core;
using CadAutomation.Core.Interfaces;
using CadAutomation.Core.Models;
using Microsoft.Extensions.Options;

namespace CadAutomation.Services;

/// <summary>
/// Validates requests, queues them for <see cref="CadWorkerService"/>, and keeps job state in memory.
/// The API never touches the CAD engine directly.
/// </summary>
public sealed class CadOrchestrator : ICadOrchestrator
{
  private readonly Channel<CadJob> _queue =
    Channel.CreateUnbounded<CadJob>(new UnboundedChannelOptions { SingleReader = true });
  private readonly ConcurrentDictionary<string, CadJob> _jobs = new(StringComparer.OrdinalIgnoreCase);
  private readonly IOptions<CadAutomationOptions> _options;

  public CadOrchestrator(IOptions<CadAutomationOptions> options)
  {
    _options = options;
  }

  public ChannelReader<CadJob> Queue => _queue.Reader;

  public JobStatusDto Enqueue(AutomationRequestDto request) => Submit(request).ToStatus();

  public async Task<AutomationResponseDto> ProcessJobAsync(AutomationRequestDto request, CancellationToken cancellationToken = default)
  {
    var job = Submit(request);

    // If the caller gives up (e.g. the HTTP request is aborted), don't leave the job running.
    using var _ = cancellationToken.Register(job.Cancel);
    return await job.Completion.WaitAsync(cancellationToken);
  }

  public JobStatusDto? GetJob(string jobId) =>
    _jobs.TryGetValue(jobId, out var job) ? job.ToStatus() : null;

  private CadJob Submit(AutomationRequestDto request)
  {
    var job = new CadJob(BuildContext(request));

    if (!_jobs.TryAdd(job.JobId, job))
      throw new JobValidationException(nameof(request.JobId), $"A job with id '{job.JobId}' already exists.");

    _queue.Writer.TryWrite(job); // unbounded: always succeeds
    return job;
  }

  private CadJobContext BuildContext(AutomationRequestDto request)
  {
    if (!Path.IsPathFullyQualified(request.BaseTemplatePath))
      throw new JobValidationException(nameof(request.BaseTemplatePath), "BaseTemplatePath must be an absolute path.");

    if (!ExportFormats.IsSupported(request.ExportFormat))
      throw new JobValidationException(nameof(request.ExportFormat),
        $"ExportFormat must be one of: {string.Join(", ", ExportFormats.Supported)}.");

    var format = request.ExportFormat.ToUpperInvariant();
    var outputPath = Path.Combine(
      Path.GetFullPath(_options.Value.OutputRoot),
      $"{request.JobId}.{ExportFormats.ExtensionFor(format)}");

    return new CadJobContext(
      request.JobId,
      Path.GetFullPath(request.BaseTemplatePath),
      outputPath,
      new Dictionary<string, double>(request.ParametricOverrides),
      format);
  }
}

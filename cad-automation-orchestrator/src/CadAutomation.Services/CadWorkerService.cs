using System.Diagnostics;
using CadAutomation.Core.Interfaces;
using CadAutomation.Core.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CadAutomation.Services;

/// <summary>
/// Runs queued jobs one at a time on a single dedicated STA thread.
/// Inventor's COM objects belong to the thread that created them and the application can only do
/// one thing at a time, so all engine calls are funneled through here instead of request threads.
/// </summary>
public sealed class CadWorkerService : BackgroundService
{
  private readonly CadOrchestrator _orchestrator;
  private readonly ICadEngine _engine;
  private readonly ILogger<CadWorkerService> _logger;

  public CadWorkerService(CadOrchestrator orchestrator, ICadEngine engine, ILogger<CadWorkerService> logger)
  {
    _orchestrator = orchestrator;
    _engine = engine;
    _logger = logger;
  }

  protected override Task ExecuteAsync(CancellationToken stoppingToken)
  {
    var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    var thread = new Thread(() =>
    {
      try
      {
        Run(stoppingToken);
        finished.TrySetResult();
      }
      catch (Exception ex)
      {
        finished.TrySetException(ex);
      }
    })
    {
      IsBackground = true,
      Name = "CadWorker"
    };

    if (OperatingSystem.IsWindows())
      thread.SetApartmentState(ApartmentState.STA);

    thread.Start();
    return finished.Task;
  }

  private void Run(CancellationToken stoppingToken)
  {
    _logger.LogInformation("CAD worker started with the {Engine} engine", _engine.Name);
    var queue = _orchestrator.Queue;

    try
    {
      while (queue.WaitToReadAsync(stoppingToken).AsTask().GetAwaiter().GetResult())
      {
        while (queue.TryRead(out var job))
          RunJob(job);
      }
    }
    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
    {
      // Host is shutting down.
    }
    finally
    {
      // Anything still waiting will never run.
      while (queue.TryRead(out var job))
        job.Complete(JobState.Canceled, Failure(job, "The service shut down before the job ran.", 0));

      // COM objects must be released on the thread that created them.
      _engine.Dispose();
    }
  }

  private void RunJob(CadJob job)
  {
    if (!job.TryStart())
    {
      job.Complete(JobState.Canceled, Failure(job, "The job was canceled.", 0));
      return;
    }

    var timer = Stopwatch.StartNew();
    try
    {
      _engine.Execute(job.Context, job.CancellationToken);
      timer.Stop();

      job.Complete(JobState.Succeeded, new AutomationResponseDto
      {
        JobId = job.JobId,
        IsSuccess = true,
        OutputFilePath = job.Context.OutputPath,
        ExecutionTimeMs = timer.ElapsedMilliseconds
      });
      _logger.LogInformation("Job {JobId} succeeded in {Ms} ms", job.JobId, timer.ElapsedMilliseconds);
    }
    catch (OperationCanceledException) when (job.CancellationToken.IsCancellationRequested)
    {
      job.Complete(JobState.Canceled, Failure(job, "The job was canceled.", timer.ElapsedMilliseconds));
    }
    catch (Exception ex)
    {
      _logger.LogError(ex, "Job {JobId} failed", job.JobId);
      job.Complete(JobState.Failed, Failure(job, ex.Message, timer.ElapsedMilliseconds));
    }
  }

  private static AutomationResponseDto Failure(CadJob job, string message, long elapsedMs) => new()
  {
    JobId = job.JobId,
    IsSuccess = false,
    ErrorMessage = message,
    ExecutionTimeMs = elapsedMs
  };
}

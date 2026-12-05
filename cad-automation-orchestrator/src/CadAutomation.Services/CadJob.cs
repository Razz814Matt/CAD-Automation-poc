using CadAutomation.Core.Models;

namespace CadAutomation.Services;

/// <summary>One job's live state, shared by the API (waiting/polling) and the worker (running).</summary>
public sealed class CadJob
{
  private readonly object _gate = new();
  private readonly TaskCompletionSource<AutomationResponseDto> _completion =
    new(TaskCreationOptions.RunContinuationsAsynchronously);
  private readonly CancellationTokenSource _cancel = new();

  public CadJob(CadJobContext context)
  {
    Context = context;
  }

  public CadJobContext Context { get; }
  public string JobId => Context.JobId;
  public JobState State { get; private set; } = JobState.Queued;
  public DateTimeOffset CreatedAt { get; } = DateTimeOffset.UtcNow;
  public DateTimeOffset? CompletedAt { get; private set; }
  public AutomationResponseDto? Result { get; private set; }

  public CancellationToken CancellationToken => _cancel.Token;
  public Task<AutomationResponseDto> Completion => _completion.Task;

  public void Cancel()
  {
    lock (_gate)
    {
      if (State is JobState.Queued or JobState.Running)
        _cancel.Cancel();
    }
  }

  /// <summary>Moves Queued to Running. Returns false if the job was canceled while it waited.</summary>
  public bool TryStart()
  {
    lock (_gate)
    {
      if (State != JobState.Queued || _cancel.IsCancellationRequested)
        return false;
      State = JobState.Running;
      return true;
    }
  }

  public void Complete(JobState finalState, AutomationResponseDto result)
  {
    lock (_gate)
    {
      if (State is JobState.Succeeded or JobState.Failed or JobState.Canceled)
        return;
      State = finalState;
      Result = result;
      CompletedAt = DateTimeOffset.UtcNow;
    }
    _completion.TrySetResult(result);
  }

  public JobStatusDto ToStatus()
  {
    lock (_gate)
    {
      return new JobStatusDto
      {
        JobId = JobId,
        State = State,
        CreatedAt = CreatedAt,
        CompletedAt = CompletedAt,
        Result = Result
      };
    }
  }
}

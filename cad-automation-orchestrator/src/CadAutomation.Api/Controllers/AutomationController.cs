using CadAutomation.Core;
using CadAutomation.Core.Interfaces;
using CadAutomation.Core.Models;
using Microsoft.AspNetCore.Mvc;

namespace CadAutomation.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class AutomationController : ControllerBase
{
  private readonly ICadOrchestrator _orchestrator;

  public AutomationController(ICadOrchestrator orchestrator)
  {
    _orchestrator = orchestrator;
  }

  /// <summary>Runs a job and waits for the result.</summary>
  [HttpPost("generate")]
  [ProducesResponseType(typeof(AutomationResponseDto), StatusCodes.Status200OK)]
  [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
  public async Task<IActionResult> Generate([FromBody] AutomationRequestDto request, CancellationToken ct)
  {
    try
    {
      return Ok(await _orchestrator.ProcessJobAsync(request, ct));
    }
    catch (JobValidationException ex)
    {
      return Invalid(ex);
    }
  }

  /// <summary>Queues a job and returns at once. Poll the Location header for the result.</summary>
  [HttpPost("jobs")]
  [ProducesResponseType(typeof(JobStatusDto), StatusCodes.Status202Accepted)]
  [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
  public IActionResult Submit([FromBody] AutomationRequestDto request)
  {
    try
    {
      var status = _orchestrator.Enqueue(request);
      return AcceptedAtAction(nameof(GetJob), new { jobId = status.JobId }, status);
    }
    catch (JobValidationException ex)
    {
      return Invalid(ex);
    }
  }

  /// <summary>Current state of a queued job, with its result once finished.</summary>
  [HttpGet("jobs/{jobId}")]
  [ProducesResponseType(typeof(JobStatusDto), StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status404NotFound)]
  public IActionResult GetJob(string jobId)
  {
    var status = _orchestrator.GetJob(jobId);
    return status is null ? NotFound() : Ok(status);
  }

  private IActionResult Invalid(JobValidationException ex)
  {
    ModelState.AddModelError(ex.Field, ex.Message);
    return ValidationProblem(ModelState);
  }
}

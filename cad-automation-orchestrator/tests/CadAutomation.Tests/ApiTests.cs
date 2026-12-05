using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CadAutomation.Core.Models;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CadAutomation.Tests;

public class ApiTests : IClassFixture<ApiTests.Factory>
{
  public sealed class Factory : WebApplicationFactory<Program>
  {
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
      builder.UseSetting("CadAutomation:Engine", "Mock");
      builder.UseSetting("CadAutomation:MockDelayMs", "50");
      builder.UseSetting("CadAutomation:OutputRoot", @"C:\exports");
    }
  }

  private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
  {
    Converters = { new JsonStringEnumConverter() }
  };

  private readonly HttpClient _client;

  public ApiTests(Factory factory)
  {
    _client = factory.CreateClient();
  }

  private static object ValidRequest(string? jobId = null) => new
  {
    jobId = jobId ?? Guid.NewGuid().ToString("N"),
    baseTemplatePath = @"C:\templates\bracket.ipt",
    parametricOverrides = new Dictionary<string, double> { ["Width"] = 120 },
    exportFormat = "STEP"
  };

  [Fact]
  public async Task Generate_returns_result_with_export_path()
  {
    var response = await _client.PostAsJsonAsync("/api/v1/automation/generate", ValidRequest("job-1"));

    response.EnsureSuccessStatusCode();
    var result = await response.Content.ReadFromJsonAsync<AutomationResponseDto>(Json);
    Assert.NotNull(result);
    Assert.True(result.IsSuccess);
    Assert.Equal("job-1", result.JobId);
    Assert.Equal(@"C:\exports\job-1.step", result.OutputFilePath);
    Assert.True(result.ExecutionTimeMs >= 40);
  }

  [Theory]
  [InlineData("relative\\bracket.ipt", "STEP", "BaseTemplatePath")]
  [InlineData("C:\\templates\\bracket.ipt", "EXE", "ExportFormat")]
  public async Task Generate_rejects_bad_input(string templatePath, string format, string field)
  {
    var response = await _client.PostAsJsonAsync("/api/v1/automation/generate",
      new { baseTemplatePath = templatePath, exportFormat = format });

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Contains(field, await response.Content.ReadAsStringAsync());
  }

  [Fact]
  public async Task Generate_rejects_unsafe_job_id()
  {
    var response = await _client.PostAsJsonAsync("/api/v1/automation/generate", ValidRequest("..\\..\\evil"));

    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task Duplicate_job_id_is_rejected()
  {
    var first = await _client.PostAsJsonAsync("/api/v1/automation/jobs", ValidRequest("dup"));
    var second = await _client.PostAsJsonAsync("/api/v1/automation/jobs", ValidRequest("dup"));

    Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
    Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
  }

  [Fact]
  public async Task Queued_job_can_be_polled_until_it_succeeds()
  {
    var submit = await _client.PostAsJsonAsync("/api/v1/automation/jobs", ValidRequest("async-1"));
    Assert.Equal(HttpStatusCode.Accepted, submit.StatusCode);
    Assert.NotNull(submit.Headers.Location);

    JobStatusDto? status = null;
    for (var i = 0; i < 50 && status?.State is not JobState.Succeeded; i++)
    {
      await Task.Delay(50);
      status = await _client.GetFromJsonAsync<JobStatusDto>(submit.Headers.Location, Json);
    }

    Assert.Equal(JobState.Succeeded, status?.State);
    Assert.Equal(@"C:\exports\async-1.step", status?.Result?.OutputFilePath);
  }

  [Fact]
  public async Task Unknown_job_returns_404()
  {
    var response = await _client.GetAsync("/api/v1/automation/jobs/does-not-exist");

    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task Health_reports_engine()
  {
    var body = await _client.GetStringAsync("/health");

    Assert.Contains("Mock", body);
  }
}

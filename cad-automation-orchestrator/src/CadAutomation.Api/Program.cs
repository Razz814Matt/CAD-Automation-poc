using System.Text.Json.Serialization;
using CadAutomation.Core.Interfaces;
using CadAutomation.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services
  .AddControllers()
  .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
  var xml = Path.Combine(AppContext.BaseDirectory, "CadAutomation.Api.xml");
  if (File.Exists(xml))
    o.IncludeXmlComments(xml);
});

// Orchestrator + background STA worker + the engine picked in appsettings ("Mock" or "Inventor").
builder.Services.AddCadAutomation(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
  app.UseSwagger();
  app.UseSwaggerUI();
}

app.MapControllers();
app.MapGet("/health", (ICadEngine engine) => Results.Ok(new { status = "ok", engine = engine.Name }));

app.Run();

// Lets the integration tests start the app with WebApplicationFactory<Program>.
public partial class Program;

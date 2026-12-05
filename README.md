# CAD Automation REST API (Proof of Concept)

[![.NET 8](https://img.shields.io/badge/.NET-8.0-blue.svg)](https://dotnet.microsoft.com/)
[![C#](https://img.shields.io/badge/C%23-12-green.svg)](https://learn.microsoft.com/en-us/dotnet/csharp/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

A small ASP.NET Core service that puts desktop CAD automation (the Autodesk Inventor COM API) behind a REST API.
A client posts a template path, some parameter values and an export format. The service opens the template,
applies the parameters, and exports a STEP / IGES / STL / DWG / PDF file.

It runs out of the box with a **mock engine**, so no Inventor license is needed to try it or to run the tests.
Switch one setting to drive a real local Inventor install.

## Why it's built this way

Inventor automation usually lives in desktop macros, and those don't hold up behind a web API:

| Problem | How this project handles it |
|---|---|
| Inventor's COM objects belong to the thread that created them, and Inventor can only do one thing at a time | All CAD work runs on **one dedicated STA worker thread**, fed by a queue (`System.Threading.Channels`). HTTP request threads never touch COM. |
| A slow export would hold the HTTP request open | There's a synchronous `generate` endpoint for simple calls, **plus a queued `jobs` endpoint** that returns `202 Accepted` with a URL to poll. |
| Leaked COM references leave orphaned `Inventor.exe` processes | Every COM object is released in `finally` blocks (`ComMemoryCleaner`), documents are closed without saving, and Inventor is shut down on the worker thread when the service stops. |
| CI machines have no CAD license | The engine sits behind `ICadEngine`. The default `MockCadEngine` makes the whole API testable anywhere. |
| Request fields end up in file paths | The job id is limited to safe characters, the template path must be absolute, and export formats are checked against an allow-list. |

## Project structure

```text
cad-automation-orchestrator/
├── src/
│   ├── CadAutomation.Core/          # DTOs, interfaces, options. No dependencies.
│   ├── CadAutomation.Services/
│   │   ├── CadOrchestrator.cs       # Validates requests, queues jobs, tracks state
│   │   ├── CadWorkerService.cs      # BackgroundService: one STA thread runs jobs in order
│   │   ├── ComMemoryCleaner.cs      # Safe COM release
│   │   └── Engines/
│   │       ├── MockCadEngine.cs     # Simulated work, no CAD needed
│   │       └── InventorCadEngine.cs # Late-bound Inventor COM: open, set params, update, export
│   └── CadAutomation.Api/           # Controller, Swagger, startup
└── tests/
    └── CadAutomation.Tests/         # xUnit integration tests over the real HTTP pipeline
```

```text
HTTP request ─► AutomationController ─► CadOrchestrator ──(Channel)──► CadWorkerService [STA thread] ─► ICadEngine
                                              ▲                                   │
                                              └──────── job state / result ◄──────┘
```

## Running it

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download).

```bash
cd cad-automation-orchestrator
dotnet run --project src/CadAutomation.Api
```

Swagger UI opens at <http://localhost:8000/swagger>.

**Everything stays on the local machine.** The API listens on `localhost:8000` only, so it can't be reached from other
computers on the network. It accepts only `localhost` host names and makes no outbound or cloud calls. The CAD work
runs against a local Inventor install and files are written to a local folder. To change the port, edit
`Kestrel:Endpoints:Http:Url` in `appsettings.json`.

```bash
dotnet test
```

## API

### `POST /api/v1/automation/generate`: run a job and wait

```json
{
  "jobId": "bracket-001",
  "baseTemplatePath": "C:\\templates\\bracket.ipt",
  "parametricOverrides": { "Width": 120, "HoleCount": 4 },
  "exportFormat": "STEP"
}
```

`jobId` is optional (a GUID is generated). Parameter values are in each parameter's own units.

```json
{
  "jobId": "bracket-001",
  "isSuccess": true,
  "outputFilePath": "C:\\exports\\bracket-001.step",
  "errorMessage": null,
  "executionTimeMs": 1203
}
```

Invalid input returns `400` with standard validation problem details. If the engine itself fails (for example a missing
template or an unknown parameter), the response is `200` with `isSuccess: false` and an `errorMessage`.

### `POST /api/v1/automation/jobs`: queue a job

Same body. Returns `202 Accepted` with a `Location` header.

### `GET /api/v1/automation/jobs/{jobId}`: job status

```json
{ "jobId": "bracket-001", "state": "Succeeded", "createdAt": "...", "completedAt": "...", "result": { ... } }
```

`state` is one of `Queued`, `Running`, `Succeeded`, `Failed`, `Canceled`.

### `GET /health`

Returns the active engine: `{ "status": "ok", "engine": "Mock" }`.

## Configuration

`src/CadAutomation.Api/appsettings.json`:

| Setting | Default | Meaning |
|---|---|---|
| `Kestrel:Endpoints:Http:Url` | `http://localhost:8000` | Address the API listens on (local machine only) |
| `CadAutomation:Engine` | `Mock` | `Mock` or `Inventor` |
| `CadAutomation:OutputRoot` | `C:\exports` | Folder export files are written to |
| `CadAutomation:MockDelayMs` | `1200` | Simulated work time for the mock |
| `CadAutomation:InventorVisible` | `false` | Show the Inventor window while jobs run |

To use real Inventor (Windows, with Inventor installed), set `Engine` to `Inventor`.
`InventorCadEngine` uses late binding (`dynamic`), so the project still builds on machines without Inventor's interop assembly.

## Scope

This is a proof of concept. Job state is kept in memory, there's a single worker, and there's no authentication.
A production version would add a persistent job store, a watchdog that restarts a hung Inventor process, and auth.
Note that Autodesk's licensing generally doesn't allow running desktop Inventor as a shared server.
Inventor Server and Autodesk Platform Services Design Automation are the sanctioned options for that.

## Aurthor Charles R (Matt)

## License

[MIT](LICENSE)

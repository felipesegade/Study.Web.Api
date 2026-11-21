[![GitHub Workflow Status](https://img.shields.io/github/actions/workflow/status/felipesegade/Study.Web.Api/dotnet.yml?branch=master)](https://github.com/felipesegade/Study.Web.Api/actions)

## OpenTelemetry

The API collects traces for incoming ASP.NET Core requests and outgoing `HttpClient` calls, and metrics for ASP.NET Core, `HttpClient`, and the .NET runtime. Serilog events are sent as OpenTelemetry logs when an OTLP endpoint is configured. All signals use the service name `Study.Web.Api`.

Export is disabled by default, so the API starts without a local collector. To export all signals, set the standard `OTEL_EXPORTER_OTLP_ENDPOINT` and optionally `OTEL_EXPORTER_OTLP_PROTOCOL` environment variables. You can also configure individual endpoints with `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT`, `OTEL_EXPORTER_OTLP_METRICS_ENDPOINT`, and `OTEL_EXPORTER_OTLP_LOGS_ENDPOINT`. The exporter uses the standard OTLP defaults when protocol is not set.

For example, to send telemetry to an OTLP/HTTP collector listening on port 4318:

```powershell
$env:OTEL_EXPORTER_OTLP_ENDPOINT = 'http://localhost:4318'
$env:OTEL_EXPORTER_OTLP_PROTOCOL = 'http/protobuf'
dotnet run --project Study.Web.Api
```

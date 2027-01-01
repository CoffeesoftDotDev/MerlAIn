using System.Diagnostics;

namespace MerlAIn.Api.Telemetry;

/// <summary>The spans of the import worker, listed under its own service name.</summary>
public static class ImportTelemetry
{
    public static readonly ActivitySource Source = new(TelemetryServices.ImportWorker);
}

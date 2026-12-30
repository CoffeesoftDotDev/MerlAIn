namespace MerlAIn.Api;

public sealed record StatusResponse(bool ModelConfigured, string? ModelName, bool Ocr);

public sealed record HealthResponse(string Status);

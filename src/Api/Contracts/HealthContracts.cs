using Domain.Enums;

namespace Api.Contracts;

/// <summary>Response body for <c>GET /health/live</c>.</summary>
/// <param name="Status">Always healthy while the process answers.</param>
/// <param name="Version">Build-assigned version of the running API (ADR 19).</param>
internal sealed record LivenessResponse(HealthStatusEnum Status, string Version);

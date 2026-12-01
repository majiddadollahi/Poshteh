using Microsoft.AspNetCore.Authorization;

namespace Poshteh.Identities.Api.Authorization;

/// <param name="HostPolicyName">The host policy to satisfy; <see langword="null"/> means "not configured" and always fails.</param>
internal sealed record HostPolicyRequirement(string? HostPolicyName) : IAuthorizationRequirement;

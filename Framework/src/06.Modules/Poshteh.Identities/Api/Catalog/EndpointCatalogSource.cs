using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Poshteh.Identities.Api.Authorization;
using Poshteh.Identities.Api.Controllers;
using Poshteh.Identities.Application.Catalog;
using Poshteh.Identities.Contracts.Extensibility;

namespace Poshteh.Identities.Api.Catalog;

/// <summary>
/// Turns every routed endpoint (controllers and minimal APIs, the module's own included) into an access:
/// <list type="bullet">
/// <item><c>[AllowAnonymous]</c> endpoints are <see cref="IdentityAccessMode.Public"/>.</item>
/// <item>The module's endpoints are linked to their <c>IdentityPermissions</c> keys (the <c>me</c> endpoints, which have
/// none, are <see cref="IdentityAccessMode.Authenticated"/>).</item>
/// <item>A host controller gets one feature (its name, plus the area when it has one) that groups all its actions.</item>
/// <item>A minimal API endpoint is feature-gated with no feature: only administrators until a feature is linked to it.</item>
/// </list>
/// Endpoints without an HTTP method (fallbacks) and conventionally routed actions are skipped.
/// </summary>
internal sealed class EndpointCatalogSource(EndpointDataSource endpoints, IHostEnvironment? environment = null) : IEndpointCatalogSource
{
    private const int MaxKeyLength = 200;
    private const int MaxRouteLength = 400;

    private static readonly Assembly ModuleAssembly = typeof(IdentitiesControllerBase).Assembly;
    private static readonly HashSet<string> HttpMethods = new(StringComparer.OrdinalIgnoreCase) { "GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS" };

    public void Contribute(PermissionCatalogBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        foreach (var endpoint in endpoints.Endpoints.OfType<RouteEndpoint>())
        {
            var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
            var route = (endpoint.RoutePattern.RawText ?? string.Empty).Trim().Trim('/');
            var action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>();
            if (methods is not { Count: > 0 } || route.Length > MaxRouteLength || action is { AttributeRouteInfo: null })
            {
                continue;
            }

            var shape = Describe(endpoint, action, builder);
            foreach (var method in methods.Where(HttpMethods.Contains).Select(method => method.ToUpperInvariant()))
            {
                var key = AccessKey(method, route);
                if (builder.HasAccessFor(method, route) || builder.HasAccess(key))
                {
                    continue;
                }

                builder.CurrentSource = shape.Source;
                builder.AddAccess(key, shape.Title, method, route, shape.Mode, shape.FeatureKeys);
            }
        }
    }

    private Shape Describe(RouteEndpoint endpoint, ControllerActionDescriptor? action, PermissionCatalogBuilder builder)
    {
        var isPublic = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;

        if (action is null)
        {
            var title = Truncate(endpoint.DisplayName ?? endpoint.RoutePattern.RawText ?? "Endpoint");
            return new Shape(ApplicationName, title, isPublic ? IdentityAccessMode.Public : IdentityAccessMode.FeatureGated, []);
        }

        var actionTitle = Truncate(action.ControllerName + "." + action.ActionName);
        if (action.ControllerTypeInfo.Assembly == ModuleAssembly)
        {
            var permissionKeys = endpoint.Metadata.GetMetadata<RequireIdentityPermissionAttribute>()?.PermissionKeys ?? [];
            var mode = isPublic ? IdentityAccessMode.Public
                : permissionKeys.Count == 0 ? IdentityAccessMode.Authenticated
                : IdentityAccessMode.FeatureGated;
            return new Shape(IdentitiesCatalogContributor.ModuleSource, actionTitle, mode, isPublic ? [] : permissionKeys.ToArray());
        }

        var source = action.ControllerTypeInfo.Assembly.GetName().Name ?? ApplicationName;
        if (isPublic)
        {
            return new Shape(source, actionTitle, IdentityAccessMode.Public, []);
        }

        var featureKey = action.RouteValues.TryGetValue("area", out var area) && !string.IsNullOrWhiteSpace(area)
            ? area + "." + action.ControllerName
            : action.ControllerName;
        if (!builder.HasFeature(featureKey))
        {
            builder.CurrentSource = source;
            builder.AddFeature(featureKey, Truncate(featureKey));
        }

        return new Shape(source, actionTitle, IdentityAccessMode.FeatureGated, [featureKey]);
    }

    private string ApplicationName =>
        string.IsNullOrWhiteSpace(environment?.ApplicationName) ? "Application" : environment.ApplicationName;

    /// <summary><c>METHOD route</c>; a route too long for the key column is replaced by a stable hash of it.</summary>
    private static string AccessKey(string method, string route)
    {
        var key = method + " " + route;
        return key.Length <= MaxKeyLength
            ? key
            : method + " #" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(route)))[..32];
    }

    private static string Truncate(string value) => value.Length <= MaxKeyLength ? value : value[..MaxKeyLength];

    private sealed record Shape(string Source, string Title, IdentityAccessMode Mode, string[] FeatureKeys);
}

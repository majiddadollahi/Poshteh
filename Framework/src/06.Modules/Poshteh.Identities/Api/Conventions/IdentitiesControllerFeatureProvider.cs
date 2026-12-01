using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Poshteh.Identities.Api.Controllers;

namespace Poshteh.Identities.Api.Conventions;

/// <summary>
/// The module's controllers are <c>internal</c>, so MVC's default provider never discovers them, even though the Web
/// SDK registers every referenced MVC assembly as an application part. Only <c>AddPoshtehIdentities</c> adds this
/// provider, which makes "package installed but not registered" expose no endpoint.
/// </summary>
internal sealed class IdentitiesControllerFeatureProvider : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        foreach (var controller in ControllerTypes)
        {
            if (!feature.Controllers.Contains(controller))
            {
                feature.Controllers.Add(controller);
            }
        }
    }

    public static IReadOnlyList<TypeInfo> ControllerTypes { get; } = typeof(IdentitiesControllerBase).Assembly
        .GetTypes()
        .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IdentitiesControllerBase).IsAssignableFrom(type))
        .Select(type => type.GetTypeInfo())
        .ToArray();
}

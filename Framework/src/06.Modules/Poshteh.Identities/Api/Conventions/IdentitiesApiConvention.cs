using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Poshteh.Endpoint.Api.Filters;
using Poshteh.Identities.Api.Controllers;

namespace Poshteh.Identities.Api.Conventions;

/// <summary>
/// Applies only to the module's controllers: prefixes their relative routes with the configured
/// <c>RoutePrefix</c> (so Swagger shows the final path) and adds the localized <c>ValidationException</c> filter.
/// Host controllers are left untouched.
/// </summary>
internal sealed class IdentitiesApiConvention(string routePrefix) : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        var prefix = new AttributeRouteModel(new RouteAttribute(routePrefix));

        foreach (var controller in application.Controllers.Where(model => typeof(IdentitiesControllerBase).IsAssignableFrom(model.ControllerType)))
        {
            foreach (var selector in controller.Selectors)
            {
                selector.AttributeRouteModel = selector.AttributeRouteModel is null
                    ? prefix
                    : AttributeRouteModel.CombineAttributeRouteModel(prefix, selector.AttributeRouteModel);
            }

            controller.Filters.Add(new TypeFilterAttribute(typeof(LocalizationValidationExceptionFilter)));
        }
    }
}

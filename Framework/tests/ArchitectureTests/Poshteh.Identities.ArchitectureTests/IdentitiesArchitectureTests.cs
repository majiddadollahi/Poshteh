using System.Reflection;
using System.Resources;
using Poshteh.Identities.Contracts.Users;
using Poshteh.Identities.Registration;

namespace Poshteh.Identities.ArchitectureTests;

/// <summary>Module boundaries, checked by reflection (no extra library).</summary>
public sealed class IdentitiesArchitectureTests
{
    private static readonly Assembly Contracts = typeof(IIdentityUserReader).Assembly;
    private static readonly Assembly Module = typeof(IdentitiesOptions).Assembly;

    [Fact]
    public void Contracts_DependOnlyOnCoreContractAndDomain()
    {
        var references = Contracts.GetReferencedAssemblies().Select(reference => reference.Name!).ToList();

        Assert.All(references, name => Assert.True(
            name is "Poshteh.Core.Domain" or "Poshteh.Core.Contract" || name.StartsWith("System", StringComparison.Ordinal) || name == "netstandard",
            $"Contracts must not reference {name}."));
    }

    [Fact]
    public void Module_PublicSurface_IsOnlyRegistrationAndOptions()
    {
        var publicTypes = Module.GetExportedTypes().Select(type => type.FullName).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(
        [
            "Poshteh.Identities.Registration.IdentitiesOptions",
            "Poshteh.Identities.Registration.IdentitiesPasswordOptions",
            "Poshteh.Identities.Registration.IdentitiesServiceCollectionExtensions"
        ], publicTypes);
    }

    [Theory]
    [InlineData("Poshteh.Identities.Domain", new[] { "Poshteh.Identities.Application", "Poshteh.Identities.Infrastructure", "Poshteh.Identities.Api", "Poshteh.Identities.Registration" })]
    [InlineData("Poshteh.Identities.Application", new[] { "Poshteh.Identities.Api" })]
    [InlineData("Poshteh.Identities.Infrastructure", new[] { "Poshteh.Identities.Api" })]
    public void Layers_DoNotDependOnOuterLayers(string layer, string[] forbidden)
    {
        var violations =
            from type in Module.GetTypes()
            where type.Namespace?.StartsWith(layer, StringComparison.Ordinal) == true
            from used in UsedTypes(type)
            where used.Namespace is not null && forbidden.Any(prefix => used.Namespace.StartsWith(prefix, StringComparison.Ordinal))
            select $"{type.FullName} -> {used.FullName}";

        Assert.Empty(violations.Distinct());
    }

    [Theory]
    [InlineData("PM.")]
    [InlineData("Mahta")]
    [InlineData("Vendor")]
    [InlineData("Buyer")]
    [InlineData("dadollahi")]
    public void NoReferenceProjectNames_InTypesOrMessages(string forbidden)
    {
        var typeNames = Module.GetTypes().Concat(Contracts.GetTypes())
            .Select(type => type.FullName ?? type.Name)
            .Where(name => name.Contains(forbidden, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(typeNames);

        var manager = new ResourceManager("Poshteh.Identities.Localization.IdentitiesMessages", Module);
        foreach (var culture in new[] { System.Globalization.CultureInfo.InvariantCulture, System.Globalization.CultureInfo.GetCultureInfo("fa") })
        {
            var hits = manager.GetResourceSet(culture, true, false)!
                .Cast<System.Collections.DictionaryEntry>()
                .Where(entry => ((string)entry.Key).Contains(forbidden, StringComparison.OrdinalIgnoreCase) ||
                                ((string?)entry.Value)?.Contains(forbidden, StringComparison.OrdinalIgnoreCase) == true)
                .Select(entry => (string)entry.Key);
            Assert.Empty(hits);
        }
    }

    [Fact]
    public void EveryCommand_BypassesTheHostUnitOfWork()
    {
        var commands = Module.GetTypes().Where(type =>
            !type.IsAbstract &&
            type.GetInterfaces().Any(@interface => @interface.IsGenericType && @interface.GetGenericTypeDefinition() == typeof(Poshteh.Core.ApplicationService.Commands.ICommand<>)));

        Assert.NotEmpty(commands);
        Assert.All(commands, command => Assert.True(typeof(Poshteh.Core.ApplicationService.Commands.IBypassUnitOfWork).IsAssignableFrom(command), command.Name));
    }

    private static IEnumerable<Type> UsedTypes(Type type)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        IEnumerable<Type> Expand(Type candidate) =>
            candidate.IsGenericType ? candidate.GetGenericArguments().SelectMany(Expand).Append(candidate) : [candidate.IsArray ? candidate.GetElementType()! : candidate];

        var types = new List<Type>();
        if (type.BaseType is not null)
        {
            types.AddRange(Expand(type.BaseType));
        }

        types.AddRange(type.GetInterfaces().SelectMany(Expand));
        types.AddRange(type.GetFields(all).SelectMany(field => Expand(field.FieldType)));
        types.AddRange(type.GetProperties(all).SelectMany(property => Expand(property.PropertyType)));
        types.AddRange(type.GetConstructors(all).SelectMany(ctor => ctor.GetParameters()).SelectMany(parameter => Expand(parameter.ParameterType)));
        types.AddRange(type.GetMethods(all).SelectMany(method => method.GetParameters().Select(parameter => parameter.ParameterType).Append(method.ReturnType)).SelectMany(Expand));
        return types;
    }
}

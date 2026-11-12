using System.Reflection;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Architecture;

/// <summary>
/// Pins the layer rules of the plugin: Domain depends on nothing of ours, Application depends on Domain and its own
/// ports, and only Infrastructure knows the outside world. The one exception is the entry point, which composes the
/// layers. The check reads the signatures and local variables of every member through reflection, private ones too.
/// </summary>
public sealed class LayerDependencyTests
{
    /// <summary>
    /// The root namespace of the plugin.
    /// </summary>
    private const string Root = "Innovayse.Hostpanel.Plugins.DigitalOcean";

    /// <summary>
    /// The members the reflection walk looks at: everything declared on the type itself.
    /// </summary>
    private const BindingFlags AllMembers = BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.DeclaredOnly;

    /// <summary>
    /// The plugin assembly.
    /// </summary>
    private static readonly Assembly PluginAssembly = typeof(DigitalOceanProvisioningProvider).Assembly;

    /// <summary>
    /// Domain rules and value types never reach the other layers.
    /// </summary>
    [Fact]
    public void Domain_DoesNotReferenceApplicationOrInfrastructure()
    {
        var offences = Offences(TypesIn("Domain"), Root + ".Application", Root + ".Infrastructure");

        Assert.Empty(offences);
    }

    /// <summary>
    /// Domain stays free of HTTP, configuration and logging.
    /// </summary>
    [Fact]
    public void Domain_DoesNotReferenceHttpConfigurationOrLogging()
    {
        var offences = Offences(
            TypesIn("Domain"),
            "System.Net.Http",
            "Microsoft.Extensions.Configuration",
            "Microsoft.Extensions.Logging");

        Assert.Empty(offences);
    }

    /// <summary>
    /// Application talks to the outside only through its ports; the entry point alone composes Infrastructure.
    /// </summary>
    [Fact]
    public void Application_DoesNotReferenceInfrastructure_ExceptTheEntryPoint()
    {
        var types = TypesIn("Application").Where(type => Outermost(type) != typeof(DigitalOceanProvisioningProvider));

        var offences = Offences(types, Root + ".Infrastructure");

        Assert.Empty(offences);
    }

    /// <summary>
    /// Infrastructure implements the ports of Application and never reaches back to the entry point.
    /// </summary>
    [Fact]
    public void Infrastructure_DoesNotReferenceTheEntryPoint()
    {
        var entryPoint = typeof(DigitalOceanProvisioningProvider).FullName ?? string.Empty;

        var offences = Offences(TypesIn("Infrastructure"), entryPoint);

        Assert.Empty(offences);
    }

    /// <summary>
    /// Every layer holds types, so the checks above cannot pass by looking at nothing.
    /// </summary>
    /// <param name="layer">The layer folder.</param>
    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    public void EveryLayer_HoldsTypes(string layer)
    {
        Assert.NotEmpty(TypesIn(layer));
    }

    /// <summary>
    /// No type of the plugin sits outside the three layer folders (types the compiler embeds are not the plugin's).
    /// </summary>
    [Fact]
    public void EveryType_LivesInALayer()
    {
        var layers = new[] { "Domain", "Application", "Infrastructure" };

        var stray = PluginAssembly.GetTypes()
            .Where(type => IsUnder(type.Namespace, Root))
            .Where(type => !layers.Any(layer => IsInLayer(type, layer)))
            .Select(type => type.FullName)
            .ToList();

        Assert.Empty(stray);
    }

    /// <summary>
    /// Enums live in an <c>Enums</c> namespace, and nothing else does.
    /// </summary>
    [Fact]
    public void Enums_LiveInAnEnumsNamespaceAndOnlyEnumsDo()
    {
        var types = PluginAssembly.GetTypes().Where(type => IsUnder(type.Namespace, Root)).ToList();

        var misplaced = types
            .Where(type => type.IsEnum != IsUnder(type.Namespace, Root + ".Domain.Enums"))
            .Select(type => type.FullName)
            .ToList();

        Assert.Empty(misplaced);
    }

    /// <summary>
    /// The entry point is the only public type of the assembly. The host creates the provider and refers to nothing
    /// else, so every other type, the failure kinds and the exception included, stays internal, and no type is
    /// widened only so a test can reach it (the test project sees the internals of the plugin).
    /// </summary>
    [Fact]
    public void EntryPoint_IsTheOnlyPublicType()
    {
        var exported = PluginAssembly.GetExportedTypes();

        Assert.Equal(typeof(DigitalOceanProvisioningProvider), Assert.Single(exported));
    }

    /// <summary>
    /// Lists the types of one layer, nested and compiler generated ones included.
    /// </summary>
    /// <param name="layer">The layer folder.</param>
    /// <returns>The types.</returns>
    private static List<Type> TypesIn(string layer)
    {
        return PluginAssembly.GetTypes().Where(type => IsInLayer(type, layer)).ToList();
    }

    /// <summary>
    /// Tells whether a type belongs to a layer by its namespace.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="layer">The layer folder.</param>
    /// <returns><see langword="true"/> when the namespace is the layer's or below it.</returns>
    private static bool IsInLayer(Type type, string layer)
    {
        return IsUnder(type.Namespace, Root + "." + layer);
    }

    /// <summary>
    /// Tells whether a namespace is the prefix itself or lies below it.
    /// </summary>
    /// <param name="ns">The namespace, possibly <see langword="null"/>.</param>
    /// <param name="prefix">The prefix.</param>
    /// <returns><see langword="true"/> for the prefix itself or anything below it.</returns>
    private static bool IsUnder(string? ns, string prefix)
    {
        return ns is not null && (ns == prefix || ns.StartsWith(prefix + ".", StringComparison.Ordinal));
    }

    /// <summary>
    /// Finds the type a nested type was declared in, however deep.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The outermost declaring type, or the type itself.</returns>
    private static Type Outermost(Type type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }

    /// <summary>
    /// Finds every reference from the given types to a forbidden namespace or type.
    /// </summary>
    /// <param name="types">The types to inspect.</param>
    /// <param name="forbidden">The forbidden namespace or full type name prefixes.</param>
    /// <returns>One line per offence, naming the type and what it references.</returns>
    private static List<string> Offences(IEnumerable<Type> types, params string[] forbidden)
    {
        var offences = new List<string>();
        foreach (var type in types)
        {
            foreach (var referenced in ReferencedTypes(type))
            {
                var name = referenced.FullName ?? referenced.Namespace;
                if (name is not null && forbidden.Any(prefix => IsUnder(name, prefix)))
                {
                    offences.Add($"{type.FullName} references {name}");
                }
            }
        }

        return offences.Distinct().ToList();
    }

    /// <summary>
    /// Collects the types a type mentions: base type, interfaces, fields, properties, method and constructor signatures
    /// and locals.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The mentioned types, generic arguments and element types unwrapped.</returns>
    private static IEnumerable<Type> ReferencedTypes(Type type)
    {
        var found = new List<Type>();
        if (type.BaseType is not null)
        {
            found.Add(type.BaseType);
        }

        found.AddRange(type.GetInterfaces());
        found.AddRange(type.GetFields(AllMembers).Select(field => field.FieldType));
        found.AddRange(type.GetProperties(AllMembers).Select(property => property.PropertyType));
        foreach (var method in type.GetMethods(AllMembers))
        {
            found.Add(method.ReturnType);
            found.AddRange(method.GetParameters().Select(parameter => parameter.ParameterType));
            found.AddRange(LocalsOf(method));
        }

        foreach (var constructor in type.GetConstructors(AllMembers))
        {
            found.AddRange(constructor.GetParameters().Select(parameter => parameter.ParameterType));
            found.AddRange(LocalsOf(constructor));
        }

        return found.SelectMany(Unwrap);
    }

    /// <summary>
    /// Reads the types of a member's local variables.
    /// </summary>
    /// <param name="member">The method or constructor.</param>
    /// <returns>The local variable types; empty for a member without a body.</returns>
    private static IEnumerable<Type> LocalsOf(MethodBase member)
    {
        return member.GetMethodBody()?.LocalVariables.Select(local => local.LocalType) ?? [];
    }

    /// <summary>
    /// Unwraps arrays, references and generic arguments down to the types they mention.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The type and everything it is built from.</returns>
    private static IEnumerable<Type> Unwrap(Type type)
    {
        yield return type;
        if (type.HasElementType && type.GetElementType() is { } element)
        {
            foreach (var inner in Unwrap(element))
            {
                yield return inner;
            }
        }

        if (type.IsConstructedGenericType)
        {
            foreach (var argument in type.GetGenericArguments().SelectMany(Unwrap))
            {
                yield return argument;
            }
        }
    }
}

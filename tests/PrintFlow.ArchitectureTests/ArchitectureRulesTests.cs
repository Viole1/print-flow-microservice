using System.Reflection;
using NetArchTest.Rules;
using PrintFlow.Catalog;
using PrintFlow.Documents;
using PrintFlow.Gateway;
using PrintFlow.Identity;
using PrintFlow.Notifications;
using PrintFlow.Orders;

namespace PrintFlow.ArchitectureTests;

/// <summary>
/// Executable architecture rules (ADR-0001/0002/0003). Every service keeps the same inner structure —
/// Domain ← Application ← (Infrastructure | Controllers | Messaging) — and services may only
/// talk to each other through the Contracts assembly (i.e. through RabbitMQ messages).
/// </summary>
public sealed class ArchitectureRulesTests
{
    private static readonly string[] FrameworkNamespaces =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Microsoft.Extensions.DependencyInjection",
        "MassTransit"
    ];

    private static readonly Dictionary<string, Assembly> Services = new()
    {
        ["Catalog"] = typeof(CatalogServiceMarker).Assembly,
        ["Orders"] = typeof(OrdersServiceMarker).Assembly,
        ["Documents"] = typeof(DocumentsServiceMarker).Assembly,
        ["Notifications"] = typeof(NotificationsServiceMarker).Assembly,
        ["Identity"] = typeof(IdentityServiceMarker).Assembly
    };

    public static IEnumerable<object[]> AllServices => Services.Keys.Select(name => new object[] { name });

    public static IEnumerable<object[]> ServicesWithDomain =>
        Services.Keys.Where(name => name != "Identity").Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(ServicesWithDomain))]
    public void Domain_DoesNotDependOnOtherLayersOrFrameworks(string service)
    {
        var forbidden = FrameworkNamespaces
            .Concat(OuterLayers(service, "Application", "Infrastructure", "Controllers", "Messaging"))
            .ToArray();

        AssertNoDependencies(service, $"PrintFlow.{service}.Domain", forbidden);
    }

    [Theory]
    [MemberData(nameof(AllServices))]
    public void Application_DependsNeitherOnInfrastructureNorOnTheWebOrBrokerFrameworks(string service)
    {
        var forbidden = FrameworkNamespaces
            .Concat(OuterLayers(service, "Infrastructure", "Controllers", "Messaging"))
            .ToArray();

        AssertNoDependencies(service, $"PrintFlow.{service}.Application", forbidden);
    }

    [Theory]
    [MemberData(nameof(AllServices))]
    public void Controllers_DoNotTouchTheDatabaseOrInfrastructure(string service)
    {
        // No direct database access from the presentation layer: controllers call application services.
        AssertNoDependencies(
            service, $"PrintFlow.{service}.Controllers",
            ["Microsoft.EntityFrameworkCore", "Npgsql", $"PrintFlow.{service}.Infrastructure", "MassTransit"]);
    }

    [Theory]
    [MemberData(nameof(AllServices))]
    public void Infrastructure_DoesNotDependOnControllers(string service)
    {
        AssertNoDependencies(service, $"PrintFlow.{service}.Infrastructure", [$"PrintFlow.{service}.Controllers"]);
    }

    [Theory]
    [InlineData("Catalog")]
    [InlineData("Orders")]
    [InlineData("Notifications")]
    public void MessageConsumers_GoThroughTheApplicationLayer(string service)
    {
        AssertNoDependencies(
            service, $"PrintFlow.{service}.Messaging",
            ["Microsoft.EntityFrameworkCore", $"PrintFlow.{service}.Infrastructure", $"PrintFlow.{service}.Domain"]);
    }

    [Theory]
    [MemberData(nameof(AllServices))]
    public void Services_ReferenceNoOtherService(string service)
    {
        // REQ-03: a service reaches another one only through messages (PrintFlow.Contracts).
        var otherServices = Services.Keys.Where(name => name != service).Select(name => $"PrintFlow.{name}")
            .Concat(["PrintFlow.Gateway", "PrintFlow.Web"])
            .ToHashSet();

        var referenced = Services[service].GetReferencedAssemblies().Select(a => a.Name!).ToHashSet();

        Assert.Empty(referenced.Intersect(otherServices));
    }

    [Fact]
    public void SharedLibraries_DoNotReferenceAnyService()
    {
        var shared = new[] { typeof(Contracts.OrderStatusChanged).Assembly, typeof(BuildingBlocks.Errors.ProblemException).Assembly };
        var services = Services.Keys.Select(name => $"PrintFlow.{name}").Append("PrintFlow.Gateway").Append("PrintFlow.Web").ToHashSet();

        foreach (var assembly in shared)
        {
            Assert.Empty(assembly.GetReferencedAssemblies().Select(a => a.Name!).Intersect(services));
        }
    }

    [Fact]
    public void Contracts_AreSealedAndFreeOfFrameworkTypes()
    {
        var contracts = typeof(Contracts.OrderStatusChanged).Assembly;

        var sealedCheck = Types.InAssembly(contracts).That().ResideInNamespace("PrintFlow.Contracts").And().AreClasses()
            .Should().BeSealed().GetResult();
        Assert.True(sealedCheck.IsSuccessful, Describe(sealedCheck));

        var frameworkCheck = Types.InAssembly(contracts).That().ResideInNamespace("PrintFlow.Contracts")
            .ShouldNot().HaveDependencyOnAny(FrameworkNamespaces).GetResult();
        Assert.True(frameworkCheck.IsSuccessful, Describe(frameworkCheck));
    }

    [Fact]
    public void Gateway_ContainsNoBusinessCode()
    {
        // The gateway only routes: it must not reference any shared or business assembly.
        var referenced = typeof(GatewayMarker).Assembly.GetReferencedAssemblies().Select(a => a.Name!);

        Assert.DoesNotContain(referenced, name => name.StartsWith("PrintFlow.", StringComparison.Ordinal));
    }

    [Fact]
    public void RuleEngine_DetectsDependencies()
    {
        // Guards against vacuous passes: the same rule style must flag code that really does use EF Core.
        var result = Types.InAssembly(Services["Orders"])
            .That().ResideInNamespaceStartingWith("PrintFlow.Orders.Infrastructure")
            .And().HaveNameEndingWith("DbContext")
            .Should().HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        Assert.True(result.IsSuccessful);

        var violation = Types.InAssembly(Services["Orders"])
            .That().ResideInNamespaceStartingWith("PrintFlow.Orders.Infrastructure")
            .ShouldNot().HaveDependencyOn("Microsoft.EntityFrameworkCore")
            .GetResult();

        Assert.False(violation.IsSuccessful);
    }

    private static IEnumerable<string> OuterLayers(string service, params string[] layers) =>
        layers.Select(layer => $"PrintFlow.{service}.{layer}");

    private static void AssertNoDependencies(string service, string layerNamespace, string[] forbidden)
    {
        var result = Types.InAssembly(Services[service])
            .That().ResideInNamespaceStartingWith(layerNamespace)
            .ShouldNot().HaveDependencyOnAny(forbidden)
            .GetResult();

        Assert.True(result.IsSuccessful, $"{layerNamespace} violates the rules: {Describe(result)}");
    }

    private static string Describe(TestResult result) =>
        string.Join(", ", result.FailingTypeNames ?? []);
}

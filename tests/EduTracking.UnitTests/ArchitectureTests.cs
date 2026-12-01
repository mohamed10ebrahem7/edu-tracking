using System.Reflection;
using EduTracking.Application.Common;
using EduTracking.Domain;
using EduTracking.Infrastructure.Persistence;

namespace EduTracking.UnitTests;

/// <summary>Guards the dependency rule: references only ever point inward.</summary>
public class ArchitectureTests
{
    private static readonly Assembly Domain = typeof(Student).Assembly;
    private static readonly Assembly Application = typeof(IApplicationDbContext).Assembly;
    private static readonly Assembly Infrastructure = typeof(ApplicationDbContext).Assembly;

    private static IEnumerable<string> References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!);

    [Fact]
    public void Domain_does_not_depend_on_outer_layers_or_frameworks()
    {
        var refs = References(Domain).ToList();
        Assert.DoesNotContain(refs, r => r.StartsWith("EduTracking.", StringComparison.Ordinal));
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Application_does_not_depend_on_infrastructure_web_or_a_database_provider()
    {
        var refs = References(Application).ToList();
        Assert.DoesNotContain("EduTracking.Infrastructure", refs);
        Assert.DoesNotContain("EduTracking.Web", refs);
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.EntityFrameworkCore.SqlServer", StringComparison.Ordinal));
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.AspNetCore.Mvc", StringComparison.Ordinal));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_web() =>
        Assert.DoesNotContain("EduTracking.Web", References(Infrastructure));

    [Fact]
    public void ApplicationDbContext_implements_the_application_port() =>
        Assert.True(typeof(IApplicationDbContext).IsAssignableFrom(typeof(ApplicationDbContext)));
}

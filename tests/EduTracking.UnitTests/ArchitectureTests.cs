using System.Reflection;
using EduTracking.Application.Common;
using EduTracking.Application.Common.Messaging;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using EduTracking.Domain;
using EduTracking.Infrastructure.Persistence;
using EduTracking.Web.Controllers;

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

    // ---- CQRS: every use case is a MediatR command or query ----

    private static readonly Type[] ApplicationTypes = Application.GetTypes();

    private static IEnumerable<Type> Requests => ApplicationTypes.Where(t =>
        !t.IsAbstract && !t.IsInterface && t.GetInterfaces().Any(i =>
            i == typeof(IRequest) || (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>))));

    private static IEnumerable<Type> Handlers => ApplicationTypes.Where(t =>
        !t.IsAbstract && t.GetInterfaces().Any(IsHandlerInterface));

    private static bool IsHandlerInterface(Type i) =>
        i.IsGenericType && (i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)
                            || i.GetGenericTypeDefinition() == typeof(IRequestHandler<>));

    private static bool Implements(Type type, Type openGeneric) =>
        type.GetInterfaces().Any(i => i == openGeneric || (i.IsGenericType && i.GetGenericTypeDefinition() == openGeneric));

    [Fact]
    public void Requests_are_public_sealed_records_named_after_their_kind()
    {
        var requests = Requests.ToList();
        Assert.NotEmpty(requests);
        foreach (var request in requests)
        {
            Assert.True(request.IsPublic && request.IsSealed, $"{request.Name} must be public sealed.");
            Assert.True(request.GetMethod("<Clone>$") is not null, $"{request.Name} must be a record.");
            if (Implements(request, typeof(IQuery<>)))
                Assert.EndsWith("Query", request.Name);
            else if (Implements(request, typeof(ICommand<>)) || Implements(request, typeof(ICommand)))
                Assert.EndsWith("Command", request.Name);
            else
                Assert.Fail($"{request.Name} must implement IQuery<T>, ICommand<T> or ICommand.");
        }
    }

    [Fact]
    public void Every_request_has_exactly_one_internal_sealed_handler()
    {
        var handled = Handlers
            .SelectMany(h => h.GetInterfaces().Where(IsHandlerInterface).Select(i => (Handler: h, Request: i.GetGenericArguments()[0])))
            .ToList();
        foreach (var request in Requests)
        {
            var handlers = handled.Where(x => x.Request == request).Select(x => x.Handler).ToList();
            Assert.True(handlers.Count == 1, $"{request.Name} has {handlers.Count} handlers.");
            var handler = handlers[0];
            Assert.True(handler.IsNotPublic && handler.IsSealed, $"{handler.Name} must be internal sealed.");
            Assert.Equal(request.Name + "Handler", handler.Name);
        }
    }

    [Fact]
    public void Query_handlers_never_save_changes()
    {
        static bool Saves(Type handler) =>
            CalledMethods(handler).Any(m => m.Name.StartsWith("SaveChanges", StringComparison.Ordinal));

        // The IL scan must see SaveChanges where it really is, or the check below proves nothing.
        Assert.Contains(Handlers.Where(h => !Implements(h, typeof(IQueryHandler<,>))), Saves);

        var queryHandlers = Handlers.Where(h => Implements(h, typeof(IQueryHandler<,>))).ToList();
        Assert.NotEmpty(queryHandlers);
        foreach (var handler in queryHandlers)
        {
            Assert.False(Saves(handler), $"{handler.Name} is a query but calls SaveChanges.");
        }
    }

    [Fact]
    public void Controllers_only_talk_to_the_application_layer_through_ISender()
    {
        var controllers = typeof(AdminController).Assembly.GetTypes()
            .Where(t => typeof(Controller).IsAssignableFrom(t) && !t.IsAbstract).ToList();
        Assert.NotEmpty(controllers);
        foreach (var parameter in controllers.SelectMany(c => c.GetConstructors()).SelectMany(c => c.GetParameters()))
        {
            var type = parameter.ParameterType;
            Assert.False(type.Assembly == Application,
                $"{parameter.Member.DeclaringType!.Name} takes {type.Name}; send a command or query through ISender instead.");
        }
    }

    /// <summary>Every method called from the type's IL, including its async state machines and lambdas.</summary>
    private static IEnumerable<MethodBase> CalledMethods(Type type)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
                                 | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var types = new[] { type }.Concat(type.GetNestedTypes(BindingFlags.NonPublic | BindingFlags.Public));
        foreach (var method in types.SelectMany(t => t.GetMethods(all).Cast<MethodBase>().Concat(t.GetConstructors(all))))
        {
            var il = method.GetMethodBody()?.GetILAsByteArray();
            if (il is null) continue;
            for (var i = 0; i < il.Length - 4; i++)
            {
                // call (0x28), callvirt (0x6F) and newobj (0x73) carry a 4-byte method token.
                if (il[i] is not (0x28 or 0x6F or 0x73)) continue;
                var token = BitConverter.ToInt32(il, i + 1);
                MethodBase? called = null;
                try { called = method.Module.ResolveMethod(token, method.DeclaringType?.GetGenericArguments(), method.IsGenericMethod ? method.GetGenericArguments() : null); }
                catch (ArgumentException) { }
                if (called is not null) { yield return called; i += 4; }
            }
        }
    }
}

using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Shuttle.Middleware.Tests;

[TestFixture]
public class NestedMiddlewareFixture
{
    private static ServiceProvider GetServiceProvider(Action<MiddlewareBuilder>? configure = null, Action<MiddlewareOptions>? configureOptions = null)
    {
        var services = new ServiceCollection();

        services.AddSingleton<ITrace, Trace>();

        var builder = services.AddMiddleware(configureOptions)
            .AddMiddlewareFrom(typeof(NestedMiddlewareFixture).Assembly)
            .AddMiddleware<PreLaunchMiddleware>(definition => definition
                .Add<ICheckWeatherMiddleware>()
                .Add<ILoadFuelMiddleware>())
            .AddMiddleware<AscentMiddleware>(definition => definition
                .Add<IIgniteMiddleware>())
            .AddMiddleware<OrbitMiddleware>(definition => definition
                .Add<IDeployPayloadMiddleware>())
            .AddMiddleware<MissionMiddleware>(definition => definition
                .Add<IPreLaunchMiddleware>()
                .Add<IAscentMiddleware>()
                .Add<IOrbitMiddleware>());

        configure?.Invoke(builder);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private static async Task<(bool Result, LaunchState State, ITrace Trace)> InvokeAsync(ServiceProvider serviceProvider, LaunchState state)
    {
        using var scope = serviceProvider.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<IMissionMiddleware>().InvokeAsync(state);

        return (result, state, serviceProvider.GetRequiredService<ITrace>());
    }

    [Test]
    public async Task Should_invoke_nested_middleware_in_order_async()
    {
        await using var serviceProvider = GetServiceProvider();

        var (result, state, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.True);
        Assert.That(state.PayloadDeployed, Is.True);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather", "load-fuel", "ignite", "deploy-payload" }));
    }

    [Test]
    public async Task Should_be_able_to_insert_a_middleware_into_a_nested_composite_middleware_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<PreLaunchMiddleware>(definition => definition.InsertAfter<ILoadFuelMiddleware, IPressurizeTanksMiddleware>()));

        var (result, state, trace) = await InvokeAsync(serviceProvider, new(cryogenic: true));

        Assert.That(result, Is.True);
        Assert.That(state.PayloadDeployed, Is.True);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather", "load-fuel", "pressurize-tanks", "ignite", "deploy-payload" }));
    }

    [Test]
    public async Task Should_be_able_to_insert_a_middleware_between_nested_composite_middleware_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<MissionMiddleware>(definition => definition.InsertAfter<IPreLaunchMiddleware, IPressurizeTanksMiddleware>()));

        var (_, state, trace) = await InvokeAsync(serviceProvider, new(cryogenic: true));

        Assert.That(state.PayloadDeployed, Is.True);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather", "load-fuel", "pressurize-tanks", "ignite", "deploy-payload" }));
    }

    [Test]
    public async Task Should_scope_ambient_context_established_in_a_nested_composite_middleware_to_that_middleware_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<PreLaunchMiddleware>(definition => definition.InsertBefore<ICheckWeatherMiddleware, ITransactionScopeMiddleware>())
            .ConfigureMiddleware<AscentMiddleware>(definition => definition.InsertBefore<IIgniteMiddleware, ITransactionProbeMiddleware>()));

        var (result, _, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.True);
        Assert.That(trace.HadTransaction, Is.False);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "transaction-begin", "check-weather", "load-fuel", "transaction-complete", "ignite", "deploy-payload" }));
    }

    [Test]
    public async Task Should_wrap_nested_composite_middleware_with_a_middleware_in_the_outer_definition_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<MissionMiddleware>(definition => definition.InsertBefore<IPreLaunchMiddleware, ITransactionScopeMiddleware>())
            .ConfigureMiddleware<AscentMiddleware>(definition => definition.InsertBefore<IIgniteMiddleware, ITransactionProbeMiddleware>()));

        var (result, _, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.True);
        Assert.That(trace.HadTransaction, Is.True);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "transaction-begin", "check-weather", "load-fuel", "ignite", "deploy-payload", "transaction-complete" }));
    }

    [Test]
    public async Task Should_scope_async_local_values_established_in_a_nested_composite_middleware_to_that_middleware_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<PreLaunchMiddleware>(definition => definition.InsertBefore<ICheckWeatherMiddleware, IAmbientContextMiddleware>())
            .ConfigureMiddleware<AscentMiddleware>(definition => definition.InsertBefore<IIgniteMiddleware, IAmbientProbeMiddleware>()));

        var (result, _, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.True);
        Assert.That(AmbientContext.Current, Is.Null);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather", "load-fuel", "ambient-after-next:outer", "ambient-seen:(null)", "ignite", "deploy-payload" }));
    }

    [Test]
    public async Task Should_flow_async_local_values_from_the_outer_definition_into_nested_composite_middleware_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<MissionMiddleware>(definition => definition.InsertBefore<IPreLaunchMiddleware, IAmbientContextMiddleware>())
            .ConfigureMiddleware<AscentMiddleware>(definition => definition.InsertBefore<IIgniteMiddleware, IAmbientProbeMiddleware>()));

        var (result, _, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.True);
        Assert.That(AmbientContext.Current, Is.Null);
        // the value set by the probe inside the nested composite middleware does not flow back to the outer middleware
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather", "load-fuel", "ambient-seen:outer", "ignite", "deploy-payload", "ambient-after-next:outer" }));
    }

    [Test]
    public async Task Should_stop_the_outer_invocation_when_a_nested_middleware_aborts_async()
    {
        var aborted = 0;

        await using var serviceProvider = GetServiceProvider(configureOptions: options =>
        {
            options.MiddlewareAborted += (_, _) =>
            {
                aborted++;
                return Task.CompletedTask;
            };
        });

        var (result, state, trace) = await InvokeAsync(serviceProvider, new(weatherClear: false));

        Assert.That(result, Is.False);
        Assert.That(state.PayloadDeployed, Is.False);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather" }));
        Assert.That(aborted, Is.EqualTo(1));
    }

    [Test]
    public async Task Should_raise_middleware_events_for_every_middleware_including_the_outermost_async()
    {
        var started = new List<string>();
        var completed = new List<string>();

        await using var serviceProvider = GetServiceProvider(configureOptions: options =>
        {
            options.MiddlewareStarting += (args, _) =>
            {
                started.Add(args.MiddlewareType.Name);
                return Task.CompletedTask;
            };

            options.MiddlewareCompleted += (args, _) =>
            {
                completed.Add(args.MiddlewareType.Name);
                return Task.CompletedTask;
            };
        });

        await InvokeAsync(serviceProvider, new());

        Assert.That(started, Is.EqualTo(new[]
        {
            "MissionMiddleware",
            "IPreLaunchMiddleware",
            "ICheckWeatherMiddleware",
            "ILoadFuelMiddleware",
            "IAscentMiddleware",
            "IIgniteMiddleware",
            "IOrbitMiddleware",
            "IDeployPayloadMiddleware"
        }));
        // a nested composite middleware continues the outer chain once its own chain has completed
        Assert.That(completed, Is.EqualTo(new[]
        {
            "ILoadFuelMiddleware",
            "ICheckWeatherMiddleware",
            "IIgniteMiddleware",
            "IDeployPayloadMiddleware",
            "IOrbitMiddleware",
            "IAscentMiddleware",
            "IPreLaunchMiddleware",
            "MissionMiddleware"
        }));
    }

    [Test]
    public async Task Should_be_able_to_invoke_a_nested_composite_middleware_on_its_own_async()
    {
        await using var serviceProvider = GetServiceProvider();

        using var scope = serviceProvider.CreateScope();

        var state = new LaunchState();

        Assert.That(await scope.ServiceProvider.GetRequiredService<PreLaunchMiddleware>().InvokeAsync(state), Is.True);
        Assert.That(state.Fuelled, Is.True);
        Assert.That(state.Ignited, Is.False);
        Assert.That(state.PayloadDeployed, Is.False);
    }
}

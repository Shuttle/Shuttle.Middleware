using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace Shuttle.Middleware.Tests;

[TestFixture]
public class DelegateMiddlewareFixture
{
    private static ServiceProvider GetServiceProvider(Action<MiddlewareDefinition> define, Action<MiddlewareBuilder>? configure = null, Action<MiddlewareOptions>? configureOptions = null)
    {
        var services = new ServiceCollection();

        services.AddSingleton<ITrace, Trace>();

        var builder = services.AddMiddleware(configureOptions)
            .AddMiddlewareFrom(typeof(DelegateMiddlewareFixture).Assembly)
            .AddMiddleware<LaunchMiddleware>(define);

        configure?.Invoke(builder);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private static async Task<(bool Result, LaunchState State, ITrace Trace)> InvokeAsync(ServiceProvider serviceProvider, LaunchState state)
    {
        using var scope = serviceProvider.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<ILaunchMiddleware>().InvokeAsync(state);

        return (result, state, serviceProvider.GetRequiredService<ITrace>());
    }

    private static void Add(MiddlewareDefinition definition, string entry)
    {
        definition.Add(async (context, next, cancellationToken) =>
        {
            context.ServiceProvider.GetRequiredService<ITrace>().Entries.Add(entry);

            await next(cancellationToken);
        });
    }

    [Test]
    public async Task Should_invoke_delegate_middleware_in_definition_order_async()
    {
        await using var serviceProvider = GetServiceProvider(definition =>
        {
            Add(definition, "delegate-1");

            definition
                .Add<ICheckWeatherMiddleware>()
                .Add<IVehicleState>(async (context, next, cancellationToken) =>
                {
                    context.ServiceProvider.GetRequiredService<ITrace>().Entries.Add("fuel-delegate");

                    context.State.Fuelled = true;

                    await next(cancellationToken);
                })
                .Add<IIgniteMiddleware>();

            Add(definition, "delegate-2");
        });

        var (result, state, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.True);
        Assert.That(state.Fuelled, Is.True);
        Assert.That(state.Ignited, Is.True);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "delegate-1", "check-weather", "fuel-delegate", "ignite", "delegate-2" }));
    }

    [Test]
    public async Task Should_wrap_downstream_middleware_async()
    {
        await using var serviceProvider = GetServiceProvider(definition => definition
            .Add(async (context, next, cancellationToken) =>
            {
                var trace = context.ServiceProvider.GetRequiredService<ITrace>();

                trace.Entries.Add("before");

                await next(cancellationToken);

                trace.Entries.Add("after");
            })
            .Add<ICheckWeatherMiddleware>()
            .Add<ILoadFuelMiddleware>());

        var (_, _, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(trace.Entries, Is.EqualTo(new[] { "before", "check-weather", "load-fuel", "after" }));
    }

    [Test]
    public async Task Should_insert_delegate_middleware_relative_to_an_anchor_async()
    {
        await using var serviceProvider = GetServiceProvider(definition => definition
                .Add<ICheckWeatherMiddleware>()
                .Add<ILoadFuelMiddleware>()
                .Add<IIgniteMiddleware>(),
            builder => builder.ConfigureMiddleware<LaunchMiddleware>(definition => definition
                .InsertAfter<ILoadFuelMiddleware, IVehicleState>(async (context, next, cancellationToken) =>
                {
                    context.State.TanksPressurized = true;

                    await next(cancellationToken);
                })
                .InsertBefore<ICheckWeatherMiddleware>(async (context, next, cancellationToken) =>
                {
                    context.ServiceProvider.GetRequiredService<ITrace>().Entries.Add("countdown");

                    await next(cancellationToken);
                })));

        var (result, state, trace) = await InvokeAsync(serviceProvider, new(cryogenic: true));

        Assert.That(result, Is.True);
        Assert.That(state.Ignited, Is.True);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "countdown", "check-weather", "load-fuel", "ignite" }));
    }

    [Test]
    public async Task Should_be_able_to_abort_from_delegate_middleware_async()
    {
        await using var serviceProvider = GetServiceProvider(definition => definition
            .Add<ICheckWeatherMiddleware>()
            .Add((context, _, _) =>
            {
                context.Abort();

                return Task.CompletedTask;
            })
            .Add<ILoadFuelMiddleware>());

        var (result, state, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.False);
        Assert.That(state.Fuelled, Is.False);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather" }));
    }

    [Test]
    public void Should_fail_when_delegate_middleware_neither_calls_next_nor_aborts()
    {
        using var serviceProvider = GetServiceProvider(definition => definition
            .Add((_, _, _) => Task.CompletedTask)
            .Add<ICheckWeatherMiddleware>());

        Assert.ThrowsAsync<InvalidOperationException>(async () => await InvokeAsync(serviceProvider, new()));
    }

    [Test]
    public async Task Should_raise_middleware_events_for_delegate_middleware_async()
    {
        var started = new List<Type>();

        await using var serviceProvider = GetServiceProvider(definition => definition
                .Add<IVehicleState>((_, next, cancellationToken) => next(cancellationToken))
                .Add<ICheckWeatherMiddleware>(),
            configureOptions: options => options.MiddlewareStarting += (args, _) =>
            {
                started.Add(args.MiddlewareType);

                return Task.CompletedTask;
            });

        await InvokeAsync(serviceProvider, new());

        Assert.That(started, Is.EqualTo(new[] { typeof(LaunchMiddleware), typeof(DelegateMiddleware<IVehicleState>), typeof(ICheckWeatherMiddleware) }));
    }

    [Test]
    public void Should_not_use_delegate_middleware_as_an_anchor()
    {
        var definition = new MiddlewareDefinition()
            .Add<IVehicleState>((_, next, cancellationToken) => next(cancellationToken))
            .Add<IVehicleState>((_, next, cancellationToken) => next(cancellationToken));

        Assert.That(definition.Middleware.Count, Is.EqualTo(2));
        Assert.That(definition.Middleware.All(item => !item.IsAnchor), Is.True);
        Assert.That(definition.Contains<DelegateMiddleware<IVehicleState>>(), Is.False);
        Assert.Throws<InvalidOperationException>(() => definition.Remove<DelegateMiddleware<IVehicleState>>());
    }

    [Test]
    public async Task Should_end_the_chain_with_terminal_delegate_middleware_async()
    {
        await using var serviceProvider = GetServiceProvider(definition => definition
            .Add(async (context, next, cancellationToken) =>
            {
                var trace = context.ServiceProvider.GetRequiredService<ITrace>();

                trace.Entries.Add("before");

                await next(cancellationToken);

                trace.Entries.Add("after");
            })
            .Add<ICheckWeatherMiddleware>()
            .Run<IPayloadState>((context, _) =>
            {
                context.ServiceProvider.GetRequiredService<ITrace>().Entries.Add("terminal");

                context.State.PayloadDeployed = true;

                return Task.CompletedTask;
            }));

        var (result, state, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.True);
        Assert.That(state.PayloadDeployed, Is.True);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "before", "check-weather", "terminal", "after" }));
    }

    [Test]
    public async Task Should_continue_the_outer_chain_after_a_nested_terminal_delegate_middleware_async()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ITrace, Trace>();

        services.AddMiddleware()
            .AddMiddlewareFrom(typeof(DelegateMiddlewareFixture).Assembly)
            .AddMiddleware<PreLaunchMiddleware>(definition => definition
                .Add<ICheckWeatherMiddleware>()
                .Run((context, _) =>
                {
                    context.ServiceProvider.GetRequiredService<ITrace>().Entries.Add("pre-launch-complete");

                    return Task.CompletedTask;
                }))
            .AddMiddleware<AscentMiddleware>(definition => definition
                .Add<ILoadFuelMiddleware>()
                .Add<IIgniteMiddleware>())
            .AddMiddleware<OrbitMiddleware>(definition => definition
                .Add<IDeployPayloadMiddleware>())
            .AddMiddleware<MissionMiddleware>(definition => definition
                .Add<IPreLaunchMiddleware>()
                .Add<IAscentMiddleware>()
                .Add<IOrbitMiddleware>());

        await using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<IMissionMiddleware>().InvokeAsync(new());

        Assert.That(result, Is.True);
        Assert.That(serviceProvider.GetRequiredService<ITrace>().Entries, Is.EqualTo(new[] { "check-weather", "pre-launch-complete", "load-fuel", "ignite", "deploy-payload" }));
    }

    [Test]
    public void Should_fail_validation_when_terminal_delegate_middleware_is_not_last()
    {
        using var serviceProvider = GetServiceProvider(definition => definition
                .Run((_, _) => Task.CompletedTask),
            builder => builder.ConfigureMiddleware<LaunchMiddleware>(definition => definition.Add<ICheckWeatherMiddleware>()));

        var exception = Assert.Throws<OptionsValidationException>(() => serviceProvider.GetRequiredService<IStartupValidator>().Validate());

        Assert.That(exception!.Failures.Single(), Does.Contain(typeof(TerminalDelegateMiddleware<object>).FullName!));
    }

    [Test]
    public void Should_fail_validation_of_delegate_middleware_with_an_incompatible_state()
    {
        using var serviceProvider = GetServiceProvider(definition => definition
            .Add<ICheckWeatherMiddleware>()
            .Add<Trace>((_, next, cancellationToken) => next(cancellationToken)));

        var exception = Assert.Throws<OptionsValidationException>(() => serviceProvider.GetRequiredService<IStartupValidator>().Validate());

        Assert.That(exception!.Failures.Count(), Is.EqualTo(1));
        Assert.That(exception.Failures.Single(), Does.Contain(typeof(DelegateMiddleware<Trace>).FullName!));
    }
}

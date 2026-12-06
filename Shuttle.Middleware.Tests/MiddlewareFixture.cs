using System.Transactions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace Shuttle.Middleware.Tests;

[TestFixture]
public class MiddlewareFixture
{
    private static ServiceProvider GetServiceProvider(Action<MiddlewareBuilder>? configure = null, Action<MiddlewareOptions>? configureOptions = null)
    {
        var services = new ServiceCollection();

        services.AddSingleton<ITrace, Trace>();

        var builder = services.AddMiddleware(configureOptions)
            .AddMiddlewareFrom(typeof(MiddlewareFixture).Assembly)
            .AddMiddleware<LaunchMiddleware>(definition => definition
                .Add<ICheckWeatherMiddleware>()
                .Add<ILoadFuelMiddleware>()
                .Add<IIgniteMiddleware>()
                .Add<IDeployPayloadMiddleware>());

        configure?.Invoke(builder);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private static async Task<(bool Result, LaunchState State, ITrace Trace)> InvokeAsync(ServiceProvider serviceProvider, LaunchState state, CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<ILaunchMiddleware>().InvokeAsync(state, cancellationToken);

        return (result, state, serviceProvider.GetRequiredService<ITrace>());
    }

    [Test]
    public async Task Should_invoke_middleware_in_definition_order_async()
    {
        await using var serviceProvider = GetServiceProvider();

        var (result, state, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.True);
        Assert.That(state.PayloadDeployed, Is.True);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather", "load-fuel", "ignite", "deploy-payload" }));
    }

    [Test]
    public void Should_fail_to_ignite_cryogenic_fuel_without_pressurizing_the_tanks()
    {
        using var serviceProvider = GetServiceProvider();

        Assert.ThrowsAsync<InvalidOperationException>(async () => await InvokeAsync(serviceProvider, new(cryogenic: true)));
    }

    [Test]
    public async Task Should_be_able_to_insert_tank_pressurization_after_fuelling_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition.InsertAfter<ILoadFuelMiddleware, IPressurizeTanksMiddleware>()));

        var (result, state, trace) = await InvokeAsync(serviceProvider, new(cryogenic: true));

        Assert.That(result, Is.True);
        Assert.That(state.PayloadDeployed, Is.True);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather", "load-fuel", "pressurize-tanks", "ignite", "deploy-payload" }));
    }

    [Test]
    public async Task Should_apply_modifications_registered_before_the_base_definition_async()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ITrace, Trace>();

        // e.g. an extension package registered before the package that defines the composite middleware
        services.ConfigureMiddleware<LaunchMiddleware>(definition => definition.InsertAfter<ILoadFuelMiddleware, IPressurizeTanksMiddleware>());

        services.AddMiddleware()
            .AddMiddlewareFrom(typeof(MiddlewareFixture).Assembly)
            .AddMiddleware<LaunchMiddleware>(definition => definition
                .Add<ICheckWeatherMiddleware>()
                .Add<ILoadFuelMiddleware>()
                .Add<IIgniteMiddleware>()
                .Add<IDeployPayloadMiddleware>());

        await using var serviceProvider = services.BuildServiceProvider();

        var (_, state, trace) = await InvokeAsync(serviceProvider, new(cryogenic: true));

        Assert.That(state.PayloadDeployed, Is.True);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather", "load-fuel", "pressurize-tanks", "ignite", "deploy-payload" }));
    }

    [Test]
    public async Task Should_flow_ambient_transaction_scope_from_a_middleware_to_downstream_middleware_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition
                .InsertBefore<ICheckWeatherMiddleware, ITransactionScopeMiddleware>()
                .InsertAfter<IDeployPayloadMiddleware, ITransactionProbeMiddleware>()));

        var (result, _, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.True);
        Assert.That(trace.HadTransaction, Is.True);
        Assert.That(Transaction.Current, Is.Null);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "transaction-begin", "check-weather", "load-fuel", "ignite", "deploy-payload", "transaction-complete" }));
    }

    [Test]
    public async Task Should_not_have_a_transaction_without_the_transaction_scope_middleware_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition.Add<ITransactionProbeMiddleware>()));

        var (_, _, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(trace.HadTransaction, Is.False);
    }

    [Test]
    public async Task Should_flow_async_local_values_to_downstream_middleware_only_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition
                .InsertBefore<ICheckWeatherMiddleware, IAmbientContextMiddleware>()
                .InsertAfter<IIgniteMiddleware, IAmbientProbeMiddleware>()));

        var (result, _, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.True);
        Assert.That(AmbientContext.Current, Is.Null);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather", "load-fuel", "ignite", "ambient-seen:outer", "deploy-payload", "ambient-after-next:outer" }));
    }

    [Test]
    public async Task Should_not_have_an_async_local_value_without_the_ambient_context_middleware_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition.Add<IAmbientProbeMiddleware>()));

        var (_, _, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(AmbientContext.Current, Is.Null);
        Assert.That(trace.Entries, Does.Contain("ambient-seen:(null)"));
    }

    [Test]
    public async Task Should_abort_and_skip_remaining_middleware_async()
    {
        var aborted = 0;
        var completed = 0;

        await using var serviceProvider = GetServiceProvider(configureOptions: options =>
        {
            options.MiddlewareAborted += (_, _) =>
            {
                aborted++;
                return Task.CompletedTask;
            };

            options.MiddlewareCompleted += (args, _) =>
            {
                if (args.MiddlewareType == typeof(LaunchMiddleware))
                {
                    completed++;
                }

                return Task.CompletedTask;
            };
        });

        var (result, state, trace) = await InvokeAsync(serviceProvider, new(weatherClear: false));

        Assert.That(result, Is.False);
        Assert.That(state.Fuelled, Is.False);
        Assert.That(state.PayloadDeployed, Is.False);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather" }));
        Assert.That(aborted, Is.EqualTo(1));
        Assert.That(completed, Is.EqualTo(0));
    }

    [Test]
    public async Task Should_allow_a_middleware_to_handle_downstream_exceptions_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition
                .InsertBefore<ICheckWeatherMiddleware, IExceptionHandlingMiddleware>()
                .InsertBefore<IIgniteMiddleware, IFailingMiddleware>()));

        var (result, state, trace) = await InvokeAsync(serviceProvider, new());

        Assert.That(result, Is.True);
        Assert.That(state.Ignited, Is.False);
        Assert.That(state.PayloadDeployed, Is.False);
        Assert.That(trace.Entries, Is.EqualTo(new[] { "check-weather", "load-fuel", "handled:failing-middleware" }));
    }

    [Test]
    public void Should_raise_failure_events_for_unhandled_exceptions()
    {
        var failed = new List<(Type MiddlewareType, Exception Exception)>();

        using var serviceProvider = GetServiceProvider(builder => builder
                .ConfigureMiddleware<LaunchMiddleware>(definition => definition
                    .InsertBefore<ICheckWeatherMiddleware, ITransactionScopeMiddleware>()
                    .InsertBefore<IIgniteMiddleware, IFailingMiddleware>()),
            options =>
            {
                options.MiddlewareFailed += (args, _) =>
                {
                    failed.Add((args.MiddlewareType, args.Exception));
                    return Task.CompletedTask;
                };
            });

        var exception = Assert.ThrowsAsync<ApplicationException>(async () => await InvokeAsync(serviceProvider, new()));

        // the failing middleware, each middleware that it passed through, and the outermost middleware
        Assert.That(failed.Select(item => item.MiddlewareType), Is.EqualTo(new[] { typeof(IFailingMiddleware), typeof(ILoadFuelMiddleware), typeof(ICheckWeatherMiddleware), typeof(ITransactionScopeMiddleware), typeof(LaunchMiddleware) }));
        Assert.That(failed.Select(item => item.Exception), Is.All.SameAs(exception));
    }

    [Test]
    public async Task Should_raise_middleware_events_async()
    {
        var events = new List<string>();

        await using var serviceProvider = GetServiceProvider(configureOptions: options =>
        {
            options.MiddlewareStarting += (args, _) =>
            {
                events.Add($"start:{args.MiddlewareType.Name}");
                return Task.CompletedTask;
            };

            options.MiddlewareCompleted += (args, _) =>
            {
                events.Add($"end:{args.MiddlewareType.Name}");
                return Task.CompletedTask;
            };
        });

        await InvokeAsync(serviceProvider, new());

        Assert.That(events, Is.EqualTo(new[]
        {
            "start:LaunchMiddleware", "start:ICheckWeatherMiddleware", "start:ILoadFuelMiddleware", "start:IIgniteMiddleware", "start:IDeployPayloadMiddleware",
            "end:IDeployPayloadMiddleware", "end:IIgniteMiddleware", "end:ILoadFuelMiddleware", "end:ICheckWeatherMiddleware", "end:LaunchMiddleware"
        }));
    }

    [Test]
    public async Task Should_not_share_features_between_invocations_of_the_same_middleware_instance_async()
    {
        await using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition.InsertBefore<ICheckWeatherMiddleware, IFeatureMiddleware>()));

        using var scope = serviceProvider.CreateScope();

        var middleware = scope.ServiceProvider.GetRequiredService<ILaunchMiddleware>();

        Assert.That(await middleware.InvokeAsync(new()), Is.True);
        Assert.That(await middleware.InvokeAsync(new()), Is.True);

        var trace = serviceProvider.GetRequiredService<ITrace>();

        Assert.That(trace.Entries.Where(item => item.StartsWith("feature")), Is.EqualTo(new[] { "feature-clean", "feature-clean" }));
    }

    [Test]
    public void Should_not_treat_cancellation_as_a_failure()
    {
        var failed = 0;

        using var serviceProvider = GetServiceProvider(configureOptions: options =>
        {
            options.MiddlewareFailed += (_, _) =>
            {
                failed++;
                return Task.CompletedTask;
            };
        });

        using var cancellationTokenSource = new CancellationTokenSource();

        cancellationTokenSource.Cancel();

        Assert.That(async () => await InvokeAsync(serviceProvider, new(), cancellationTokenSource.Token), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(failed, Is.EqualTo(0));
    }

    [Test]
    public void Should_reject_a_middleware_that_does_not_accept_the_composite_middleware_state()
    {
        using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition.Add<IIncompatibleMiddleware>()));

        var exception = Assert.ThrowsAsync<OptionsValidationException>(async () => await InvokeAsync(serviceProvider, new()));

        Assert.That(exception!.Message, Does.Contain(typeof(IIncompatibleMiddleware).FullName));
    }

    [Test]
    public void Should_fail_when_a_middleware_has_not_been_registered()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ITrace, Trace>();
        services.AddMiddleware()
            .AddMiddleware<ICheckWeatherMiddleware, CheckWeatherMiddleware>()
            .AddMiddleware<LaunchMiddleware>(definition => definition
                .Add<ICheckWeatherMiddleware>()
                .Add<ILoadFuelMiddleware>());

        using var serviceProvider = services.BuildServiceProvider();

        var exception = Assert.ThrowsAsync<OptionsValidationException>(async () => await InvokeAsync(serviceProvider, new()));

        Assert.That(exception!.Message, Does.Contain(typeof(ILoadFuelMiddleware).FullName));
    }

    [Test]
    public void Should_fail_when_the_composite_middleware_has_no_definition()
    {
        var services = new ServiceCollection();

        services.AddMiddleware();
        services.AddScoped<ILaunchMiddleware, LaunchMiddleware>();

        using var serviceProvider = services.BuildServiceProvider();

        Assert.ThrowsAsync<InvalidOperationException>(async () => await InvokeAsync(serviceProvider, new()));
    }

    [Test]
    public void Should_fail_when_a_middleware_neither_calls_next_nor_aborts()
    {
        using var serviceProvider = GetServiceProvider(builder => builder
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition.InsertAfter<ICheckWeatherMiddleware, IForgetfulMiddleware>()));

        var exception = Assert.ThrowsAsync<InvalidOperationException>(async () => await InvokeAsync(serviceProvider, new()));

        Assert.That(exception!.Message, Does.Contain(typeof(IForgetfulMiddleware).FullName));
        Assert.That(serviceProvider.GetRequiredService<ITrace>().Entries, Is.EqualTo(new[] { "check-weather" }));
    }
}

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace Shuttle.Middleware.Tests;

[TestFixture]
public class StartupValidationFixture
{
    private static void Validate(IServiceCollection services)
    {
        using var serviceProvider = services.BuildServiceProvider();

        serviceProvider.GetRequiredService<IStartupValidator>().Validate();
    }

    private static IServiceCollection GetServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ITrace, Trace>();

        return services;
    }

    private static List<string> GetFailures(Exception exception)
    {
        return exception switch
        {
            OptionsValidationException optionsValidationException => optionsValidationException.Failures.ToList(),
            AggregateException aggregateException => aggregateException.InnerExceptions.SelectMany(GetFailures).ToList(),
            _ => throw new AssertionException($"Unexpected exception type '{exception.GetType().FullName}'.")
        };
    }

    [Test]
    public void Should_pass_validation_of_valid_middleware_definitions()
    {
        var services = GetServices();

        services.AddMiddleware()
            .AddMiddlewareFrom(typeof(StartupValidationFixture).Assembly)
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
                .Add<IOrbitMiddleware>())
            .ConfigureMiddleware<PreLaunchMiddleware>(definition => definition.InsertAfter<ILoadFuelMiddleware, IPressurizeTanksMiddleware>())
            .ConfigureMiddleware<MissionMiddleware>(definition => definition.InsertBefore<IPreLaunchMiddleware, ITransactionScopeMiddleware>());

        Assert.That(() => Validate(services), Throws.Nothing);
    }

    [Test]
    public void Should_report_all_failures_of_all_middleware_definitions()
    {
        var services = GetServices();

        services.AddMiddleware()
            .AddMiddleware<ICheckWeatherMiddleware, CheckWeatherMiddleware>()
            .AddMiddleware<LaunchMiddleware>(definition => definition
                .Add<ICheckWeatherMiddleware>()
                .Add<ILoadFuelMiddleware>())
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition.Add<IIncompatibleMiddleware>())
            .ConfigureMiddleware<PreLaunchMiddleware>(definition => definition.InsertAfter<IIgniteMiddleware, IPressurizeTanksMiddleware>());

        var exception = Assert.Throws<AggregateException>(() => Validate(services));

        var failures = GetFailures(exception!);

        Assert.That(failures, Has.Count.EqualTo(5));
        Assert.That(failures, Has.Exactly(1).Matches<string>(failure => failure.Contains($"'{typeof(ILoadFuelMiddleware).FullName}'") && failure.Contains("registered")));
        Assert.That(failures, Has.Exactly(1).Matches<string>(failure => failure.Contains($"'{typeof(IIncompatibleMiddleware).FullName}'") && failure.Contains("IMiddleware<LaunchState>")));
        Assert.That(failures, Has.Exactly(1).Matches<string>(failure => failure.Contains($"'{typeof(IIncompatibleMiddleware).FullName}'") && failure.Contains("registered")));
        Assert.That(failures, Has.Exactly(1).Matches<string>(failure => failure.Contains($"'{typeof(IIgniteMiddleware).FullName}' has not been added")));
        Assert.That(failures, Has.Exactly(1).Matches<string>(failure => failure.Contains($"No middleware has been defined for '{typeof(PreLaunchMiddleware).FullName}'")));
    }

    [Test]
    public void Should_report_a_missing_anchor_at_startup()
    {
        var services = GetServices();

        services.AddMiddleware()
            .AddMiddlewareFrom(typeof(StartupValidationFixture).Assembly)
            .AddMiddleware<LaunchMiddleware>(definition => definition
                .Add<ICheckWeatherMiddleware>()
                .Add<IIgniteMiddleware>())
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition.InsertAfter<ILoadFuelMiddleware, IPressurizeTanksMiddleware>());

        var exception = Assert.Throws<OptionsValidationException>(() => Validate(services));

        Assert.That(exception!.OptionsName, Is.EqualTo(typeof(LaunchMiddleware).FullName));
        Assert.That(exception.Failures.Single(), Does.Contain($"'{typeof(ILoadFuelMiddleware).FullName}' has not been added"));
    }

    [Test]
    public void Should_report_a_middleware_that_has_been_added_more_than_once()
    {
        var services = GetServices();

        services.AddMiddleware()
            .AddMiddlewareFrom(typeof(StartupValidationFixture).Assembly)
            .AddMiddleware<LaunchMiddleware>(definition => definition
                .Add<ICheckWeatherMiddleware>()
                .Add<IIgniteMiddleware>())
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition.InsertBefore<IIgniteMiddleware, ICheckWeatherMiddleware>());

        var exception = Assert.Throws<OptionsValidationException>(() => Validate(services));

        Assert.That(exception!.Failures.Single(), Does.Contain($"'{typeof(ICheckWeatherMiddleware).FullName}' has already been added"));
    }

    [Test]
    public void Should_report_a_definition_for_a_type_that_is_not_a_composite_middleware()
    {
        var services = GetServices();

        services.AddMiddleware()
            .AddMiddlewareFrom(typeof(StartupValidationFixture).Assembly)
            .ConfigureMiddleware<LaunchState>(definition => definition.Add<ICheckWeatherMiddleware>());

        var exception = Assert.Throws<OptionsValidationException>(() => Validate(services));

        Assert.That(exception!.Failures.Single(), Does.Contain($"'{typeof(LaunchState).FullName}' does not derive from 'Middleware<TState>'"));
    }

    [Test]
    public void Should_validate_a_definition_on_first_use_when_startup_validation_has_not_been_performed()
    {
        var services = GetServices();

        services.AddMiddleware()
            .AddMiddlewareFrom(typeof(StartupValidationFixture).Assembly)
            .AddMiddleware<LaunchMiddleware>(definition => definition
                .Add<ICheckWeatherMiddleware>()
                .Add<IIgniteMiddleware>())
            .ConfigureMiddleware<LaunchMiddleware>(definition => definition.Remove<ILoadFuelMiddleware>());

        using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();

        var exception = Assert.ThrowsAsync<OptionsValidationException>(async () => await scope.ServiceProvider.GetRequiredService<ILaunchMiddleware>().InvokeAsync(new()));

        Assert.That(exception!.Failures.Single(), Does.Contain($"'{typeof(ILoadFuelMiddleware).FullName}' has not been added"));
    }
}

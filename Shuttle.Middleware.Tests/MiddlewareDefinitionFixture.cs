using NUnit.Framework;

namespace Shuttle.Middleware.Tests;

[TestFixture]
public class MiddlewareDefinitionFixture
{
    private static MiddlewareDefinition GetDefinition()
    {
        return new MiddlewareDefinition()
            .Add<ICheckWeatherMiddleware>()
            .Add<ILoadFuelMiddleware>()
            .Add<IIgniteMiddleware>();
    }

    [Test]
    public void Should_insert_after_anchor()
    {
        var definition = GetDefinition().InsertAfter<ILoadFuelMiddleware, IPressurizeTanksMiddleware>();

        Assert.That(definition.Middleware.Select(item => item.MiddlewareType), Is.EqualTo(new[] { typeof(ICheckWeatherMiddleware), typeof(ILoadFuelMiddleware), typeof(IPressurizeTanksMiddleware), typeof(IIgniteMiddleware) }));
    }

    [Test]
    public void Should_insert_after_last_middleware()
    {
        var definition = GetDefinition().InsertAfter<IIgniteMiddleware, IPressurizeTanksMiddleware>();

        Assert.That(definition.Middleware[^1].MiddlewareType, Is.EqualTo(typeof(IPressurizeTanksMiddleware)));
    }

    [Test]
    public void Should_insert_before_anchor()
    {
        var definition = GetDefinition().InsertBefore<ICheckWeatherMiddleware, ITransactionScopeMiddleware>();

        Assert.That(definition.Middleware.Select(item => item.MiddlewareType), Is.EqualTo(new[] { typeof(ITransactionScopeMiddleware), typeof(ICheckWeatherMiddleware), typeof(ILoadFuelMiddleware), typeof(IIgniteMiddleware) }));
    }

    [Test]
    public void Should_replace_middleware()
    {
        var definition = GetDefinition().Replace<ILoadFuelMiddleware, IPressurizeTanksMiddleware>();

        Assert.That(definition.Middleware.Select(item => item.MiddlewareType), Is.EqualTo(new[] { typeof(ICheckWeatherMiddleware), typeof(IPressurizeTanksMiddleware), typeof(IIgniteMiddleware) }));
    }

    [Test]
    public void Should_remove_middleware()
    {
        var definition = GetDefinition().Remove<ILoadFuelMiddleware>();

        Assert.That(definition.Middleware.Select(item => item.MiddlewareType), Is.EqualTo(new[] { typeof(ICheckWeatherMiddleware), typeof(IIgniteMiddleware) }));
        Assert.That(definition.Contains<ILoadFuelMiddleware>(), Is.False);
    }

    [Test]
    public void Should_not_allow_a_middleware_to_be_added_twice()
    {
        Assert.Throws<InvalidOperationException>(() => GetDefinition().Add<IIgniteMiddleware>());
        Assert.Throws<InvalidOperationException>(() => GetDefinition().InsertAfter<ICheckWeatherMiddleware, IIgniteMiddleware>());
        Assert.Throws<InvalidOperationException>(() => GetDefinition().Replace<ICheckWeatherMiddleware, IIgniteMiddleware>());
    }

    [Test]
    public void Should_fail_when_the_anchor_has_not_been_added()
    {
        Assert.Throws<InvalidOperationException>(() => GetDefinition().InsertAfter<IPressurizeTanksMiddleware, ITransactionProbeMiddleware>());
        Assert.Throws<InvalidOperationException>(() => GetDefinition().InsertBefore<IPressurizeTanksMiddleware, ITransactionProbeMiddleware>());
        Assert.Throws<InvalidOperationException>(() => GetDefinition().Remove<IPressurizeTanksMiddleware>());
    }
}

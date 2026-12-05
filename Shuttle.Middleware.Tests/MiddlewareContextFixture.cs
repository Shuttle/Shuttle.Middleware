using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Shuttle.Middleware.Tests;

[TestFixture]
public class MiddlewareContextFixture
{
    [Test]
    public void Should_be_able_to_set_get_and_remove_features()
    {
        using var serviceProvider = new ServiceCollection().BuildServiceProvider();

        var context = new MiddlewareContext<object>(typeof(object), new(), serviceProvider);
        var marker = new InvocationMarker();

        Assert.That(context.Features.Get<InvocationMarker>(), Is.Null);
        Assert.Throws<InvalidOperationException>(() => context.Features.GetRequiredFeature<InvocationMarker>());

        context.Features.Set(marker);

        Assert.That(context.Features.GetRequiredFeature<InvocationMarker>(), Is.SameAs(marker));

        context.Features.Set<InvocationMarker>(null);

        Assert.That(context.Features.Get<InvocationMarker>(), Is.Null);
    }
}

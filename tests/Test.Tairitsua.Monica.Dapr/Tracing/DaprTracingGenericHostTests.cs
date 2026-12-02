using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Monica.Core;
using Monica.Core.Modularity.Exceptions;
using Monica.Core.Modularity.Extensions;
using Tairitsua.Monica.Dapr.Modules;
using Monica.Modules;
using Xunit;

namespace Test.Tairitsua.Monica.Dapr.Tracing;

public sealed class DaprTracingGenericHostTests
{
    [Fact]
    public void AddMonica_WhenActorInvocationTracingIsSelected_ShouldRejectGenericHostWithFeatureReason()
    {
        var builder = Host.CreateApplicationBuilder();

        Action compose = () => builder.AddMonica(monica =>
        {
            monica.ConfigureTypeDiscovery(static options => options.ExcludeDefault());
            monica.AddChainTracing().UseDaprActorInvocationTracing();
        });

        compose.Should().Throw<ModuleRegistrationException>()
            .WithMessage("*Actor invocation tracing middleware must run in an ASP.NET Core request pipeline.*");
    }
}

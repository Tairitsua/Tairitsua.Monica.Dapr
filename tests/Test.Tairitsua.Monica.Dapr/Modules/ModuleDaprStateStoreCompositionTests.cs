using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Monica.Core.Modularity.Extensions;
using Tairitsua.Monica.Dapr.Services;
using Monica.Modules;
using Tairitsua.Monica.Dapr.Modules;
using Monica.StateStore.Abstractions;
using Xunit;

namespace Test.Tairitsua.Monica.Dapr.Modules;

public sealed class ModuleDaprStateStoreCompositionTests
{
    [Fact]
    public void Build_WhenDaprStateStoreProviderIsSelected_ShouldResolveSdkNativeProvider()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.AddMonica(monica =>
        {
            monica.ConfigureTypeDiscovery(static options => options.ExcludeDefault());
            monica.AddStateStore()
                .UseDaprStateStoreProvider(static options => options.StateStoreName = "test-state-store");
        });

        using var host = builder.Build();
        var provider = host.Services.GetRequiredService<IDistributedStateStore>();

        Assert.IsType<DaprStateStoreProvider>(provider);
    }
}

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Monica.Core.Modularity;
using Monica.Core.Modularity.Abstractions;
using Monica.Core.Modularity.Models;
using Monica.Modules;
using Tairitsua.Monica.Dapr.Tracing;

namespace Tairitsua.Monica.Dapr.Modules;

/// <summary>Enables tracing for requests handled by the Dapr actor runtime.</summary>
public static class DaprActorTracingRegistrationExtensions
{
    /// <summary>
    /// Enables actor invocation tracing without buffering or rewriting response bodies.
    /// </summary>
    public static ModuleRegistration<ModuleChainTracing, ModuleChainTracingOption> UseDaprActorInvocationTracing(this ModuleRegistration<ModuleChainTracing, ModuleChainTracingOption> module)
    {
        module.Require<ModuleJsonSerialization>();
        module.RequireWebHost("Actor invocation tracing middleware must run in an ASP.NET Core request pipeline.");
        module.Require<ModuleResultEnvelope>();
        module.Require<ModuleExceptionHandling>();

        module.ConfigureServices(context => { context.Services.TryAddTransient<ActorInvocationTracingMiddleware>(); });
        module.ConfigureApplicationBuilder(
            context => { context.ApplicationBuilder.UseMiddleware<ActorInvocationTracingMiddleware>(); },
            ModuleWebStage.AfterRouting);

        return module;
    }
}

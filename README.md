# Tairitsua.Monica.Dapr

<p align="center">
  <img src="monica-compatibility-mark.png" alt="Monica Compatibility Mark" width="128" />
</p>

<p align="center">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-10B981" alt="MIT license"></a>
  <img src="https://img.shields.io/badge/status-archived-6B7280" alt="Archived">
</p>

<p align="center">
  English | <a href="README.zh_CN.md">简体中文</a>
</p>

This read-only source archive preserves the Dapr integrations retired from [Monica](https://github.com/Tairitsua/Monica). It targets the [last retained Monica source revision](https://github.com/Tairitsua/Monica/tree/e17dcef788f1f586ea7bcb8b42285abdddbb931f) and Dapr .NET SDK 1.18.4. Compatibility is self-attested by the publisher for that snapshot. This is an independent extension archive without ongoing maintenance or current-framework support.

| Local package | Preserved functionality |
| --- | --- |
| `Tairitsua.Monica.Dapr` | Dapr client and sidecar readiness, EventBus pub/sub and streaming subscriptions, service invocation, state stores, fixed-lease distributed locks, and actor tracing and error diagnostics |
| `Tairitsua.Monica.Dapr.DataChannel` | Opt-in input and output bindings for DataChannel pipelines |

Older first-party NuGet releases remain tied to their original Monica release. The packages in this repository are built locally. The retired Kafka, State Store, Locker, EventBus and Kubernetes console elements can be inspected at the pinned source revision.

## Build the archive

Install Git, .NET 10 SDK, and Python 3.10 or later. Run these commands from the repository root.

~~~bash
python scripts/prepare_monica_feed.py
dotnet restore Tairitsua.Monica.Dapr.slnx
dotnet build Tairitsua.Monica.Dapr.slnx -c Release --no-restore
dotnet test Tairitsua.Monica.Dapr.slnx -c Release --no-build
dotnet pack Tairitsua.Monica.Dapr.slnx -c Release --no-build -o artifacts/packages
~~~

The bootstrap script fetches the public Monica revision pinned in `Directory.Build.props` and builds its required assemblies into NuGet packages under `artifacts/monica-feed`. All archived modules restore against that exact local version. To consume the locally built packages, add both artifact directories to the application's NuGet sources and use version `0.1.0-alpha.1` for the extension packages. Keep the application's Monica dependencies on the same source pin.

## Compose a legacy host

Import `Monica.Core.Modularity.Extensions`, `Monica.Modules`, and `Tairitsua.Monica.Dapr.Modules` in the host. Select only the adapters it needs.

~~~csharp
builder.AddMonica(monica =>
{
    monica.AddEventBus()
        .UseDaprProvider(options => options.PubSubName = "pubsub");

    monica.AddStateStore()
        .UseDaprStateStoreProvider(options => options.StateStoreName = "state");

    monica.AddLocker()
        .UseDaprProvider(options => options.StoreName = "locks");
});
~~~

Provision a compatible [Dapr sidecar and components](https://v1-18.docs.dapr.io/developing-applications/sdks/dotnet/dotnet-client/) separately. Component names must match the host options. The EventBus and State Store selections include the Dapr client and readiness check. The locker uses a separate client and a fixed lease. It defaults to two minutes and does not renew or report ownership loss.

- Service invocation is selected with `AddApiClient().UseHttpTransport().UseDaprProvider()`. Configure API generation, the domain-to-app-ID mapping and the complete call timeout on the API client module.
- `AddDaprClient(...)` also configures sidecar readiness and can expose `/dapr/metadata` when Minimal API exposure is explicitly enabled for the host or module. Restrict the endpoint to authorized operators.
- For an ASP.NET Core host that already maps Dapr SDK actor endpoints, use `AddChainTracing().UseDaprActorInvocationTracing()`. Actor implementation and routing remain with the SDK.
- For bindings, import `Tairitsua.Monica.Dapr.DataChannel.Modules` and select `AddDataChannel().UseDaprBindings().UseSetup<TSetup>()`. Use `DaprBindingEndpoint` and `DaprBindingOptions` from `Tairitsua.Monica.Dapr.DataChannel.Providers`. The input route must match the Dapr component and must be unique within the host. Output selects the binding by component name.

For a web host, finish the Monica lifecycle with `app.UseMonica()` and `app.MapMonica()`. When adopting this snapshot from the former first-party packages, replace `Monica.Dapr` and `Monica.DataChannel.Dapr` with the corresponding names above. Update Dapr imports and any stored assembly-qualified component names.

## Migrate to current Monica

- Use the native Kafka EventBus provider for cross-process events and the native Kafka endpoint for DataChannel streams. Moving existing Kafka-backed pub/sub requires an explicit format cutover. Pause publishers and let the original provider deliver pending Outbox entries. Drain CloudEvents with the original consumers, record each partition's next offset, and initialize the new consumer groups at those offsets before resuming native publishing. Native Monica Kafka uses raw JSON plus Monica headers.
- Use the Redis State Store, a Medallion lock provider and HTTP application invocation for those respective capabilities. Check state keys, serialization and coordination scope before moving existing data or lock consumers.
- If an application owns an EF Core Kafka console database, include a migration removing the obsolete `DaprPubSubName` and `IsDaprBacked` columns from `mo_eventbus_kafka_clusters`.

MIT license. [Source attribution and license](LICENSE).

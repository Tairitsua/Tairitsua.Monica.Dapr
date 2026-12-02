# Tairitsua.Monica.Dapr

<p align="center">
  <img src="monica-compatibility-mark.png" alt="Monica 兼容性标志" width="128" />
</p>

<p align="center">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-10B981" alt="MIT 许可证"></a>
  <img src="https://img.shields.io/badge/status-archived-6B7280" alt="已归档">
</p>

<p align="center">
  <a href="README.md">English</a> | 简体中文
</p>

本仓库以只读方式保留从 [Monica](https://github.com/Tairitsua/Monica) 退役的 Dapr 集成。代码基于[退役前的 Monica 源码版本](https://github.com/Tairitsua/Monica/tree/e17dcef788f1f586ea7bcb8b42285abdddbb931f)和 Dapr .NET SDK 1.18.4。兼容性由发布者针对这一快照自行确认。仓库作为独立扩展归档，后续 Monica 版本不在支持范围内。

| 本地包 | 保留的功能 |
| --- | --- |
| `Tairitsua.Monica.Dapr` | Dapr 客户端与 sidecar 就绪检查、EventBus 发布订阅和流式订阅、服务调用、状态存储、固定租期分布式锁，以及 Actor 链路和错误诊断 |
| `Tairitsua.Monica.Dapr.DataChannel` | DataChannel 管道按需启用的输入和输出 binding |

原有官方 NuGet 包对应各自发布时的 Monica 版本。本仓库的包可在本地构建。历史 Kafka、State Store、Locker、EventBus 和 Kubernetes 控制台的 Dapr 元素可在上面的源码版本中查看。

## 构建源码

准备 Git、.NET 10 SDK 和 Python 3.10 或更高版本，在仓库根目录执行。

~~~bash
python scripts/prepare_monica_feed.py
dotnet restore Tairitsua.Monica.Dapr.slnx
dotnet build Tairitsua.Monica.Dapr.slnx -c Release --no-restore
dotnet test Tairitsua.Monica.Dapr.slnx -c Release --no-build
dotnet pack Tairitsua.Monica.Dapr.slnx -c Release --no-build -o artifacts/packages
~~~

脚本获取 `Directory.Build.props` 锁定的公开 Monica 提交，将依赖打包到 `artifacts/monica-feed`。归档模块依赖这一精确版本。应用安装本地包时，将两个产物目录加到 NuGet 源，选择 `0.1.0-alpha.1` 的扩展包，并让 Monica 依赖指向同一源码版本。

## 配置旧版宿主

宿主引用 `Monica.Core.Modularity.Extensions`、`Monica.Modules` 和 `Tairitsua.Monica.Dapr.Modules`，按需启用适配器。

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

需单独部署兼容的 [Dapr sidecar 和组件](https://v1-18.docs.dapr.io/developing-applications/sdks/dotnet/dotnet-client/)，组件名要与选项匹配。EventBus 和 State Store 会带入 Dapr 客户端及就绪检查。Locker 使用单独的客户端，租期默认两分钟，适配器不续租，也不能报告锁已丢失。

- 服务调用使用 `AddApiClient().UseHttpTransport().UseDaprProvider()`，API 生成、域到应用 ID 的映射和完整调用超时仍由 API 客户端配置。
- `AddDaprClient(...)` 可调整 sidecar 就绪检查。宿主或模块显式启用 Minimal API 后可暴露 `/dapr/metadata`，应限制为有权限的运维人员访问。
- 已经映射 Dapr SDK Actor 端点的 ASP.NET Core 宿主，可用 `AddChainTracing().UseDaprActorInvocationTracing()` 记录调用链。
- 使用 binding 时，引入 `Tairitsua.Monica.Dapr.DataChannel.Modules` 并注册 `AddDataChannel().UseDaprBindings().UseSetup<TSetup>()`。两个端点类型 `DaprBindingEndpoint` 和 `DaprBindingOptions` 位于 `Tairitsua.Monica.Dapr.DataChannel.Providers`。输入路由需要匹配组件配置，并在宿主内唯一。输出通过组件名称选择 binding。

Web 宿主继续调用 `app.UseMonica()` 和 `app.MapMonica()`。从原官方包迁移到这份快照时，替换 `Monica.Dapr`、`Monica.DataChannel.Dapr` 包名，更新 Dapr 的命名空间引用，以及已存储的程序集限定类型名。

## 迁移到当前 Monica

- 跨进程事件和 DataChannel 流可改用原生 Kafka。切换已有的 Dapr Kafka pub/sub 时，先暂停生产者，让原 Provider 发完 Outbox 待发送记录。使用原消费者排空 CloudEvent，记录各分区的下一消费位点，再为新消费组设置位点并恢复生产。原生 Kafka 使用原始业务 JSON 和 Monica 消息头。
- 状态存储、分布式锁和跨进程调用可分别改用 Redis State Store、Medallion 锁 Provider 和 HTTP 应用调用。切换前核对存储键格式、序列化和锁的协调范围。
- 自有 EF Core Kafka 控制台数据库的应用，需要为 `mo_eventbus_kafka_clusters` 生成迁移，删除废弃的 `DaprPubSubName` 和 `IsDaprBacked` 列。

本项目采用 MIT 许可证，见[源码署名及许可](LICENSE)。

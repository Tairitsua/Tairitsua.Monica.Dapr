using System.Text.Json;
using Monica.Core.ExceptionHandling.Services;
using Xunit;

namespace Test.Tairitsua.Monica.Dapr.Tracing;

public sealed class LegacyDaprExceptionDiagnosticsTests
{
    [Fact]
    public void CaptureRemote_WhenALegacyChainEmbedsAnotherResponse_ShouldExtractItAndCleanTheResultSummary()
    {
        var nestedResponse = CreateLegacyResponse();
        var message = "error invoke actor method: error from actor service: (500) " + nestedResponse.GetRawText();
        string[] stack = ["Dapr.DaprApiException: " + message, "   at ActorClient.Invoke()"];
        var response = JsonSerializer.SerializeToElement(new
        {
            code = 500,
            message = "Forwarding service failed",
            metadata = new
            {
                exception = new { type = "Dapr.DaprApiException", message, stackTrace = stack },
                chain = new { operation = "InvokeActor", result = message, exceptionMessage = stack }
            }
        });

        var remote = ExceptionDiagnosticProjection.CaptureRemote(response);

        Assert.NotNull(remote);
        Assert.NotNull(remote.Diagnostics);
        var entry = Assert.Single(remote.Diagnostics.Exceptions);
        Assert.DoesNotContain("{", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("metadata", entry.Message, StringComparison.Ordinal);
        Assert.NotNull(entry.Remote);
        Assert.Equal("sample-actor-host", entry.Remote.Service);
        Assert.Equal("remote-trace-123", entry.Remote.TraceId);
        Assert.NotNull(entry.Remote.Diagnostics);
        Assert.Single(entry.Remote.Diagnostics.Exceptions);
        Assert.NotNull(remote.Chain);
        var summary = remote.Chain["result"]!.GetValue<string>();
        Assert.DoesNotContain("{", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("metadata", summary, StringComparison.Ordinal);
    }

    [Fact]
    public void CaptureRemote_WhenLegacyCallsShareAStackButHaveDifferentResponses_ShouldPreserveBothRemoteFailures()
    {
        var payload = JsonSerializer.SerializeToElement(new
        {
            code = 500,
            message = "Two remote calls failed",
            metadata = new
            {
                chain = new
                {
                    operation = "Parallel actor calls",
                    children = new[]
                    {
                        CreateCall("first-trace", "First remote failure"),
                        CreateCall("second-trace", "Second remote failure")
                    }
                }
            }
        });

        var remote = ExceptionDiagnosticProjection.CaptureRemote(payload);

        Assert.NotNull(remote);
        Assert.NotNull(remote.Diagnostics);
        Assert.Equal(2, remote.Diagnostics.Exceptions.Count);
        Assert.All(remote.Diagnostics.Exceptions, entry =>
        {
            Assert.Equal("Dapr.DaprApiException", entry.Type);
            Assert.DoesNotContain("{", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("metadata", entry.Message, StringComparison.Ordinal);
            Assert.NotNull(entry.Remote);
        });
        var first = Assert.Single(remote.Diagnostics.Exceptions, entry => entry.Remote?.TraceId == "first-trace");
        var second = Assert.Single(remote.Diagnostics.Exceptions, entry => entry.Remote?.TraceId == "second-trace");
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(first.Message, second.Message);
        Assert.Equal(first.StackTrace, second.StackTrace);
        Assert.Equal("First remote failure", first.Remote!.Message);
        Assert.Equal("Second remote failure", second.Remote!.Message);
        Assert.NotNull(remote.Chain);
        Assert.Equal(first.Id, remote.Chain["children"]![0]!["exceptionId"]!.GetValue<string>());
        Assert.Equal(second.Id, remote.Chain["children"]![1]!["exceptionId"]!.GetValue<string>());

        static object CreateCall(string traceId, string message)
        {
            var response = JsonSerializer.Serialize(new
            {
                code = 500,
                message,
                metadata = new { error = new { code = "remote.failed", traceId, service = "sample-actor-host" } }
            });
            var failure = "error invoke actor method: error from actor service: (500) " + response;
            return new
            {
                operation = "InvokeActor",
                result = failure,
                exceptionMessage = new[] { "Dapr.DaprApiException: " + failure, "   at ActorClient.Invoke()" }
            };
        }
    }

    private static JsonElement CreateLegacyResponse()
    {
        string[] legacyStack =
        [
            "System.InvalidOperationException: Remote storage failed",
            "   at Database.Save()",
            "   at SampleActor.Update()"
        ];
        return JsonSerializer.SerializeToElement(new
        {
            code = 500,
            message = "Remote request failed",
            metadata = new
            {
                error = new { code = "internal.unexpected", traceId = "remote-trace-123", service = "sample-actor-host" },
                exception = new
                {
                    type = "System.InvalidOperationException",
                    message = "Remote storage failed",
                    stackTrace = legacyStack,
                    method = "PUT",
                    path = "/actors/SampleActor/sample-123/method/Update"
                },
                chain = new
                {
                    type = "Rpc",
                    operation = "SampleActor.Update",
                    result = "Error[5ms]",
                    exceptionMessage = legacyStack,
                    children = new[]
                    {
                        new { type = "Database", operation = "INSERT", result = "Error[1ms]", exceptionMessage = legacyStack }
                    }
                }
            }
        });
    }
}

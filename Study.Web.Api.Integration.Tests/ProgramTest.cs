using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Study.Web.Api.Integration.Tests;

public class ProgramTest(WebApiFixture fixture)
{
    [Fact]
    public async Task Should_weatherforecast_returns_200()
    {
        // Arrange
        var client = fixture.Factory.CreateClient();

        // Act
        var response = await client.GetAsync("/weatherforecast", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(200, (int)response.StatusCode);
    }

    [Fact]
    public async Task Should_export_telemetry_when_otlp_endpoint_is_configured()
    {
        using var collector = new OtlpCollector();
        var originalEndpoint = Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT");
        var originalProtocol = Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_PROTOCOL");

        try
        {
            Environment.SetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT", collector.Endpoint);
            Environment.SetEnvironmentVariable("OTEL_EXPORTER_OTLP_PROTOCOL", "http/protobuf");

            await using (var factory = new WebApplicationFactory<Program>())
            {
                using var client = factory.CreateClient();
                var response = await client.GetAsync("/weatherforecast", TestContext.Current.CancellationToken);

                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }

            var receivedPaths = await collector.WaitForSignalsAsync(TimeSpan.FromSeconds(15));

            Assert.Contains("/v1/traces", receivedPaths);
            Assert.Contains("/v1/metrics", receivedPaths);
            Assert.Contains("/v1/logs", receivedPaths);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT", originalEndpoint);
            Environment.SetEnvironmentVariable("OTEL_EXPORTER_OTLP_PROTOCOL", originalProtocol);
        }
    }

    private sealed class OtlpCollector : IDisposable
    {
        private static readonly string[] SignalPaths = ["/v1/traces", "/v1/metrics", "/v1/logs"];

        private readonly HttpListener listener = new();
        private readonly ConcurrentBag<string> receivedPaths = [];
        private readonly CancellationTokenSource cancellation = new();
        private readonly Task collectionTask;

        public OtlpCollector()
        {
            var portListener = new TcpListener(IPAddress.Loopback, 0);
            portListener.Start();
            var port = ((IPEndPoint)portListener.LocalEndpoint).Port;
            portListener.Stop();

            Endpoint = $"http://127.0.0.1:{port}";
            listener.Prefixes.Add($"{Endpoint}/");
            listener.Start();
            collectionTask = CollectAsync();
        }

        public string Endpoint { get; }

        public async Task<IReadOnlyCollection<string>> WaitForSignalsAsync(TimeSpan timeout)
        {
            await collectionTask.WaitAsync(timeout);
            return receivedPaths.ToArray();
        }

        public void Dispose()
        {
            cancellation.Cancel();
            listener.Stop();
            collectionTask.GetAwaiter().GetResult();
            listener.Close();
            cancellation.Dispose();
        }

        private async Task CollectAsync()
        {
            while (!SignalPaths.All(path => receivedPaths.Contains(path)))
            {
                HttpListenerContext context;
                try
                {
                    context = await listener.GetContextAsync().WaitAsync(cancellation.Token);
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                    return;
                }
                catch (HttpListenerException) when (cancellation.IsCancellationRequested)
                {
                    return;
                }

                receivedPaths.Add(context.Request.Url!.AbsolutePath);
                context.Response.StatusCode = (int)HttpStatusCode.OK;
                context.Response.ContentLength64 = 0;
                context.Response.Close();
            }
        }
    }
}
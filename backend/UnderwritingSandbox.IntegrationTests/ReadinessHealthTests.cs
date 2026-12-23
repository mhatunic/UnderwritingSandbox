using System.Net;
using System.Net.Http.Json;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Xunit.Abstractions;

namespace UnderwritingSandbox.IntegrationTests;

public sealed class ReadinessHealthTests(BindApiFixture fixture, ITestOutputHelper output)
    : IClassFixture<BindApiFixture>
{
    [Fact]
    public async Task ReadinessIdentifiesKafkaOutageAndRecoversWhileLivenessStaysUp()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(75));
        var token = deadline.Token;
        using var admin = new AdminClientBuilder(new AdminClientConfig
        {
            BootstrapServers = fixture.KafkaBootstrapServers
        }).Build();
        await admin.CreateTopicsAsync([new TopicSpecification
        {
            Name = BindApiFixture.EventsTopic, NumPartitions = 1, ReplicationFactor = 1
        }], new CreateTopicsOptions { RequestTimeout = TimeSpan.FromSeconds(10) });

        using var client = fixture.CreateClient();
        await WaitForReadyAsync();

        await fixture.StopKafkaAsync(token);
        using (var response = await client.GetAsync("/health/ready", token))
        {
            var report = Assert.IsType<ReadinessReport>(await response.Content.ReadFromJsonAsync<ReadinessReport>(token));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            AssertReport(report, "Unhealthy", "Unhealthy");
            output.WriteLine($"During Kafka outage: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync(token)}");
        }

        using (var liveness = await client.GetAsync("/health", token))
        {
            Assert.Equal(HttpStatusCode.OK, liveness.StatusCode);
            output.WriteLine($"Liveness during Kafka outage: {(int)liveness.StatusCode}");
        }

        await fixture.StartKafkaAsync(token);
        await WaitForReadyAsync();

        async Task WaitForReadyAsync()
        {
            while (true)
            {
                using var response = await client.GetAsync("/health/ready", token);
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    var report = Assert.IsType<ReadinessReport>(
                        await response.Content.ReadFromJsonAsync<ReadinessReport>(token));
                    AssertReport(report, "Healthy", "Healthy");
                    output.WriteLine($"Readiness: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync(token)}");
                    return;
                }

                Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
                await Task.Delay(200, token);
            }
        }
    }

    private static void AssertReport(ReadinessReport report, string status, string kafkaStatus)
    {
        Assert.Equal(status, report.Status);
        Assert.Equal(new[] { "kafka", "mongodb", "postgresql", "rabbitmq" }, report.Checks.Keys.Order());
        Assert.Equal("Healthy", report.Checks["postgresql"]);
        Assert.Equal("Healthy", report.Checks["mongodb"]);
        Assert.Equal("Healthy", report.Checks["rabbitmq"]);
        Assert.Equal(kafkaStatus, report.Checks["kafka"]);
    }

    private sealed record ReadinessReport(string Status, Dictionary<string, string> Checks);
}

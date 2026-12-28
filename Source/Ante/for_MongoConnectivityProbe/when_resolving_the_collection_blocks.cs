// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
using System.Diagnostics;
using Ante.Invitations.Accepting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MongoDB.Driver;

namespace Ante.for_MongoConnectivityProbe;

/// <summary>
/// Resolving a scoped MongoDB collection blocks while the server is down. Readiness has to answer within its bound
/// anyway, including the disposal of the health check's own scope.
/// </summary>
public class when_resolving_the_collection_blocks : Specification
{
    static readonly TimeSpan _deadline = AnteHealthChecks.DependencyTimeout * 4;

    readonly ManualResetEventSlim _serverAnswers = new();
    ServiceProvider _provider = null!;
    HealthReport[] _reports = [];
    TimeSpan _answeredIn;
    int _resolutions;

    void Establish()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddAnteHealthChecks();
        services.AddScoped<IMongoCollection<AcceptedInvitation>>(_ =>
        {
            Interlocked.Increment(ref _resolutions);
            _serverAnswers.Wait();
            throw new TimeoutException("No server is available.");
        });
        _provider = services.BuildServiceProvider();
    }

    async Task Because()
    {
        var health = _provider.GetRequiredService<HealthCheckService>();
        var started = Stopwatch.GetTimestamp();
        _reports = await Task
            .WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(() => health.CheckHealthAsync(registration => registration.Name == "mongodb"))))
            .WaitAsync(_deadline);
        _answeredIn = Stopwatch.GetElapsedTime(started);
    }

    async Task Destroy()
    {
        _serverAnswers.Set();
        await _provider.DisposeAsync();
    }

    [Fact] void should_answer_every_request_as_unhealthy() => Assert.All(_reports, report => Assert.Equal(HealthStatus.Unhealthy, report.Status));
    [Fact] void should_answer_within_the_deadline() => (_answeredIn < _deadline).ShouldBeTrue();
    [Fact] void should_share_one_resolution_between_the_requests() => _resolutions.ShouldEqual(1);
}
#endif

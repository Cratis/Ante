// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ante.Onboarding.AccessControl;

/// <summary>
/// Registers the configured declaration inboxes without holding up application startup when Chronicle is unavailable,
/// retrying with the same backoff as the host inboxes.
/// </summary>
/// <param name="subscriptions">The runtime declaration inbox registration.</param>
/// <param name="options">The validated configuration.</param>
/// <param name="logger">Logs failed attempts.</param>
public class AccessControlDeclarationRegistration(
    AccessControlDeclarationSubscriptions subscriptions,
    IOptions<AnteOptions> options,
    ILogger<AccessControlDeclarationRegistration> logger) : BackgroundService
{
    /// <summary>
    /// Registers the declaration inboxes, their background registration and their readiness check.
    /// </summary>
    /// <param name="builder">The application builder.</param>
    /// <param name="checks">The health checks to add the readiness check to.</param>
    public static void AddTo(WebApplicationBuilder builder, IHealthChecksBuilder checks)
    {
        builder.Services.AddSingleton<AccessControlDeclarationSubscriptions>();
        builder.Services.AddHostedService<AccessControlDeclarationRegistration>();
        builder.Services.AddTransient<AccessControlDeclarationHealthCheck>();
        checks.AddCheck<AccessControlDeclarationHealthCheck>("access-control-declarations", tags: [AnteHealthChecks.ReadyTag], timeout: AnteHealthChecks.HostRoutingTimeout);
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // BackgroundService.StartAsync runs the synchronous prefix of ExecuteAsync on the host startup path.
        await Task.Yield();
        var failures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await subscriptions.Initialize(options.Value, stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogDeclarationRegistrationFailed(ex);
                failures++;
            }

            var delay = TimeSpan.FromSeconds(Math.Min(30, Math.Pow(2, Math.Min(failures - 1, 5))));
            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }
}

/// <summary>
/// Reports whether every configured declaration inbox reactor is subscribed and active. Healthy when none is configured.
/// </summary>
/// <param name="subscriptions">The runtime declaration inbox registration.</param>
/// <param name="options">The frozen startup options.</param>
public class AccessControlDeclarationHealthCheck(AccessControlDeclarationSubscriptions subscriptions, IOptions<AnteOptions> options) : IHealthCheck
{
    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var failure = await subscriptions.GetReadinessFailure(options.Value).WaitAsync(AnteHealthChecks.DependencyTimeout, cancellationToken);
            return failure is null ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy(failure);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy(AccessControlDeclarationSubscriptions.UnavailableInboxes(options.Value, "handler state unavailable"));
        }
    }
}

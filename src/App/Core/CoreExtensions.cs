// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

global using static CommonTypeUnions.Extensions.ResultExtensions;
global using CommonTypeUnions.Unions;
using BlazorDesktop.Hosting;
using ChromaConnect.App.Core.Services;
using ChromaConnect.Common.Extensions;
using ChromaConnect.Common.Protos.Status;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using System.Diagnostics;
using System.IO;

namespace ChromaConnect.App.Core;

/// <summary>
/// Core extension methods.
/// </summary>
public static class CoreExtensions
{
    /// <summary>
    /// Adds core configuration to a <see cref="BlazorDesktopHostBuilder"/>.
    /// </summary>
    /// <param name="builder">The <see cref="BlazorDesktopHostBuilder"/> to add configuration to.</param>
    /// <returns>The <see cref="BlazorDesktopHostBuilder"/> to continue adding configuration to.</returns>
    public static BlazorDesktopHostBuilder ConfigureCore(this BlazorDesktopHostBuilder builder)
    {
        builder.ConfigureChromaConnect()
            .ConfigureBackgroundServices()
            .ConfigureTelemetry()
            .ConfigureMediatr()
            .ConfigureHttpClient()
            .ConfigureDeveloperTools();

        return builder;
    }

    private static BlazorDesktopHostBuilder ConfigureChromaConnect(this BlazorDesktopHostBuilder builder)
    {
        builder.Configuration.AddChromaConnectConfiguration();
        builder.Services.AddChromaConnectServices("ChromaConnect.App");
        builder.Logging.AddChromaConnectLogging(builder.Configuration);

        return builder;
    }

    private static BlazorDesktopHostBuilder ConfigureBackgroundServices(this BlazorDesktopHostBuilder builder)
    {
        builder.Services.AddHostedService<ServiceMonitor>();
        builder.Services.AddChromaConnectGrpcClient<StatusGrpc.StatusGrpcClient>(builder.Configuration);
        builder.Services.AddSingleton<StatusMonitor>();
        builder.Services.AddHostedService(services => services.GetRequiredService<StatusMonitor>());

        return builder;
    }

    private static BlazorDesktopHostBuilder ConfigureTelemetry(this BlazorDesktopHostBuilder builder)
    {
        // Collecting telemetry nobody exports slows down startup and every request.
        if (string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            return builder;
        }

        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics.AddRuntimeInstrumentation()
                    .AddHttpClientInstrumentation();
            })
            .WithTracing(tracing =>
            {
                tracing.AddHttpClientInstrumentation()
                .AddGrpcClientInstrumentation();
            });

        builder.Services.AddOpenTelemetry()
            .UseOtlpExporter();

        return builder;
    }

    private static BlazorDesktopHostBuilder ConfigureMediatr(this BlazorDesktopHostBuilder builder)
    {
        builder.Services.AddMediatR(config =>
        {
            config.RegisterServicesFromAssemblyContaining<Program>();
        });

        return builder;
    }

    private static BlazorDesktopHostBuilder ConfigureHttpClient(this BlazorDesktopHostBuilder builder)
    {
        var appDirectory = AppDomain.CurrentDomain.BaseDirectory;
        var appExecutable = $"{AppDomain.CurrentDomain.FriendlyName}.exe";
        var appPath = Path.Combine(appDirectory, appExecutable);
        var appVersionInfo = FileVersionInfo.GetVersionInfo(appPath);
        var appVersion = appVersionInfo.ProductVersion;

        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler();
            http.ConfigureHttpClient(client =>
            {
                client.DefaultRequestHeaders.Add("User-Agent", $"ChromaConnect/{appVersion}");
            });
        });

        builder.Services.AddHttpClient();

        return builder;
    }

    private static BlazorDesktopHostBuilder ConfigureDeveloperTools(this BlazorDesktopHostBuilder builder)
    {
        if (builder.HostEnvironment.IsDevelopment())
        {
            builder.UseDeveloperTools();
        }

        return builder;
    }
}

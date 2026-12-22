using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Prometheus;
using ShellyExporter.Cli.Configuration;
using ShellyExporter.Cli.Scraping;
using ShellyRpc;
using YamlDotNet.Core;

namespace ShellyExporter.Cli;

public static class Program
{
	public static async Task<int> Main(string[] arguments)
	{
		if (arguments.Contains("-v") || arguments.Contains("--version"))
		{
			Console.WriteLine(ApplicationInfo.Summary);
			return 0;
		}

		if (arguments.Length != 1)
		{
			Console.WriteLine("Please specify configuration file path: shelly-exporter <config_file_path>");
			return 2;
		}

		if (!File.Exists(arguments[0]))
		{
			Console.WriteLine("The configuration file at the specified path does not exist.");
			return 2;
		}

		string configFileContent = await File.ReadAllTextAsync(arguments[0]);

		ConfigurationRoot config;
		try
		{
			config = new ConfigurationReader(configFileContent).Read();
		}
		catch (YamlException exception)
		{
			Console.WriteLine($"The configuration file is invalid: {exception.Message}");
			return 2;
		}

		if (config.Exporter.RequestTimeoutSeconds <= 0)
		{
			Console.WriteLine("The request timeout must be greater than zero.");
			return 2;
		}

		bool isValidListenAddress = IPEndPoint.TryParse(config.Exporter.ListenAddress, out IPEndPoint? listenEndPoint);
		if (!isValidListenAddress || listenEndPoint!.Port == 0)
		{
			Console.WriteLine("The listen address must be an IP address with a port, e.g. 127.0.0.1:8080.");
			return 2;
		}

		WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(arguments);

		builder.Logging.ClearProviders();
		builder.Logging.AddConsole();
		builder.Logging.AddFilter("Microsoft.Hosting.Lifetime", LogLevel.Warning);
		builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
		builder.Logging.AddFilter("System.Net.Http", LogLevel.Warning);

		builder.WebHost.ConfigureKestrel(options => options.Listen(listenEndPoint));

		builder.Services.AddSingleton(config);
		builder.Services.AddSingleton(Metrics.NewCustomRegistry());
		builder.Services.AddShellyRpc();
		builder.Services.AddSingleton<ShellyMetricsCollector>();

		await using WebApplication app = builder.Build();

		CollectorRegistry      registry  = app.Services.GetRequiredService<CollectorRegistry>();
		ShellyMetricsCollector collector = app.Services.GetRequiredService<ShellyMetricsCollector>();
		registry.AddBeforeCollectCallback(collector.CollectAsync);

		Metrics
			.WithCustomRegistry(registry)
			.CreateGauge(
				"shelly_exporter_build_info",
				"Version and commit of the exporter. Always 1.",
				"version",
				"commit"
			)
			.WithLabels(ApplicationInfo.Version, ApplicationInfo.Commit)
			.Set(1);

		app.MapGet(
			"/metrics",
			(RequestDelegate)(async context =>
			{
				context.Response.ContentType = PrometheusConstants.TextContentTypeWithVersionAndEncoding;
				await registry.CollectAndExportAsTextAsync(context.Response.Body, context.RequestAborted);
			})
		);

		app.Logger.LogInformation("{Banner}", ApplicationInfo.Banner);
		app.Logger.LogInformation("Starting application, listening on {ListenAddress}", listenEndPoint);
		await app.RunAsync();

		return 0;
	}
}

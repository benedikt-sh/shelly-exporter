using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Prometheus;
using ShellyExporter.Cli.Configuration;
using ShellyExporter.Cli.Scraping;
using ShellyRpc;

namespace ShellyExporter.Cli;

public static class Program
{
	public static async Task<int> Main(string[] arguments)
	{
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

		HostApplicationBuilder builder = Host.CreateApplicationBuilder(arguments);

		builder.Logging.ClearProviders();
		builder.Logging.AddConsole();
		builder.Logging.AddFilter("Microsoft.Hosting.Lifetime", LogLevel.Warning);
		builder.Logging.AddFilter("System.Net.Http", LogLevel.Warning);

		string            configFileContent = await File.ReadAllTextAsync(arguments[0]);
		ConfigurationRoot config            = new ConfigurationReader(configFileContent).Read();

		if (config.Exporter.RequestTimeoutSeconds <= 0)
		{
			Console.WriteLine("The request timeout must be greater than zero.");
			return 2;
		}

		builder.Services.AddSingleton(config);
		builder.Services.AddSingleton(Metrics.NewCustomRegistry());
		builder.Services.AddShellyRpc();
		builder.Services.AddSingleton<ShellyMetricsCollector>();
		builder.Services.AddHostedService<MetricServerHostedService>();

		using IHost host = builder.Build();

		ILogger logger = host
			.Services
			.GetRequiredService<ILoggerFactory>()
			.CreateLogger(nameof(Program));

		logger.LogInformation("Starting application");
		await host.RunAsync();

		return 0;
	}
}

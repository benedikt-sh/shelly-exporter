using Microsoft.Extensions.Hosting;
using Prometheus;
using ShellyExporter.Cli.Configuration;

namespace ShellyExporter.Cli.Scraping;

public sealed class MetricServerHostedService(
	CollectorRegistry registry,
	ShellyMetricsCollector collector,
	ConfigurationRoot configuration
)
	: IHostedService,
		IDisposable
{
	private MetricServer? _metricServer;

	public Task StartAsync(CancellationToken cancellationToken)
	{
		registry.AddBeforeCollectCallback(collector.CollectAsync);

		_metricServer = new MetricServer(configuration.Exporter.Port, registry: registry);
		_metricServer.Start();

		return Task.CompletedTask;
	}

	public async Task StopAsync(CancellationToken cancellationToken)
	{
		if (_metricServer != null)
		{
			await _metricServer.StopAsync();
		}
	}

	public void Dispose()
	{
		_metricServer?.Dispose();
	}
}

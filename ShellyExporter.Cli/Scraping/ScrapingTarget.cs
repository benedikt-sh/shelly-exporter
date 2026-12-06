using Prometheus;
using ShellyRpc;

namespace ShellyExporter.Cli.Scraping;

public sealed class ScrapingTarget(string baseUrl, IShellyDevice device)
{
	public string BaseUrl { get; } = baseUrl;

	public IShellyDevice Device { get; } = device;

	/// <summary>
	///		Guards the metric updates of this target, because overlapping scrapes run the collection concurrently.
	/// </summary>
	public Lock SyncRoot { get; } = new();

	/// <summary>
	///		MAC address of the last successful scrape, used to report the device as down when it becomes unreachable.
	/// </summary>
	public string? Mac { get; set; }

	/// <summary>
	///		Label sets published for gauges whose label values change over time, so outdated series can be removed.
	/// </summary>
	public Dictionary<Gauge, IReadOnlyList<string[]>> PublishedLabelSets { get; } = [];
}

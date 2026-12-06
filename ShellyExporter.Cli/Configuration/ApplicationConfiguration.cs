namespace ShellyExporter.Cli.Configuration;

public class ApplicationConfiguration
{
	public int Port { get; set; }

	public double RequestTimeoutSeconds { get; set; } = 3;

	public List<ScrapingTargetConfiguration> ScrapingTargets { get; set; } = [];
}

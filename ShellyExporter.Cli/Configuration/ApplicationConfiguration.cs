namespace ShellyExporter.Cli.Configuration;

public class ApplicationConfiguration
{
	public string ListenAddress { get; set; } = "0.0.0.0:8080";

	public double RequestTimeoutSeconds { get; set; } = 3;

	public List<ScrapingTargetConfiguration> ScrapingTargets { get; set; } = [];
}

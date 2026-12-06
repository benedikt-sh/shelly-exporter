namespace ShellyExporter.Cli.Configuration;

public class ScrapingTargetConfiguration
{
	public string BaseUrl { get; set; } = string.Empty;

	public string Username { get; set; } = "admin";

	public string Password { get; set; } = string.Empty;
}

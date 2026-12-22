using System.Reflection;

namespace ShellyExporter.Cli;

public static class ApplicationInfo
{
	private static readonly Assembly _assembly = typeof(ApplicationInfo).Assembly;

	public static string Name { get; } = _assembly.GetName().Name!;

	// AssemblyName.Version drops pre-release suffixes such as "-alpha.1", the informational version keeps them.
	public static string Version { get; } =
		_assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

	public static string Title { get; } = $"{Name} {Version}";

	public static string Banner { get; } = CreateBanner();

	private static string CreateBanner()
	{
		var separator = new string('=', Title.Length);
		return string.Join('\n', separator, Title, separator);
	}
}

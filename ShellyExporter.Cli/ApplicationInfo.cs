using System.Reflection;
using System.Runtime.InteropServices;

namespace ShellyExporter.Cli;

public static class ApplicationInfo
{
	private static readonly Assembly _assembly = typeof(ApplicationInfo).Assembly;

	// The SDK appends the commit hash to the informational version: <version>+<commit>.
	// It is missing if the project is built outside of a git repository.
	private static readonly string[] _versionParts = _assembly
		.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
		.InformationalVersion
		.Split('+', 2);

	public static string Name { get; } = _assembly.GetName().Name!;

	public static string Version { get; } = _versionParts[0];

	public static string Commit { get; } = _versionParts is [_, var commit] ? commit[..10] : "unknown";

	public static string Runtime { get; } =
		$"{RuntimeInformation.FrameworkDescription} ({RuntimeInformation.RuntimeIdentifier})";

	public static string Summary { get; } = $"{Name} {Version}\nCommit: {Commit}\nRuntime: {Runtime}";

	public static string Banner { get; } = CreateBanner();

	private static string CreateBanner()
	{
		var separator = new string('=', Summary.Split('\n').Max(line => line.Length));
		return string.Join('\n', separator, Summary, separator);
	}
}

using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace ShellyExporter.Cli.Configuration;

public class ConfigurationReader(string configFileContent)
	: IConfigurationReader
{
	public ConfigurationRoot Read()
	{
		IDeserializer deserializer = new StaticDeserializerBuilder(new YamlStaticContext())
			.WithNamingConvention(UnderscoredNamingConvention.Instance)
			.Build();

		return deserializer.Deserialize<ConfigurationRoot>(configFileContent);
	}
}

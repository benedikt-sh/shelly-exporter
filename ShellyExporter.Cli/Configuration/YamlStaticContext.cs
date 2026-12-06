using YamlDotNet.Serialization;

namespace ShellyExporter.Cli.Configuration;

[YamlStaticContext]
[YamlSerializable(typeof(ConfigurationRoot))]
[YamlSerializable(typeof(ApplicationConfiguration))]
[YamlSerializable(typeof(ScrapingTargetConfiguration))]
public partial class YamlStaticContext;

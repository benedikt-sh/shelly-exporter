using System.Globalization;
using Microsoft.Extensions.Logging;
using Prometheus;
using ShellyExporter.Cli.Configuration;
using ShellyRpc;
using ShellyRpc.Components.Shelly;
using ShellyRpc.Components.Switch;
using ShellyRpc.Components.Sys;
using ShellyRpc.Components.WiFi;

namespace ShellyExporter.Cli.Scraping;

public sealed class ShellyMetricsCollector
{
	private const string MacLabel = "mac";

	private const double EnergyResetThresholdWattHours = 1;

	private readonly IReadOnlyList<ScrapingTarget> _targets;

	private readonly ILogger<ShellyMetricsCollector> _logger;

	private readonly Gauge _up;

	private readonly Gauge _info;

	private readonly Gauge _output;

	private readonly Gauge _power;

	private readonly Gauge _voltage;

	private readonly Gauge _current;

	private readonly Gauge _frequency;

	private readonly Gauge _temperature;

	private readonly Gauge _error;

	private readonly Counter _energy;

	private readonly Counter _switchOn;

	private readonly Gauge _uptime;

	private readonly Gauge _restartRequired;

	private readonly Gauge _ramSize;

	private readonly Gauge _ramFree;

	private readonly Gauge _fsSize;

	private readonly Gauge _fsFree;

	private readonly Gauge _updateAvailable;

	private readonly Gauge _rssi;

	/// <summary>
	///		Gauges with only the MAC label, removed together when a device becomes unreachable.
	/// </summary>
	private readonly IReadOnlyList<Gauge> _deviceGauges;

	public ShellyMetricsCollector(
		CollectorRegistry registry,
		IShellyClientFactory clientFactory,
		ConfigurationRoot configuration,
		ILogger<ShellyMetricsCollector> logger
	)
	{
		_logger = logger;

		TimeSpan requestTimeout = TimeSpan.FromSeconds(configuration.Exporter.RequestTimeoutSeconds);

		_targets = configuration
			.Exporter
			.ScrapingTargets
			.Select(target => new ScrapingTarget(
					target.BaseUrl,
					clientFactory.Create(
						new ShellyDeviceConfiguration
						{
							BaseUrl        = target.BaseUrl,
							Username       = target.Username,
							Password       = target.Password,
							RequestTimeout = requestTimeout
						}
					)
				)
			)
			.ToList();

		MetricFactory metricFactory = Metrics.WithCustomRegistry(registry);

		_up = metricFactory.CreateGauge(
			"shelly_up",
			"Whether the last request to the device succeeded.",
			MacLabel
		);

		_info = metricFactory.CreateGauge(
			"shelly_device_info",
			"Identification of the device. Always 1.",
			MacLabel,
			"id",
			"name",
			"model",
			"generation",
			"app",
			"firmware_version"
		);

		_output = metricFactory.CreateGauge(
			"shelly_switch_output",
			"Whether the output of the switch is on.",
			MacLabel
		);

		_power = metricFactory.CreateGauge(
			"shelly_switch_power_watts",
			"Instantaneous active power delivered to the load.",
			MacLabel
		);

		_voltage = metricFactory.CreateGauge(
			"shelly_switch_voltage_volts",
			"Supply voltage.",
			MacLabel
		);

		_current = metricFactory.CreateGauge(
			"shelly_switch_current_amperes",
			"Current delivered to the load.",
			MacLabel
		);

		_frequency = metricFactory.CreateGauge(
			"shelly_switch_frequency_hertz",
			"Network frequency.",
			MacLabel
		);

		_temperature = metricFactory.CreateGauge(
			"shelly_switch_temperature_celsius",
			"Internal temperature of the device.",
			MacLabel
		);

		_error = metricFactory.CreateGauge(
			"shelly_switch_error",
			"Error condition currently present on the switch. Always 1.",
			MacLabel,
			"error"
		);

		_energy = metricFactory.CreateCounter(
			"shelly_switch_energy_watthours_total",
			"Total active energy measured by the device.",
			MacLabel
		);

		_switchOn = metricFactory.CreateCounter(
			"shelly_switch_on_total",
			"Number of times the output was switched from off to on.",
			MacLabel
		);

		_uptime = metricFactory.CreateGauge(
			"shelly_sys_uptime_seconds",
			"Seconds since the last reboot of the device.",
			MacLabel
		);

		_restartRequired = metricFactory.CreateGauge(
			"shelly_sys_restart_required",
			"Whether the device needs a restart to apply a change.",
			MacLabel
		);

		_ramSize = metricFactory.CreateGauge(
			"shelly_sys_ram_size_bytes",
			"Total RAM of the device.",
			MacLabel
		);

		_ramFree = metricFactory.CreateGauge(
			"shelly_sys_ram_free_bytes",
			"Free RAM of the device.",
			MacLabel
		);

		_fsSize = metricFactory.CreateGauge(
			"shelly_sys_fs_size_bytes",
			"Total file system size of the device.",
			MacLabel
		);

		_fsFree = metricFactory.CreateGauge(
			"shelly_sys_fs_free_bytes",
			"Free file system space of the device.",
			MacLabel
		);

		_updateAvailable = metricFactory.CreateGauge(
			"shelly_sys_update_available",
			"Firmware update available for the device. Always 1.",
			MacLabel,
			"channel",
			"version"
		);

		_rssi = metricFactory.CreateGauge(
			"shelly_wifi_rssi_dbm",
			"Strength of the WiFi signal.",
			MacLabel
		);

		_deviceGauges =
		[
			_output,
			_power,
			_voltage,
			_current,
			_frequency,
			_temperature,
			_uptime,
			_restartRequired,
			_ramSize,
			_ramFree,
			_fsSize,
			_fsFree,
			_rssi
		];
	}

	public Task CollectAsync(CancellationToken cancellationToken)
	{
		return Task.WhenAll(_targets.Select(target => CollectTargetAsync(target, cancellationToken)));
	}

	private async Task CollectTargetAsync(ScrapingTarget target, CancellationToken cancellationToken)
	{
		DeviceInfo   deviceInfo;
		SwitchStatus switchStatus;
		SysStatus    sysStatus;
		WiFiStatus   wifiStatus;

		try
		{
			IShellyDevice device = target.Device;

			Task<DeviceInfo> deviceInfoTask = device.Shelly.GetDeviceInfoAsync(
				cancellationToken: cancellationToken
			);
			Task<SwitchStatus> switchStatusTask = device.Switch.GetSwitchStatusAsync(
				cancellationToken: cancellationToken
			);
			Task<SysStatus>    sysStatusTask    = device.Sys.GetSysStatusAsync(cancellationToken);
			Task<WiFiStatus>   wifiStatusTask   = device.WiFi.GetWiFiStatusAsync(cancellationToken);

			await Task.WhenAll(deviceInfoTask, switchStatusTask, sysStatusTask, wifiStatusTask);

			deviceInfo   = deviceInfoTask.Result;
			switchStatus = switchStatusTask.Result;
			sysStatus    = sysStatusTask.Result;
			wifiStatus   = wifiStatusTask.Result;
		}
		catch (Exception exception)
		{
			_logger.LogWarning("Scraping {BaseUrl} failed: {Error}", target.BaseUrl, exception.Message);

			lock (target.SyncRoot)
			{
				ReportDown(target);
			}

			return;
		}

		lock (target.SyncRoot)
		{
			string mac = deviceInfo.Mac;
			target.Mac = mac;

			UpdateInfo(target, deviceInfo);
			UpdateSwitch(target, mac, switchStatus);
			UpdateSys(target, mac, sysStatus);

			_rssi
				.WithLabels(mac)
				.Set(wifiStatus.Rssi);

			_up
				.WithLabels(mac)
				.Set(1);
		}
	}

	private void ReportDown(ScrapingTarget target)
	{
		string? mac = target.Mac;
		if (mac == null)
		{
			return;
		}

		// Drop the last known values so an unreachable device does not keep reporting stale data. The info metric
		// stays, so the device can still be identified while it is down.
		foreach (Gauge gauge in _deviceGauges)
		{
			gauge.RemoveLabelled(mac);
		}

		_energy.RemoveLabelled(mac);
		_switchOn.RemoveLabelled(mac);
		PublishLabelSets(target, _error, []);
		PublishLabelSets(target, _updateAvailable, []);

		_up
			.WithLabels(mac)
			.Set(0);
	}

	private void UpdateInfo(ScrapingTarget target, DeviceInfo deviceInfo)
	{
		string[] labelValues =
		[
			deviceInfo.Mac,
			deviceInfo.Id,
			deviceInfo.Name ?? string.Empty,
			deviceInfo.Model,
			deviceInfo.Generation.ToString(CultureInfo.InvariantCulture),
			deviceInfo.App,
			deviceInfo.Version
		];

		PublishLabelSets(target, _info, [labelValues]);
	}

	private void UpdateSwitch(ScrapingTarget target, string mac, SwitchStatus status)
	{
		_output
			.WithLabels(mac)
			.Set(status.Output ? 1 : 0);

		SetOrRemove(_power, mac, status.Power);
		SetOrRemove(_voltage, mac, status.Voltage);
		SetOrRemove(_current, mac, status.Current);
		SetOrRemove(_frequency, mac, status.Frequency);
		SetOrRemove(_temperature, mac, status.Temperature?.Celsius);

		// Devices lose the fractional watt-hour on reboot. Only a larger drop is a real reset of the device counter.
		UpdateCounter(_energy, mac, status.ActiveEnergy?.Total, EnergyResetThresholdWattHours);
		UpdateCounter(_switchOn, mac, status.Counts?.SwitchOn, 0);

		PublishLabelSets(
			target,
			_error,
			status
				.Errors
				.Select(error => new[] { mac, error })
				.ToList()
		);
	}

	private void UpdateSys(ScrapingTarget target, string mac, SysStatus status)
	{
		_uptime
			.WithLabels(mac)
			.Set(status.Uptime);

		_restartRequired
			.WithLabels(mac)
			.Set(status.RestartRequired ? 1 : 0);

		_ramSize
			.WithLabels(mac)
			.Set(status.RamSize);

		_ramFree
			.WithLabels(mac)
			.Set(status.RamFree);

		_fsSize
			.WithLabels(mac)
			.Set(status.FsSize);

		_fsFree
			.WithLabels(mac)
			.Set(status.FsFree);

		List<string[]> updates = [];
		if (status.AvailableUpdates.Stable != null)
		{
			updates.Add([mac, "stable", status.AvailableUpdates.Stable.Version]);
		}

		if (status.AvailableUpdates.Beta != null)
		{
			updates.Add([mac, "beta", status.AvailableUpdates.Beta.Version]);
		}

		PublishLabelSets(target, _updateAvailable, updates);
	}

	/// <summary>
	///		Sets the given label sets of the gauge to 1 and removes the ones published by the previous scrape that
	///		are no longer present, e.g. after a rename, a firmware update or a cleared error.
	/// </summary>
	private static void PublishLabelSets(ScrapingTarget target, Gauge gauge, IReadOnlyList<string[]> labelSets)
	{
		if (target.PublishedLabelSets.TryGetValue(gauge, out IReadOnlyList<string[]>? previousLabelSets))
		{
			IEnumerable<string[]> outdatedLabelSets = previousLabelSets
				.Where(previous => labelSets.All(current => !current.SequenceEqual(previous)));

			foreach (string[] outdatedLabelSet in outdatedLabelSets)
			{
				gauge.RemoveLabelled(outdatedLabelSet);
			}
		}

		foreach (string[] labelSet in labelSets)
		{
			gauge
				.WithLabels(labelSet)
				.Set(1);
		}

		target.PublishedLabelSets[gauge] = labelSets;
	}

	/// <summary>
	///		Follows a counter of the device. IncTo never decreases a counter, so a drop larger than the threshold
	///		is treated as a reset of the device counter and the series is recreated.
	/// </summary>
	private static void UpdateCounter(Counter counter, string mac, double? value, double resetThreshold)
	{
		if (value == null)
		{
			counter.RemoveLabelled(mac);
			return;
		}

		if (value.Value < counter.WithLabels(mac).Value - resetThreshold)
		{
			counter.RemoveLabelled(mac);
		}

		counter
			.WithLabels(mac)
			.IncTo(value.Value);
	}

	private static void SetOrRemove(Gauge gauge, string mac, double? value)
	{
		if (value.HasValue)
		{
			gauge
				.WithLabels(mac)
				.Set(value.Value);
		}
		else
		{
			gauge.RemoveLabelled(mac);
		}
	}
}

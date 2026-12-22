# shelly-exporter

Unofficial prometheus exporter for Shelly Gen2 smart plugs and newer devices.

Not affiliated with or endorsed by Shelly Group.

The exporter talks to the local RPC API of Shelly Gen2 and newer devices. It reads the devices every time its
`/metrics` endpoint is scraped. Tested with the Shelly Plus Plug S (firmware 1.7.6) and the Shelly Plug S Gen3
(firmware 2.2.0).

## Installation

Download `shelly-exporter-linux-x64.tar.gz` or `shelly-exporter-linux-arm64.tar.gz` from the
[releases](https://github.com/benedikt-sh/shelly-exporter/releases). The archive contains a single native binary,
no .NET runtime is needed.

```bash
tar \
  --extract \
  --gzip \
  --file shelly-exporter-linux-x64.tar.gz
./shelly-exporter config.yml
```

## Configuration

```yaml
exporter:
  listen_address: 0.0.0.0:8080
  request_timeout_seconds: 3
  scraping_targets:
    - base_url: http://192.168.1.10
      password: secret
    - base_url: http://192.168.1.11
      username: admin
      password: secret
```

| Key                       | Description                                                                    |
|---------------------------|--------------------------------------------------------------------------------|
| `listen_address`          | IP address and port of the `/metrics` endpoint. Defaults to `0.0.0.0:8080`.    |
| `request_timeout_seconds` | Timeout of a single request to a device. Defaults to 3.                        |
| `base_url`                | URL of the device.                                                             |
| `username`                | Digest auth user. Defaults to `admin`.                                         |
| `password`                | Digest auth password, if authentication is enabled on device.                  |

The `/metrics` endpoint has no authentication and exposes device names, MAC addresses and firmware versions. Use
`127.0.0.1:8080` as `listen_address` if the scraper runs on the same host.

## Metrics

Every metric except `shelly_exporter_build_info` has a `mac` label with the MAC address of the device. Values a
device does not report are not exported. If a device is unreachable, only `shelly_up` (set to 0) and
`shelly_device_info` remain of it.

| Metric                                 | Type    | Description                                                                      |
|----------------------------------------|---------|----------------------------------------------------------------------------------|
| `shelly_exporter_build_info`           | gauge   | Always 1. Labels `version` and `commit` of the exporter.                         |
| `shelly_up`                            | gauge   | 1 if the last request to the device succeeded, 0 otherwise.                      |
| `shelly_device_info`                   | gauge   | Always 1. Labels `id`, `name`, `model`, `generation`, `app`, `firmware_version`. |
| `shelly_switch_output`                 | gauge   | 1 if the output is on, 0 otherwise.                                              |
| `shelly_switch_power_watts`            | gauge   | Active power delivered to the load.                                              |
| `shelly_switch_voltage_volts`          | gauge   | Supply voltage.                                                                  |
| `shelly_switch_current_amperes`        | gauge   | Current delivered to the load.                                                   |
| `shelly_switch_frequency_hertz`        | gauge   | Network frequency. Not reported by every device.                                 |
| `shelly_switch_temperature_celsius`    | gauge   | Internal temperature of the device.                                              |
| `shelly_switch_energy_watthours_total` | counter | Total active energy measured by the device.                                      |
| `shelly_switch_on_total`               | counter | Off-to-on switching cycles. Not reported by every device.                        |
| `shelly_switch_error`                  | gauge   | Always 1 per active error. Label `error`, e.g. `overpower` or `overtemp`.        |
| `shelly_sys_uptime_seconds`            | gauge   | Seconds since the last reboot.                                                   |
| `shelly_sys_restart_required`          | gauge   | 1 if the device needs a restart to apply a change.                               |
| `shelly_sys_ram_size_bytes`            | gauge   | Total RAM.                                                                       |
| `shelly_sys_ram_free_bytes`            | gauge   | Free RAM.                                                                        |
| `shelly_sys_fs_size_bytes`             | gauge   | Total file system size.                                                          |
| `shelly_sys_fs_free_bytes`             | gauge   | Free file system space.                                                          |
| `shelly_sys_update_available`          | gauge   | Always 1 per available firmware update. Labels `channel` and `version`.          |
| `shelly_wifi_rssi_dbm`                 | gauge   | WiFi signal strength.                                                            |

The device name can change, so it is only a label of `shelly_device_info`. Join it where needed:

```promql
shelly_switch_power_watts * on (mac) group_left (name) shelly_device_info
```

The energy counter comes from the device itself, so consumption per period is its increase, e.g. for the selected
dashboard range:

```promql
increase(shelly_switch_energy_watthours_total[$__range])
```

## Grafana dashboards

[`grafana/dashboards`](grafana/dashboards) contains two dashboards in the v2 dashboard schema
(`dashboard.grafana.app/v2`, tested with Grafana 13.3). Both expect the metrics with `job="shelly-exporter"` and
select the Prometheus datasource through a variable.

`shelly-overview` shows all devices. Click a device name to open its detail dashboard.

![shelly-overview](docs/shelly-overview.png)

`shelly-detail` shows a single device.

![shelly-detail](docs/shelly-detail.png)

The screenshots show generated sample data.

## Grafana Alloy

[`alloy/config.alloy`](alloy/config.alloy) is an example config that scrapes the exporter every 15 seconds with
`job="shelly-exporter"` and pushes the metrics via OTLP with basic auth. It reads its settings from the environment:

| Variable                  | Description                                            |
|---------------------------|--------------------------------------------------------|
| `OTLP_GATEWAY_ENDPOINT`   | OTLP endpoint, e.g. `otlp.example.com:443`.            |
| `OTLP_GATEWAY_USERNAME`   | Basic auth username.                                   |
| `SHELLY_EXPORTER_ADDRESS` | Address of the exporter. Defaults to `localhost:8080`. |

The basic auth password is read from `/etc/alloy/otlp.key`.

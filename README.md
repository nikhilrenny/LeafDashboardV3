<p align="center">
  <img src="docs/branding/leaf-mark.png" width="56" alt="LEAF mark">
</p>
<p align="center">
  <img src="docs/branding/wordmark.png" width="220" alt="LEAF wordmark">
</p>


**A multimodal optical plant health sensor and desktop dashboard — built to outperform a £2,500 chlorophyll meter at roughly 1/15th the cost.**

LEAF fuses 18-channel reflectance spectroscopy (AS7343 visible + AS7263 NIR) with active chlorophyll fluorescence (Fv/Fm) to detect plant stress before it's visible to the eye. It's benchmarked directly against the industry-standard Opti-Sciences CCM-200 Plus — and adds three measurement modalities that instrument fundamentally cannot provide.

| | LEAF (PoC) | CCM-200 Plus |
|---|---|---|
| Cost | ~£170 | ~£2,500 |
| Spectral channels | 18 | 2 |
| Chlorophyll fluorescence (Fv/Fm) | ✅ | ❌ |
| Saturates at high chlorophyll | ❌ | ✅ |
| Red-edge / pigment indices | ✅ | ❌ |

---

## Dashboard

`LeafDashboardV3` is the companion Windows application — a WPF desktop app that triggers captures, visualises spectra, computes vegetation indices, and cross-validates against the CCM-200 during calibration.

### Measure
Live capture with an annotated spectral chart (peak/trough/red-edge/NIR-plateau callouts), reference-frame tracking, and a built-in CCM-200 cross-validation panel with auto-save.

<img src="docs/screenshots/measure.png" width="600" alt="Measure tab">

### Inspect
Full diagnostic view of a capture: OJIP fluorescence transient, energy-partitioning breakdown, stress-indicator matrix, and per-channel SNR/headroom diagnostics.

<img src="docs/screenshots/inspect-ojip.png" width="600" alt="Inspect — OJIP transient">
<img src="docs/screenshots/inspect-diagnostics.png" width="600" alt="Inspect — channel diagnostics">

### Analyse
Computed vegetation indices (NDVI, GNDVI, NDRE, CIre, PRI, WI, CRI, ARI, Fv/Fm) grouped by category, plus a full pairwise NDI/Ratio/Difference matrix across all channels.

<img src="docs/screenshots/analyse-indices.png" width="600" alt="Analyse — indices">
<img src="docs/screenshots/analyse-matrix.png" width="600" alt="Analyse — NDI matrix">

### History
Searchable, filterable capture log with per-row spectral thumbnails, CCM pairing status, and CSV export. Async-loaded (20 most recent by default, full-corpus search on demand) to keep startup instant as the log grows.

<img src="docs/screenshots/history.png" width="600" alt="History">

### Settings
Device mode (Simulator/Serial), sensor gain and integration-time controls, simulator parameter sliders, CCM calibration targets, and per-channel enable/disable toggles across all 22 channels.

<img src="docs/screenshots/settings.png" width="600" alt="Settings">

---

## Architecture

```
Leaf.Core      Models, channel registry, capture store, settings — no WPF dependency
Leaf.Devices   IDevice abstraction — SimulatorDevice today, SerialDevice on hardware arrival
Leaf.App       WPF shell, pages, view models, custom controls
```

**Simulator-first.** All UI and analysis logic is developed and validated against `SimulatorDevice` behind a common `IDevice` interface, so dashboard work is never blocked on hardware bring-up. `SerialDevice` is a drop-in swap using an identical wire format.

**Capture model.** Each `Capture` holds `IReadOnlyDictionary<ChannelId, double>` plus metadata (timestamps, gains, integration times, optional CCM reading). Indices are pure functions over this dictionary — no business logic in the views, fully re-runnable against historical data.

## Firmware

AS7343 + AS7263 bring-up is confirmed on a Seeed XIAO nRF52840, streaming a combined 19-channel CSV sketch (`firmware/as7343_as7263_combined/`) with a live matplotlib plotter (`tools/as7343_plotter.py`) for bench validation. The fluorescence channel is next, pending the RG665 filter.

**Planned:** `LEAF_Sensor` — a standalone, publishable Arduino library wrapping AS7343 + AS7263 + fluorescence behind a single `LeafSensor` class (`begin()` / `measure()` / `LeafReading`), on-device index computation (NDVI, NDRE, CIre, PRI, WI), and no SparkFun Toolkit dependency in the public API. Targets XIAO nRF52840, Arduino Uno R4, and ESP32.

## Sensing hardware

| Component | Role |
|---|---|
| AS7343 | 14-channel visible spectroscopy (405–855 nm) |
| AS7263 | 6-channel NIR spectroscopy (610–860 nm) |
| SST-10-B 450 nm LED + BPW34 photodiode | Active chlorophyll fluorescence excitation/detection |
| Schott RG665 long-pass filter | Excitation rejection (OD≈9 at 450 nm) |
| PTFE disc | White reflectance reference |
| PSoC 5LP (CY8CKIT-059) | Precision analog frontend — internal TIA, 20-bit ΔΣ ADC, UDB lock-in |

## Tech stack

- C# / WPF, .NET 8 LTS
- [WPF-UI](https://github.com/lepoco/wpfui) (Fluent design)
- CommunityToolkit.Mvvm
- System.IO.Ports (serial device layer)

## Status

Dashboard v3: all five pages (Measure / Inspect / Analyse / History / Settings) complete against the simulator. Firmware bring-up (AS7343 + AS7263 on nRF52840) in progress; fluorescence channel pending optical filter arrival. `SerialDevice` implementation is next once hardware is validated.

## Getting started

```
git clone https://github.com/nikhilrenny/LeafDashboardV3.git
```

Open in Visual Studio 2022, restore NuGet packages, run `Leaf.App`. The dashboard starts in Simulator mode by default — no hardware required.

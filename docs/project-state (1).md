# LEAF Dashboard v3 – Project State

> Last updated: 2026-06-16

---

## Status: Inspect tab feature-rich redesign complete

---

## What's shipped

### Shell + infrastructure
- `MainWindow` with WPF-UI NavigationView sidebar (Measure / Inspect / Analyse / History / Settings)
- `App.xaml.cs` – DI host, smooth scroll fix, startup navigation to Measure
- `Themes/SharedStyles.xaml` – Card, Lbl, SecLabel, BTV styles merged globally
- `WindowBackdropType="None"` + solid `#1C1C1C` background
- `GlobalUsings.cs` in Leaf.App – `Leaf.Core`, `Leaf.Core.Services`, `Leaf.Devices`

### Solution structure (3 projects)
| Project | Contents | WPF? |
|---|---|---|
| `Leaf.Core` | Models, enums, CaptureStore, CaptureSerializer, SettingsStore, AppSettings | ❌ |
| `Leaf.Devices` | IDevice, SimulatorDevice | ❌ |
| `Leaf.App` | Views, ViewModels, Controls, Converters, App, MainWindow | ✅ |

### Models / Services / Devices
`Capture`, `ChannelId`, `ChannelMeta`, `ChannelRegistry`, `Source`, `Kind`, `CcmReading`
`AppSettings`, `SettingsStore`, `CaptureStore`, `CaptureSerializer`
`IDevice`, `SimulatorDevice`

### Controls (Leaf.App/Controls/)
`SpectrumTileStrip`, `ReferenceFrameCard`, `CcmPanel`, `InspectHintBanner`,
`FluorescenceCard`, `ChannelDiagnosticsGrid`, `IndicesPanel`, `MatrixPanel`,
`EnergyPartitionPanel`, `StressMatrixPanel`, `SnrHeatmapPanel`, `FlagRibbon`,
`OjipCurveControl`, `SpectralRadarControl`

### Pages
| Page | ViewModel | Status |
|---|---|---|
| MeasurePage | MeasureViewModel | ✅ tiles + annotated chart + ref frames + CCM panel |
| InspectPage | InspectViewModel | ✅ **full redesign this session** — see below |
| AnalysePage | AnalyseViewModel | ✅ indices panel + NDI matrix toggle |
| HistoryPage | HistoryViewModel | ✅ grouped list + mini spectrum + search/filter + CSV export |
| SettingsPage | SettingsViewModel | ✅ device / simulator sliders / CCM sections |

### Inspect tab — new features (this session)
| Feature | Control | Notes |
|---|---|---|
| Context strip | inline InspectPage | Gain/int/fluor chips + dark/white ref dots |
| Dark adaptation warning | inline InspectPage | BTV-gated amber banner |
| Capture score tile (E) | inline | 0–100 composite |
| Fm/F0 ratio tile (H) | inline | healthy ≥3× |
| φ Photochemistry tile | inline | Kitajima-Butler dark-adapted |
| Active channels tile | inline | ok/low/near-sat counts |
| OJIP transient curve (A) | OjipCurveControl | Canvas, synthetic O/J/I/P from F0/Fm, purple accent |
| Energy partitioning (B) | EnergyPartitionPanel | φP/φNPQ/φF bars, amber accent |
| Stress indicator matrix (C) | StressMatrixPanel | 5 signals, traffic-light dots, coral accent |
| Spectral fingerprint radar (F) | SpectralRadarControl | Canvas hexagonal, 6 axes from channel data |
| SNR heatmap (D) | SnrHeatmapPanel | 22 coloured tiles grouped by source |
| Flag ribbon (G) | FlagRibbon | ok/low/near-sat chips |
| Enhanced diagnostics | ChannelDiagnosticsGrid | +SNR dB col, +Flag pill col, no hover highlight |

**AdcMax bug fixed:** simulator returns 0–1, was dividing by 65535 → headroom always 100%.

**New VM properties:** `F0Value`, `FmValue`, `RadarUvBlue/Green/Red/RedEdge/Nir/Fluor`,
`PhiP/PhiNpq/PhiF`, `CaptureScore`, `FmF0Text`, `TotalChannels/HasLow/HasNearSat`,
`StressSignals`, `HeatmapGroups`.

---

## Architecture notes
- `CaptureStore.Instance` singleton – all VMs subscribe to `Selected` via INPC
- `AppSettings` plain class – `SettingsStore.Load()` / `Save()` pattern
- `Capture.Channels = IReadOnlyDictionary<ChannelId, double>` (0–1 normalised from simulator)
- Canvas controls (OjipCurve, SpectralRadar) subscribe to VM property changes via INPC, redraw on SizeChanged+Loaded

---

## Parked / next session

- **Hover highlight** still present in ChannelDiagnosticsGrid (ListViewItem IsSelected trigger — edit_file attempt mangled file, fixed by rewrite but IsSelected trigger may still be active)
- **Settings page channel list** — should match Measure tab visual style (currently no channels section in Settings)
- **Inspect context strip row** — dark/white frame ages hardcoded "—" (need reference-frame timestamp tracking)
- SerialDevice implementation (after hardware arrives)
- CSV export end-to-end verify
- OJIP/radar: Phase 2 polish (OJIP currently synthetic; real data needs SPINE firmware)

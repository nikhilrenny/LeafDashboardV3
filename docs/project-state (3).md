# LEAF Dashboard v3 — Project State

> Last updated: 2026-06-17

---

## Status: Inspect + Analyse polish complete. Next: History tab review.

---

## What's shipped

### Shell + infrastructure
- `MainWindow` with WPF-UI NavigationView sidebar (Measure / Inspect / Analyse / History / Settings)
- `App.xaml.cs` — DI host, smooth scroll fix, startup navigation to Measure
- `Themes/SharedStyles.xaml` — Card, Lbl, SecLabel, BTV styles merged globally
- `WindowBackdropType="None"` + solid `#1C1C1C` background
- `GlobalUsings.cs` in Leaf.App — `Leaf.Core`, `Leaf.Core.Services`, `Leaf.Devices`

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

### CaptureStore additions
`DarkFrameTime`, `WhiteFrameTime` — static DateTime? properties shared between MeasureViewModel and InspectViewModel for ref-frame age display.

### Controls (Leaf.App/Controls/)
`SpectrumTileStrip`, `ReferenceFrameCard`, `CcmPanel`, `InspectHintBanner`,
`FluorescenceCard`, `ChannelDiagnosticsGrid`, `IndicesPanel`, `MatrixPanel`,
`EnergyPartitionPanel`, `StressMatrixPanel`, `OjipCurveControl`, `SpectralRadarControl`,
`SpectralLollipopControl`

Removed: `SnrHeatmapPanel`, `FlagRibbon` (replaced by lollipop chart + inline diagnostics)

### Pages
| Page | ViewModel | Status |
|---|---|---|
| MeasurePage | MeasureViewModel | ✅ tiles + annotated chart + ref frames + CCM panel |
| InspectPage | InspectViewModel | ✅ full redesign — see below |
| AnalysePage | AnalyseViewModel | ✅ indices + matrix + empty state + info tooltips |
| HistoryPage | HistoryViewModel | ✅ grouped list + mini spectrum + search/filter + CSV export |
| SettingsPage | SettingsViewModel | ✅ device / simulator sliders / CCM sections |

### Inspect tab (this session)
| Feature | Notes |
|---|---|
| Context strip | Matches Measure style — monospace bar, no pill borders |
| Ref frame ages | Synced via CaptureStore.DarkFrameTime / WhiteFrameTime |
| SpectralLollipopControl | Replaces ScottPlot chart — Canvas, wavelength-coloured stems+circles, white value labels |
| Empty state | Shows until first capture or History selection |
| ChannelDiagnosticsGrid | Hover highlight removed, header highlight removed, Raw column added, columns widened |
| StressMatrixPanel | Hover highlight removed |
| EnergyPartitionPanel | Note collapsed to single muted line, EnergySummary split to two lines |
| F0/Fm/Fv display | Fixed precision — F3 format (was F0, showed 0 for normalised values) |
| SpectralRadarControl | Label overlap improved — increased radius + vertical offset for top/bottom axes |

### Analyse tab (this session)
| Feature | Notes |
|---|---|
| CRI/ARI formulas fixed | CRI = (1/R515)−(1/R550), ARI = (1/R550)−(1/R690) — correct Gitelson formulas |
| Info tooltip on index cards | `i` button with `ToolTipService.InitialShowDelay="0"`, description on each card |
| Empty state | Shows until first capture or History selection (HasCapture/NoCapture pattern) |
| Matrix x-axis alignment | Fixed — header TextBlock Width=34 matches cell Border Width=34 |

---

## Architecture notes
- `CaptureStore.Instance` singleton — all VMs subscribe to `Selected` via INPC
- `AppSettings` plain class — `SettingsStore.Load()` / `Save()` pattern
- `Capture.Channels = IReadOnlyDictionary<ChannelId, double>` (0–1 normalised from simulator)
- **Empty state pattern:** `HasCapture` + `NoCapture` properties on each VM. Constructor does NOT call `Refresh` — subscription fires on `Selected` change. AnalyseViewModel is the exception: calls `Refresh` in constructor so existing captures load, `HasCapture` set correctly inside `Refresh`.
- Canvas controls (OjipCurve, SpectralRadar, SpectralLollipop) subscribe to VM/CaptureStore via INPC, redraw on SizeChanged+Loaded
- `FindScrollableAncestor` guards against non-Visual nodes (`Run`, etc.) with early return

---

## Parked / next session

- **History tab review** — next session focus
- MeasurePage topbar cap ID distortion — Run elements render taller; fix via `CaptureIdTimestamp` computed property (see memory)
- Settings page channel list — no channels section yet
- Inspect context strip dark/white ages show "—" (hardcoded; CaptureStore timestamps now wired but ages not formatted with fresh/stale suffix in Inspect)
- SerialDevice implementation (after hardware arrives)
- CSV export end-to-end verify
- OJIP/radar Phase 2 polish (synthetic data; real data needs SPINE firmware)
- Lollipop x-axis first label shows wrong wavelength (485 instead of 405)

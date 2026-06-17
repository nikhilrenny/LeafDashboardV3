# LEAF Dashboard v3 — Project State

> Last updated: 2026-06-17

---

## Status: History perf + Settings overhaul complete. Next: MeasurePage topbar fix.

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
| InspectPage | InspectViewModel | ✅ full redesign — lollipop chart, OJIP, radar, energy partition, stress matrix |
| AnalysePage | AnalyseViewModel | ✅ indices + matrix + empty state + info tooltips |
| HistoryPage | HistoryViewModel | ✅ async load, 20-row default, full search, filter, CSV export |
| SettingsPage | SettingsViewModel | ✅ full overhaul — see below |

### History tab (this session)
| Change | Notes |
|---|---|
| Async load | `LoadDefaultAsync` — disk I/O + BuildRow off UI thread via `Task.Run` |
| 20-row default | Only last 20 captures shown on open; eliminates startup lag |
| Full search | `SearchAsync` runs against full corpus when text entered; already cached after first load |
| CS8826 fix | Partial method signatures changed from `string _` to `string value` throughout |

### Settings tab (this session)
| Change | Notes |
|---|---|
| ComboBox fix | `sys:Int32` items — gain dropdowns now bind correctly to `int` properties |
| Zero-guard defaults | Constructor guards all fields with `> 0` check; stale JSON no longer shows 0 |
| Analysis section | NDI / Ratio / Difference + Wavelength / Source toggle buttons, bound to `MatrixFormula` / `MatrixAxisOrder` |
| Active channels | 22-channel pill grid (3 groups), wavelength-coloured when enabled, grey when disabled; batch toggle-all per group |
| `ChannelToggleItem` | `ObservableObject` with `SetSilent()` for batch ops without O(n) saves |
| Logo footer | `leaf-mark.png` + "LEAF Dashboard · v3.0 · simulator/serial build" |
| Partial signatures | All `On*Changed` callbacks use `value` not `_` (CS8826 fix) |

---

## Architecture notes
- `CaptureStore.Instance` singleton — all VMs subscribe to `Selected` via INPC
- `AppSettings` plain class — `SettingsStore.Load()` / `Save()` pattern
- `Capture.Channels = IReadOnlyDictionary<ChannelId, double>` (0–1 normalised from simulator)
- **Empty state pattern:** `HasCapture` + `NoCapture` properties on each VM. Constructor does NOT call `Refresh` — subscription fires on `Selected` change. AnalyseViewModel is the exception: calls `Refresh` in constructor so existing captures load, `HasCapture` set correctly inside `Refresh`.
- Canvas controls (OjipCurve, SpectralRadar, SpectralLollipop) subscribe to VM/CaptureStore via INPC, redraw on SizeChanged+Loaded
- `FindScrollableAncestor` guards against non-Visual nodes (`Run`, etc.) with early return
- **History load pattern:** `LoadDefaultAsync` (20 rows) on init; `SearchAsync` (full corpus) on non-empty search text; both use `Task.Run` for disk I/O + BuildRow

---

## Parked / next session

- **MeasurePage topbar cap ID distortion** — Run elements render taller than button height; fix via `CaptureIdTimestamp` computed property (NotifyPropertyChangedFor on both _captureId and _timestamp fields), bind single TextBlock.Text instead of Run elements
- **InspectPage navigation caching** — `NavigationCacheMode` not supported in WPF-UI; fix via DI singleton registration of InspectPage in App.xaml.cs
- **Inspect context strip ages** — dark/white frame ages show "—" hardcoded; CaptureStore timestamps wired but age formatting with fresh/stale suffix not yet applied in Inspect
- SerialDevice implementation (after hardware arrives)
- CSV export end-to-end verify
- OJIP/radar Phase 2 polish (synthetic data; real data needs SPINE firmware)
- Lollipop x-axis first label shows wrong wavelength (485 instead of 405)

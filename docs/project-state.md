# LEAF Dashboard v3 — Project State

> Last updated: 2026-06-16

---

## Status: All 5 pages complete + Leaf.Core / Leaf.Devices / Leaf.App split done

---

## What's shipped

### Shell + infrastructure
- `MainWindow` with WPF-UI NavigationView sidebar (Measure / Inspect / Analyse / History / Settings)
- `App.xaml.cs` — DI host, smooth scroll fix, startup navigation to Measure
- `Themes/SharedStyles.xaml` — Card, Lbl, SecLabel, BTV styles merged globally
- `WindowBackdropType="None"` + solid `#1C1C1C` background (Mica removed)
- `GlobalUsings.cs` in Leaf.App — `Leaf.Core`, `Leaf.Core.Services`, `Leaf.Devices`

### Solution structure (3 projects)
| Project | Contents | WPF? |
|---|---|---|
| `Leaf.Core` | Models, enums, CaptureStore, CaptureSerializer, SettingsStore, AppSettings | ❌ |
| `Leaf.Devices` | IDevice, SimulatorDevice | ❌ |
| `Leaf.App` | Views, ViewModels, Controls, Converters, App, MainWindow | ✅ |

### Models (Leaf.Core/Models/)
`Capture`, `ChannelId`, `ChannelMeta`, `ChannelRegistry`, `Source`, `Kind`, `CcmReading`

### Services (Leaf.Core/Services/)
`AppSettings`, `SettingsStore`, `CaptureStore`, `CaptureSerializer`

### Devices (Leaf.Devices/)
`IDevice`, `SimulatorDevice`

### Controls (all in Leaf.App/Controls/)
`SpectrumTileStrip`, `ReferenceFrameCard`, `CcmPanel`, `InspectHintBanner`,
`FluorescenceCard`, `ChannelDiagnosticsGrid`, `IndicesPanel`, `MatrixPanel`

### Pages
| Page | ViewModel | Status |
|---|---|---|
| MeasurePage | MeasureViewModel | ✅ tiles + annotated chart + ref frames + CCM panel |
| InspectPage | InspectViewModel | ✅ tiles + fluorescence card + channel diagnostics |
| AnalysePage | AnalyseViewModel | ✅ indices panel + NDI matrix toggle |
| HistoryPage | HistoryViewModel | ✅ grouped list + mini spectrum + search/filter + CSV export |
| SettingsPage | SettingsViewModel | ✅ device / simulator sliders / CCM sections |

---

## Architecture notes

- `CaptureStore.Instance` singleton — all VMs subscribe to `Selected` via INPC
- `AppSettings` plain class — `SettingsStore.Load()` / `Save()` pattern
- `Capture.Channels = IReadOnlyDictionary<ChannelId, double>`
- `MeasureViewModel` uses `App.Get<IDevice>()` — shares DI singleton so Settings sliders affect captures
- Scroll wheel: `ScrollViewerBehavior` attached DP + `UIElement.PreviewMouseWheel` class handler
- **Navigation pattern:** `App.Get<INavigationService>().Navigate(typeof(TargetPage))` — requires `SetNavigationControl(NavView)` in MainWindow constructor (done)
- **Leaf.Core** enforces zero-WPF boundary at compiler level — SerialDevice and ML can reference it cleanly

---

## Parked / next

- ~~Phase 3: Rename `LEAF.v3` → `Leaf.App`~~ ✅ done 2026-06-16
- Phase 4: `Leaf.Core.Tests` xUnit project — in progress
- CSV export wiring (button exists, command implemented — verify end-to-end)
- SerialDevice implementation (after hardware arrives)

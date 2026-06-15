# LEAF Dashboard v3 — Project State

> Last updated: 2026-06-15

---

## Status: All 5 pages complete (simulator-first)

---

## What's shipped

### Shell + infrastructure
- `MainWindow` with WPF-UI NavigationView sidebar (Measure / Inspect / Analyse / History / Settings)
- `App.xaml.cs` — DI host, smooth scroll fix (accumulated-target QuinticEase), startup navigation to Measure
- `Themes/SharedStyles.xaml` — Card, Lbl, SecLabel, BTV styles merged globally
- `WindowBackdropType="None"` + solid `#1C1C1C` background (Mica removed)
- Models: `Capture`, `ChannelId`, `ChannelMeta`, `ChannelRegistry`, `Source`, `Kind`, `CcmReading`
- Services: `CaptureStore`, `IDevice`, `SimulatorDevice`, `AppSettings`, `SettingsStore`, `CaptureSerializer`

### Controls (all in Controls/)
- `SpectrumTileStrip` — 4 summary tiles (GreenPeak / RedTrough / Fv/Fm / RedEdge λ)
- `ReferenceFrameCard` — reusable card with 5 DependencyProperties (Title, IconSymbol, IsStale, AgeText, RefreshCommand)
- `CcmPanel` — CCM-200 cross-validation inputs + stats strip
- `InspectHintBanner` — static info banner
- `FluorescenceCard` — F0/Fm/Fv mini tiles + large Fv/Fm + range bar + status
- `ChannelDiagnosticsGrid` — 3 ListViews (AS7343 / AS7263 / Fluor) with dark header style
- `IndicesPanel` — grouped index cards (Greenness / Stress / Pigment / Fluorescence)
- `MatrixPanel` — 18×18 NDI heatmap (pure XAML, blue→grey→green)

### Pages
| Page | ViewModel | Status |
|---|---|---|
| MeasurePage | MeasureViewModel | ✅ tiles + annotated chart + ref frames + CCM panel |
| InspectPage | InspectViewModel | ✅ tiles + fluorescence card + channel diagnostics |
| AnalysePage | AnalyseViewModel | ✅ indices panel + NDI matrix toggle |
| HistoryPage | HistoryViewModel | ✅ grouped list + mini spectrum + search/filter |
| SettingsPage | SettingsViewModel | ✅ device / simulator sliders / CCM sections |

---

## Architecture notes

- `CaptureStore.Instance` singleton — all VMs subscribe to `Selected` via INPC
- `AppSettings` plain class — `SettingsStore.Load()` / `Save()` pattern
- `Capture.Channels = IReadOnlyDictionary<ChannelId, double>`
- All index/matrix computation inline in VMs (no engine classes yet)
- `MeasureViewModel` uses `App.Get<IDevice>()` — shares the DI singleton so Settings sliders affect captures
- Scroll wheel: `ScrollViewerBehavior` attached DP + `UIElement.PreviewMouseWheel` class handler with accumulated target
- **Navigation pattern:** `App.Get<INavigationService>().Navigate(typeof(TargetPage))` works from anywhere. Requires `App.Get<INavigationService>().SetNavigationControl(NavView)` called in `MainWindow` constructor — already done. Use this pattern for all future nav wiring.

---

## Parked / next

- CSV export (History topbar button — not wired)
- SerialDevice implementation (after hardware arrives)
- Phase 1: Leaf.Core project split (ADR 011)

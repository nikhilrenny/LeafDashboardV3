# LEAF Dashboard v3 — Project Context

## Identity
- Repo: nikhilrenny/LeafDashboardV3
- Local: D:\Projects\LEAF\dashboardv3\
- Drive folder ID: 1aNZcgEbFJ07CecfChmpuIuT_brkJupLT
- Notion page: https://app.notion.com/p/37ead1319e2881319678d94bb62aaba6

## Stack
- C# / WPF / .NET 8 LTS
- Visual Studio 2022 Community
- NuGet: WPF-UI (lepoco), CommunityToolkit.Mvvm, ScottPlot.WPF, System.IO.Ports

## Architecture rules (carry forward from v2)
- Simulator-first: IDevice → SimulatorDevice; SerialDevice deferred
- AppSettings is a plain class with Load()/Save() — no .Current, no `with`
- CaptureStore singleton exposes Selected via INotifyPropertyChanged
- Data model: Capture = IReadOnlyDictionary<ChannelId, double> + metadata
- Persistence: JSONL source-of-truth + CSV export
- Never set both Style attribute and <Button.Style> child on same element

## House rules
- Read this file + docs/project-state.md + docs/decisions.md at session start
- Read live from Drive — don't rely on snapshots
- Confirm before any write operation
- Ask before generating files

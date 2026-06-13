# Architectural Decisions

## Carried from v2

| # | Decision | Rationale |
|---|----------|-----------|
| 1 | Simulator-first (IDevice) | No hardware dependency during dashboard dev |
| 2 | AppSettings plain class, not record | `with` expressions invalid; direct mutation + Save() |
| 3 | JSONL source-of-truth | Append-only; CSV is ML artifact export |
| 4 | Feature-level sensor fusion | Right approach at prototype stage |
| 5 | CaptureStore singleton | All VMs subscribe to Selected via INPC |

## v3-specific decisions

_None yet._

# Architecture

## Layers

| Project | Responsibility |
|---|---|
| `FactoryPulse.Core` | Domain models (`TagDefinition`, `TagReading`, `Alarm`), abstractions (`ITagReader`, `IReadingSink`), alarm rules. No I/O. |
| `FactoryPulse.Simulator` | `FillingLineSimulator` — an `ITagReader` that produces realistic filling-line data on a 60s scenario. Standalone demo in `Program.cs`. |
| `FactoryPulse.Collector` | Console host: 1s loop, alarm evaluation with raise/clear tracking, CSV sink, console status line. |

## Why interfaces?

`ITagReader` is the seam where a real plant plugs in:

- **Now:** `FillingLineSimulator`
- **Real project (Oskon-style):** `OpcUaTagReader` reading a Siemens S7-1500 via OPC UA

Same for `IReadingSink`:

- **Phase 1:** `CsvReadingSink`
- **Phase 2:** SQL Server sink (EF Core, see `database/schema.sql`)

The collector loop and alarm engine depend only on the interfaces.

## Scenario (60 seconds, repeating)

| Time | State |
|---|---|
| 0–20s | Normal production |
| 20–35s | Tank overheats → warning, then critical alarm |
| 35–45s | Motor fault → line stopped, pressure collapses |
| 45–60s | Recovery → values normalise, alarms clear |

## Roadmap

- **Phase 2:** SQL Server sink + ASP.NET Core Web API (machines, alarms, work orders)
- **Phase 3:** Blazor dashboard + SignalR live updates, trend charts
- **Phase 4:** OEE calculation, downtime reasons, reports
- **Phase 5:** JWT auth + roles, Excel export

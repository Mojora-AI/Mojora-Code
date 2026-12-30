# Architecture — Mojora Code

**Scope:** conceptual documentation of the October 2026 implementation. Component labels describe design responsibilities, not a network topology or security audit.

## Component boundaries

| Layer | Responsibility | Documented technology |
|---|---|---|
| Workbench | Projects, planned changes, conversation and development tools; display of live run state | React, TypeScript, Vite, xterm, SignalR client |
| Application API | Session identity, API contracts, request validation, streamed/live application events | ASP.NET Core, SignalR |
| Application and domain | Project planning/revisions, sessions, proposals, coding runs, approvals, execution and policies | .NET 10 layered application |
| Infrastructure | Runtime adapters; project file and local Git access; controlled build/test/preview execution; backup and provider handling | .NET services; separately installed engineering tools |
| Persistence | Project state, plans and revisions, session and run records, identity, approvals and audit events | Entity Framework Core, SQLite |
| External runtimes | Model-backed coding tools configured for a run; local engineering tooling | Separately installed agent/tool runtimes |

## Typical workflow

1. A user creates a project and develops an initial description and structured plan.
2. The planning assistant can suggest changes; the user reviews and explicitly accepts or rejects them. Revision checks guard concurrent changes.
3. An approved coding task is handed to the chosen configured runtime as a bounded session/run. The application records its state and can display progress.
4. Development commands, tests and a run-specific preview are available through the workspace. Local Git operations help the engineer inspect changes and record a commit.
5. The engineer reviews results, unresolved findings and required approvals. A completed agent turn does not prove a feature is accepted.

## Trust and review boundaries

The web interface is not the final authority for a permission decision. Execution, identity, review and provider policy mechanisms reside on the application side. External runtimes are a distinct trust boundary; local data handling and permissions depend on configuration. The documented system was not fully accepted for public internet operation. This architecture is illustrative and does not expose implementation secrets, production endpoints, tokens or local machine paths.

# Mojora Code – Planning Core reference edition

Mojora Code was a historical experiment in orchestrating coding agents and project workflows. This separate, deliberately constrained reference edition contains **genuine original C# planning and state-rule code**, not the complete historical agent workbench. The original host was decommissioned in October 2026 and is not included or restarted by this edition.

## Included

- Structured planning state and edit operations: phases, work packages, sprints, requirements, decisions and conflict handling.
- Revision records and proposals; deterministic parsing of candidate proposal JSON (no model call).
- Markdown import and in-memory export of planning content.
- Pure workspace-mode and session-status transition rules.
- In-memory planning DTOs, a new package-free synthetic console example, and the original selected pure planning test source.

The original source namespaces and relative paths are intentionally preserved for provenance. New project files and the demonstration compile only the allowlisted pure logic.

## Deliberately excluded

There is no web application, server, real agent or model provider, API client, shell, terminal, project filesystem access, deployment, credentials, database, backups, Git integration, remote access or real user/project material. No provider executables, media, private operational documents or Git history are included. This is a safe reference subset, not a production-ready alternative to Claude Code, Codex or any other agent. The status/approval rules are in-memory examples, not a runtime enforcement mechanism.

## Run the synthetic demonstration

Requires the .NET 10 SDK. The reference library and demo have no third-party package dependencies.

```sh
dotnet run --project demo/Mojora.Code.Demo.csproj
```

This runs fixed, synthetic in-memory checks and does not start an agent, request network access, invoke a shell from the application or modify a project. An optional xUnit test project compiles the original selected planning tests; its development-only dependencies are declared separately.

```sh
dotnet test tests/Mojora.Code.Reference.Tests.csproj
```

## Verified scope

.NET 10 isolated compilation and the package-free synthetic console demonstration passed all 14 checks. The unchanged original selected xUnit PlanEngine test class passed 13/13 tests using the cached runner version 3.1.0; package restore used local cache only. No full web application, agent runtime, process, provider, live filesystem workflow, security enforcement or deployment was tested or is included.

## Rights and provenance

© 2026 Mojora AI / Mojtaba Akhundzadeh. The original Mojora-owned material in this Planning Core reference edition is licensed under [MIT](LICENSE). Third-party dependencies and platform components retain their own licenses. See COPYRIGHT.md and THIRD_PARTY_NOTICES.md.

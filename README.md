# Mojora Code

**An AI-assisted software engineering workspace — by Mojora AI.**

> Historical project showcase · original implementation snapshot: October 2026. The former production service was decommissioned on 26 October 2026. This is a historical project profile plus an independently checked, restricted **MIT Planning Core source reference**. It is not a downloadable full agent application, active service, or production-readiness claim.

## Open-source Planning Core

[Explore the genuine C# reference subset](source/README.md) · [MIT license](source/LICENSE). It includes deterministic project planning, in-memory state-transition rules and original unit tests, with no real provider, shell, terminal, project filesystem, network or host execution. All 14 synthetic checks and 13 original selected planning tests passed in isolation. This is a safe, reusable reference subset, not the complete historical workspace.

## Purpose

Mojora Code was designed as a unified workspace for planning software projects, coordinating coding-agent sessions and reviewing the work they produce. Instead of rebuilding the underlying language models or coding agents, it provides its own project, orchestration, execution, review and governance layer around separately configured agent runtimes.

The central idea is simple: project context, planning, coding, testing and human approval should belong to the same engineering workflow. A coding agent can assist the work; it does not replace the engineer's decision about what is ready to use.

## Selected implementation areas

- **Project Studio and planning:** create a project from an idea, maintain its structured plan, track work packages, decisions and revisions, review AI-generated proposals before accepting them, and export planning documents.
- **Agent workbench:** up to four project work areas with conversation history, session controls, selectable compatible runtimes, personas and tools for development work.
- **Development tools:** managed terminal, project files, search, local Git status/diffs/history/commits, controlled execution profiles, test and build jobs, and a preview of a development run.
- **Governance:** permission checks, explicit approval boundaries, audit records, provider configuration, cost controls and documented backup/restore mechanisms. These are engineering design features, not independently established security or compliance guarantees.
- **Session continuity:** persistence of project context, plans and agent sessions, with recovery and explicit safeguards against unintended duplicate dispatches.

## Architecture

![Mojora Code conceptual architecture](architecture.svg)

The documented implementation uses a React/TypeScript interface, Vite, SignalR for live application events and an embedded terminal component. The application backend is ASP.NET Core/.NET 10, organised into API, application, domain, contracts and infrastructure layers. Entity Framework Core and SQLite support local persistent state. Agent/runtime adapters and controlled execution profiles connect the workspace to separately installed tools. The source project includes Linux service/deployment templates and a macOS development guide; those operational materials are deliberately not included in this public showcase.

See [Architecture](ARCHITECTURE.md) for the conceptual component boundaries and workflow.

## Status and limitations

This case study describes the historical October 2026 implementation. Provider/workbench acceptance and final internet-operation acceptance were not complete according to the project's documents. Runtime capabilities and security boundaries depend on the installation and available tools; some Linux-specific sandbox/worker paths do not apply unchanged on macOS. No hosted instance is offered and no performance, security certification or autonomous delivery claims are made. Git operations in the documented Project Studio were local; the workbench did not offer direct GitHub publishing.

## Origin and rights

A Mojora AI project originally developed under the working title *Mojora Claude*. It integrates independently supplied coding-agent and engineering tools and is not their replacement, official distribution or affiliated product. Mentions of third-party names describe integrations only. Only the curated Planning Core reference source is distributed here. The original agent host, provider software, model weights, user content, private deployment configuration and credentials are excluded. See [Third-party acknowledgements](NOTICE.md).


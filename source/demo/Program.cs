using MojoraClaude.Application.ProjectStudio.Planning;
using MojoraClaude.Domain.ProjectStudio.Planning;
using MojoraClaude.Domain.Governance;
using MojoraClaude.Domain.Enums;
using MojoraClaude.Domain.Sessions;

// Synthetic in-memory demonstration. No providers, filesystem, network or command execution.
var now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
var checks = 0;
void Check(bool ok, string description) { if (!ok) throw new InvalidOperationException(description); Console.WriteLine("PASS: " + description); checks++; }
PlanOperation Phase(string id) => new() { Op = PlanOperation.AddElement, ElementId = id, Title = "Example phase", Kind = PlanElementKind.Phase };
var state = new PlanState();
var first = PlanEngine.Apply(state, [Phase("example-phase"), new PlanOperation { Op = PlanOperation.SetDraftSection, Key = "mvp", Text = "In-memory example only" }], 1, 2, "Example", now);
Check(first.IsApplied, "valid planning changes accepted");
Check(state.Elements.Count == 0, "original state unchanged");
Check(PlanEngine.Codes(first.State)["example-phase"] == "P1", "phase code");
var revised = PlanEngine.Apply(first.State, [new PlanOperation { Op = PlanOperation.SetDraftSection, Key = "mvp", Text = "Revision A" }], 2, 3, "Example", now);
Check(revised.IsApplied, "revision accepted");
var conflict = PlanEngine.Apply(revised.State, [new PlanOperation { Op = PlanOperation.SetDraftSection, Key = "mvp", Text = "Revision B" }], 2, 4, "Example", now);
Check(!conflict.IsApplied && conflict.Conflicts.Count == 1, "stale overlapping edit rejected");
Check(conflict.State.Draft.Sections["mvp"] == "Revision A", "conflict preserves accepted value");
var illegal = PlanEngine.Apply(revised.State, [new PlanOperation { Op = PlanOperation.AddElement, ElementId = "bad", Title = "Invalid sprint", Kind = PlanElementKind.Sprint }], 3, 4, "Example", now);
Check(!illegal.IsApplied, "invalid hierarchy rejected");
Check(PlanMarkdown.ProjectMarkdown(revised.State, "Example").Contains("Example"), "markdown generated as a string only");
Check(PlanProposalBuilder.ExtractJson("not a structured proposal") is null, "invalid untrusted model-like text rejected");
Check(PlanProposalBuilder.ExtractJson("{\"zusammenfassung\":\"Synthetic example\"}").HasValue, "valid synthetic JSON parsed locally");
Check(!WorkspaceModeTransitions.Evaluate(WorkspaceMode.ManualTest, WorkspaceMode.ReadOnly, true).IsAllowed, "mode change blocked during simulated activity");
Check(WorkspaceModeTransitions.Evaluate(WorkspaceMode.ManualTest, WorkspaceMode.ReadOnly, false).IsAllowed, "mode change allowed when simulated idle");
Check(SessionStatusRules.IsTransitionAllowed(SessionStatus.Created, SessionStatus.Starting), "simulated session transition allowed");
Check(!SessionStatusRules.IsTransitionAllowed(SessionStatus.Stopped, SessionStatus.Running), "terminal session transition rejected");
Console.WriteLine($"{checks} checks passed. No agent or external service was started.");

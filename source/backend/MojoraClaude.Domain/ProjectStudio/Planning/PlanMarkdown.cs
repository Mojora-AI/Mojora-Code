using System.Text;
using System.Text.RegularExpressions;

namespace MojoraClaude.Domain.ProjectStudio.Planning;

/// <summary>
/// Ausgaben des strukturierten Plans als Markdown: PROJECT.md (Entwurf),
/// PLAN.md (Detailplanung) und der vollstaendige Export. Immer aus dem Plan
/// erzeugt - keine zweite Datenquelle.
/// </summary>
public static partial class PlanMarkdown
{
    /// <summary>Der Entwurf als PROJECT.md.</summary>
    public static string ProjectMarkdown(PlanState state, string projectName)
    {
        var text = new StringBuilder().AppendLine($"# {projectName}").AppendLine();
        AppendDraft(text, state, "##");
        AppendRequirements(text, state, "##");
        return text.ToString().TrimEnd() + "\n";
    }

    /// <summary>Die Detailplanung als PLAN.md (fuer Coding Runs und die bestehenden Pruefungen).</summary>
    public static string PlanMarkdownFile(PlanState state, string projectName)
    {
        var text = new StringBuilder().AppendLine($"# Plan: {projectName}").AppendLine();
        AppendRequirements(text, state, "##");
        AppendStructure(text, state);
        AppendDecisions(text, state);
        return text.ToString().TrimEnd() + "\n";
    }

    /// <summary>Vollstaendiger Export: Entwurf, Detailplanung, offene Punkte, Entscheidungen.</summary>
    public static string Export(PlanState state, string projectName, int revision, IReadOnlyList<string> openProposals)
    {
        var text = new StringBuilder()
            .AppendLine($"# Projektplan: {projectName}")
            .AppendLine()
            .AppendLine($"Stand {revision} · Entwurf {(state.Draft.Confirmed ? "bestätigt" : "nicht bestätigt")}"
                        + $" · Planung {(state.Detail.WrittenToPlanMarkdownRevision == revision ? "bestätigt" : state.Detail.Started ? "in Arbeit" : "nicht begonnen")}")
            .AppendLine()
            .AppendLine("## Idee und Ziel")
            .AppendLine();
        AppendDraft(text, state, "###");
        AppendRequirements(text, state, "##");

        if (state.Detail.Started)
        {
            text.AppendLine("## Plan").AppendLine();
            AppendStructure(text, state, "###");
        }

        if (!string.IsNullOrWhiteSpace(state.ImportedPlanMarkdown))
        {
            text.AppendLine("## Bisheriger Plan (PLAN.md vor dem Planungsstudio)").AppendLine()
                .AppendLine(state.ImportedPlanMarkdown!.Trim()).AppendLine();
        }

        AppendOpenPoints(text, state, openProposals);
        AppendDecisions(text, state, "##", includeSuperseded: true);
        return text.ToString().TrimEnd() + "\n";
    }

    private static void AppendDraft(StringBuilder text, PlanState state, string level)
    {
        foreach (var (key, label) in DraftSections.All)
        {
            if (!state.Draft.Sections.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value)) continue;
            text.AppendLine($"{level} {label}").AppendLine().AppendLine(value.Trim()).AppendLine();
        }
    }

    private static void AppendRequirements(StringBuilder text, PlanState state, string level)
    {
        var codes = PlanEngine.RequirementCodes(state);
        var active = state.Requirements.Where(requirement => !requirement.Archived).OrderBy(requirement => requirement.Order).ToList();
        if (active.Count == 0) return;
        text.AppendLine($"{level} Anforderungen").AppendLine();
        foreach (var (scope, label) in RequirementValues.Scopes)
        {
            var group = active.Where(requirement => requirement.Scope == scope).ToList();
            if (group.Count == 0) continue;
            text.AppendLine($"**{char.ToUpperInvariant(label[0])}{label[1..]}**").AppendLine();
            foreach (var requirement in group)
            {
                text.AppendLine($"- {codes[requirement.Id]} {requirement.Title} ({RequirementValues.PriorityLabel(requirement.Priority)})");
                foreach (var (key, fieldLabel) in RequirementValues.Fields)
                    if (requirement.Fields.TryGetValue(key, out var value)) text.AppendLine($"  {fieldLabel}: {value.Trim().Replace("\n", "\n  ")}");
            }

            text.AppendLine();
        }
    }

    private static void AppendStructure(StringBuilder text, PlanState state, string level = "##")
    {
        var codes = PlanEngine.Codes(state);
        var requirementCodes = PlanEngine.RequirementCodes(state);
        var sub = level + "#";

        void Element(PlanElement element, string heading)
        {
            text.AppendLine($"{heading} {codes.GetValueOrDefault(element.Id)} {PlanElementFields.KindLabel(element.Kind)}: {element.Title}").AppendLine();
            if (element.ReviewReason is { } reason) text.AppendLine($"> Prüfhinweis: {reason}").AppendLine();
            var covered = element.RequirementIds.Select(id => requirementCodes.TryGetValue(id, out var code) ? code : null).OfType<string>().ToList();
            if (covered.Count > 0) text.AppendLine($"**Anforderungen:** {string.Join(", ", covered)}").AppendLine();
            foreach (var (key, label) in PlanElementFields.For(element.Kind))
            {
                if (!element.Fields.TryGetValue(key, out var value)) continue;
                text.AppendLine($"**{label}:**").AppendLine().AppendLine(value.Trim()).AppendLine();
            }

            foreach (var child in PlanEngine.ChildrenOf(state, element.Id).Where(child => !child.Archived))
                Element(child, heading.Length < 6 ? heading + "#" : heading);
        }

        var phases = PlanEngine.ChildrenOf(state, null).Where(element => !element.Archived && element.Kind == PlanElementKind.Phase).ToList();
        foreach (var phase in phases) Element(phase, level);

        var backlog = PlanEngine.ChildrenOf(state, null).Where(element => !element.Archived && element.Kind != PlanElementKind.Phase).ToList();
        if (backlog.Count > 0)
        {
            text.AppendLine($"{level} Backlog").AppendLine();
            foreach (var item in backlog) Element(item, sub);
        }

        if (phases.Count == 0 && backlog.Count == 0) text.AppendLine("_Noch keine Phasen, Arbeitspakete oder Sprints._").AppendLine();
    }

    private static void AppendOpenPoints(StringBuilder text, PlanState state, IReadOnlyList<string> openProposals)
    {
        var codes = PlanEngine.Codes(state);
        var lines = new List<string>();
        if (state.Draft.Sections.TryGetValue("offen", out var offen)) lines.Add($"- Entwurf: {offen.Trim().Replace("\n", "\n  ")}");
        foreach (var element in state.Elements.Where(element => !element.Archived).OrderBy(element => codes.GetValueOrDefault(element.Id), StringComparer.Ordinal))
        {
            var code = codes.GetValueOrDefault(element.Id);
            if (element.ReviewReason is { } reason) lines.Add($"- {code} {element.Title}: Prüfhinweis – {reason}");
            if (element.Fields.TryGetValue("offen", out var open)) lines.Add($"- {code} {element.Title}: {open.Trim().Replace("\n", "\n  ")}");
            if (element.Fields.TryGetValue("annahmen", out var annahmen)) lines.Add($"- {code} {element.Title} (Annahme): {annahmen.Trim().Replace("\n", "\n  ")}");
        }

        var requirementCodes = PlanEngine.RequirementCodes(state);
        foreach (var requirement in state.Requirements.Where(requirement => !requirement.Archived && requirement.Scope == RequirementValues.Mvp
                     && !state.Elements.Any(element => !element.Archived && element.RequirementIds.Contains(requirement.Id))))
            lines.Add($"- {requirementCodes[requirement.Id]} {requirement.Title}: im MVP, aber noch in keinem Arbeitspaket eingeplant");
        foreach (var requirement in state.Requirements.Where(requirement => !requirement.Archived && requirement.Scope == RequirementValues.Offen))
            lines.Add($"- {requirementCodes[requirement.Id]} {requirement.Title}: Umfang noch nicht entschieden");

        if (state.Detail.Started && state.Draft.LastChangedRevision > state.Detail.BasedOnDraftRevision)
            lines.Add("- Der Entwurf wurde nach Beginn der Detailplanung geändert; die Detailplanung ist darauf noch nicht geprüft.");
        foreach (var proposal in openProposals) lines.Add($"- Offener KI-Vorschlag (nicht bestätigt): {proposal}");

        text.AppendLine("## Offene Punkte").AppendLine();
        if (lines.Count == 0) text.AppendLine("_Keine._").AppendLine();
        else text.AppendLine(string.Join("\n", lines)).AppendLine();
    }

    private static void AppendDecisions(StringBuilder text, PlanState state, string level = "##", bool includeSuperseded = false)
    {
        var decisions = state.Decisions.Where(decision => includeSuperseded || decision.SupersededById is null).ToList();
        if (decisions.Count == 0 && !includeSuperseded) return;
        var codes = PlanEngine.Codes(state);
        text.AppendLine($"{level} Entscheidungen").AppendLine();
        if (decisions.Count == 0) text.AppendLine("_Keine._").AppendLine();
        foreach (var decision in decisions.OrderBy(decision => decision.DecidedAt))
        {
            var status = decision.SupersededById is not null ? " (ersetzt)" : string.Empty;
            text.AppendLine($"- **{decision.Text}**{status} – {decision.DecidedAt:dd.MM.yyyy HH:mm} UTC, {decision.DecidedBy}");
            if (decision.Reason is { } reason) text.AppendLine($"  Begründung: {reason.Replace("\n", "\n  ")}");
            var affected = decision.AffectedElementIds.Select(id => state.Elements.FirstOrDefault(element => element.Id == id))
                .OfType<PlanElement>().Select(element => $"{codes.GetValueOrDefault(element.Id) ?? "archiviert"} {element.Title}").ToList();
            if (affected.Count > 0) text.AppendLine($"  Betrifft: {string.Join(", ", affected)}");
            if (decision.AffectedRequirements is { } requirements) text.AppendLine($"  Anforderungen: {requirements}");
        }

        text.AppendLine();
    }

    /// <summary>
    /// Uebernahme einer vorhandenen PROJECT.md in die Abschnitte des Entwurfs:
    /// Ueberschriften werden zugeordnet, nicht zuordenbare Teile landen mit
    /// ihrer Ueberschrift unter "Anforderungen". Nichts geht verloren.
    /// </summary>
    public static Dictionary<string, string> ImportProjectMarkdown(string? markdown)
    {
        var sections = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(markdown)) return sections;

        string? heading = null;
        var body = new StringBuilder();

        void Flush()
        {
            var content = body.ToString().Trim();
            body.Clear();
            if (content.Length == 0 && heading is null) return;
            var key = heading is null ? "problem" : Map(heading);
            var entry = key is null ? $"### {heading}\n\n{content}".Trim() : content;
            if (entry.Length == 0) return;
            var target = key ?? "anforderungen";
            sections[target] = sections.TryGetValue(target, out var existing) ? existing + "\n\n" + entry : entry;
        }

        foreach (var line in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            if (HeadingOne().IsMatch(line)) continue;
            var match = SubHeading().Match(line);
            if (match.Success)
            {
                Flush();
                heading = match.Groups[1].Value.Trim();
                continue;
            }

            body.AppendLine(line);
        }

        Flush();
        return sections;
    }

    private static string? Map(string heading)
    {
        var h = heading.ToLowerInvariant();
        if (h.Contains("mvp")) return "mvp";
        if (h.Contains("ausschl") || h.Contains("nicht im umfang") || h.Contains("nicht-ziel") || h.Contains("out of scope")) return "ausschluesse";
        if (h.Contains("zielgruppe") || h.Contains("nutzer") || h.Contains("nutzung") || h.Contains("anwender")) return "zielgruppe";
        if (h.Contains("risik") || h.Contains("machbar")) return "risiken";
        if (h.Contains("offen") || h.Contains("frage") || h.Contains("annahme")) return "offen";
        if (h.Contains("nutzen") || h.Contains("abgrenz") || h.Contains("mehrwert")) return "nutzen";
        if (h.Contains("anforderung") || h.Contains("funktion") || h.Contains("umfang") || h.Contains("feature")) return "anforderungen";
        if (h.Contains("ziel") || h.Contains("problem") || h.Contains("zweck") || h.Contains("idee") || h.Contains("überblick") || h.Contains("ueberblick")) return "problem";
        return null;
    }

    [GeneratedRegex(@"^#\s+\S")]
    private static partial Regex HeadingOne();

    [GeneratedRegex(@"^#{2,6}\s+(.+)$")]
    private static partial Regex SubHeading();
}

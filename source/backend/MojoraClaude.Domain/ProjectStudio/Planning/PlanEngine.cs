using System.Text.Json;

namespace MojoraClaude.Domain.ProjectStudio.Planning;

/// <summary>Eine Aenderung am Plan - von Hand oder aus einem angenommenen KI-Vorschlag.</summary>
public sealed record PlanOperation
{
    public const string SetDraftSection = "setDraftSection";
    public const string AddElement = "addElement";
    public const string UpdateElement = "updateElement";
    public const string MoveElement = "moveElement";
    public const string ArchiveElement = "archiveElement";
    public const string RestoreElement = "restoreElement";
    public const string SetReview = "setReview";
    public const string ClearReview = "clearReview";
    public const string AddDecision = "addDecision";
    public const string UpdateDecision = "updateDecision";
    public const string AcknowledgeDraftChanges = "acknowledgeDraftChanges";
    public const string AddRequirement = "addRequirement";
    public const string UpdateRequirement = "updateRequirement";
    public const string MoveRequirement = "moveRequirement";
    public const string ArchiveRequirement = "archiveRequirement";
    public const string RestoreRequirement = "restoreRequirement";
    public const string SetElementRequirements = "setElementRequirements";

    public string Op { get; init; } = string.Empty;

    /// <summary>Entwurfsabschnitt.</summary>
    public string? Key { get; init; }

    public string? Text { get; init; }

    public string? ElementId { get; init; }

    public PlanElementKind? Kind { get; init; }

    public string? ParentId { get; init; }

    /// <summary>Position unter den Geschwistern; ohne Angabe ans Ende.</summary>
    public int? Index { get; init; }

    public string? Title { get; init; }

    /// <summary>Nur die genannten Felder; ein leerer Text loescht das Feld.</summary>
    public Dictionary<string, string?>? Fields { get; init; }

    public string? Reason { get; init; }

    public string? DecisionId { get; init; }

    public List<string>? AffectedElementIds { get; init; }

    public string? AffectedRequirements { get; init; }

    public string? SupersedesId { get; init; }

    /// <summary>Anforderung: Kennung (bei Aenderungen an einer Anforderung in <see cref="ElementId"/>).</summary>
    public string? Priority { get; init; }

    /// <summary>Anforderung: mvp, spaeter oder offen.</summary>
    public string? Scope { get; init; }

    /// <summary>Arbeitspaket/Sprint: die abgedeckten Anforderungen.</summary>
    public List<string>? RequirementIds { get; init; }

    /// <summary>Ausdruecklich ueber eine zwischenzeitliche Aenderung hinweg speichern.</summary>
    public bool Force { get; init; }
}

/// <summary>Ein Teil des Plans, das seit der Basis von jemand anderem geaendert wurde.</summary>
public sealed record PlanConflict(string Target, string Label, string? Theirs, string? Mine);

/// <summary>Eine Aenderung in Worten: was, vorher, nachher - ohne interne Kennungen.</summary>
public sealed record PlanChange(string Bereich, string? Vorher, string? Nachher);

public sealed record PlanApplyResult(PlanState State, IReadOnlyList<PlanConflict> Conflicts, string? Error)
{
    public bool IsApplied => Error is null && Conflicts.Count == 0;
}

/// <summary>
/// Die fachlichen Regeln des Planungsstudios - rein, ohne Datenbank.
/// <list type="bullet">
///   <item>Hierarchie: Phase → Arbeitspaket → Sprint; Arbeitspakete ohne Phase = Backlog;
///         Sprints an Phase oder Arbeitspaket.</item>
///   <item>Konflikt: Ein Teil, das nach der Basisrevision geaendert wurde, wird nicht still
///         ueberschrieben - ausser ausdruecklich (<see cref="PlanOperation.Force"/>).</item>
///   <item>Ein geaenderter, bestaetigter Entwurf gilt nicht mehr als bestaetigt; hat die
///         Detailplanung begonnen, bekommt sie einen Pruefhinweis.</item>
/// </list>
/// </summary>
public static class PlanEngine
{
    public const int MaxTextLength = 20_000;
    public const int MaxTitleLength = 300;
    public const int MaxElements = 500;
    public const int MaxDecisions = 300;
    public const int MaxRequirements = 400;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static PlanState Clone(PlanState state) =>
        JsonSerializer.Deserialize<PlanState>(JsonSerializer.Serialize(state, Json), Json)!;

    public static string NewId(string prefix) => prefix + Guid.NewGuid().ToString("N")[..10];

    public static PlanApplyResult Apply(
        PlanState current, IReadOnlyList<PlanOperation> operations, int baseRevision, int newRevision,
        string actor, DateTime now)
    {
        if (operations.Count == 0)
        {
            return new(current, [], "Es gibt keine Änderung zu speichern.");
        }

        var state = Clone(current);
        var conflicts = new List<PlanConflict>();

        foreach (var operation in operations)
        {
            var error = ApplyOne(state, current, operation, baseRevision, newRevision, actor, now, conflicts);
            if (error is not null)
            {
                return new(current, [], error);
            }
        }

        if (conflicts.Count > 0)
        {
            return new(current, conflicts, null);
        }

        if (state.Elements.Count > MaxElements)
        {
            return new(current, [], $"Ein Plan hat höchstens {MaxElements} Elemente.");
        }

        if (state.Decisions.Count > MaxDecisions)
        {
            return new(current, [], $"Ein Plan hat höchstens {MaxDecisions} Entscheidungen.");
        }

        if (state.Requirements.Count > MaxRequirements)
        {
            return new(current, [], $"Ein Plan hat höchstens {MaxRequirements} Anforderungen.");
        }

        Renumber(state);
        return new(state, [], null);
    }

    private static string? ApplyOne(
        PlanState state, PlanState original, PlanOperation operation, int baseRevision, int newRevision,
        string actor, DateTime now, List<PlanConflict> conflicts)
    {
        switch (operation.Op)
        {
            case PlanOperation.SetDraftSection:
            {
                if (operation.Key is not { } key || !DraftSections.IsKnown(key))
                {
                    return "Unbekannter Abschnitt des Entwurfs.";
                }

                var text = Normalize(operation.Text);
                if (text.Length > MaxTextLength)
                {
                    return $"Ein Abschnitt darf höchstens {MaxTextLength} Zeichen lang sein.";
                }

                if (!operation.Force && original.Draft.SectionRevisions.TryGetValue(key, out var changed) && changed > baseRevision)
                {
                    conflicts.Add(new($"draft:{key}", $"Entwurf · {DraftSections.LabelOf(key)}",
                        original.Draft.Sections.GetValueOrDefault(key), text));
                    return null;
                }

                var before = state.Draft.Sections.GetValueOrDefault(key) ?? string.Empty;
                if (before == text)
                {
                    return null;
                }

                if (text.Length == 0) state.Draft.Sections.Remove(key);
                else state.Draft.Sections[key] = text;
                state.Draft.SectionRevisions[key] = newRevision;
                state.Draft.LastChangedRevision = newRevision;
                state.Draft.Confirmed = false;
                return null;
            }

            case PlanOperation.AddElement:
            {
                if (operation.Kind is not { } kind)
                {
                    return "Die Art des neuen Elements fehlt.";
                }

                var id = string.IsNullOrWhiteSpace(operation.ElementId) ? NewId("e") : operation.ElementId!;
                if (state.Elements.Any(element => element.Id == id))
                {
                    return "Dieses Element gibt es bereits.";
                }

                if (ParentError(state, kind, operation.ParentId) is { } parentError)
                {
                    return parentError;
                }

                var title = Normalize(operation.Title);
                if (title.Length == 0) title = $"Neue{(kind == PlanElementKind.Phase ? "" : "s")} {PlanElementFields.KindLabel(kind)}";
                if (title.Length > MaxTitleLength) return $"Ein Titel darf höchstens {MaxTitleLength} Zeichen lang sein.";

                var element = new PlanElement
                {
                    Id = id,
                    Kind = kind,
                    ParentId = string.IsNullOrWhiteSpace(operation.ParentId) ? null : operation.ParentId,
                    Title = title,
                    LastChangedRevision = newRevision
                };

                if (SetFields(element, operation.Fields) is { } fieldError)
                {
                    return fieldError;
                }

                if (operation.RequirementIds is { Count: > 0 } && LinkError(state, element, operation.RequirementIds) is { } linkError)
                {
                    return linkError;
                }

                Insert(state, element, operation.Index);
                return null;
            }

            case PlanOperation.SetElementRequirements:
            {
                var element = state.Elements.FirstOrDefault(candidate => candidate.Id == operation.ElementId);
                if (element is null) return "Dieses Element gibt es nicht mehr.";
                if (ConflictOn(original, element.Id, baseRevision, operation) is { } conflict)
                {
                    conflicts.Add(conflict with { Mine = "Anforderungen neu zugeordnet" });
                    return null;
                }

                if (LinkError(state, element, operation.RequirementIds ?? []) is { } linkError) return linkError;
                element.LastChangedRevision = newRevision;
                return null;
            }

            case PlanOperation.AddRequirement:
            {
                var id = string.IsNullOrWhiteSpace(operation.ElementId) ? NewId("r") : operation.ElementId!;
                if (state.Requirements.Any(requirement => requirement.Id == id)) return "Diese Anforderung gibt es bereits.";
                var title = Normalize(operation.Title);
                if (title.Length == 0) title = "Neue Anforderung";
                if (title.Length > MaxTitleLength) return $"Ein Titel darf höchstens {MaxTitleLength} Zeichen lang sein.";

                var requirement = new PlanRequirement
                {
                    Id = id,
                    Title = title,
                    Priority = RequirementValues.NormalizePriority(operation.Priority) ?? RequirementValues.Soll,
                    Scope = RequirementValues.NormalizeScope(operation.Scope) ?? RequirementValues.Offen,
                    LastChangedRevision = newRevision
                };
                if (SetRequirementFields(requirement, operation.Fields) is { } fieldError) return fieldError;

                var active = state.Requirements.OrderBy(candidate => candidate.Order).ToList();
                active.Insert(operation.Index is { } wanted ? Math.Clamp(wanted, 0, active.Count) : active.Count, requirement);
                for (var i = 0; i < active.Count; i++) active[i].Order = i;
                state.Requirements.Add(requirement);
                return null;
            }

            case PlanOperation.UpdateRequirement:
            case PlanOperation.MoveRequirement:
            case PlanOperation.ArchiveRequirement:
            case PlanOperation.RestoreRequirement:
            {
                var requirement = state.Requirements.FirstOrDefault(candidate => candidate.Id == operation.ElementId);
                if (requirement is null) return "Diese Anforderung gibt es nicht mehr.";
                var before = original.Requirements.FirstOrDefault(candidate => candidate.Id == requirement.Id);
                if (!operation.Force && before is not null && before.LastChangedRevision > baseRevision)
                {
                    conflicts.Add(new($"requirement:{requirement.Id}", $"Anforderung „{Shorten(before.Title)}“", SummarizeRequirement(before),
                        operation.Op == PlanOperation.UpdateRequirement ? DescribeRequirement(operation) : OperationWord(operation.Op)));
                    return null;
                }

                var oldSummary = SummarizeRequirement(requirement);
                switch (operation.Op)
                {
                    case PlanOperation.UpdateRequirement:
                        if (operation.Title is not null)
                        {
                            var title = Normalize(operation.Title);
                            if (title.Length == 0) return "Eine Anforderung braucht einen Titel.";
                            if (title.Length > MaxTitleLength) return $"Ein Titel darf höchstens {MaxTitleLength} Zeichen lang sein.";
                            requirement.Title = title;
                        }

                        if (operation.Priority is not null)
                        {
                            if (RequirementValues.NormalizePriority(operation.Priority) is not { } priority) return "Unbekannte Priorität.";
                            requirement.Priority = priority;
                        }
                        if (operation.Scope is not null)
                        {
                            if (RequirementValues.NormalizeScope(operation.Scope) is not { } scope) return "Unbekannter Umfang.";
                            requirement.Scope = scope;
                        }

                        if (SetRequirementFields(requirement, operation.Fields) is { } fieldError) return fieldError;
                        break;

                    case PlanOperation.MoveRequirement:
                    {
                        var ordered = state.Requirements.OrderBy(candidate => candidate.Order).Where(candidate => candidate.Id != requirement.Id).ToList();
                        ordered.Insert(Math.Clamp(operation.Index ?? ordered.Count, 0, ordered.Count), requirement);
                        for (var i = 0; i < ordered.Count; i++) ordered[i].Order = i;
                        break;
                    }

                    default:
                        requirement.Archived = operation.Op == PlanOperation.ArchiveRequirement;
                        break;
                }

                requirement.LastChangedRevision = newRevision;

                // Was sich an einer Anforderung inhaltlich aendert, betrifft die Teile des Plans,
                // die sie abdecken: sie werden zur Pruefung markiert - ein Hinweis, keine Aenderung.
                if (operation.Op != PlanOperation.MoveRequirement && SummarizeRequirement(requirement) != oldSummary)
                {
                    var code = RequirementCodes(original).GetValueOrDefault(requirement.Id) ?? "Anforderung";
                    var what = operation.Op switch
                    {
                        PlanOperation.ArchiveRequirement => "wurde verworfen",
                        PlanOperation.RestoreRequirement => "gilt wieder",
                        _ => "wurde geändert"
                    };
                    foreach (var element in state.Elements.Where(element => !element.Archived && element.RequirementIds.Contains(requirement.Id)))
                        element.ReviewReason = $"Anforderung {code} „{Shorten(requirement.Title)}“ {what} – bitte prüfen, ob dieser Teil noch passt.";
                }

                return null;
            }

            case PlanOperation.UpdateElement:
            {
                var element = state.Elements.FirstOrDefault(candidate => candidate.Id == operation.ElementId);
                if (element is null) return "Dieses Element gibt es nicht mehr.";
                if (ConflictOn(original, element.Id, baseRevision, operation) is { } conflict)
                {
                    conflicts.Add(conflict with { Mine = Describe(operation) });
                    return null;
                }

                if (operation.Title is not null)
                {
                    var title = Normalize(operation.Title);
                    if (title.Length == 0) return "Ein Element braucht einen Titel.";
                    if (title.Length > MaxTitleLength) return $"Ein Titel darf höchstens {MaxTitleLength} Zeichen lang sein.";
                    element.Title = title;
                }

                if (SetFields(element, operation.Fields) is { } fieldError) return fieldError;
                element.LastChangedRevision = newRevision;
                return null;
            }

            case PlanOperation.MoveElement:
            {
                var element = state.Elements.FirstOrDefault(candidate => candidate.Id == operation.ElementId);
                if (element is null) return "Dieses Element gibt es nicht mehr.";
                if (ConflictOn(original, element.Id, baseRevision, operation) is { } conflict)
                {
                    conflicts.Add(conflict with { Mine = "verschoben" });
                    return null;
                }

                var parent = string.IsNullOrWhiteSpace(operation.ParentId) ? null : operation.ParentId;
                if (ParentError(state, element.Kind, parent) is { } parentError) return parentError;
                if (parent is not null && IsDescendant(state, parent, element.Id)) return "Ein Element kann nicht unter sich selbst verschoben werden.";

                state.Elements.Remove(element);
                element.ParentId = parent;
                element.LastChangedRevision = newRevision;
                Insert(state, element, operation.Index);
                return null;
            }

            case PlanOperation.ArchiveElement:
            case PlanOperation.RestoreElement:
            {
                var element = state.Elements.FirstOrDefault(candidate => candidate.Id == operation.ElementId);
                if (element is null) return "Dieses Element gibt es nicht mehr.";
                if (ConflictOn(original, element.Id, baseRevision, operation) is { } conflict)
                {
                    conflicts.Add(conflict with { Mine = operation.Op == PlanOperation.ArchiveElement ? "archiviert" : "wiederhergestellt" });
                    return null;
                }

                var archive = operation.Op == PlanOperation.ArchiveElement;
                if (!archive && element.ParentId is { } parentId
                    && state.Elements.FirstOrDefault(candidate => candidate.Id == parentId) is { Archived: true })
                {
                    return "Das übergeordnete Element ist archiviert - bitte zuerst dieses wiederherstellen.";
                }

                // Archivieren nimmt die Unterelemente mit; Wiederherstellen nur das Element selbst.
                foreach (var target in archive ? WithDescendants(state, element.Id) : [element])
                {
                    target.Archived = archive;
                    target.LastChangedRevision = newRevision;
                }

                return null;
            }

            case PlanOperation.SetReview:
            case PlanOperation.ClearReview:
            {
                var element = state.Elements.FirstOrDefault(candidate => candidate.Id == operation.ElementId);
                if (element is null) return "Dieses Element gibt es nicht mehr.";
                element.ReviewReason = operation.Op == PlanOperation.SetReview
                    ? Normalize(operation.Reason) is { Length: > 0 } reason ? reason : "Überprüfung empfohlen"
                    : null;
                element.LastChangedRevision = newRevision;
                return null;
            }

            case PlanOperation.AcknowledgeDraftChanges:
                state.Detail.BasedOnDraftRevision = state.Draft.LastChangedRevision;
                return null;

            case PlanOperation.AddDecision:
            {
                var text = Normalize(operation.Text);
                if (text.Length == 0) return "Eine Entscheidung braucht einen Text.";
                if (text.Length > MaxTextLength) return $"Eine Entscheidung darf höchstens {MaxTextLength} Zeichen lang sein.";

                var decision = new PlanDecision
                {
                    Id = string.IsNullOrWhiteSpace(operation.DecisionId) ? NewId("d") : operation.DecisionId!,
                    Text = text,
                    Reason = Normalize(operation.Reason) is { Length: > 0 } reason ? reason : null,
                    AffectedElementIds = (operation.AffectedElementIds ?? []).Where(id => state.Elements.Any(e => e.Id == id)).Distinct().ToList(),
                    AffectedRequirements = Normalize(operation.AffectedRequirements) is { Length: > 0 } requirements ? requirements : null,
                    DecidedAt = now,
                    DecidedBy = actor,
                    LastChangedRevision = newRevision
                };

                if (operation.SupersedesId is { } supersedes)
                {
                    var earlier = state.Decisions.FirstOrDefault(candidate => candidate.Id == supersedes);
                    if (earlier is null) return "Die ersetzte Entscheidung gibt es nicht.";
                    if (earlier.SupersededById is not null) return "Diese Entscheidung wurde bereits ersetzt.";
                    earlier.SupersededById = decision.Id;
                    earlier.LastChangedRevision = newRevision;
                    decision.SupersedesId = supersedes;
                }

                state.Decisions.Add(decision);
                return null;
            }

            case PlanOperation.UpdateDecision:
            {
                var decision = state.Decisions.FirstOrDefault(candidate => candidate.Id == operation.DecisionId);
                if (decision is null) return "Diese Entscheidung gibt es nicht.";
                var originalDecision = original.Decisions.FirstOrDefault(candidate => candidate.Id == decision.Id);
                if (!operation.Force && originalDecision is not null && originalDecision.LastChangedRevision > baseRevision)
                {
                    conflicts.Add(new($"decision:{decision.Id}", $"Entscheidung „{Shorten(decision.Text)}“", decision.Text, operation.Text));
                    return null;
                }

                if (operation.Text is not null)
                {
                    var text = Normalize(operation.Text);
                    if (text.Length == 0) return "Eine Entscheidung braucht einen Text.";
                    decision.Text = text;
                }

                if (operation.Reason is not null) decision.Reason = Normalize(operation.Reason) is { Length: > 0 } reason ? reason : null;
                if (operation.AffectedElementIds is not null)
                    decision.AffectedElementIds = operation.AffectedElementIds.Where(id => state.Elements.Any(e => e.Id == id)).Distinct().ToList();
                if (operation.AffectedRequirements is not null)
                    decision.AffectedRequirements = Normalize(operation.AffectedRequirements) is { Length: > 0 } requirements ? requirements : null;
                decision.LastChangedRevision = newRevision;
                return null;
            }

            default:
                return "Unbekannte Änderung.";
        }
    }

    private static PlanConflict? ConflictOn(PlanState original, string elementId, int baseRevision, PlanOperation operation)
    {
        if (operation.Force) return null;
        var before = original.Elements.FirstOrDefault(candidate => candidate.Id == elementId);
        return before is not null && before.LastChangedRevision > baseRevision
            ? new PlanConflict($"element:{elementId}", ElementLabel(original, before), Summarize(before), null)
            : null;
    }

    private static string? ParentError(PlanState state, PlanElementKind kind, string? parentId)
    {
        var parent = string.IsNullOrWhiteSpace(parentId) ? null : state.Elements.FirstOrDefault(candidate => candidate.Id == parentId);
        if (!string.IsNullOrWhiteSpace(parentId) && parent is null) return "Das übergeordnete Element gibt es nicht.";
        if (parent is { Archived: true }) return "Unter ein archiviertes Element kann nichts gelegt werden.";

        return kind switch
        {
            PlanElementKind.Phase when parent is not null => "Eine Phase steht immer auf oberster Ebene.",
            PlanElementKind.Arbeitspaket when parent is not null && parent.Kind != PlanElementKind.Phase =>
                "Ein Arbeitspaket gehört zu einer Phase oder in den Backlog.",
            PlanElementKind.Sprint when parent is null => "Ein Sprint gehört zu einer Phase oder einem Arbeitspaket.",
            PlanElementKind.Sprint when parent.Kind == PlanElementKind.Sprint => "Ein Sprint gehört zu einer Phase oder einem Arbeitspaket.",
            _ => null
        };
    }

    private static string? SetFields(PlanElement element, Dictionary<string, string?>? fields)
    {
        if (fields is null) return null;
        foreach (var (key, value) in fields)
        {
            if (!PlanElementFields.IsKnown(element.Kind, key)) return $"Das Feld „{key}“ gibt es bei {PlanElementFields.KindLabel(element.Kind)} nicht.";
            var text = Normalize(value);
            if (text.Length > MaxTextLength) return $"Ein Feld darf höchstens {MaxTextLength} Zeichen lang sein.";
            if (text.Length == 0) element.Fields.Remove(key);
            else element.Fields[key] = text;
        }

        return null;
    }

    private static string? LinkError(PlanState state, PlanElement element, IReadOnlyList<string> requirementIds)
    {
        var ids = requirementIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        if (ids.Count > 0 && element.Kind == PlanElementKind.Phase) return "Anforderungen ordnen Sie Arbeitspaketen und Sprints zu, nicht Phasen.";
        if (ids.FirstOrDefault(id => state.Requirements.All(requirement => requirement.Id != id)) is { } unknown)
            return "Eine der zugeordneten Anforderungen gibt es nicht.";
        element.RequirementIds = ids;
        return null;
    }

    private static string? SetRequirementFields(PlanRequirement requirement, Dictionary<string, string?>? fields)
    {
        if (fields is null) return null;
        foreach (var (key, value) in fields)
        {
            if (!RequirementValues.IsKnownField(key)) return $"Das Feld „{key}“ gibt es bei Anforderungen nicht.";
            var text = Normalize(value);
            if (text.Length > MaxTextLength) return $"Ein Feld darf höchstens {MaxTextLength} Zeichen lang sein.";
            if (text.Length == 0) requirement.Fields.Remove(key);
            else requirement.Fields[key] = text;
        }

        return null;
    }

    /// <summary>Lesbare Kennungen der Anforderungen: R1, R2 … in ihrer Reihenfolge, ohne verworfene.</summary>
    public static Dictionary<string, string> RequirementCodes(PlanState state)
    {
        var codes = new Dictionary<string, string>(StringComparer.Ordinal);
        var i = 0;
        foreach (var requirement in state.Requirements.Where(requirement => !requirement.Archived).OrderBy(requirement => requirement.Order))
            codes[requirement.Id] = $"R{++i}";
        return codes;
    }

    public static string SummarizeRequirement(PlanRequirement requirement)
    {
        var parts = new List<string>
        {
            requirement.Title,
            $"{RequirementValues.PriorityLabel(requirement.Priority)} · {RequirementValues.ScopeLabel(requirement.Scope)}"
        };
        foreach (var (key, label) in RequirementValues.Fields)
            if (requirement.Fields.TryGetValue(key, out var value)) parts.Add($"{label}: {value}");
        if (requirement.Archived) parts.Add("verworfen");
        return string.Join("\n", parts);
    }

    private static string DescribeRequirement(PlanOperation operation)
    {
        var parts = new List<string>();
        if (operation.Title is not null) parts.Add(operation.Title);
        if (operation.Priority is not null) parts.Add($"Priorität: {RequirementValues.PriorityLabel(RequirementValues.NormalizePriority(operation.Priority) ?? operation.Priority)}");
        if (operation.Scope is not null) parts.Add($"Umfang: {RequirementValues.ScopeLabel(RequirementValues.NormalizeScope(operation.Scope) ?? operation.Scope)}");
        if (operation.Fields is not null) parts.AddRange(operation.Fields.Select(field => $"{RequirementValues.FieldLabel(field.Key)}: {field.Value}"));
        return string.Join("\n", parts);
    }

    private static string OperationWord(string op) => op switch
    {
        PlanOperation.ArchiveRequirement => "verworfen",
        PlanOperation.RestoreRequirement => "wiederhergestellt",
        _ => "verschoben"
    };

    private static void Insert(PlanState state, PlanElement element, int? index)
    {
        var siblings = state.Elements.Where(candidate => candidate.ParentId == element.ParentId).OrderBy(candidate => candidate.Order).ToList();
        var position = index is { } wanted ? Math.Clamp(wanted, 0, siblings.Count) : siblings.Count;
        siblings.Insert(position, element);
        for (var i = 0; i < siblings.Count; i++) siblings[i].Order = i;
        state.Elements.Add(element);
    }

    private static void Renumber(PlanState state)
    {
        var order = 0;
        foreach (var requirement in state.Requirements.OrderBy(requirement => requirement.Order).ToList()) requirement.Order = order++;

        foreach (var group in state.Elements.GroupBy(element => element.ParentId))
        {
            var i = 0;
            foreach (var element in group.OrderBy(element => element.Order)) element.Order = i++;
        }
    }

    private static bool IsDescendant(PlanState state, string candidateId, string ancestorId)
    {
        var current = state.Elements.FirstOrDefault(element => element.Id == candidateId);
        while (current is not null)
        {
            if (current.Id == ancestorId) return true;
            current = current.ParentId is null ? null : state.Elements.FirstOrDefault(element => element.Id == current.ParentId);
        }

        return false;
    }

    public static IEnumerable<PlanElement> WithDescendants(PlanState state, string id)
    {
        var root = state.Elements.FirstOrDefault(element => element.Id == id);
        if (root is null) yield break;
        yield return root;
        foreach (var child in state.Elements.Where(element => element.ParentId == id).ToList())
            foreach (var nested in WithDescendants(state, child.Id))
                yield return nested;
    }

    public static IEnumerable<PlanElement> ChildrenOf(PlanState state, string? parentId) =>
        state.Elements.Where(element => element.ParentId == parentId).OrderBy(element => element.Order);

    /// <summary>
    /// Verstaendliche Kennungen statt interner IDs: P1, P1.A2, P1.A2.S1, P1.S1, B1 (Backlog),
    /// B1.S1. Archivierte Elemente zaehlen nicht mit.
    /// </summary>
    public static Dictionary<string, string> Codes(PlanState state)
    {
        var codes = new Dictionary<string, string>(StringComparer.Ordinal);

        void Walk(string? parentId, string prefix)
        {
            int phase = 0, paket = 0, sprint = 0;
            foreach (var element in ChildrenOf(state, parentId).Where(element => !element.Archived))
            {
                var code = element.Kind switch
                {
                    PlanElementKind.Phase => $"P{++phase}",
                    PlanElementKind.Arbeitspaket when parentId is null => $"B{++paket}",
                    PlanElementKind.Arbeitspaket => $"{prefix}A{++paket}",
                    _ => $"{prefix}S{++sprint}"
                };
                codes[element.Id] = code;
                Walk(element.Id, code + ".");
            }
        }

        Walk(null, string.Empty);
        return codes;
    }

    public static string ElementLabel(PlanState state, PlanElement element) =>
        $"{PlanElementFields.KindLabel(element.Kind)} „{Shorten(element.Title)}“";

    /// <summary>Beschreibt in Worten, was sich zwischen zwei Staenden geaendert hat.</summary>
    public static IReadOnlyList<PlanChange> Diff(PlanState before, PlanState after)
    {
        var changes = new List<PlanChange>();

        foreach (var (key, label) in DraftSections.All)
        {
            var old = before.Draft.Sections.GetValueOrDefault(key);
            var neu = after.Draft.Sections.GetValueOrDefault(key);
            if (old != neu) changes.Add(new($"Entwurf · {label}", old, neu));
        }

        if (before.Draft.Confirmed != after.Draft.Confirmed && after.Draft.Confirmed)
            changes.Add(new("Entwurf", "nicht bestätigt", "bestätigt"));
        if (before.Detail.Started != after.Detail.Started)
            changes.Add(new("Detailplanung", before.Detail.Started ? "begonnen" : "nicht begonnen", after.Detail.Started ? "begonnen" : "nicht begonnen"));
        if (before.Detail.BasedOnDraftRevision != after.Detail.BasedOnDraftRevision && before.Detail.Started)
            changes.Add(new("Detailplanung", "Entwurfsänderung nicht geprüft", "Entwurfsänderung als geprüft markiert"));

        var oldElements = before.Elements.ToDictionary(element => element.Id);
        var newElements = after.Elements.ToDictionary(element => element.Id);

        foreach (var element in after.Elements.Where(element => !oldElements.ContainsKey(element.Id)))
            changes.Add(new($"{ElementLabel(after, element)} hinzugefügt", null, Summarize(element)));

        foreach (var element in before.Elements.Where(element => !newElements.ContainsKey(element.Id)))
            changes.Add(new($"{ElementLabel(before, element)} entfernt", Summarize(element), null));

        foreach (var neu in after.Elements)
        {
            if (!oldElements.TryGetValue(neu.Id, out var old)) continue;
            var label = ElementLabel(after, neu);
            if (old.Title != neu.Title) changes.Add(new($"{PlanElementFields.KindLabel(neu.Kind)} · Titel", old.Title, neu.Title));
            foreach (var (key, fieldLabel) in PlanElementFields.For(neu.Kind))
            {
                var a = old.Fields.GetValueOrDefault(key);
                var b = neu.Fields.GetValueOrDefault(key);
                if (a != b) changes.Add(new($"{label} · {fieldLabel}", a, b));
            }

            if (old.ParentId != neu.ParentId)
                changes.Add(new($"{label} verschoben", ParentLabel(before, old.ParentId), ParentLabel(after, neu.ParentId)));

            if (old.Archived != neu.Archived) changes.Add(new(label, old.Archived ? "archiviert" : "aktiv", neu.Archived ? "archiviert" : "aktiv"));
            if (old.ReviewReason != neu.ReviewReason) changes.Add(new($"{label} · Prüfhinweis", old.ReviewReason, neu.ReviewReason));
            if (!old.RequirementIds.SequenceEqual(neu.RequirementIds))
                changes.Add(new($"{label} · Anforderungen", RequirementList(before, old.RequirementIds), RequirementList(after, neu.RequirementIds)));
        }

        // Reihenfolge je Ebene - nur die Elemente, die vorher und nachher dort stehen.
        foreach (var parentId in after.Elements.Select(element => element.ParentId).Distinct())
        {
            var vorher = ChildrenOf(before, parentId).Select(element => element.Id).Where(id => newElements.TryGetValue(id, out var e) && e.ParentId == parentId).ToList();
            var nachher = ChildrenOf(after, parentId).Select(element => element.Id).Where(id => oldElements.TryGetValue(id, out var e) && e.ParentId == parentId).ToList();
            if (vorher.Count > 1 && !vorher.SequenceEqual(nachher))
            {
                changes.Add(new($"Reihenfolge unter {ParentLabel(after, parentId)}",
                    string.Join(" → ", vorher.Select(id => oldElements[id].Title)),
                    string.Join(" → ", nachher.Select(id => newElements[id].Title))));
            }
        }

        var oldRequirements = before.Requirements.ToDictionary(requirement => requirement.Id);
        var newRequirements = after.Requirements.ToDictionary(requirement => requirement.Id);
        foreach (var requirement in after.Requirements)
        {
            if (!oldRequirements.TryGetValue(requirement.Id, out var old))
            {
                changes.Add(new($"Anforderung „{Shorten(requirement.Title)}“ hinzugefügt", null, SummarizeRequirement(requirement)));
                continue;
            }

            var label = $"Anforderung „{Shorten(requirement.Title)}“";
            if (old.Archived != requirement.Archived) changes.Add(new(label, old.Archived ? "verworfen" : "gültig", requirement.Archived ? "verworfen" : "gültig"));
            if (old.Title != requirement.Title) changes.Add(new("Anforderung · Titel", old.Title, requirement.Title));
            if (old.Priority != requirement.Priority)
                changes.Add(new($"{label} · Priorität", RequirementValues.PriorityLabel(old.Priority), RequirementValues.PriorityLabel(requirement.Priority)));
            if (old.Scope != requirement.Scope)
                changes.Add(new($"{label} · Umfang", RequirementValues.ScopeLabel(old.Scope), RequirementValues.ScopeLabel(requirement.Scope)));
            foreach (var (key, fieldLabel) in RequirementValues.Fields)
            {
                var a = old.Fields.GetValueOrDefault(key);
                var b = requirement.Fields.GetValueOrDefault(key);
                if (a != b) changes.Add(new($"{label} · {fieldLabel}", a, b));
            }
        }

        foreach (var requirement in before.Requirements.Where(requirement => !newRequirements.ContainsKey(requirement.Id)))
            changes.Add(new($"Anforderung „{Shorten(requirement.Title)}“ entfernt", SummarizeRequirement(requirement), null));

        var vorherReihe = before.Requirements.Where(r => newRequirements.ContainsKey(r.Id)).OrderBy(r => r.Order).Select(r => r.Id).ToList();
        var nachherReihe = after.Requirements.Where(r => oldRequirements.ContainsKey(r.Id)).OrderBy(r => r.Order).Select(r => r.Id).ToList();
        if (vorherReihe.Count > 1 && !vorherReihe.SequenceEqual(nachherReihe))
            changes.Add(new("Reihenfolge der Anforderungen",
                string.Join(" → ", vorherReihe.Select(id => oldRequirements[id].Title)),
                string.Join(" → ", nachherReihe.Select(id => newRequirements[id].Title))));

        var oldDecisions = before.Decisions.ToDictionary(decision => decision.Id);
        foreach (var decision in after.Decisions)
        {
            if (!oldDecisions.TryGetValue(decision.Id, out var old))
            {
                changes.Add(new("Entscheidung getroffen", null, decision.Text));
                continue;
            }

            if (old.Text != decision.Text) changes.Add(new("Entscheidung", old.Text, decision.Text));
            if (old.Reason != decision.Reason) changes.Add(new($"Entscheidung „{Shorten(decision.Text)}“ · Begründung", old.Reason, decision.Reason));
            if (old.SupersededById != decision.SupersededById && decision.SupersededById is not null)
                changes.Add(new($"Entscheidung „{Shorten(decision.Text)}“", "gültig", "ersetzt"));
        }

        return changes;
    }

    private static string? RequirementList(PlanState state, IReadOnlyList<string> ids)
    {
        if (ids.Count == 0) return null;
        var codes = RequirementCodes(state);
        return string.Join(", ", ids.Select(id => state.Requirements.FirstOrDefault(requirement => requirement.Id == id))
            .OfType<PlanRequirement>().Select(requirement => $"{codes.GetValueOrDefault(requirement.Id) ?? "verworfen"} {requirement.Title}"));
    }

    private static string ParentLabel(PlanState state, string? parentId) =>
        parentId is null ? "oberste Ebene / Backlog"
        : state.Elements.FirstOrDefault(element => element.Id == parentId) is { } parent ? ElementLabel(state, parent) : "–";

    public static string Summarize(PlanElement element)
    {
        var parts = new List<string> { element.Title };
        foreach (var (key, label) in PlanElementFields.For(element.Kind))
            if (element.Fields.TryGetValue(key, out var value)) parts.Add($"{label}: {value}");
        return string.Join("\n", parts);
    }

    private static string? Describe(PlanOperation operation)
    {
        var parts = new List<string>();
        if (operation.Title is not null) parts.Add(operation.Title);
        if (operation.Fields is not null) parts.AddRange(operation.Fields.Select(field => $"{field.Key}: {field.Value}"));
        return parts.Count == 0 ? null : string.Join("\n", parts);
    }

    public static string Shorten(string text, int max = 60) => text.Length <= max ? text : text[..max] + "…";

    private static string Normalize(string? text) => (text ?? string.Empty).Replace("\r\n", "\n").Trim();
}

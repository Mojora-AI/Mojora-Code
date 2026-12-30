namespace MojoraClaude.Contracts.ProjectStudio;

/// <summary>Der strukturierte Plan eines Vorhabens (Planungsstudio, 18.10.2026).</summary>
public sealed record PlanDto
{
    public required Guid DraftId { get; init; }
    public Guid? ProjectId { get; init; }
    public required string ProjectName { get; init; }
    public required int Revision { get; init; }

    /// <summary>"Entwurf" oder "Detailplanung".</summary>
    public required string Level { get; init; }

    /// <summary>Der empfohlene naechste Planungsschritt in Worten.</summary>
    public required string StepLabel { get; init; }

    public required PlanDraftDto Draft { get; init; }
    public required PlanDetailDto Detail { get; init; }
    public required IReadOnlyList<PlanElementDto> Elements { get; init; }
    public required IReadOnlyList<PlanDecisionDto> Decisions { get; init; }

    /// <summary>Anforderungen (20.10.2026) - auch verworfene, mit <c>Archived</c>.</summary>
    public IReadOnlyList<PlanRequirementDto> Requirements { get; init; } = [];

    public string? ImportedPlanMarkdown { get; init; }

    /// <summary>Die Session des KI-Assistenten - nur, wenn sie benutzbar ist.</summary>
    public Guid? AssistantSessionId { get; init; }

    public Guid? WorkspaceProjectId { get; init; }
    public required int OpenProposals { get; init; }

    /// <summary>Stand der Ausgaben PROJECT.md / PLAN.md.</summary>
    public required PlanFilesDto Files { get; init; }
}

public sealed record PlanDraftDto
{
    public required IReadOnlyList<PlanSectionDto> Sections { get; init; }
    public required bool Confirmed { get; init; }
    public DateTime? ConfirmedAt { get; init; }
}

public sealed record PlanSectionDto
{
    public required string Key { get; init; }
    public required string Label { get; init; }
    public required string Text { get; init; }
}

public sealed record PlanDetailDto
{
    public required bool Started { get; init; }
    public DateTime? StartedAt { get; init; }

    /// <summary>Der Entwurf wurde geaendert, nachdem die Detailplanung zuletzt geprueft wurde.</summary>
    public required bool DraftChangedSinceReview { get; init; }
}

public sealed record PlanElementDto
{
    public required string Id { get; init; }

    /// <summary>Phase, Arbeitspaket oder Sprint.</summary>
    public required string Kind { get; init; }

    public string? ParentId { get; init; }
    public required int Order { get; init; }

    /// <summary>Lesbare Kennung (P1, P1.A2, P1.A2.S1, B1) - leer bei archivierten Elementen.</summary>
    public string? Code { get; init; }

    public required string Title { get; init; }
    public required IReadOnlyDictionary<string, string> Fields { get; init; }
    public required bool Archived { get; init; }
    public string? ReviewReason { get; init; }

    /// <summary>Die abgedeckten Anforderungen (Arbeitspaket, Sprint).</summary>
    public IReadOnlyList<string> RequirementIds { get; init; } = [];
}

public sealed record PlanRequirementDto
{
    public required string Id { get; init; }

    /// <summary>R1, R2 … - leer bei verworfenen Anforderungen.</summary>
    public string? Code { get; init; }

    public required int Order { get; init; }
    public required string Title { get; init; }

    /// <summary>muss, soll, kann.</summary>
    public required string Priority { get; init; }

    /// <summary>mvp, spaeter, offen.</summary>
    public required string Scope { get; init; }

    public required IReadOnlyDictionary<string, string> Fields { get; init; }
    public required bool Archived { get; init; }
}

public sealed record PlanDecisionDto
{
    public required string Id { get; init; }
    public required string Text { get; init; }
    public string? Reason { get; init; }
    public required IReadOnlyList<string> AffectedElementIds { get; init; }
    public string? AffectedRequirements { get; init; }
    public required DateTime DecidedAt { get; init; }
    public required string DecidedBy { get; init; }
    public string? SupersedesId { get; init; }
    public string? SupersededById { get; init; }
}

public sealed record PlanFilesDto
{
    /// <summary>Confirmed, Changed, Missing ... wie im Projektkontext.</summary>
    public required string ProjectMarkdown { get; init; }
    public required string PlanMarkdown { get; init; }

    /// <summary>Revision, die zuletzt als PLAN.md ausgegeben wurde.</summary>
    public int? PlanWrittenRevision { get; init; }
}

/// <summary>Eine Aenderung - wie <c>PlanOperation</c> der Domaene, ohne deren Typen.</summary>
public sealed record PlanOperationDto
{
    public string Op { get; init; } = string.Empty;
    public string? Key { get; init; }
    public string? Text { get; init; }
    public string? ElementId { get; init; }
    public string? Kind { get; init; }
    public string? ParentId { get; init; }
    public int? Index { get; init; }
    public string? Title { get; init; }
    public Dictionary<string, string?>? Fields { get; init; }
    public string? Reason { get; init; }
    public string? DecisionId { get; init; }
    public List<string>? AffectedElementIds { get; init; }
    public string? AffectedRequirements { get; init; }
    public string? SupersedesId { get; init; }
    public string? Priority { get; init; }
    public string? Scope { get; init; }
    public List<string>? RequirementIds { get; init; }
    public bool Force { get; init; }
}

public sealed record PlanChangeRequest
{
    public int BaseRevision { get; init; }
    public List<PlanOperationDto>? Operations { get; init; }
    public string? Reason { get; init; }
}

public sealed record PlanBaseRequest
{
    public int BaseRevision { get; init; }
}

public sealed record PlanRestoreRequest
{
    public int Revision { get; init; }
    public string? Reason { get; init; }
}

public sealed record PlanConflictDto
{
    public required string Target { get; init; }
    public required string Label { get; init; }
    public string? Theirs { get; init; }
    public string? Mine { get; init; }
}

public sealed record PlanChangeLineDto
{
    public required string Bereich { get; init; }
    public string? Vorher { get; init; }
    public string? Nachher { get; init; }
}

public sealed record PlanRevisionDto
{
    public required int Number { get; init; }
    public required DateTime CreatedAt { get; init; }

    /// <summary>Import, User, AiProposal, Restore.</summary>
    public required string AuthorKind { get; init; }

    public required string AuthorName { get; init; }
    public required string Summary { get; init; }
    public string? Reason { get; init; }
    public required IReadOnlyList<PlanChangeLineDto> Changes { get; init; }

    /// <summary>Nur beim Einzelabruf: der damalige Stand als Markdown.</summary>
    public string? Markdown { get; init; }
}

public sealed record PlanRevisionListDto
{
    public required IReadOnlyList<PlanRevisionDto> Revisions { get; init; }
}

public sealed record CreatePlanProposalRequest
{
    /// <summary>entwurf, struktur, element, auswirkungen.</summary>
    public string? Art { get; init; }

    public string? ElementId { get; init; }

    /// <summary>Ein Hinweis des Menschen an die KI (optional).</summary>
    public string? Hinweis { get; init; }
}

public sealed record PlanProposalItemDto
{
    public required int Index { get; init; }
    public required string Label { get; init; }
    public string? Vorher { get; init; }
    public string? Nachher { get; init; }
    public required PlanOperationDto Operation { get; init; }

    /// <summary>Gehoert zu diesem Eintrag (etwa ein Sprint zu seinem neuen Arbeitspaket).</summary>
    public int? ParentIndex { get; init; }
}

public sealed record PlanProposalDto
{
    public required Guid Id { get; init; }
    public required string Kind { get; init; }
    public required string KindLabel { get; init; }
    public string? TargetLabel { get; init; }
    public required string Summary { get; init; }
    public required IReadOnlyList<string> Questions { get; init; }
    public required IReadOnlyList<PlanProposalItemDto> Items { get; init; }

    /// <summary>Open, Accepted, PartiallyAccepted, Rejected.</summary>
    public required string Status { get; init; }

    public required DateTime CreatedAt { get; init; }
    public required int BaseRevision { get; init; }

    /// <summary>Teile, die seit dem Vorschlag geaendert wurden - Annahme waere ein Konflikt.</summary>
    public required IReadOnlyList<string> ChangedSince { get; init; }
}

public sealed record PlanProposalListDto
{
    public required IReadOnlyList<PlanProposalDto> Proposals { get; init; }
}

public sealed record AcceptPlanProposalRequest
{
    public List<AcceptPlanProposalItem>? Items { get; init; }

    /// <summary>Zwischenzeitliche Aenderungen ausdruecklich ueberschreiben.</summary>
    public bool Force { get; init; }

    public string? Reason { get; init; }
}

public sealed record AcceptPlanProposalItem
{
    public int Index { get; init; }

    /// <summary>Vom Menschen veraenderte Fassung des Eintrags (optional).</summary>
    public PlanOperationDto? Operation { get; init; }
}

public sealed record AttachPlanAssistantRequest
{
    public Guid SessionId { get; init; }
}

public sealed record PlanAssistantPromptDto
{
    public required string Prompt { get; init; }
}

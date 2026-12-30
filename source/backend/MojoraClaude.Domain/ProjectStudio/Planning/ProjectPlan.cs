namespace MojoraClaude.Domain.ProjectStudio.Planning;

/// <summary>Der gespeicherte Plan eines Vorhabens - aktueller Stand und Revisionsnummer.</summary>
public sealed class ProjectPlan
{
    private ProjectPlan()
    {
        StateJson = "{}";
    }

    public ProjectPlan(Guid id, Guid draftId, string stateJson, DateTime createdAt)
    {
        Id = id;
        DraftId = draftId;
        StateJson = stateJson;
        Revision = 1;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid DraftId { get; private set; }

    /// <summary>Der aktuelle <see cref="PlanState"/> als JSON.</summary>
    public string StateJson { get; private set; }

    /// <summary>Nummer der aktuellen Revision - steigt mit jedem Aenderungsvorgang.</summary>
    public int Revision { get; private set; }

    /// <summary>Die Session des KI-Assistenten dieses Plans (im Studio-Arbeitsprojekt).</summary>
    public Guid? AssistantSessionId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public void Advance(string stateJson, int revision, DateTime now)
    {
        StateJson = stateJson;
        Revision = revision;
        UpdatedAt = now;
    }

    public void AttachAssistant(Guid sessionId, DateTime now)
    {
        AssistantSessionId = sessionId;
        UpdatedAt = now;
    }
}

public enum PlanAuthorKind
{
    /// <summary>Uebernahme aus PROJECT.md/PLAN.md beim ersten Oeffnen.</summary>
    Import,
    User,

    /// <summary>Ein vom Menschen angenommener KI-Vorschlag.</summary>
    AiProposal,
    Restore
}

/// <summary>Ein gespeicherter Aenderungsvorgang - mit vollstaendigem Stand, damit jede Version wiederherstellbar ist.</summary>
public sealed class ProjectPlanRevision
{
    private ProjectPlanRevision()
    {
        Summary = string.Empty;
        ChangesJson = "[]";
        SnapshotJson = "{}";
        AuthorName = string.Empty;
    }

    public ProjectPlanRevision(
        Guid id, Guid planId, int number, DateTime createdAt, PlanAuthorKind authorKind, Guid? authorUserId,
        string authorName, string summary, string? reason, string changesJson, string snapshotJson, Guid? proposalId = null)
    {
        Id = id;
        PlanId = planId;
        Number = number;
        CreatedAt = createdAt;
        AuthorKind = authorKind;
        AuthorUserId = authorUserId;
        AuthorName = authorName;
        Summary = summary.Length <= 500 ? summary : summary[..500];
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()[..Math.Min(reason.Trim().Length, 2000)];
        ChangesJson = changesJson;
        SnapshotJson = snapshotJson;
        ProposalId = proposalId;
    }

    public Guid Id { get; private set; }
    public Guid PlanId { get; private set; }
    public int Number { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public PlanAuthorKind AuthorKind { get; private set; }
    public Guid? AuthorUserId { get; private set; }
    public string AuthorName { get; private set; }
    public string Summary { get; private set; }
    public string? Reason { get; private set; }

    /// <summary>Liste von <see cref="PlanChange"/> als JSON.</summary>
    public string ChangesJson { get; private set; }

    public string SnapshotJson { get; private set; }

    public Guid? ProposalId { get; private set; }
}

public enum PlanProposalStatus
{
    Open,
    Accepted,
    PartiallyAccepted,
    Rejected
}

/// <summary>
/// Ein KI-Vorschlag: Eintraege (Operationen mit vorher/nachher) auf Grundlage
/// einer Revision. Offen ist er keine Entscheidung und keine Aenderung.
/// </summary>
public sealed class ProjectPlanProposal
{
    public const int MaxKindLength = 30;

    private ProjectPlanProposal()
    {
        Kind = string.Empty;
        Summary = string.Empty;
        ItemsJson = "[]";
        QuestionsJson = "[]";
    }

    public ProjectPlanProposal(
        Guid id, Guid planId, string kind, string? targetElementId, int baseRevision, string summary,
        string itemsJson, string questionsJson, Guid createdByUserId, DateTime createdAt)
    {
        Id = id;
        PlanId = planId;
        Kind = kind;
        TargetElementId = targetElementId;
        BaseRevision = baseRevision;
        Summary = summary.Length <= 4000 ? summary : summary[..4000];
        ItemsJson = itemsJson;
        QuestionsJson = questionsJson;
        CreatedByUserId = createdByUserId;
        CreatedAt = createdAt;
        Status = PlanProposalStatus.Open;
    }

    public Guid Id { get; private set; }
    public Guid PlanId { get; private set; }

    /// <summary>entwurf, struktur, element, auswirkungen.</summary>
    public string Kind { get; private set; }

    public string? TargetElementId { get; private set; }
    public int BaseRevision { get; private set; }
    public string Summary { get; private set; }

    /// <summary>Liste von Vorschlagseintraegen als JSON.</summary>
    public string ItemsJson { get; private set; }

    public string QuestionsJson { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public PlanProposalStatus Status { get; private set; }
    public DateTime? ResolvedAt { get; private set; }
    public int? ResolutionRevision { get; private set; }

    public void Resolve(PlanProposalStatus status, int? revision, DateTime now)
    {
        Status = status;
        ResolutionRevision = revision;
        ResolvedAt = now;
    }
}

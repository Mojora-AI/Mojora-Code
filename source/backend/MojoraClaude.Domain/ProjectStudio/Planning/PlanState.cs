namespace MojoraClaude.Domain.ProjectStudio.Planning;

/// <summary>
/// Der strukturierte Plan eines Vorhabens (Planungsstudio, 18.10.2026) - die
/// eine Datenquelle der Planung. PROJECT.md, PLAN.md und der Markdown-Export
/// sind Ausgaben daraus.
///
/// Gespeichert als JSON (<see cref="Schema"/> fuer spaetere Migrationen). Jedes
/// Teil merkt sich die Revision seiner letzten Aenderung - darauf beruht die
/// Konfliktpruefung zwischen Flaechen, Vorschlaegen und Menschen.
/// </summary>
public sealed class PlanState
{
    /// <summary>2 (20.10.2026): Anforderungen als eigene Eintraege, verknuepft mit Arbeitspaketen und Sprints.</summary>
    public const int CurrentSchema = 2;

    public int Schema { get; set; } = CurrentSchema;

    public PlanDraft Draft { get; set; } = new();

    public PlanDetail Detail { get; set; } = new();

    public List<PlanElement> Elements { get; set; } = [];

    /// <summary>Was gebraucht wird - mit Prioritaet, Umfang (MVP/spaeter/offen) und Abnahmekriterien.</summary>
    public List<PlanRequirement> Requirements { get; set; } = [];

    public List<PlanDecision> Decisions { get; set; } = [];

    /// <summary>Eine vor dem Planungsstudio bestaetigte PLAN.md - sichtbar und fuer die KI nutzbar, nicht bearbeitbar.</summary>
    public string? ImportedPlanMarkdown { get; set; }
}

/// <summary>Ebene A: Entwurf und MVP-Planung.</summary>
public sealed class PlanDraft
{
    public Dictionary<string, string> Sections { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Revision der letzten Aenderung je Abschnitt (Konfliktpruefung).</summary>
    public Dictionary<string, int> SectionRevisions { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Revision der letzten inhaltlichen Aenderung am Entwurf.</summary>
    public int LastChangedRevision { get; set; }

    /// <summary>Bestaetigt - und seitdem nicht geaendert.</summary>
    public bool Confirmed { get; set; }

    public int? ConfirmedRevision { get; set; }

    public DateTime? ConfirmedAt { get; set; }
}

/// <summary>Ebene B: ausfuehrliche Projektplanung - nur nach ausdruecklichem Wechsel.</summary>
public sealed class PlanDetail
{
    public bool Started { get; set; }

    public DateTime? StartedAt { get; set; }

    /// <summary>
    /// Auf welchem Stand des Entwurfs die Detailplanung zuletzt geprueft wurde.
    /// Liegt der Entwurf danach, zeigt die Detailplanung einen Pruefhinweis.
    /// </summary>
    public int BasedOnDraftRevision { get; set; }

    /// <summary>Wann der Plan zuletzt als PLAN.md ausgegeben wurde (Revision).</summary>
    public int? WrittenToPlanMarkdownRevision { get; set; }
}

public enum PlanElementKind
{
    Phase,
    Arbeitspaket,
    Sprint
}

public sealed class PlanElement
{
    public string Id { get; set; } = string.Empty;

    public PlanElementKind Kind { get; set; }

    /// <summary>Phase: keine. Arbeitspaket: Phase oder keine (Backlog). Sprint: Phase oder Arbeitspaket.</summary>
    public string? ParentId { get; set; }

    public int Order { get; set; }

    public string Title { get; set; } = string.Empty;

    public Dictionary<string, string> Fields { get; set; } = new(StringComparer.Ordinal);

    public bool Archived { get; set; }

    /// <summary>Gesetzt, wenn das Element ueberprueft werden sollte - mit Grund. Ein Hinweis, keine Aussage.</summary>
    public string? ReviewReason { get; set; }

    /// <summary>Die Anforderungen, die dieses Arbeitspaket oder dieser Sprint abdeckt (Phasen: keine).</summary>
    public List<string> RequirementIds { get; set; } = [];

    public int LastChangedRevision { get; set; }
}

/// <summary>
/// Eine Anforderung (20.10.2026): was das Produkt koennen muss. Prioritaet und
/// Umfang sind getrennt - eine Muss-Anforderung kann trotzdem bewusst nach dem
/// MVP kommen.
/// </summary>
public sealed class PlanRequirement
{
    public string Id { get; set; } = string.Empty;

    public int Order { get; set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>muss, soll oder kann.</summary>
    public string Priority { get; set; } = RequirementValues.Soll;

    /// <summary>mvp, spaeter oder offen (noch nicht entschieden).</summary>
    public string Scope { get; set; } = RequirementValues.Offen;

    public Dictionary<string, string> Fields { get; set; } = new(StringComparer.Ordinal);

    public bool Archived { get; set; }

    public int LastChangedRevision { get; set; }
}

public static class RequirementValues
{
    public const string Muss = "muss";
    public const string Soll = "soll";
    public const string Kann = "kann";
    public const string Mvp = "mvp";
    public const string Spaeter = "spaeter";
    public const string Offen = "offen";

    public static readonly IReadOnlyList<(string Key, string Label)> Priorities = [(Muss, "Muss"), (Soll, "Soll"), (Kann, "Kann")];

    public static readonly IReadOnlyList<(string Key, string Label)> Scopes = [(Mvp, "im MVP"), (Spaeter, "später"), (Offen, "noch offen")];

    public static readonly IReadOnlyList<(string Key, string Label)> Fields =
    [
        ("beschreibung", "Beschreibung"),
        ("abnahmekriterien", "Abnahmekriterien"),
        ("grund", "Begründung und Herkunft")
    ];

    public static string? NormalizePriority(string? value) => Normalize(value, Priorities);

    public static string? NormalizeScope(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "später" => Spaeter,
        _ => Normalize(value, Scopes)
    };

    public static string PriorityLabel(string key) => Priorities.FirstOrDefault(entry => entry.Key == key).Label ?? key;

    public static string ScopeLabel(string key) => Scopes.FirstOrDefault(entry => entry.Key == key).Label ?? key;

    public static string FieldLabel(string key) => Fields.FirstOrDefault(entry => entry.Key == key).Label ?? key;

    public static bool IsKnownField(string key) => Fields.Any(entry => entry.Key == key);

    private static string? Normalize(string? value, IReadOnlyList<(string Key, string Label)> allowed)
    {
        var text = value?.Trim().ToLowerInvariant();
        return allowed.FirstOrDefault(entry => entry.Key == text || entry.Label.ToLowerInvariant() == text).Key;
    }
}

public sealed class PlanDecision
{
    public string Id { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public string? Reason { get; set; }

    public List<string> AffectedElementIds { get; set; } = [];

    /// <summary>Betroffene Anforderungen in Worten (aus dem Entwurf).</summary>
    public string? AffectedRequirements { get; set; }

    public DateTime DecidedAt { get; set; }

    public string DecidedBy { get; set; } = string.Empty;

    public string? SupersedesId { get; set; }

    public string? SupersededById { get; set; }

    public int LastChangedRevision { get; set; }
}

/// <summary>Die Abschnitte des Entwurfs - feste Schluessel, deutsche Bezeichnungen.</summary>
public static class DraftSections
{
    public static readonly IReadOnlyList<(string Key, string Label)> All =
    [
        ("problem", "Problem und Ziel"),
        ("zielgruppe", "Zielgruppe und Nutzung"),
        ("anforderungen", "Anforderungen"),
        ("nutzen", "Nutzen und Abgrenzung"),
        ("offen", "Offene Fragen und Annahmen"),
        ("risiken", "Machbarkeit und Risiken"),
        ("mvp", "MVP-Umfang"),
        ("ausschluesse", "Bewusste Ausschlüsse")
    ];

    public static bool IsKnown(string key) => All.Any(section => section.Key == key);

    public static string LabelOf(string key) => All.FirstOrDefault(section => section.Key == key).Label ?? key;
}

/// <summary>Die Felder je Elementart - alle optional, keine Pflichtfelder.</summary>
public static class PlanElementFields
{
    public static readonly IReadOnlyList<(string Key, string Label)> Phase =
    [
        ("ziel", "Ziel und Umfang"),
        ("ergebnisse", "Erwartete Ergebnisse"),
        ("voraussetzungen", "Voraussetzungen und Abhängigkeiten"),
        ("abschlusskriterien", "Abschlusskriterien"),
        ("annahmen", "Annahmen (noch nicht bestätigt)"),
        ("offen", "Offene Fragen und Risiken")
    ];

    public static readonly IReadOnlyList<(string Key, string Label)> Arbeitspaket =
    [
        ("ziel", "Ziel und Beschreibung"),
        ("anforderungen", "Zugehörige Anforderungen"),
        ("aufgaben", "Aufgaben und Ergebnisse"),
        ("abhaengigkeiten", "Abhängigkeiten"),
        ("abnahmekriterien", "Abnahmekriterien"),
        ("annahmen", "Annahmen (noch nicht bestätigt)"),
        ("offen", "Offene Fragen und Risiken")
    ];

    public static readonly IReadOnlyList<(string Key, string Label)> Sprint =
    [
        ("ziel", "Sprintziel"),
        ("umfang", "Umfang und Abgrenzung"),
        ("aufgaben", "Aufgaben"),
        ("ergebnisse", "Erwartete Ergebnisse"),
        ("abnahmekriterien", "Abnahmekriterien"),
        ("pruefungen", "Vorgesehene Tests und Prüfungen"),
        ("annahmen", "Annahmen (noch nicht bestätigt)"),
        ("offen", "Offene Fragen und Risiken")
    ];

    public static IReadOnlyList<(string Key, string Label)> For(PlanElementKind kind) => kind switch
    {
        PlanElementKind.Phase => Phase,
        PlanElementKind.Arbeitspaket => Arbeitspaket,
        _ => Sprint
    };

    public static bool IsKnown(PlanElementKind kind, string key) => For(kind).Any(field => field.Key == key);

    public static string LabelOf(PlanElementKind kind, string key) => For(kind).FirstOrDefault(field => field.Key == key).Label ?? key;

    public static string KindLabel(PlanElementKind kind) => kind switch
    {
        PlanElementKind.Phase => "Phase",
        PlanElementKind.Arbeitspaket => "Arbeitspaket",
        _ => "Sprint"
    };
}

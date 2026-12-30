namespace MojoraClaude.Domain.Enums;

/// <summary>
/// Arbeitsmodus eines Projekts (Sprint 5.1, Abschnitt 2).
///
/// Der Modus beantwortet die Frage, wer gerade am Projekt arbeitet: Claude
/// oder der Mensch. Beides gleichzeitig ist die Situation, die Phase 5
/// verhindern soll.
///
/// Sprint 5.1 fuehrt den Modus ein und macht ihn sichtbar; die Durchsetzung
/// einzelner Aktionen folgt in Sprint 5.3 und 5.4.
/// </summary>
public enum WorkspaceMode
{
    /// <summary>Claude arbeitet; der Mensch testet nicht gleichzeitig manuell.</summary>
    ClaudeWorking = 0,

    /// <summary>Der Mensch testet selbst; Claude darf nur lesen und analysieren.</summary>
    ManualTest = 1,

    /// <summary>Nichts wird veraendert.</summary>
    ReadOnly = 2,

    /// <summary>Aenderungen werden geprueft, nicht ausgefuehrt.</summary>
    Review = 3
}

/// <summary>
/// Wer eine Aenderung ausgeloest hat (Phase-5-Uebersicht, Abschnitt 15).
/// Phase 5 ist noch kein Mehrbenutzersystem; unterschieden wird nur die Art
/// des Handelnden.
/// </summary>
public enum ActorType
{
    User = 0,
    Agent = 1,
    System = 2
}

using MojoraClaude.Domain.Enums;

namespace MojoraClaude.Domain.Governance;

/// <summary>Warum ein Moduswechsel abgelehnt wurde.</summary>
public enum ModeTransitionDenial
{
    /// <summary>Kein Grund: der Wechsel ist erlaubt.</summary>
    None = 0,

    /// <summary>
    /// Es laeuft eine veraendernde Aktion im Projekt.
    ///
    /// Sprint 5.4 Abschnitt 5 nennt diesen Grund ausdruecklich beim Namen:
    /// PROJECT_HAS_ACTIVE_MUTATION.
    /// </summary>
    ProjectHasActiveMutation = 1,

    /// <summary>Der angeforderte Modus ist unbekannt.</summary>
    UnknownMode = 2
}

/// <summary>Ergebnis der Pruefung eines Moduswechsels.</summary>
public readonly record struct ModeTransitionDecision(
    bool IsAllowed,
    ModeTransitionDenial Denial,
    string Reason)
{
    public static ModeTransitionDecision Allow() =>
        new(true, ModeTransitionDenial.None, string.Empty);

    public static ModeTransitionDecision Deny(ModeTransitionDenial denial, string reason) =>
        new(false, denial, reason);
}

/// <summary>
/// Regeln fuer den Wechsel des Arbeitsmodus (Sprint 5.1, WP5.1.5).
///
/// Reine Domaenenlogik: keine Datenbank, keine Uhr, keine Prozesse. Damit ist
/// die Regel an einer Stelle nachlesbar und einzeln pruefbar.
///
/// <b>Die Regel in einem Satz:</b> Solange im Projekt eine veraendernde Aktion
/// laeuft, bleibt der Modus, wie er ist.
///
/// Warum so streng, obwohl Abschnitt 17 des Phasenplans nur einzelne Uebergaenge
/// nennt: Ein laufender Testlauf, Build, Dienstbefehl oder Agentenschritt
/// gehoert zu dem Modus, unter dem er begonnen wurde. Ihn mitten im Lauf einem
/// Modus zu unterstellen, der ihn verboten haette, waere eine Luecke – und zwar
/// genau die Luecke, die Phase 5 schliessen soll. Der Phasenplan laesst dafuer
/// ausdruecklich die Wahl: "Mode-Wechsel wird blockiert oder wartet auf sauberen
/// Stop" (Abschnitt 16). Blockieren ist die einfachere und ehrlichere Haelfte:
/// der Mensch sieht sofort, woran es liegt, und kann den Lauf beenden.
/// </summary>
public static class WorkspaceModeTransitions
{
    public static ModeTransitionDecision Evaluate(
        WorkspaceMode current,
        WorkspaceMode target,
        bool hasActiveMutation)
    {
        if (!Enum.IsDefined(target))
        {
            return ModeTransitionDecision.Deny(
                ModeTransitionDenial.UnknownMode,
                "Der angeforderte Arbeitsmodus ist unbekannt.");
        }

        // Der Wechsel auf den bereits gesetzten Modus aendert nichts und ist
        // deshalb immer zulaessig – auch waehrend eines laufenden Vorgangs.
        if (current == target)
        {
            return ModeTransitionDecision.Allow();
        }

        if (hasActiveMutation)
        {
            return ModeTransitionDecision.Deny(
                ModeTransitionDenial.ProjectHasActiveMutation,
                "Im Projekt laeuft eine veraendernde Aktion. "
                + "Der Arbeitsmodus kann erst danach gewechselt werden.");
        }

        return ModeTransitionDecision.Allow();
    }

    /// <summary>
    /// Ob der Modus veraendernde Aktionen ueberhaupt zulaesst. Sprint 5.1 nutzt
    /// das nur zur Anzeige; durchgesetzt wird es in Sprint 5.3 und 5.4.
    /// </summary>
    public static bool AllowsMutation(WorkspaceMode mode) =>
        mode == WorkspaceMode.ClaudeWorking;
}

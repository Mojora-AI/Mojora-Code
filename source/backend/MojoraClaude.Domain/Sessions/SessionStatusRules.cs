using MojoraClaude.Domain.Enums;

namespace MojoraClaude.Domain.Sessions;

/// <summary>
/// Einzige Quelle der Wahrheit fuer die Zustandsmaschine einer AgentSession.
/// Bildet die in Sprint 0.5, Abschnitt 9 bis 11 verbindlich festgelegten
/// Uebergaenge ab.
/// </summary>
public static class SessionStatusRules
{
    private static readonly IReadOnlyDictionary<SessionStatus, IReadOnlySet<SessionStatus>> AllowedTransitions =
        new Dictionary<SessionStatus, IReadOnlySet<SessionStatus>>
        {
            [SessionStatus.Created] = new HashSet<SessionStatus>
            {
                SessionStatus.Starting
            },
            [SessionStatus.Starting] = new HashSet<SessionStatus>
            {
                SessionStatus.Interrupted,
                SessionStatus.Running,
                SessionStatus.Stopping,
                SessionStatus.Failed
            },
            [SessionStatus.Running] = new HashSet<SessionStatus>
            {
                SessionStatus.Interrupted,
                SessionStatus.WaitingForInput,
                SessionStatus.Stopping,
                SessionStatus.Failed
            },
            [SessionStatus.WaitingForInput] = new HashSet<SessionStatus>
            {
                SessionStatus.Interrupted,
                SessionStatus.Running,
                SessionStatus.Stopping,
                SessionStatus.Failed
            },
            [SessionStatus.Stopping] = new HashSet<SessionStatus>
            {
                SessionStatus.Interrupted,
                SessionStatus.Stopped,
                SessionStatus.Failed
            },
            [SessionStatus.Stopped] = new HashSet<SessionStatus>(),
            [SessionStatus.Failed] = new HashSet<SessionStatus>(),
            [SessionStatus.Interrupted] = new HashSet<SessionStatus>()
        };

    /// <summary>
    /// Terminale Zustaende gemaess Sprint 0.5, Abschnitt 11. Eine Session in
    /// einem terminalen Zustand wird in Phase 1 nicht wiederbelebt.
    /// </summary>
    public static bool IsTerminal(SessionStatus status) =>
        status is SessionStatus.Stopped or SessionStatus.Failed
            or SessionStatus.Interrupted;

    /// <summary>
    /// Zustaende, aus denen eine Session ueber den ausdruecklich eingefuehrten
    /// Resume-Use-Case wieder aufgenommen werden darf (Sprint 2.4).
    ///
    /// Sprint 0.5 Abschnitt 10 verbietet den Uebergang Stopped -> Starting
    /// ausdruecklich nur "ohne explizit eingefuehrte Resume-/Retry-Funktion",
    /// und Abschnitt 11 sieht Resume als neuen definierten Use Case in Phase 2
    /// vor. Die regulaere Uebergangstabelle bleibt unveraendert: ein
    /// versehentlicher Uebergang Stopped -> Starting ist weiterhin verboten
    /// und nur ueber diese gesonderte Regel moeglich.
    /// </summary>
    public static bool IsResumable(SessionStatus status) =>
        status is SessionStatus.Stopped or SessionStatus.Failed
            or SessionStatus.Interrupted;

    /// <summary>
    /// Prueft, ob der Uebergang von <paramref name="from"/> nach
    /// <paramref name="to"/> fachlich erlaubt ist.
    /// </summary>
    public static bool IsTransitionAllowed(SessionStatus from, SessionStatus to) =>
        AllowedTransitions.TryGetValue(from, out var targets) && targets.Contains(to);

    /// <summary>
    /// Liefert alle aus <paramref name="status"/> erreichbaren Folgezustaende.
    /// Fuer terminale Zustaende ist die Menge leer.
    /// </summary>
    public static IReadOnlySet<SessionStatus> AllowedTransitionsFrom(SessionStatus status) =>
        AllowedTransitions.TryGetValue(status, out var targets)
            ? targets
            : new HashSet<SessionStatus>();
}

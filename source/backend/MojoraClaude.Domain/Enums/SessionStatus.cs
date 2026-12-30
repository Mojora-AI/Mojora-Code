namespace MojoraClaude.Domain.Enums;

/// <summary>
/// Fachliche Zustaende einer AgentSession in Phase 1.
/// Verbindlich definiert in Sprint 0.5, Abschnitt 7 und 8.
/// </summary>
public enum SessionStatus
{
    /// <summary>Session-Datensatz existiert, der Agentenprozess wurde noch nicht gestartet.</summary>
    Created = 0,

    /// <summary>Startvorgang laeuft, Runtime wird initialisiert.</summary>
    Starting = 1,

    /// <summary>Agent verarbeitet aktiv eine Eingabe oder erzeugt Output.</summary>
    Running = 2,

    /// <summary>Session ist aktiv und wartet auf weitere Benutzereingabe.</summary>
    WaitingForInput = 3,

    /// <summary>Kontrollierter Stop wurde angefordert.</summary>
    Stopping = 4,

    /// <summary>Session wurde sauber beendet. Terminaler Zustand.</summary>
    Stopped = 5,

    /// <summary>Session ist aufgrund eines Fehlers nicht mehr regulaer aktiv. Terminaler Zustand.</summary>
    Failed = 6,

    /// <summary>
    /// Die Session wurde unterbrochen, ohne zu scheitern (12.09.2026).
    ///
    /// <b>Der Unterschied zu <see cref="Failed"/> ist eine Aussage ueber die
    /// Ursache, nicht ueber die Schwere.</b> Failed heisst: etwas ist
    /// schiefgegangen - der Agent hat einen Fehler gemeldet, der Start ist
    /// misslungen, der Prozess ist unerwartet gestorben. Interrupted heisst:
    /// es ist nichts schiefgegangen, die Session konnte nur nicht
    /// weiterlaufen. Der haeufigste Fall ist ein Neustart des Servers.
    ///
    /// <b>Warum das kein Wortspiel ist.</b> Bis hierher setzte die
    /// Wiederaufnahme beim Start jede offene Session auf Failed. Nach jedem
    /// Neustart stand die halbe Sessionliste rot da - und keine einzige
    /// dieser Sessions war gescheitert. Wer das liest, sucht einen Fehler,
    /// den es nie gab.
    ///
    /// Der Zustand ist terminal wie Failed, und wie Failed laesst er sich
    /// fortsetzen. Was sich unterscheidet, ist das, was der Mensch sieht.
    /// </summary>
    Interrupted = 7
}

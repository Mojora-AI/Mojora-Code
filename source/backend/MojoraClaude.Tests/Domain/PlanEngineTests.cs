using MojoraClaude.Application.ProjectStudio.Planning;
using MojoraClaude.Domain.ProjectStudio.Planning;

namespace MojoraClaude.Tests.Domain;

/// <summary>Planungsstudio (18.10.2026): die fachlichen Regeln des strukturierten Plans.</summary>
public class PlanEngineTests
{
    private static readonly DateTime Jetzt = new(2026, 10, 18, 12, 0, 0, DateTimeKind.Utc);

    private static PlanState Anwenden(PlanState state, int basis, int neu, params PlanOperation[] operations)
    {
        var result = PlanEngine.Apply(state, operations, basis, neu, "Anna", Jetzt);
        Assert.Null(result.Error);
        Assert.Empty(result.Conflicts);
        return result.State;
    }

    private static PlanOperation Neu(string id, PlanElementKind kind, string? parent = null, string? title = null, int? index = null) =>
        new() { Op = PlanOperation.AddElement, ElementId = id, Kind = kind, ParentId = parent, Title = title ?? id, Index = index };

    [Fact]
    public void Hierarchie_Phase_Arbeitspaket_Sprint_und_Backlog()
    {
        var state = Anwenden(new PlanState(), 1, 2,
            Neu("p1", PlanElementKind.Phase),
            Neu("a1", PlanElementKind.Arbeitspaket, "p1"),
            Neu("s1", PlanElementKind.Sprint, "a1"),
            Neu("s2", PlanElementKind.Sprint, "p1"),
            Neu("b1", PlanElementKind.Arbeitspaket));

        var codes = PlanEngine.Codes(state);
        Assert.Equal("P1", codes["p1"]);
        Assert.Equal("P1.A1", codes["a1"]);
        Assert.Equal("P1.A1.S1", codes["s1"]);
        Assert.Equal("P1.S1", codes["s2"]);
        Assert.Equal("B1", codes["b1"]);

        foreach (var (kind, parent, fehler) in new (PlanElementKind, string?, string)[]
                 {
                     (PlanElementKind.Phase, "p1", "Eine Phase steht immer auf oberster Ebene."),
                     (PlanElementKind.Sprint, null, "Ein Sprint gehört zu einer Phase oder einem Arbeitspaket."),
                     (PlanElementKind.Sprint, "s1", "Ein Sprint gehört zu einer Phase oder einem Arbeitspaket."),
                     (PlanElementKind.Arbeitspaket, "a1", "Ein Arbeitspaket gehört zu einer Phase oder in den Backlog.")
                 })
        {
            Assert.Equal(fehler, PlanEngine.Apply(state, [Neu("x", kind, parent)], 2, 3, "Anna", Jetzt).Error);
        }
    }

    [Fact]
    public void Verschieben_Reihenfolge_Aufteilen_und_Archivieren()
    {
        var state = Anwenden(new PlanState(), 1, 2,
            Neu("p1", PlanElementKind.Phase, title: "Grundlagen"),
            Neu("p2", PlanElementKind.Phase, title: "Ausbau"),
            Neu("a1", PlanElementKind.Arbeitspaket, "p1", "Datenmodell"),
            Neu("s1", PlanElementKind.Sprint, "a1", "Sprint 1"));

        // Reihenfolge: Ausbau vor Grundlagen.
        state = Anwenden(state, 2, 3, new PlanOperation { Op = PlanOperation.MoveElement, ElementId = "p2", Index = 0 });
        Assert.Equal(["p2", "p1"], PlanEngine.ChildrenOf(state, null).Select(e => e.Id));

        // In eine andere Phase verschieben - samt Sprint.
        state = Anwenden(state, 3, 4, new PlanOperation { Op = PlanOperation.MoveElement, ElementId = "a1", ParentId = "p2" });
        Assert.Equal("p2", state.Elements.Single(e => e.Id == "a1").ParentId);
        Assert.Equal("a1", state.Elements.Single(e => e.Id == "s1").ParentId);

        // Unpassende Hierarchie wird abgewiesen.
        Assert.NotNull(PlanEngine.Apply(state, [new PlanOperation { Op = PlanOperation.MoveElement, ElementId = "p1", ParentId = "p2" }], 4, 5, "Anna", Jetzt).Error);

        // Aufteilen = zweites Element daneben anlegen, erstes kuerzen (ein Vorgang).
        state = Anwenden(state, 4, 5,
            new PlanOperation { Op = PlanOperation.UpdateElement, ElementId = "a1", Title = "Datenmodell (Teil 1)" },
            Neu("a2", PlanElementKind.Arbeitspaket, "p2", "Datenmodell (Teil 2)", index: 1));
        Assert.Equal(["a1", "a2"], PlanEngine.ChildrenOf(state, "p2").Select(e => e.Id));

        // Archivieren nimmt Unterelemente mit; Kennungen zaehlen sie nicht.
        state = Anwenden(state, 5, 6, new PlanOperation { Op = PlanOperation.ArchiveElement, ElementId = "a1" });
        Assert.True(state.Elements.Single(e => e.Id == "s1").Archived);
        Assert.Equal("P1.A1", PlanEngine.Codes(state)["a2"]);
        Assert.DoesNotContain("a1", PlanEngine.Codes(state).Keys);

        // Wiederherstellen.
        state = Anwenden(state, 6, 7, new PlanOperation { Op = PlanOperation.RestoreElement, ElementId = "a1" });
        Assert.False(state.Elements.Single(e => e.Id == "a1").Archived);
    }

    [Fact]
    public void Konflikt_statt_stillem_Ueberschreiben()
    {
        var state = Anwenden(new PlanState(), 1, 2,
            new PlanOperation { Op = PlanOperation.SetDraftSection, Key = "mvp", Text = "Kleiner Umfang" },
            Neu("p1", PlanElementKind.Phase, title: "Phase"));

        // Fläche B speichert auf Basis 2 ...
        state = Anwenden(state, 2, 3, new PlanOperation { Op = PlanOperation.SetDraftSection, Key = "mvp", Text = "Von B" });

        // ... Fläche A hatte noch Basis 2 und aendert denselben Abschnitt: Konflikt, nichts geaendert.
        var konflikt = PlanEngine.Apply(state, [new PlanOperation { Op = PlanOperation.SetDraftSection, Key = "mvp", Text = "Von A" }], 2, 4, "Anna", Jetzt);
        var c = Assert.Single(konflikt.Conflicts);
        Assert.Equal("Entwurf · MVP-Umfang", c.Label);
        Assert.Equal("Von B", c.Theirs);
        Assert.Equal("Von A", c.Mine);
        Assert.Equal("Von B", konflikt.State.Draft.Sections["mvp"]);

        // Andere Teile auf alter Basis bleiben speicherbar.
        var anderes = PlanEngine.Apply(state, [new PlanOperation { Op = PlanOperation.SetDraftSection, Key = "risiken", Text = "R" }], 2, 4, "Anna", Jetzt);
        Assert.True(anderes.IsApplied);

        // Ausdruecklich ueberschreiben geht.
        var bewusst = PlanEngine.Apply(state, [new PlanOperation { Op = PlanOperation.SetDraftSection, Key = "mvp", Text = "Von A", Force = true }], 2, 4, "Anna", Jetzt);
        Assert.Equal("Von A", bewusst.State.Draft.Sections["mvp"]);
    }

    [Fact]
    public void Entwurfsaenderung_hebt_Bestaetigung_auf_und_markiert_Detailplanung()
    {
        var state = new PlanState();
        state.Draft.Confirmed = true;
        state.Detail.Started = true;
        state.Detail.BasedOnDraftRevision = 1;

        state = Anwenden(state, 1, 2, new PlanOperation { Op = PlanOperation.SetDraftSection, Key = "anforderungen", Text = "Neu: Export" });

        Assert.False(state.Draft.Confirmed);
        Assert.True(state.Draft.LastChangedRevision > state.Detail.BasedOnDraftRevision);

        state = Anwenden(state, 2, 3, new PlanOperation { Op = PlanOperation.AcknowledgeDraftChanges });
        Assert.Equal(state.Draft.LastChangedRevision, state.Detail.BasedOnDraftRevision);
    }

    [Fact]
    public void Entscheidungen_mit_Ersetzen()
    {
        var state = Anwenden(new PlanState(), 1, 2, Neu("p1", PlanElementKind.Phase));
        state = Anwenden(state, 2, 3, new PlanOperation
        {
            Op = PlanOperation.AddDecision, DecisionId = "d1", Text = "Web statt App", Reason = "Schneller",
            AffectedElementIds = ["p1", "unbekannt"], AffectedRequirements = "Mobil nutzbar"
        });
        var d1 = state.Decisions.Single();
        Assert.Equal(["p1"], d1.AffectedElementIds);
        Assert.Equal("Anna", d1.DecidedBy);

        state = Anwenden(state, 3, 4, new PlanOperation { Op = PlanOperation.AddDecision, DecisionId = "d2", Text = "Doch App", SupersedesId = "d1" });
        Assert.Equal("d2", state.Decisions.Single(d => d.Id == "d1").SupersededById);
        Assert.NotNull(PlanEngine.Apply(state, [new PlanOperation { Op = PlanOperation.AddDecision, Text = "x", SupersedesId = "d1" }], 4, 5, "Anna", Jetzt).Error);
    }

    [Fact]
    public void Aenderungen_in_Worten_ohne_interne_Kennungen()
    {
        var before = Anwenden(new PlanState(), 1, 2,
            Neu("p1", PlanElementKind.Phase, title: "Grundlagen"),
            Neu("p2", PlanElementKind.Phase, title: "Ausbau"));
        var after = Anwenden(before, 2, 3,
            new PlanOperation { Op = PlanOperation.UpdateElement, ElementId = "p1", Fields = new() { ["ziel"] = "Basis schaffen" } },
            new PlanOperation { Op = PlanOperation.MoveElement, ElementId = "p2", Index = 0 });

        var changes = PlanEngine.Diff(before, after);
        Assert.Contains(changes, c => c.Bereich == "Phase „Grundlagen“ · Ziel und Umfang" && c.Vorher is null && c.Nachher == "Basis schaffen");
        Assert.Contains(changes, c => c.Bereich.StartsWith("Reihenfolge") && c.Vorher == "Grundlagen → Ausbau" && c.Nachher == "Ausbau → Grundlagen");
        Assert.DoesNotContain(changes, c => c.Bereich.Contains("p1") || (c.Nachher ?? "").Contains("p2"));
    }

    [Fact]
    public void PROJECT_md_wird_in_Abschnitte_uebernommen_ohne_Verlust()
    {
        var sections = PlanMarkdown.ImportProjectMarkdown(
            "# Werkstatt\n\nWerkzeuge verleihen.\n\n## Ziel\nWeniger Suchen.\n\n## Zielgruppe\nHandwerker.\n\n## MVP\nAusleihe.\n\n## Technik\nWeb.\n");
        Assert.Contains("Werkzeuge verleihen.", sections["problem"]);
        Assert.Contains("Weniger Suchen.", sections["problem"]);
        Assert.Equal("Handwerker.", sections["zielgruppe"]);
        Assert.Equal("Ausleihe.", sections["mvp"]);
        Assert.Contains("### Technik", sections["anforderungen"]);
        Assert.Contains("Web.", sections["anforderungen"]);
    }

    [Fact]
    public void Export_enthaelt_Plan_offene_Punkte_und_Entscheidungen()
    {
        var state = Anwenden(new PlanState(), 1, 2,
            new PlanOperation { Op = PlanOperation.SetDraftSection, Key = "mvp", Text = "Ausleihe" },
            Neu("p1", PlanElementKind.Phase, title: "Grundlagen"),
            new PlanOperation { Op = PlanOperation.AddDecision, Text = "SQLite reicht" });
        state = Anwenden(state, 2, 3, new PlanOperation { Op = PlanOperation.UpdateElement, ElementId = "p1", Fields = new() { ["annahmen"] = "Ein Standort" } });
        state.Detail.Started = true;

        var markdown = PlanMarkdown.Export(state, "Werkstatt", 3, ["Gesamtstruktur: drei Phasen"]);
        Assert.Contains("### MVP-Umfang", markdown);
        Assert.Contains("P1 Phase: Grundlagen", markdown);
        Assert.Contains("(Annahme): Ein Standort", markdown);
        Assert.Contains("Offener KI-Vorschlag (nicht bestätigt): Gesamtstruktur: drei Phasen", markdown);
        Assert.Contains("**SQLite reicht**", markdown);
    }

    [Fact]
    public void KI_Antworten_werden_geprueft_nicht_geglaubt()
    {
        var state = Anwenden(new PlanState(), 1, 2, Neu("p1", PlanElementKind.Phase, title: "Grundlagen"));

        Assert.Null(PlanProposalBuilder.ExtractJson("Ich denke, wir sollten..."));
        var json = PlanProposalBuilder.ExtractJson("Hier:\n```json\n{\"zusammenfassung\":\"S\",\"fragen\":[\"Wer?\"],\"phasen\":[{\"titel\":\"Analyse\",\"ziel\":\"Verstehen\",\"unbekannt\":\"x\",\"arbeitspakete\":[{\"titel\":\"Interviews\",\"sprints\":[{\"titel\":\"S1\",\"pruefungen\":\"Review\"}]}]},{\"ziel\":\"ohne Titel\"}]}\n```\nfertig");
        Assert.NotNull(json);

        var built = PlanProposalBuilder.Build(PlanProposalBuilder.Struktur, json!.Value, state, null);
        Assert.Equal("S", built.Summary);
        Assert.Equal(["Wer?"], built.Questions);
        Assert.Equal(3, built.Items.Count);                       // Phase ohne Titel verworfen
        Assert.Equal("Neue Phase 2: Analyse", built.Items[0].Label);
        Assert.False(built.Items[0].Operation.Fields!.ContainsKey("unbekannt"));
        Assert.Equal(0, built.Items[1].ParentIndex);
        Assert.Equal(built.Items[0].Operation.ElementId, built.Items[1].Operation.ParentId);
        Assert.Equal(1, built.Items[2].ParentIndex);

        // Auswirkungen nur fuer existierende Kennungen.
        var impact = PlanProposalBuilder.Build(PlanProposalBuilder.Auswirkungen,
            PlanProposalBuilder.ExtractJson("{\"betroffen\":[{\"kennung\":\"P1\",\"grund\":\"MVP kleiner\"},{\"kennung\":\"P9\",\"grund\":\"?\"}]}")!.Value, state, null);
        var item = Assert.Single(impact.Items);
        Assert.Equal(PlanOperation.SetReview, item.Operation.Op);
        Assert.Equal("p1", item.Operation.ElementId);
    }

    // --- Anforderungen (20.10.2026) ------------------------------------------

    private static PlanOperation Anforderung(string id, string title, string? scope = null) =>
        new() { Op = PlanOperation.AddRequirement, ElementId = id, Title = title, Scope = scope, Priority = "Muss" };

    [Fact]
    public void Anforderungen_haben_Kennungen_Prioritaet_und_Umfang()
    {
        var state = Anwenden(new PlanState(), 1, 2, Anforderung("r1", "Erfassen", "mvp"), Anforderung("r2", "Erinnern"),
            Anforderung("r0", "Anmelden") with { Index = 0 });

        Assert.Equal(["Anmelden", "Erfassen", "Erinnern"], state.Requirements.OrderBy(r => r.Order).Select(r => r.Title));
        Assert.Equal("R2", PlanEngine.RequirementCodes(state)["r1"]);
        var r1 = state.Requirements.Single(r => r.Id == "r1");
        Assert.Equal(("muss", "mvp"), (r1.Priority, r1.Scope));
        Assert.Equal("offen", state.Requirements.Single(r => r.Id == "r2").Scope);

        var falsch = PlanEngine.Apply(state, [new PlanOperation { Op = PlanOperation.UpdateRequirement, ElementId = "r1", Scope = "irgendwann" }], 2, 3, "Anna", Jetzt);
        Assert.Equal("Unbekannter Umfang.", falsch.Error);
    }

    [Fact]
    public void Eine_geaenderte_oder_verworfene_Anforderung_markiert_was_sie_abdeckt()
    {
        var state = Anwenden(new PlanState(), 1, 2, Anforderung("r1", "Erfassen", "mvp"),
            Neu("p1", PlanElementKind.Phase), Neu("a1", PlanElementKind.Arbeitspaket, "p1") with { RequirementIds = ["r1"] },
            Neu("a2", PlanElementKind.Arbeitspaket, "p1"));

        // Nur verschoben: keine Markierung.
        state = Anwenden(state, 2, 3, new PlanOperation { Op = PlanOperation.MoveRequirement, ElementId = "r1", Index = 0 });
        Assert.Null(state.Elements.Single(e => e.Id == "a1").ReviewReason);

        state = Anwenden(state, 3, 4, new PlanOperation { Op = PlanOperation.UpdateRequirement, ElementId = "r1", Scope = "spaeter" });
        Assert.StartsWith("Anforderung R1 „Erfassen“ wurde geändert", state.Elements.Single(e => e.Id == "a1").ReviewReason);
        Assert.Null(state.Elements.Single(e => e.Id == "a2").ReviewReason);

        state = Anwenden(state, 4, 5, new PlanOperation { Op = PlanOperation.ClearReview, ElementId = "a1" },
            new PlanOperation { Op = PlanOperation.ArchiveRequirement, ElementId = "r1" });
        Assert.Contains("wurde verworfen", state.Elements.Single(e => e.Id == "a1").ReviewReason);
        Assert.Empty(PlanEngine.RequirementCodes(state));
    }

    [Fact]
    public void Anforderungen_werden_nicht_still_ueberschrieben()
    {
        var state = Anwenden(new PlanState(), 1, 2, Anforderung("r1", "Erfassen"));
        state = Anwenden(state, 2, 3, new PlanOperation { Op = PlanOperation.UpdateRequirement, ElementId = "r1", Title = "Erfassen am Tresen" });

        var veraltet = PlanEngine.Apply(state, [new PlanOperation { Op = PlanOperation.UpdateRequirement, ElementId = "r1", Title = "Erfassen per App" }], 2, 4, "Ben", Jetzt);
        var konflikt = Assert.Single(veraltet.Conflicts);
        Assert.Equal("requirement:r1", konflikt.Target);
        Assert.Contains("Erfassen am Tresen", konflikt.Theirs);
    }

    [Fact]
    public void Phasen_decken_keine_Anforderungen_ab_und_unbekannte_werden_abgewiesen()
    {
        var state = Anwenden(new PlanState(), 1, 2, Anforderung("r1", "Erfassen"), Neu("p1", PlanElementKind.Phase), Neu("a1", PlanElementKind.Arbeitspaket, "p1"));
        Assert.NotNull(PlanEngine.Apply(state, [new PlanOperation { Op = PlanOperation.SetElementRequirements, ElementId = "p1", RequirementIds = ["r1"] }], 2, 3, "Anna", Jetzt).Error);
        Assert.NotNull(PlanEngine.Apply(state, [new PlanOperation { Op = PlanOperation.SetElementRequirements, ElementId = "a1", RequirementIds = ["rx"] }], 2, 3, "Anna", Jetzt).Error);

        state = Anwenden(state, 2, 3, new PlanOperation { Op = PlanOperation.SetElementRequirements, ElementId = "a1", RequirementIds = ["r1", "r1"] });
        Assert.Equal(["r1"], state.Elements.Single(e => e.Id == "a1").RequirementIds);
        Assert.Contains(PlanEngine.Diff(new PlanState(), state), change => change.Bereich.StartsWith("Anforderung „Erfassen“ hinzugefügt"));
    }
}

using System.Text.Json;
using System.Text.RegularExpressions;
using MojoraClaude.Domain.ProjectStudio.Planning;

namespace MojoraClaude.Application.ProjectStudio.Planning;

/// <summary>Ein Eintrag eines KI-Vorschlags: eine pruefbare Aenderung mit vorher/nachher.</summary>
public sealed record PlanProposalItem(int Index, string Label, string? Vorher, string? Nachher, PlanOperation Operation, int? ParentIndex = null);

public sealed record PlanProposalDraft(string Summary, IReadOnlyList<string> Questions, IReadOnlyList<PlanProposalItem> Items);

/// <summary>
/// Uebersetzt die JSON-Antwort der KI in pruefbare Vorschlagseintraege - mit den
/// Regeln des Plans: nur bekannte Abschnitte/Felder, Kennungen statt IDs,
/// Hierarchie wie im Plan. Unbrauchbares wird weggelassen, nie erfunden.
/// </summary>
public static partial class PlanProposalBuilder
{
    public const string Entwurf = "entwurf";
    public const string Struktur = "struktur";
    public const string Element = "element";
    public const string Auswirkungen = "auswirkungen";
    public const string Rueckfragen = "rueckfragen";
    public const string Anforderungen = "anforderungen";
    public const string Mvp = "mvp";
    public const string Pruefung = "kontrolle";

    public static readonly IReadOnlyDictionary<string, string> KindLabels = new Dictionary<string, string>
    {
        [Rueckfragen] = "Rückfragen zur Idee",
        [Entwurf] = "Entwurf",
        [Anforderungen] = "Anforderungen",
        [Mvp] = "MVP-Abgrenzung",
        [Struktur] = "Projektstruktur",
        [Element] = "Überarbeitung",
        [Auswirkungen] = "Auswirkungen prüfen",
        [Pruefung] = "Plan prüfen"
    };

    /// <summary>Das JSON-Objekt aus der Antwort: der letzte ```json-Block, sonst das aeusserste {...}.</summary>
    public static JsonElement? ExtractJson(string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer)) return null;
        var candidates = new List<string>();
        foreach (Match match in FencedJson().Matches(answer)) candidates.Add(match.Groups[1].Value);
        candidates.Reverse();
        var first = answer.IndexOf('{');
        var last = answer.LastIndexOf('}');
        if (first >= 0 && last > first) candidates.Add(answer[first..(last + 1)]);

        foreach (var candidate in candidates)
        {
            try
            {
                using var document = JsonDocument.Parse(candidate, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                if (document.RootElement.ValueKind == JsonValueKind.Object) return document.RootElement.Clone();
            }
            catch (JsonException)
            {
                // naechster Kandidat
            }
        }

        return null;
    }

    public static PlanProposalDraft Build(string kind, JsonElement json, PlanState state, string? targetElementId)
    {
        var summary = Text(json, "zusammenfassung") ?? string.Empty;
        var questions = json.TryGetProperty("fragen", out var fragen) && fragen.ValueKind == JsonValueKind.Array
            ? fragen.EnumerateArray().Select(entry => entry.ValueKind == JsonValueKind.String ? entry.GetString() : null)
                .OfType<string>().Where(entry => entry.Trim().Length > 0).Select(entry => entry.Trim()).Take(20).ToList()
            : [];

        var items = kind switch
        {
            Entwurf or Rueckfragen => DraftItems(json, state),
            Anforderungen => RequirementItems(json, state),
            Mvp => [.. ScopeItems(json, state), .. DraftItems(json, state, ["mvp", "ausschluesse"])],
            Struktur => StructureItems(json, state),
            Element => ElementItems(json, state, targetElementId),
            Auswirkungen or Pruefung => ImpactItems(json, state),
            _ => []
        };

        return new(summary, questions, items);
    }

    private static List<PlanProposalItem> DraftItems(JsonElement json, PlanState state, IReadOnlyList<string>? only = null)
    {
        var items = new List<PlanProposalItem>();
        if (!json.TryGetProperty("abschnitte", out var sections) || sections.ValueKind != JsonValueKind.Object) return items;
        foreach (var (key, label) in DraftSections.All)
        {
            if (only is not null && !only.Contains(key)) continue;
            if (Text(sections, key) is not { } text) continue;
            var before = state.Draft.Sections.GetValueOrDefault(key);
            if (before?.Trim() == text.Trim()) continue;
            items.Add(new(items.Count, $"Entwurf · {label}", before, text,
                new PlanOperation { Op = PlanOperation.SetDraftSection, Key = key, Text = text }));
        }

        return items;
    }

    /// <summary>Neue Anforderungen und Aenderungen an bestehenden (per Kennung R1 …).</summary>
    private static List<PlanProposalItem> RequirementItems(JsonElement json, PlanState state)
    {
        var items = new List<PlanProposalItem>();
        var byCode = PlanEngine.RequirementCodes(state).ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);
        var codes = PlanEngine.RequirementCodes(state);
        var next = codes.Count;

        foreach (var entry in Array(json, "anforderungen"))
        {
            var title = Text(entry, "titel");
            var priority = RequirementValues.NormalizePriority(Text(entry, "prioritaet") ?? Text(entry, "priorität"));
            var scope = RequirementValues.NormalizeScope(Text(entry, "umfang"));
            var fields = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var (key, _) in RequirementValues.Fields)
                if (Text(entry, key) is { } value) fields[key] = value;

            if (Text(entry, "kennung") is { } code && byCode.TryGetValue(code.Trim(), out var id))
            {
                var existing = state.Requirements.First(requirement => requirement.Id == id);
                var changedFields = fields.Where(field => existing.Fields.GetValueOrDefault(field.Key)?.Trim() != field.Value?.Trim())
                    .ToDictionary(field => field.Key, field => field.Value);
                var newTitle = title is not null && title.Trim() != existing.Title.Trim() ? title : null;
                var newPriority = priority is not null && priority != existing.Priority ? priority : null;
                var newScope = scope is not null && scope != existing.Scope ? scope : null;
                if (newTitle is null && newPriority is null && newScope is null && changedFields.Count == 0) continue;
                var operation = new PlanOperation
                {
                    Op = PlanOperation.UpdateRequirement, ElementId = id, Title = newTitle, Priority = newPriority, Scope = newScope,
                    Fields = changedFields.Count == 0 ? null : changedFields
                };
                var after = PlanEngine.SummarizeRequirement(Preview(existing, operation));
                items.Add(new(items.Count, $"{codes[id]} „{PlanEngine.Shorten(existing.Title)}“ ändern", PlanEngine.SummarizeRequirement(existing), after, operation));
                continue;
            }

            if (title is null) continue;
            var add = new PlanOperation
            {
                Op = PlanOperation.AddRequirement, ElementId = PlanEngine.NewId("r"),
                Title = title.Length > PlanEngine.MaxTitleLength ? title[..PlanEngine.MaxTitleLength] : title,
                Priority = priority ?? RequirementValues.Soll, Scope = scope ?? RequirementValues.Offen, Fields = fields
            };
            items.Add(new(items.Count, $"Neue Anforderung R{++next}: {title}", null,
                PlanEngine.SummarizeRequirement(Preview(new PlanRequirement { Title = title }, add)), add));
        }

        return items;
    }

    /// <summary>MVP-Abgrenzung: der Umfang je Anforderung, mit Grund.</summary>
    private static List<PlanProposalItem> ScopeItems(JsonElement json, PlanState state)
    {
        var items = new List<PlanProposalItem>();
        var codes = PlanEngine.RequirementCodes(state);
        var byCode = codes.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Array(json, "umfang"))
        {
            if (Text(entry, "kennung") is not { } code || !byCode.TryGetValue(code.Trim(), out var id)) continue;
            if (RequirementValues.NormalizeScope(Text(entry, "umfang")) is not { } scope) continue;
            var requirement = state.Requirements.First(candidate => candidate.Id == id);
            var reason = Text(entry, "grund");
            if (scope == requirement.Scope) continue;
            var fields = reason is null ? null : new Dictionary<string, string?> { ["grund"] = reason };
            items.Add(new(items.Count, $"{codes[id]} „{PlanEngine.Shorten(requirement.Title)}“: {RequirementValues.ScopeLabel(scope)}",
                RequirementValues.ScopeLabel(requirement.Scope),
                RequirementValues.ScopeLabel(scope) + (reason is null ? string.Empty : $"\nGrund: {reason}"),
                new PlanOperation { Op = PlanOperation.UpdateRequirement, ElementId = id, Scope = scope, Fields = fields }));
        }

        return items;
    }

    private static PlanRequirement Preview(PlanRequirement requirement, PlanOperation operation)
    {
        var preview = new PlanRequirement
        {
            Title = operation.Title ?? requirement.Title,
            Priority = operation.Priority ?? requirement.Priority,
            Scope = operation.Scope ?? requirement.Scope,
            Fields = new Dictionary<string, string>(requirement.Fields, StringComparer.Ordinal)
        };
        foreach (var (key, value) in operation.Fields ?? [])
            if (string.IsNullOrWhiteSpace(value)) preview.Fields.Remove(key);
            else preview.Fields[key] = value;
        return preview;
    }

    private static List<string>? RequirementRefs(JsonElement source, PlanState state)
    {
        if (!source.TryGetProperty("anforderungen", out var refs) || refs.ValueKind != JsonValueKind.Array) return null;
        var byCode = PlanEngine.RequirementCodes(state).ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);
        var ids = refs.EnumerateArray().Select(entry => entry.ValueKind == JsonValueKind.String ? entry.GetString()?.Trim() : null)
            .Select(code => code is not null && byCode.TryGetValue(code, out var id) ? id : null).OfType<string>().Distinct().ToList();
        return ids.Count == 0 ? null : ids;
    }

    private static List<PlanProposalItem> StructureItems(JsonElement json, PlanState state)
    {
        var items = new List<PlanProposalItem>();
        var phaseIndex = PlanEngine.ChildrenOf(state, null).Count(element => element.Kind == PlanElementKind.Phase && !element.Archived);

        foreach (var phase in Array(json, "phasen"))
        {
            var phaseItem = Add(items, PlanElementKind.Phase, phase, null, null, $"Neue Phase {++phaseIndex}", state);
            if (phaseItem is null) continue;
            foreach (var paket in Array(phase, "arbeitspakete"))
            {
                var paketItem = Add(items, PlanElementKind.Arbeitspaket, paket, phaseItem.Operation.ElementId, phaseItem.Index, "Neues Arbeitspaket", state);
                if (paketItem is null) continue;
                foreach (var sprint in Array(paket, "sprints"))
                    Add(items, PlanElementKind.Sprint, sprint, paketItem.Operation.ElementId, paketItem.Index, "Neuer Sprint", state);
            }

            foreach (var sprint in Array(phase, "sprints"))
                Add(items, PlanElementKind.Sprint, sprint, phaseItem.Operation.ElementId, phaseItem.Index, "Neuer Sprint", state);
        }

        foreach (var paket in Array(json, "backlog"))
        {
            var paketItem = Add(items, PlanElementKind.Arbeitspaket, paket, null, null, "Neues Arbeitspaket im Backlog", state);
            if (paketItem is null) continue;
            foreach (var sprint in Array(paket, "sprints"))
                Add(items, PlanElementKind.Sprint, sprint, paketItem.Operation.ElementId, paketItem.Index, "Neuer Sprint", state);
        }

        return items;
    }

    private static List<PlanProposalItem> ElementItems(JsonElement json, PlanState state, string? targetElementId)
    {
        var items = new List<PlanProposalItem>();
        var element = state.Elements.FirstOrDefault(candidate => candidate.Id == targetElementId);
        if (element is null) return items;

        if (json.TryGetProperty("element", out var proposed) && proposed.ValueKind == JsonValueKind.Object)
        {
            var title = Text(proposed, "titel");
            var fields = FieldsOf(proposed, element.Kind)
                .Where(field => element.Fields.GetValueOrDefault(field.Key)?.Trim() != field.Value?.Trim())
                .ToDictionary(field => field.Key, field => field.Value);
            if (title?.Trim() == element.Title.Trim()) title = null;
            if (title is not null || fields.Count > 0)
            {
                var before = string.Join("\n", (title is null ? [] : new[] { $"Titel: {element.Title}" })
                    .Concat(fields.Keys.Select(key => $"{PlanElementFields.LabelOf(element.Kind, key)}: {element.Fields.GetValueOrDefault(key) ?? "(leer)"}")));
                var after = string.Join("\n", (title is null ? [] : new[] { $"Titel: {title}" })
                    .Concat(fields.Select(field => $"{PlanElementFields.LabelOf(element.Kind, field.Key)}: {field.Value}")));
                items.Add(new(items.Count, $"{PlanEngine.ElementLabel(state, element)} überarbeiten", before, after,
                    new PlanOperation { Op = PlanOperation.UpdateElement, ElementId = element.Id, Title = title, Fields = fields }));
            }
        }

        if (element.Kind != PlanElementKind.Phase && json.TryGetProperty("element", out var target) && RequirementRefs(target, state) is { } refs
            && !refs.OrderBy(id => id).SequenceEqual(element.RequirementIds.OrderBy(id => id)))
        {
            var codes = PlanEngine.RequirementCodes(state);
            string Names(IEnumerable<string> ids) => string.Join(", ", ids.Select(id => codes.GetValueOrDefault(id) ?? "verworfen"));
            items.Add(new(items.Count, $"{PlanEngine.ElementLabel(state, element)}: Anforderungen zuordnen",
                element.RequirementIds.Count == 0 ? null : Names(element.RequirementIds), Names(refs),
                new PlanOperation { Op = PlanOperation.SetElementRequirements, ElementId = element.Id, RequirementIds = refs }));
        }

        foreach (var child in Array(json, "neue_unterelemente"))
        {
            var art = Text(child, "art")?.ToLowerInvariant() ?? string.Empty;
            var kind = art.StartsWith("arbeit", StringComparison.Ordinal) ? PlanElementKind.Arbeitspaket : PlanElementKind.Sprint;
            if (element.Kind == PlanElementKind.Sprint) break;
            if (element.Kind == PlanElementKind.Arbeitspaket && kind != PlanElementKind.Sprint) continue;
            var source = child.TryGetProperty("felder", out var felder) && felder.ValueKind == JsonValueKind.Object ? Merge(child, felder) : child;
            Add(items, kind, source, element.Id, null, $"Neues {(kind == PlanElementKind.Sprint ? "Sprint" : "Arbeitspaket")} unter {element.Title}", state);
        }

        return items;
    }

    private static List<PlanProposalItem> ImpactItems(JsonElement json, PlanState state)
    {
        var items = new List<PlanProposalItem>();
        var byCode = PlanEngine.Codes(state).ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Array(json, "betroffen"))
        {
            var code = Text(entry, "kennung");
            var reason = Text(entry, "grund") ?? "Überprüfung empfohlen";
            if (code is null || !byCode.TryGetValue(code.Trim(), out var id)) continue;
            var element = state.Elements.First(candidate => candidate.Id == id);
            items.Add(new(items.Count, $"{code} {PlanEngine.ElementLabel(state, element)} prüfen", element.ReviewReason, $"Prüfhinweis: {reason}",
                new PlanOperation { Op = PlanOperation.SetReview, ElementId = id, Reason = $"KI-Hinweis: {reason}" }));
        }

        return items;
    }

    private static PlanProposalItem? Add(List<PlanProposalItem> items, PlanElementKind kind, JsonElement source, string? parentId, int? parentIndex, string label,
        PlanState? state = null)
    {
        var title = Text(source, "titel");
        if (title is null) return null;
        var fields = FieldsOf(source, kind);
        // Die strukturierte Zuordnung ersetzt das Freitextfeld - die KI nennt Kennungen.
        var refs = kind == PlanElementKind.Phase || state is null ? null : RequirementRefs(source, state);
        if (refs is not null) fields.Remove("anforderungen");
        var operation = new PlanOperation
        {
            Op = PlanOperation.AddElement,
            ElementId = PlanEngine.NewId("e"),
            Kind = kind,
            ParentId = parentId,
            Title = title.Length > PlanEngine.MaxTitleLength ? title[..PlanEngine.MaxTitleLength] : title,
            Fields = fields,
            RequirementIds = refs
        };
        var codes = state is null ? [] : PlanEngine.RequirementCodes(state);
        var after = string.Join("\n", new[] { title }
            .Concat(refs is null ? [] : [$"Anforderungen: {string.Join(", ", refs.Select(id => codes.GetValueOrDefault(id) ?? id))}"])
            .Concat(fields.Select(field => $"{PlanElementFields.LabelOf(kind, field.Key)}: {field.Value}")));
        var item = new PlanProposalItem(items.Count, $"{label}: {title}", null, after, operation, parentIndex);
        items.Add(item);
        return item;
    }

    private static Dictionary<string, string?> FieldsOf(JsonElement source, PlanElementKind kind)
    {
        var fields = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var (key, _) in PlanElementFields.For(kind))
            if (Text(source, key) is { } value) fields[key] = value;
        return fields;
    }

    private static JsonElement Merge(JsonElement child, JsonElement felder)
    {
        var merged = new Dictionary<string, JsonElement>();
        foreach (var property in child.EnumerateObject()) merged[property.Name] = property.Value;
        foreach (var property in felder.EnumerateObject()) merged[property.Name] = property.Value;
        return JsonSerializer.SerializeToElement(merged);
    }

    private static IEnumerable<JsonElement> Array(JsonElement json, string name) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(name, out var array) && array.ValueKind == JsonValueKind.Array
            ? array.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).Take(100)
            : [];

    private static string? Text(JsonElement json, string name)
    {
        if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty(name, out var value)) return null;
        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Array => string.Join("\n", value.EnumerateArray().Select(entry => entry.ValueKind == JsonValueKind.String ? $"- {entry.GetString()}" : entry.ToString())),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.ToString(),
            _ => null
        };
        text = text?.Trim();
        return string.IsNullOrEmpty(text) ? null : text.Length > PlanEngine.MaxTextLength ? text[..PlanEngine.MaxTextLength] : text;
    }

    [GeneratedRegex(@"```(?:json)?\s*\n(.*?)```", RegexOptions.Singleline)]
    private static partial Regex FencedJson();
}

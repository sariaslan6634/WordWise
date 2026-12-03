namespace WordWise.Application.Features.Words
{
    /// <summary>Altyazıda tıklanan sözcüğün düzensiz bir biçim olduğunu anlatan bilgi (went → go).</summary>
    public sealed record IrregularForm(string Form, string Base, string Kind, string Description, string Summary);

    /// <summary>
    /// Düzensiz fiil (went, gone), düzensiz çoğul (children), düzensiz karşılaştırma (better) ve am/is/are/has/does/goes
    /// biçimlerinin ana sözcüğünü bulur. Sözlüğümüzde çekimli biçimler tutulmadığı için bu tablo kod içindedir; veri gerektirmez.
    /// </summary>
    public static class IrregularForms
    {
        // "ana|geçmiş(ler)|ortaç(lar)" — alternatifler "/" ile ayrılır.
        private static readonly string[] Verbs =
        {
            "be|was/were|been",
            "arise|arose|arisen",
            "awake|awoke|awoken",
            "bear|bore|borne/born",
            "beat|beat|beaten",
            "become|became|become",
            "begin|began|begun",
            "bend|bent|bent",
            "bet|bet|bet",
            "bind|bound|bound",
            "bite|bit|bitten",
            "bleed|bled|bled",
            "blow|blew|blown",
            "break|broke|broken",
            "breed|bred|bred",
            "bring|brought|brought",
            "broadcast|broadcast|broadcast",
            "build|built|built",
            "burn|burnt/burned|burnt/burned",
            "burst|burst|burst",
            "buy|bought|bought",
            "cast|cast|cast",
            "catch|caught|caught",
            "choose|chose|chosen",
            "cling|clung|clung",
            "come|came|come",
            "cost|cost|cost",
            "creep|crept|crept",
            "cut|cut|cut",
            "deal|dealt|dealt",
            "dig|dug|dug",
            "do|did|done",
            "draw|drew|drawn",
            "dream|dreamt/dreamed|dreamt/dreamed",
            "drink|drank|drunk",
            "drive|drove|driven",
            "eat|ate|eaten",
            "fall|fell|fallen",
            "feed|fed|fed",
            "feel|felt|felt",
            "fight|fought|fought",
            "find|found|found",
            "flee|fled|fled",
            "fling|flung|flung",
            "fly|flew|flown",
            "forbid|forbade|forbidden",
            "forecast|forecast|forecast",
            "foresee|foresaw|foreseen",
            "forget|forgot|forgotten",
            "forgive|forgave|forgiven",
            "freeze|froze|frozen",
            "get|got|gotten/got",
            "give|gave|given",
            "go|went|gone",
            "grind|ground|ground",
            "grow|grew|grown",
            "hang|hung|hung",
            "have|had|had",
            "hear|heard|heard",
            "hide|hid|hidden",
            "hit|hit|hit",
            "hold|held|held",
            "hurt|hurt|hurt",
            "keep|kept|kept",
            "kneel|knelt|knelt",
            "know|knew|known",
            "lay|laid|laid",
            "lead|led|led",
            "leap|leapt/leaped|leapt/leaped",
            "learn|learnt/learned|learnt/learned",
            "leave|left|left",
            "lend|lent|lent",
            "let|let|let",
            "lie|lay|lain",
            "light|lit|lit",
            "lose|lost|lost",
            "make|made|made",
            "mean|meant|meant",
            "meet|met|met",
            "mistake|mistook|mistaken",
            "overcome|overcame|overcome",
            "overtake|overtook|overtaken",
            "oversee|oversaw|overseen",
            "pay|paid|paid",
            "put|put|put",
            "quit|quit|quit",
            "read|read|read",
            "rebuild|rebuilt|rebuilt",
            "ride|rode|ridden",
            "ring|rang|rung",
            "rise|rose|risen",
            "run|ran|run",
            "say|said|said",
            "see|saw|seen",
            "seek|sought|sought",
            "sell|sold|sold",
            "send|sent|sent",
            "set|set|set",
            "shake|shook|shaken",
            "shine|shone|shone",
            "shoot|shot|shot",
            "show|showed|shown",
            "shrink|shrank|shrunk",
            "shut|shut|shut",
            "sing|sang|sung",
            "sink|sank|sunk",
            "sit|sat|sat",
            "sleep|slept|slept",
            "slide|slid|slid",
            "smell|smelt/smelled|smelt/smelled",
            "speak|spoke|spoken",
            "speed|sped|sped",
            "spell|spelt/spelled|spelt/spelled",
            "spend|spent|spent",
            "spill|spilt/spilled|spilt/spilled",
            "spin|spun|spun",
            "spit|spat|spat",
            "split|split|split",
            "spread|spread|spread",
            "spring|sprang|sprung",
            "stand|stood|stood",
            "steal|stole|stolen",
            "stick|stuck|stuck",
            "sting|stung|stung",
            "stink|stank|stunk",
            "strike|struck|struck",
            "swear|swore|sworn",
            "sweep|swept|swept",
            "swim|swam|swum",
            "swing|swung|swung",
            "take|took|taken",
            "teach|taught|taught",
            "tear|tore|torn",
            "tell|told|told",
            "think|thought|thought",
            "throw|threw|thrown",
            "undergo|underwent|undergone",
            "understand|understood|understood",
            "undo|undid|undone",
            "upset|upset|upset",
            "wake|woke|woken",
            "wear|wore|worn",
            "weave|wove|woven",
            "weep|wept|wept",
            "win|won|won",
            "wind|wound|wound",
            "withdraw|withdrew|withdrawn",
            "withstand|withstood|withstood",
            "write|wrote|written",
        };

        // "tekil|çoğul"
        private static readonly string[] Plurals =
        {
            "child|children",
            "man|men",
            "woman|women",
            "person|people",
            "foot|feet",
            "tooth|teeth",
            "mouse|mice",
            "goose|geese",
            "ox|oxen",
            "louse|lice",
            "life|lives",
            "wife|wives",
            "knife|knives",
            "leaf|leaves",
            "wolf|wolves",
            "half|halves",
            "shelf|shelves",
            "thief|thieves",
            "calf|calves",
            "loaf|loaves",
            "self|selves",
            "elf|elves",
            "scarf|scarves",
            "analysis|analyses",
            "crisis|crises",
            "criterion|criteria",
            "phenomenon|phenomena",
            "cactus|cacti",
            "fungus|fungi",
            "nucleus|nuclei",
            "stimulus|stimuli",
            "bacterium|bacteria",
            "datum|data",
            "medium|media",
            "die|dice",
            "thesis|theses",
            "hypothesis|hypotheses",
            "axis|axes",
            "basis|bases",
        };

        // "sıfat|karşılaştırma|üstünlük"
        private static readonly string[] Comparatives =
        {
            "good|better|best",
            "bad|worse|worst",
            "far|farther|farthest",
        };

        // "biçim|ana" (şimdiki zaman, 3. tekil kişi)
        private static readonly string[] Presents =
        {
            "am|be",
            "is|be",
            "are|be",
            "has|have",
            "does|do",
            "goes|go",
        };

        private static readonly Dictionary<string, IrregularForm> Index = Build();

        /// <summary>Sözcük düzensiz bir biçimse bilgisini, değilse null döner. Ana sözcüğün kendisi (go, child...) için de null döner.</summary>
        public static IrregularForm? Find(string raw) =>
            Index.TryGetValue(WordForms.Clean(raw), out var form) ? form : null;

        /// <summary>Ana sözcüğün düzensiz biçimleri (go → went, gone, goes; child → children...). Yoksa boş liste.</summary>
        public static IReadOnlyList<string> FormsOf(string baseWord)
        {
            var key = WordForms.Clean(baseWord);
            return Index.Values.Where(f => string.Equals(f.Base, key, StringComparison.Ordinal)).Select(f => f.Form).Distinct().ToList();
        }

        private static Dictionary<string, IrregularForm> Build()
        {
            var index = new Dictionary<string, IrregularForm>(StringComparer.Ordinal);

            foreach (var line in Verbs)
            {
                var parts = line.Split('|');
                var baseForm = parts[0];
                var pasts = parts[1].Split('/');
                var participles = parts[2].Split('/');
                var summary = $"{baseForm} – {parts[1]} – {parts[2]}";
                foreach (var form in pasts.Concat(participles).Distinct())
                {
                    if (form == baseForm) continue;
                    var isPast = pasts.Contains(form);
                    var isParticiple = participles.Contains(form);
                    var (kind, description) = (isPast, isParticiple) switch
                    {
                        (true, true) => ("PastAndParticiple", $"{baseForm} fiilinin 2. ve 3. hali (V2 · V3)"),
                        (true, false) => ("Past", $"{baseForm} fiilinin 2. hali (V2 · past simple)"),
                        _ => ("Participle", $"{baseForm} fiilinin 3. hali (V3 · past participle)"),
                    };
                    index.TryAdd(form, new IrregularForm(form, baseForm, kind, description, summary));
                }
            }

            foreach (var line in Presents)
            {
                var parts = line.Split('|');
                index.TryAdd(parts[0], new IrregularForm(parts[0], parts[1], "Present", $"{parts[1]} fiilinin şimdiki zaman biçimi ({parts[0]})", $"{parts[1]} → {parts[0]}"));
            }

            foreach (var line in Plurals)
            {
                var parts = line.Split('|');
                index.TryAdd(parts[1], new IrregularForm(parts[1], parts[0], "Plural", $"{parts[0]} isminin düzensiz çoğulu", $"{parts[0]} → {parts[1]}"));
            }

            foreach (var line in Comparatives)
            {
                var parts = line.Split('|');
                var summary = $"{parts[0]} – {parts[1]} – {parts[2]}";
                index.TryAdd(parts[1], new IrregularForm(parts[1], parts[0], "Comparative", $"{parts[0]} sözcüğünün karşılaştırma (daha …) hali", summary));
                index.TryAdd(parts[2], new IrregularForm(parts[2], parts[0], "Superlative", $"{parts[0]} sözcüğünün en üstünlük (en …) hali", summary));
            }

            return index;
        }
    }
}

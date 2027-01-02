using Domain.Source;
using Domain.Source.Checking;
using Domain.Source.Data;
using Domain.Source.Cli;
using Domain.Source.Server;
using Domain.Source.Releases;
using Domain.Source.Rendering;

const string Usage = """
    domainsrc — Domain Source command-line tool

    Usage:
      domainsrc check  [--root DIR] [--no-fix]     check records, IDs, references and styles;
                                                   adds missing paragraph IDs and writes aliases
                                                   as full addresses unless --no-fix (chapter
                                                   openings are only reported)
      domainsrc build  [--root DIR] [--out DIR]    check, then write the HTML page and the JSON bundle
                       [--mono]                    (default out/); --mono draws the page in black and white.
                                                   A book bakes from the ruleset_version its publication.yaml names
      domainsrc score  [--root DIR]                every species and subspecies, Origin and History scored against the rates in
                                                   data/valuations/, line by line, with any off the target flagged
      domainsrc notes  FROM [TO] [--root DIR]      patch notes between two releases: git revisions such as
                       [--title TEXT]              tags; TO defaults to the files as they are now. For a book
                                                   with its own ruleset, these are ruleset versions
      domainsrc edit   [--root DIR] [--port N]     open the editor in a browser (project tree, text,
                       [--no-open]                 preview, properties, and the format editor);
                                                   the editor window shows the same thing
      domainsrc format [--root DIR] [--port N]     open the format editor for theme.yaml presets
                       [--no-open]
      domainsrc matter [--root DIR]                add the standard covers, front matter and back matter a project lacks
      domainsrc migrate [--root DIR]               move passage files to the chapter layout: paragraphs.txt
                                                   plus section and sidebar files, keeping every ID

    The root is found by walking up from the current folder to the one holding theme.yaml. A book
    finds its rules in the folder its publication.yaml's ruleset: line names (../domain-ruleset).
    """;

if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
{
    Console.WriteLine(Usage);
    return args.Length == 0 ? 1 : 0;
}

var command = args[0];
string? Opt(string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;
bool Flag(string name) => args.Contains(name);

var root = Opt("--root") is { } r ? Path.GetFullPath(r) : Paths.FindRoot(Directory.GetCurrentDirectory());
if (root is null)
{
    Console.Error.WriteLine("Couldn't find the project (a folder with theme.yaml and text/publication.yaml). Run it in the book's folder, or use --root.");
    return 2;
}

switch (command)
{
    case "check":
        return Commands.Check(root, fix: !Flag("--no-fix"));
    case "build":
        return Commands.Build(root, Opt("--out") is { } o ? Path.GetFullPath(o) : Path.Combine(root, "out"), Flag("--mono"));
    case "score":
        return Commands.Score(root);
    case "notes":
        var revs = args.Skip(1).TakeWhile(a => !a.StartsWith("--")).ToArray();
        if (revs.Length is < 1 or > 2)
        {
            Console.Error.WriteLine("notes needs a release to compare from, like `domainsrc notes v0.7`, and optionally one to compare to.");
            return 1;
        }
        return Commands.Notes(root, revs[0], revs.ElementAtOrDefault(1), Opt("--title"));
    case "matter":
        try
        {
            var added = Domain.Source.Projects.MatterMaker.AddStandard(root);
            Console.WriteLine(added.Count == 0 ? "The project already has the standard covers, front matter and back matter." : "Added: " + string.Join("; ", added) + ".");
            return Commands.Check(root, fix: false);
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    case "migrate":
        try
        {
            var report = Domain.Source.Prose.Migrator.Run(root);
            Console.WriteLine($"Moved {report.Chapters} chapter(s) to the section layout: {report.Sections} section(s), " +
                              $"{report.Sidebars} sidebar(s)" + (report.IdsAdded > 0 ? $", after adding {report.IdsAdded} missing ID(s)" : "") + ".");
            return Commands.Check(root, fix: false);
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    case "format":
        var port = int.TryParse(Opt("--port"), out var p) ? p : 5170;
        await new FormatServer(root, port).RunAsync(openBrowser: !Flag("--no-open"), page: "format");
        return 0;
    case "edit":
        var editPort = int.TryParse(Opt("--port"), out var ep) ? ep : 5170;
        await new FormatServer(root, editPort).RunAsync(openBrowser: !Flag("--no-open"));
        return 0;
    default:
        Console.Error.WriteLine($"Unknown command '{command}'.\n");
        Console.WriteLine(Usage);
        return 1;
}

namespace Domain.Source.Cli
{
    static class Commands
    {
        public static int Check(string root, bool fix)
        {
            var repo = SourceRepo.Load(root);
            var result = Checker.Check(repo);
            Print(result.Diagnostics);

            if (result.MissingIds.Count > 0)
            {
                if (fix)
                {
                    var added = IdWriter.AddMissing(repo, result.MissingIds);
                    Console.WriteLine($"Added {added} missing ID(s) to the passage files.");
                }
                else
                {
                    Console.WriteLine($"{result.MissingIds.Count} block(s) have no ID; run check without --no-fix to add them.");
                }
            }
            if (result.Unplaced.Count > 0)
            {
                if (fix)
                {
                    var placed = Domain.Source.Prose.SectionFiles.PlaceUnlisted(SourceRepo.Load(root));
                    Console.WriteLine($"Placed {placed} new block(s) in the section of the block before each.");
                }
                else
                {
                    Console.WriteLine($"{result.Unplaced.Count} block(s) aren't in any section; run check without --no-fix to place them.");
                }
            }
            // check reports the openings it would mark but leaves the chapter files alone: the editor
            // writes {dropword:Word} into a chapter when its section opens, or with Check and tidy.
            if (result.MissingDropWords.Count > 0)
                Console.WriteLine($"{result.MissingDropWords.Count} chapter opening(s) aren't written in as {{dropword:...}} yet; the editor writes each in when its section opens.");
            if (result.AliasUses.Count > 0)
            {
                if (fix)
                {
                    var expanded = Aliases.ExpandInFiles(repo);
                    Console.WriteLine($"Wrote {expanded} alias(es) as full addresses, like @[body] as @[domain.body].");
                }
                else
                {
                    Console.WriteLine($"{result.AliasUses.Sum(u => u.Uses)} reference(s) use an alias; run check without --no-fix to write the full addresses.");
                }
            }
            return Summary(result.Diagnostics, repo);
        }

        public static int Build(string root, string outDir, bool mono)
        {
            var repo = SourceRepo.Load(root);
            string? pinned = null;
            (string From, string To)? shown = null;
            try
            {
                // A book that names its ruleset version bakes from that version's files, not the
                // ruleset folder as it is, so the numbers printed match the version the book states.
                if (repo.HasOwnRuleset && repo.RulesetVersion is { } version && Directory.Exists(repo.RulesetRoot))
                {
                    try { pinned = GitSnapshot.Export(repo.RulesetRoot, version); }
                    catch (InvalidOperationException ex)
                    {
                        Console.Error.WriteLine($"Build stopped: the book bakes from ruleset version {version}, which couldn't be read. {ex.Message}");
                        return 1;
                    }
                    if (GitSnapshot.DriftFrom(repo.RulesetRoot, version) is { } drift)
                        Console.WriteLine($"Note: baking from ruleset {version}; the ruleset folder has {drift}, which this book leaves out.");
                    else Console.WriteLine($"Baking from ruleset {version}.");
                    var working = repo.RulesetRoot;
                    repo = SourceRepo.Load(root, pinned);
                    // Name the pinned files as the ruleset's, at that version, not by their temp folder.
                    shown = (Paths.Rel(root, pinned) + "/", Paths.Rel(root, working) + "@" + version + "/");
                }
                else if (repo.HasOwnRuleset)
                    Console.WriteLine("Note: publication.yaml names no ruleset_version, so this bakes from the ruleset folder as it is.");
                return Bake(repo, outDir, mono, shown);
            }
            finally
            {
                if (pinned is not null) try { Directory.Delete(pinned, recursive: true); } catch (IOException) { }
            }
        }

        static int Bake(SourceRepo repo, string outDir, bool mono, (string From, string To)? shown)
        {
            var result = Checker.Check(repo);
            Print(result.Diagnostics, shown);
            if (result.Diagnostics.HasErrors)
            {
                Console.Error.WriteLine("Build stopped: fix the errors above first.");
                return 1;
            }
            if (result.MissingIds.Count > 0)
                Console.WriteLine($"Note: {result.MissingIds.Count} block(s) have no ID yet; run `domainsrc check` to add them.");
            var page = SiteBuilder.Build(repo, outDir, mono);
            Console.WriteLine($"Built {page}" + (mono ? " in black and white" : ""));
            Console.WriteLine($"Built {BundleWriter.Write(repo, outDir)}");
            return 0;
        }

        public static int Score(string root)
        {
            var repo = SourceRepo.Load(root);
            var rates = Valuation.Load(repo.Data, out var problem);
            if (rates is null)
            {
                Console.Error.WriteLine(problem);
                return 1;
            }
            int off = 0, errors = 0;
            foreach (var card in Scorer.All(repo.Data, rates))
            {
                bool flagged = Math.Abs(card.Drift) > card.Tolerance;
                if (flagged) off++;
                Console.WriteLine($"{card.Name} ({card.Subspecies}): {card.Total} of {card.Target}" + (flagged ? "  <-- off the target" : ""));
                foreach (var l in card.Lines)
                    Console.WriteLine($"    {l.Label,-13} {l.Value,-26} -> {l.Points}");
                if (card.UsesBudget)
                    Console.WriteLine($"    {"Features",-13} {"budget " + card.Budget + ", none entered",-26} -> {card.Budget}");
                else
                    foreach (var f in card.Features)
                        Console.WriteLine($"    {"Feature",-13} {f.Name + (f.InSpecies ? " (species)" : ""),-26} -> {f.Points}");
                foreach (var p in card.Problems)
                {
                    if (p.Severity == "error") errors++;
                    Console.WriteLine($"    {p.Severity}: {p.Message}");
                }
            }
            // The Origins and Histories, each against its own budget (Matt, 2026-12-27).
            if (rates.BackgroundProblem is { } bp) { Console.WriteLine(bp); errors++; }
            foreach (var card in BackgroundScorer.All(repo.Data, rates))
            {
                bool flagged = Math.Abs(card.Drift) > card.Tolerance;
                if (flagged) off++;
                Console.WriteLine($"{card.Name} ({card.Id}): {card.Total} of {card.Target}" + (flagged ? "  <-- off the target" : ""));
                foreach (var l in card.Lines)
                    Console.WriteLine($"    {l.Label,-22} {l.Value,-30} -> {l.Points}");
                foreach (var f in card.Features)
                    Console.WriteLine($"    {"Feature",-22} {f.Name,-30} -> {f.Points}");
                foreach (var p in card.Problems)
                {
                    if (p.Severity == "error") errors++;
                    Console.WriteLine($"    {p.Severity}: {p.Message}");
                }
            }
            Console.WriteLine($"Scored against {rates.Id}: species target {rates.Target}, a drift of {rates.Tolerance} is fine" +
                (rates.Origin is { } o ? $"; Origins {o.Target}" : "") + (rates.History is { } h ? $"; Histories {h.Target}" : "") +
                $". {off} off the target, {errors} error(s).");
            return errors > 0 ? 1 : 0;
        }

        public static int Notes(string root, string from, string? to, string? title)
        {
            var temps = new List<string>();
            try
            {
                // A book with a ruleset of its own: the releases are the ruleset's versions, and the
                // book's text is read as it is now on both sides, so the notes list the rule changes.
                var current = SourceRepo.Load(root);
                SourceRepo Load(string? rev)
                {
                    if (rev is null) return current;
                    if (current.HasOwnRuleset)
                    {
                        var rules = GitSnapshot.Export(current.RulesetRoot, rev);
                        temps.Add(rules);
                        return SourceRepo.Load(root, rules);
                    }
                    var dir = GitSnapshot.Export(root, rev);
                    temps.Add(dir);
                    return SourceRepo.Load(dir);
                }
                var before = Load(from);
                var after = Load(to);
                var notes = PatchNotes.Compare(before, after);
                var heading = title ?? $"Changes from {from} to {to ?? "now"}";
                Console.Write(notes.Format($"{heading} ({DateTime.Now:yyyy-MM-dd})"));
                return 0;
            }
            catch (InvalidOperationException ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
            finally
            {
                foreach (var dir in temps)
                    try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
            }
        }

        static void Print(DiagnosticBag diags, (string From, string To)? shown = null)
        {
            foreach (var d in diags.OrderBy(d => d.Severity).ThenBy(d => d.File).ThenBy(d => d.Line))
            {
                var writer = d.Severity == Severity.Error ? Console.Error : Console.Out;
                var line = d.ToString();
                writer.WriteLine(shown is { } s && line.StartsWith(s.From, StringComparison.Ordinal) ? s.To + line[s.From.Length..] : line);
            }
        }

        static int Summary(DiagnosticBag diags, SourceRepo repo)
        {
            var passages = repo.Passages.Count();
            var kind = repo.Book.All.Where(c => c.HasText && !c.AwaitsBoxes).All(c => c.UsesSections) ? "sections" : "passages";
            Console.WriteLine($"{repo.Data.Records.Count} records, {repo.Book.Chapters.Count} chapters{(repo.Book.BookParts.Count > 0 ? $", {repo.Book.BookParts.Count} book parts" : "")}, {repo.Book.All.Count(c => !c.IsMain && !c.IsPart)} cover, front and back pages, {passages} {kind}: " +
                              $"{diags.ErrorCount} error(s), {diags.WarningCount} warning(s).");
            return diags.HasErrors ? 1 : 0;
        }
    }
}

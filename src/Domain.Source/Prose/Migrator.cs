using System.Text;
using Domain.Source.Checking;
using Domain.Source.Styling;

namespace Domain.Source.Prose;

/// <summary>
/// One-time move from passage files to Milestone 3's chapter layout: each chapter's blocks go into
/// its paragraphs.txt (in reading order, text unchanged), each passage becomes a section file that
/// lists its blocks' IDs, and each box styled with a container preset (a sidebar, an end note)
/// becomes a sidebar file. Every ID stays the same, so links and patch notes keep working.
/// Tables stay boxes in the paragraph file, since their cells belong to them.
/// </summary>
public static class Migrator
{
    public sealed record Report(int Chapters, int Sections, int Sidebars, int IdsAdded);

    public static Report Run(string root)
    {
        var repo = SourceRepo.Load(root);
        if (repo.LoadDiagnostics.HasErrors)
            throw new InvalidOperationException("Fix the errors `check` reports before migrating.");
        var legacy = repo.Book.All.Where(c => !c.UsesSections && c.HasText && !c.AwaitsBoxes).ToList();
        if (legacy.Count == 0 && !File.Exists(Path.Combine(root, "text", "book.yaml")))
            throw new InvalidOperationException("Nothing to migrate: every chapter already uses sections.");

        // Every block needs its ID before it can be listed.
        var check = Checker.Check(repo);
        int added = 0;
        if (check.MissingIds.Count > 0)
        {
            added = IdWriter.AddMissing(repo, check.MissingIds);
            repo = SourceRepo.Load(root);
            legacy = repo.Book.All.Where(c => !c.UsesSections && c.HasText && !c.AwaitsBoxes).ToList();
        }

        int sections = 0, sidebars = 0;
        foreach (var chapter in legacy)
        {
            var dir = Path.Combine(root, "text", chapter.Folder);
            var label = chapter.Number is { } n ? $"chapter {n}, {chapter.Title}" : chapter.Title;
            var para = new StringBuilder($"<!-- Every paragraph, list, heading and table of {label}, each ending in its ID.\n" +
                                         "     The files in sections/ and sidebars/ list which go where. -->\n");
            var sectionFiles = new List<(string Name, string Text)>();
            var sidebarFiles = new List<(string Name, string Text)>();
            var order = new List<string>();

            foreach (var passage in chapter.Passages)
            {
                var name = Path.GetFileNameWithoutExtension(passage.File);
                var title = passage.Blocks.OfType<Heading>().FirstOrDefault()?.PlainText ?? name;
                para.Append($"\n<!-- Section: {title} -->\n");
                var ids = new List<string>();
                int boxes = 0;
                foreach (var block in passage.Blocks)
                {
                    if (block is Container box && repo.Theme.Presets.GetValueOrDefault(box.Name)?.Kind == PresetKinds.Container)
                    {
                        // The box's children go in the paragraph file; the box itself becomes a sidebar file.
                        boxes++;
                        var inner = box.Children.Where(c => c is not Comment).Select(c => c.Id!).ToList();
                        para.Append($"\n<!-- {box.Name}: in sidebars/{name}-{box.Name}{(boxes > 1 ? boxes : "")}.sidebar -->\n");
                        foreach (var child in box.Children) para.Append('\n').Append(Text(passage, child)).Append('\n');
                        var file = $"{name}-{box.Name}{(boxes > 1 ? boxes : "")}";
                        sidebarFiles.Add((file, SectionFiles.Write(
                            $"The {box.Name} box in {title}. Its paragraphs are in ../paragraphs.txt.",
                            [("id", box.Id!), ("name", $"{title} {box.Name}"), ("preset", box.Name)], inner)));
                        ids.Add(box.Id!);
                        continue;
                    }
                    para.Append('\n').Append(Text(passage, block)).Append('\n');
                    if (block is not Comment) ids.Add(block.Id!);
                }
                var fields = new List<(string, string)> { ("id", passage.Id), ("name", title) };
                foreach (var (k, v) in passage.FrontMatter)
                    if (k != "id" && v is string sv) fields.Add((k, sv));
                sectionFiles.Add((name, SectionFiles.Write(
                    $"Section of {label}: its blocks in reading order, by ID.\nThe text is in ../paragraphs.txt.", fields, ids)));
                order.Add(name);
            }

            File.WriteAllText(Path.Combine(dir, BookLoader.ParagraphsFile), para.ToString(), new UTF8Encoding(false));
            Directory.CreateDirectory(Path.Combine(dir, "sections"));
            foreach (var (name, text) in sectionFiles)
                File.WriteAllText(Path.Combine(dir, "sections", name + ".section"), text, new UTF8Encoding(false));
            if (sidebarFiles.Count > 0) Directory.CreateDirectory(Path.Combine(dir, "sidebars"));
            foreach (var (name, text) in sidebarFiles)
                File.WriteAllText(Path.Combine(dir, "sidebars", name + ".sidebar"), text, new UTF8Encoding(false));

            // chapter.yaml: the passage order becomes the section order (same names), comments kept.
            var chapterPath = Path.Combine(root, chapter.File);
            var cy = File.ReadAllText(chapterPath).Replace("\r\n", "\n").Split('\n').Select(l => l == "passages:" ? "sections:" : l);
            File.WriteAllText(chapterPath, string.Join("\n", cy), new UTF8Encoding(false));
            foreach (var passage in chapter.Passages) File.Delete(Path.Combine(root, passage.File));
            sections += sectionFiles.Count;
            sidebars += sidebarFiles.Count;
        }

        var oldBook = Path.Combine(root, "text", "book.yaml");
        var publication = Path.Combine(root, "text", "publication.yaml");
        if (File.Exists(oldBook) && !File.Exists(publication))
            File.Move(oldBook, publication);
        return new Report(legacy.Count, sections, sidebars, added);
    }

    /// <summary>A block's lines exactly as written.</summary>
    static string Text(Passage passage, Block block) =>
        string.Join("\n", passage.Lines[(block.Line - 1)..(block.EndLine + 1)]);
}

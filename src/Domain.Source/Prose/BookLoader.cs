namespace Domain.Source.Prose;

/// <summary>Loads text/book.yaml, each chapter's chapter.yaml, and its passage files in order.</summary>
public static class BookLoader
{
    public static Book Load(string root, DiagnosticBag diags)
    {
        var bookPath = Path.Combine(root, "text", "book.yaml");
        var bookRel = Paths.Rel(root, bookPath);
        var map = Yaml.TryLoadFile(bookPath, bookRel, diags) ?? new();
        var book = new Book { Id = map.Str("id") ?? "book", Title = map.Str("title") ?? "" };

        foreach (var folder in map.StrList("chapters"))
        {
            var dir = Path.Combine(root, "text", folder);
            var chapterPath = Path.Combine(dir, "chapter.yaml");
            var chapterRel = Paths.Rel(root, chapterPath);
            if (!File.Exists(chapterPath))
            {
                diags.Error(bookRel, 0, $"Chapter folder text/{folder} has no chapter.yaml.");
                continue;
            }
            var cm = Yaml.TryLoadFile(chapterPath, chapterRel, diags);
            if (cm is null) continue;

            int? number = int.TryParse(cm.Str("number"), out var n) ? n : null;
            var chapter = new Chapter
            {
                Id = cm.Str("id") ?? $"chapter.{folder}",
                Number = number,
                Title = cm.Str("title") ?? folder,
                Folder = folder,
                File = chapterRel,
            };
            if (cm.Str("id") is null) diags.Error(chapterRel, 0, "Chapter has no id.");
            if (cm.Str("title") is null) diags.Error(chapterRel, 0, "Chapter has no title.");

            var listed = cm.StrList("passages");
            foreach (var name in listed)
            {
                var path = Path.Combine(dir, name + ".passage");
                var rel = Paths.Rel(root, path);
                if (!File.Exists(path))
                {
                    diags.Error(chapterRel, 0, $"Passage {name} is listed but {rel} does not exist.");
                    continue;
                }
                var passage = PassageParser.Parse(File.ReadAllText(path), rel, path, diags);
                passage.Chapter = chapter;
                chapter.Passages.Add(passage);
            }
            foreach (var extra in Directory.GetFiles(dir, "*.passage").Select(Path.GetFileNameWithoutExtension))
                if (!listed.Contains(extra!))
                    diags.Warn(chapterRel, 0, $"{extra}.passage is in the folder but not in the passage order, so it is not built.");

            book.Chapters.Add(chapter);
        }
        return book;
    }
}

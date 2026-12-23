namespace Domain.Source.Server;

/// <summary>The projects opened lately, newest first, kept in the user's settings folder so the window and the browser share them.</summary>
public static class Recent
{
    static string File => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DomainSource", "recent.txt");

    public static List<string> List()
    {
        try
        {
            return System.IO.File.Exists(File)
                ? System.IO.File.ReadAllLines(File).Select(l => l.Trim()).Where(l => l.Length > 0 && Directory.Exists(l)).Distinct().Take(10).ToList()
                : new();
        }
        catch (IOException) { return new(); }
        catch (UnauthorizedAccessException) { return new(); }
    }

    public static void Add(string root)
    {
        try
        {
            var list = List().Where(r => r != root).Prepend(root).Take(10).ToList();
            Directory.CreateDirectory(Path.GetDirectoryName(File)!);
            System.IO.File.WriteAllLines(File, list);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

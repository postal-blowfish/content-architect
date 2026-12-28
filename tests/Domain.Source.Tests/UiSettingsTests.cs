using System.Drawing;
using Domain.Source.Server;

namespace Domain.Source.Tests;

/// <summary>
/// The editor's settings kept between runs (Matt, 2026-12-27): the pages' own settings copied into
/// a file, put back when a page opens with its storage empty, and the window's place and size.
/// </summary>
public class UiSettingsTests
{
    static string Temp() => Path.Combine(Path.GetTempPath(), "domainsrc-settings-" + Guid.NewGuid().ToString("N")[..8]);

    [Fact]
    public void Settings_are_kept_in_a_file_and_put_back_first_in_each_page()
    {
        var before = UiSettings.Folder;
        UiSettings.Folder = Temp();
        try
        {
            Assert.True(UiSettings.Set("domain-source-layout", "{\"context\":\"hardcover\",\"view\":\"covers\"}"));
            Assert.True(UiSettings.Set("ui.theme", "light"));
            Assert.False(UiSettings.Set("something-else", "x"));   // only the pages' own keys
            Assert.Equal("light", UiSettings.Load()["ui.theme"]);
            UiSettings.Set("ui.theme", null);
            Assert.False(UiSettings.Load().ContainsKey("ui.theme"));

            var page = UiSettings.Into("<!DOCTYPE html><html><head><title>x</title><script>read()</script></head><body></body></html>");
            var seed = page.IndexOf("var saved = {\"domain-source-layout\":", StringComparison.Ordinal);
            Assert.True(seed > 0 && seed < page.IndexOf("read()", StringComparison.Ordinal), "The settings go back before the page reads them.");
            Assert.Contains("fetch('/api/ui-settings'", page);
            // A value can't close the script it's in.
            UiSettings.Set("records-tab", "</script><b>");
            Assert.DoesNotContain("</script><b>", UiSettings.Into("<head></head>"));
        }
        finally { UiSettings.Folder = before; }
    }

    [Fact]
    public void The_window_remembers_its_place_and_checks_it_is_still_on_a_screen()
    {
        var before = UiSettings.Folder;
        UiSettings.Folder = Temp();
        try
        {
            Assert.Null(WindowMemory.Load());
            new WindowMemory(100, 80, 1500, 950, true).Save();
            Assert.Equal(new WindowMemory(100, 80, 1500, 950, true), WindowMemory.Load());

            var screens = new[] { new Rectangle(0, 0, 1920, 1040) };
            Assert.True(new WindowMemory(100, 80, 1500, 950, false).OnScreen(screens));
            // Left on a second screen that's gone: it's put back in the middle.
            Assert.False(new WindowMemory(2500, 80, 1500, 950, false).OnScreen(screens));
            Assert.True(new WindowMemory(2500, 80, 1500, 950, false).OnScreen([.. screens, new Rectangle(1920, 0, 2560, 1400)]));
            // A size that can't be right (a minimized window's) gives way to the usual one, and maximized still counts.
            File.WriteAllText(Path.Combine(UiSettings.Folder, "window.json"), "{\"Left\":-32000,\"Top\":-32000,\"Width\":160,\"Height\":28,\"Maximized\":true}");
            Assert.Equal(new WindowMemory(0, 0, 1440, 900, true), WindowMemory.Load());
            // A file that isn't one is ignored.
            File.WriteAllText(Path.Combine(UiSettings.Folder, "window.json"), "not json");
            Assert.Null(WindowMemory.Load());
        }
        finally { UiSettings.Folder = before; }
    }

    [Fact]
    public void The_window_keeps_its_place_the_tab_the_picked_item_and_the_format_tab_s_pick()
    {
        // Matt, 2026-12-28: "when i close it and bring it back up it returns to the screen i was on".
        Assert.Contains("'domain-source-screen.' + (project ? project.id : '')", AppPage.Html);
        Assert.Contains("remember({ tab: view });", AppPage.Html);
        Assert.Contains("remember({ item: id });", AppPage.Html);
        Assert.Contains("remember({ props: id });", AppPage.Html);
        Assert.Contains("localStorage.setItem('domain-source-format'", EditorPage.Html);
        // Both are kept in the settings file between runs, like the rest of the window's settings.
        Assert.True(UiSettings.IsSetting("domain-source-screen.book.domain"));
        Assert.True(UiSettings.IsSetting("domain-source-format"));
    }
}

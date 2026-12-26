using System.Text;

namespace Domain.Source.Prose;

/// <summary>
/// Parses inline markup: **bold**, *italic*, @[ref], @[ref|label], {value.path}, {roll:...}, {dropword:...}.
/// A backslash escapes the next character, so \@ \{ \* print as themselves.
/// An opener with no closer is kept as plain text.
/// </summary>
public static class InlineParser
{
    public static IReadOnlyList<Inline> Parse(string text)
    {
        int i = 0;
        return ParseUntil(text, ref i, null, out _);
    }

    static List<Inline> ParseUntil(string s, ref int i, string? closer, out bool closed)
    {
        var result = new List<Inline>();
        var buf = new StringBuilder();
        void Flush()
        {
            if (buf.Length > 0) { result.Add(new TextRun(buf.ToString())); buf.Clear(); }
        }

        while (i < s.Length)
        {
            if (closer is not null && AtCloser(s, i, closer))
            {
                Flush();
                closed = true;
                return result;
            }

            char c = s[i];
            if (c == '\\' && i + 1 < s.Length)
            {
                buf.Append(s[i + 1]);
                i += 2;
            }
            else if (c == '@' && i + 1 < s.Length && s[i + 1] == '[' && s.IndexOf(']', i + 2) is var end and > 0)
            {
                Flush();
                var body = s[(i + 2)..end];
                var bar = body.IndexOf('|');
                result.Add(bar < 0
                    ? new RefLink(body.Trim(), null)
                    : new RefLink(body[..bar].Trim(), body[(bar + 1)..]));
                i = end + 1;
            }
            else if (c == '{' && s.IndexOf('}', i + 1) is var close and > 0)
            {
                Flush();
                var body = s[(i + 1)..close];
                result.Add(body.StartsWith("roll:") ? new RollRef(body[5..].Trim())
                    : body.StartsWith("dropword:") ? new DropWord(body[9..].Trim())
                    : new ValueRef(body.Trim()));
                i = close + 1;
            }
            else if (c == '*')
            {
                var marker = i + 1 < s.Length && s[i + 1] == '*' ? "**" : "*";
                int start = i;
                i += marker.Length;
                var children = ParseUntil(s, ref i, marker, out bool ok);
                if (ok && children.Count > 0)
                {
                    Flush();
                    result.Add(marker == "**" ? new Strong(children) : new Emphasis(children));
                    i += marker.Length;
                }
                else
                {
                    // No closer (or nothing inside): the marker is literal text; re-read what followed it.
                    buf.Append(marker);
                    i = start + marker.Length;
                }
            }
            else
            {
                buf.Append(c);
                i++;
            }
        }
        Flush();
        closed = false;
        return result;
    }

    static bool AtCloser(string s, int i, string closer)
    {
        if (closer == "**") return i + 1 < s.Length && s[i] == '*' && s[i + 1] == '*';
        // A single * closes italic only when it is not the start of a **.
        return s[i] == '*' && !(i + 1 < s.Length && s[i + 1] == '*');
    }

    /// <summary>The text of inlines with markup removed (references shown by target).</summary>
    public static string Plain(IEnumerable<Inline> inlines, Func<RefLink, string>? refText = null) =>
        string.Concat(inlines.Select(x => x switch
        {
            TextRun t => t.Text,
            Strong b => Plain(b.Children, refText),
            Emphasis e => Plain(e.Children, refText),
            RefLink r => refText?.Invoke(r) ?? r.Label ?? r.Target,
            ValueRef v => "{" + v.Path + "}",
            RollRef r => r.Source,
            DropWord w => w.Text,
            _ => "",
        }));

    public static IEnumerable<Inline> Descendants(IEnumerable<Inline> inlines)
    {
        foreach (var x in inlines)
        {
            yield return x;
            var kids = x switch { Strong b => b.Children, Emphasis e => e.Children, _ => null };
            if (kids is not null)
                foreach (var k in Descendants(kids)) yield return k;
        }
    }
}

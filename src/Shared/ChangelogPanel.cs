using System.Globalization;
using System.Text;
using AppUp;

namespace AppUp.Sample;

internal static class ChangelogPanel
{
    public const int DefaultWidth = 78;
    private const int MinWidth = 40;
    private const int MaxWidth = 120;

    public static void ConfigureConsole()
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch (IOException)
        {
        }
        catch (System.Security.SecurityException)
        {
        }
    }

    public static int ConsoleWidth()
    {
        try
        {
            if (!Console.IsOutputRedirected && Console.WindowWidth > 0)
            {
                return Math.Clamp(Console.WindowWidth - 1, MinWidth, MaxWidth);
            }
        }
        catch (IOException)
        {
        }

        return DefaultWidth;
    }

    public static string Render(
        ChangelogResult changelog,
        string currentVersion,
        string? latestTag = null,
        int width = DefaultWidth)
    {
        int panelWidth = Math.Clamp(width, MinWidth, MaxWidth);
        var builder = new StringBuilder();

        string title = !changelog.Succeeded
            ? "⚠ Changelog unavailable"
            : changelog.Entries.Count > 0 ? "⬆ Update available" : "✅ Up to date";
        builder.Append("╭─ ").Append(title).Append('\n');
        builder.Append("│  ").Append(BuildVersionLine(changelog, currentVersion, latestTag)).Append('\n');

        if (!changelog.Succeeded)
        {
            builder.Append("│\n");
            AppendWrapped(
                builder,
                changelog.Error ?? "Unknown error.",
                "│ ⚠ ",
                "│   ",
                panelWidth - 4);
        }
        else if (changelog.Entries.Count == 0)
        {
            builder.Append("│\n");
            builder.Append("│ 📋 No newer releases with changelog entries were found.\n");
        }
        else
        {
            builder.Append("│\n");
            builder.Append("│ 📋 Changelog · ")
                .Append(changelog.Entries.Count == 1 ? "1 release" : $"{changelog.Entries.Count} releases")
                .Append('\n');
            builder.Append("│ ").Append('─', Math.Max(1, panelWidth - 2)).Append('\n');

            for (int index = 0; index < changelog.Entries.Count; index++)
            {
                if (index > 0)
                {
                    builder.Append("│\n");
                }

                ChangelogEntry entry = changelog.Entries[index];
                builder.Append("│ ").Append(BuildEntryHeading(entry)).Append('\n');

                string notes = ChangelogFormatter.ToPlainText(entry.Notes).Trim();
                if (notes.Length == 0)
                {
                    builder.Append("│    (no release notes)\n");
                    continue;
                }

                AppendWrapped(builder, notes, "│    ", "│    ", panelWidth - 5);
            }
        }

        builder.Append('╰').Append('─', Math.Max(1, panelWidth - 1)).Append('\n');
        return builder.ToString().TrimEnd('\n');
    }

    private static string BuildVersionLine(ChangelogResult changelog, string currentVersion, string? latestTag)
    {
        string current = string.IsNullOrWhiteSpace(currentVersion) ? "unknown" : currentVersion.Trim();
        if (!string.IsNullOrWhiteSpace(latestTag))
        {
            return $"current {current} → latest {latestTag}";
        }

        if (changelog.Succeeded && changelog.Entries.Count > 0)
        {
            return $"current {current} → latest {changelog.Entries[0].TagName}";
        }

        return $"current {current}";
    }

    private static string BuildEntryHeading(ChangelogEntry entry)
    {
        var heading = new StringBuilder("🏷 ");
        heading.Append(entry.Version);
        if (entry.PublishedAt is { } publishedAt)
        {
            heading.Append(" · ").Append(publishedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        if (entry.IsPrerelease)
        {
            heading.Append(" · 🧪 pre-release");
        }

        return heading.ToString();
    }

    private static void AppendWrapped(
        StringBuilder builder,
        string text,
        string firstPrefix,
        string continuationPrefix,
        int textWidth)
    {
        string? first = null;
        foreach (string line in Wrap(text, textWidth))
        {
            builder.Append(first is null ? firstPrefix : continuationPrefix).Append(line).Append('\n');
            first ??= string.Empty;
        }

        if (first is null)
        {
            builder.Append(firstPrefix).Append('\n');
        }
    }

    private static IEnumerable<string> Wrap(string text, int width)
    {
        int availableWidth = Math.Max(10, width);
        string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');

        foreach (string rawLine in normalized.Split('\n'))
        {
            string line = rawLine.TrimEnd();
            if (line.Length <= availableWidth)
            {
                yield return line;
                continue;
            }

            int indentLength = 0;
            while (indentLength < line.Length && char.IsWhiteSpace(line[indentLength]))
            {
                indentLength++;
            }

            string indent = line[..indentLength];
            string[] words = line[indentLength..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var current = new StringBuilder(indent);
            foreach (string word in words)
            {
                bool hasWord = current.Length > indent.Length;
                if (hasWord && current.Length + 1 + word.Length > availableWidth)
                {
                    yield return current.ToString();
                    current.Clear().Append(indent);
                    hasWord = false;
                }

                if (hasWord)
                {
                    current.Append(' ');
                }

                current.Append(word);
            }

            if (current.Length > 0)
            {
                yield return current.ToString();
            }
        }
    }
}

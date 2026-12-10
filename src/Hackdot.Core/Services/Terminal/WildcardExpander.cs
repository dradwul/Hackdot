using Hackdot.Core.Models;

namespace Hackdot.Core.Services.Terminal;

/// <summary>
/// The shell's wildcards: <c>*.jpg</c>, <c>/var/log/*</c>, <c>IMG_204?.jpg</c> become the matching file names before
/// the command runs – like bash. Quoted words are never expanded (<c>find -name '*.txt'</c>), names starting with a
/// dot only match a pattern that starts with a dot, and a pattern that matches nothing stays as it was typed.
/// </summary>
public static class WildcardExpander
{
    public static IReadOnlyList<string> Expand(ShellSession session, string pattern)
    {
        if (!Glob.HasWildcards(pattern))
        {
            return [pattern];
        }

        // Like bash, a leading ~ becomes the home folder in the results.
        var typed = pattern == "~" || pattern.StartsWith("~/", StringComparison.Ordinal)
            ? session.User.Home.TrimEnd('/') + pattern[1..]
            : pattern;

        var absolute = typed.StartsWith('/');
        var segments = typed.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var start = session.FileSystem.GetDirectory(absolute ? "/" : session.CurrentDirectory);
        if (start is null)
        {
            return [pattern];
        }

        // Each candidate: what to print (as typed: absolute or relative) and the folder it points to.
        var candidates = new List<(string Shown, VirtualNode Node)> { (absolute ? "/" : "", start) };

        foreach (var (segment, index) in segments.Select((segment, index) => (segment, index)))
        {
            var last = index == segments.Length - 1;
            var next = new List<(string, VirtualNode)>();

            foreach (var (shown, node) in candidates)
            {
                if (node is not VirtualDirectory directory)
                {
                    continue;
                }

                if (!Glob.HasWildcards(segment))
                {
                    var child = segment switch
                    {
                        "." => directory,
                        ".." => session.FileSystem.GetDirectory(VirtualPath.GetParent(directory.Path)) ?? directory,
                        _ => directory.GetChild(segment),
                    };

                    if (child is not null && (last || child is VirtualDirectory))
                    {
                        next.Add((Join(shown, segment), child));
                    }

                    continue;
                }

                // Listing a folder needs read permission on it, just like ls.
                if (!session.CanRead(directory) || !session.CanEnter(directory))
                {
                    continue;
                }

                foreach (var child in directory.SortedChildren())
                {
                    var hidden = child.Name.StartsWith('.');
                    if ((hidden && !segment.StartsWith('.')) || !Glob.IsMatch(child.Name, segment))
                    {
                        continue;
                    }

                    if (last || child is VirtualDirectory)
                    {
                        next.Add((Join(shown, child.Name), child));
                    }
                }
            }

            candidates = next;
        }

        var matches = candidates.Select(candidate => candidate.Shown).Where(shown => shown.Length > 0).ToList();
        return matches.Count > 0 ? matches : [pattern];
    }

    private static string Join(string shown, string name) =>
        shown.Length == 0 ? name : shown.EndsWith('/') ? shown + name : shown + "/" + name;
}

namespace BetterLyrics.Plugins.PostProcessor.JapaneseKanji.Core;

internal sealed class PhraseTrie
{
    private sealed class Node
    {
        public Dictionary<char, Node>? Children;
        public string? Replacement;
    }

    private readonly Node _root = new();

    public int Count { get; private set; }

    public int MaxLength { get; private set; }

    public void Add(string source, string target)
    {
        if (source.Length < 2) return;

        var node = _root;
        foreach (var c in source)
        {
            node.Children ??= new Dictionary<char, Node>();
            if (!node.Children.TryGetValue(c, out var next))
            {
                next = new Node();
                node.Children[c] = next;
            }

            node = next;
        }

        node.Replacement = target;
        Count++;
        if (source.Length > MaxLength) MaxLength = source.Length;
    }

    public bool TryMatch(string text, int start, out int length, out string replacement)
    {
        var node = _root;
        var bestLength = 0;
        string? best = null;
        var limit = Math.Min(MaxLength, text.Length - start);

        for (var i = 0; i < limit; i++)
        {
            if (node.Children is null || !node.Children.TryGetValue(text[start + i], out var next)) break;

            node = next;
            if (node.Replacement is not null)
            {
                bestLength = i + 1;
                best = node.Replacement;
            }
        }

        length = bestLength;
        replacement = best ?? string.Empty;
        return bestLength > 0;
    }
}

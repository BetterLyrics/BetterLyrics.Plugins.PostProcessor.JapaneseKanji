using System.Reflection;
using System.Text;

namespace BetterLyrics.Plugins.PostProcessor.JapaneseKanji.Core;

internal readonly record struct RestoreSegment(int SourceIndex, int SourceLength, string Replacement);

internal sealed record RestoreResult(string Text, IReadOnlyList<RestoreSegment> Segments);

internal sealed class KanjiRestorer
{
    private const string ResourceSuffix = ".Resources.";

    private readonly Dictionary<char, string> _characters;
    private readonly PhraseTrie _phrases;

    private KanjiRestorer(Dictionary<char, string> characters, PhraseTrie phrases)
    {
        _characters = characters;
        _phrases = phrases;
    }

    public int CharacterCount => _characters.Count;

    public int PhraseCount => _phrases.Count;

    public static KanjiRestorer Load()
    {
        var assembly = typeof(KanjiRestorer).Assembly;
        return new KanjiRestorer(LoadCharacters(assembly), LoadPhrases(assembly));
    }

    public string Restore(string text)
    {
        return RestoreCore(text, null);
    }

    public RestoreResult RestoreWithSegments(string text)
    {
        var segments = new List<RestoreSegment>(text.Length);
        var restored = RestoreCore(text, segments);
        return new RestoreResult(restored, segments);
    }

    private string RestoreCore(string text, List<RestoreSegment>? segments)
    {
        if (string.IsNullOrEmpty(text)) return text;

        StringBuilder? builder = null;
        var copied = 0;
        var index = 0;

        while (index < text.Length)
        {
            if (_phrases.TryMatch(text, index, out var length, out var phrase))
            {
                builder ??= new StringBuilder(text.Length + 8);
                builder.Append(text, copied, index - copied);
                builder.Append(phrase);
                segments?.Add(new RestoreSegment(index, length, phrase));
                index += length;
                copied = index;
                continue;
            }

            var source = text[index];
            if (_characters.TryGetValue(source, out var target))
            {
                target = ResolveContext(source, target, text, index);
                if (!IsIdentity(source, target))
                {
                    builder ??= new StringBuilder(text.Length + 8);
                    builder.Append(text, copied, index - copied);
                    builder.Append(target);
                    segments?.Add(new RestoreSegment(index, 1, target));
                    index++;
                    copied = index;
                    continue;
                }
            }

            segments?.Add(new RestoreSegment(index, 1, source.ToString()));
            index++;
        }

        if (builder is null) return text;

        builder.Append(text, copied, text.Length - copied);
        return builder.ToString();
    }

    private static string ResolveContext(char source, string target, string text, int index)
    {
        // 発 is normally part of a kanji compound, while a standalone 髪 appears with kana.
        if (source == '发' && IsCharacter(target, '発'))
        {
            var previous = index > 0 ? text[index - 1] : '\0';
            var next = index + 1 < text.Length ? text[index + 1] : '\0';
            if (!JapaneseScript.IsCjkIdeograph(previous) && !JapaneseScript.IsCjkIdeograph(next))
                return "髪";
        }
        // 叶う and its inflections keep 叶; other contexts are the leaf 葉.
        else if (source == '叶' && IsCharacter(target, '葉'))
        {
            if (index + 1 < text.Length && IsKanauEnding(text[index + 1])) return "叶";
        }

        return target;
    }

    private static bool IsKanauEnding(char value)
    {
        return value is 'う' or 'わ' or 'い' or 'え' or 'お' or 'っ';
    }

    private static bool IsIdentity(char source, string target)
    {
        return target.Length == 1 && target[0] == source;
    }

    private static bool IsCharacter(string value, char expected)
    {
        return value.Length == 1 && value[0] == expected;
    }

    private static Dictionary<char, string> LoadCharacters(Assembly assembly)
    {
        var characters = new Dictionary<char, string>();

        using var stream = OpenResource(assembly, "char-map.tsv");
        using var reader = new StreamReader(stream, Encoding.UTF8);

        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;

            var parts = line.Split('\t');
            if (parts.Length < 2 || parts[0].Length != 1 || parts[1].Length == 0) continue;

            characters[parts[0][0]] = parts[1];
        }

        return characters;
    }

    private static PhraseTrie LoadPhrases(Assembly assembly)
    {
        var phrases = new PhraseTrie();

        using var stream = OpenResource(assembly, "phrase-map.tsv");
        using var reader = new StreamReader(stream, Encoding.UTF8);

        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;

            var parts = line.Split('\t');
            if (parts.Length < 2 || parts[0].Length < 2 || parts[1].Length == 0) continue;

            phrases.Add(parts[0], parts[1]);
        }

        return phrases;
    }

    private static Stream OpenResource(Assembly assembly, string fileName)
    {
        var suffix = ResourceSuffix + fileName;
        var name = assembly.GetManifestResourceNames()
            .FirstOrDefault(resource => resource.EndsWith(suffix, StringComparison.Ordinal));

        if (name is null)
            throw new InvalidOperationException($"Embedded resource '{fileName}' was not found.");

        return assembly.GetManifestResourceStream(name)
               ?? throw new InvalidOperationException($"Embedded resource '{fileName}' could not be opened.");
    }
}

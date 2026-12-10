using System.Text;
using BetterLyrics.Plugins.PostProcessor.JapaneseKanji.Core;
using BetterLyrics.Sdk.Abstractions.Plugins;
using BetterLyrics.Sdk.Interfaces.Plugins;
using BetterLyrics.Sdk.Models.Lyrics;

namespace BetterLyrics.Plugins.PostProcessor.JapaneseKanji;

public sealed class Plugin : PluginBase<Config>, ILyricsPostProcessor
{
    private KanjiRestorer? _restorer;

    public override string Title { get; set; } = "Japanese Kanji Restorer";

    public Task<LyricsPostProcessResult?> PostProcessAsync(LyricsPostProcessRequest request,
        CancellationToken token)
    {
        var restorer = _restorer;
        if (restorer is null || request.Lines.Count == 0) return Task.FromResult<LyricsPostProcessResult?>(null);

        var tag = request.LanguageTag?.ToString();
        if (JapaneseScript.IsChineseTag(tag)) return Task.FromResult<LyricsPostProcessResult?>(null);

        var isJapaneseTag = JapaneseScript.IsJapaneseTag(tag);
        if (!isJapaneseTag && !request.Lines.Any(line => JapaneseScript.ContainsKana(line.Text)))
            return Task.FromResult<LyricsPostProcessResult?>(null);

        List<LyricsPostProcessLine>? result = null;

        for (var i = 0; i < request.Lines.Count; i++)
        {
            token.ThrowIfCancellationRequested();

            var line = request.Lines[i];
            if (line.Text.Length == 0) continue;
            if (!isJapaneseTag && !JapaneseScript.ContainsKana(line.Text)) continue;

            LyricsPostProcessLine updated;
            if (line.PrimarySyllables is { Count: > 0 } sourceSyllables)
            {
                var restored = restorer.RestoreWithSegments(line.Text);
                if (string.Equals(restored.Text, line.Text, StringComparison.Ordinal)) continue;

                updated = line with
                {
                    Text = restored.Text,
                    PrimarySyllables = BuildSyllables(restored.Segments, sourceSyllables, line.Text)
                };
            }
            else
            {
                var text = restorer.Restore(line.Text);
                if (string.Equals(text, line.Text, StringComparison.Ordinal)) continue;

                updated = line with { Text = text };
            }

            result ??= new List<LyricsPostProcessLine>(request.Lines);
            result[i] = updated;
        }

        return Task.FromResult(result is null
            ? null
            : new LyricsPostProcessResult { Lines = result });
    }

    private static List<LyricsPostProcessSyllable>? BuildSyllables(
        IReadOnlyList<RestoreSegment> segments,
        IReadOnlyList<LyricsPostProcessSyllable> sourceSyllables,
        string sourceText)
    {
        var coverage = new StringBuilder(sourceText.Length);
        foreach (var syllable in sourceSyllables) coverage.Append(syllable.Text);
        if (!coverage.Equals(sourceText)) return null;

        var result = new List<LyricsPostProcessSyllable>(sourceSyllables.Count);
        var segmentIndex = 0;
        var cursor = 0;

        foreach (var syllable in sourceSyllables)
        {
            var end = cursor + syllable.Text.Length;
            var text = new StringBuilder(syllable.Text.Length + 4);

            while (segmentIndex < segments.Count && segments[segmentIndex].SourceIndex < end)
            {
                var segment = segments[segmentIndex];
                var segmentEnd = segment.SourceIndex + segment.SourceLength;

                // 1:1 replacements split per character, so each source character keeps its own slot.
                if (segment.Replacement.Length == segment.SourceLength)
                {
                    var start = Math.Max(segment.SourceIndex, cursor);
                    var stop = Math.Min(segmentEnd, end);
                    if (stop > start)
                        text.Append(segment.Replacement, start - segment.SourceIndex, stop - start);

                    if (segmentEnd <= end) segmentIndex++;
                    else break;
                }
                else
                {
                    // A growing/shrinking phrase belongs to the syllable containing its first character.
                    if (segment.SourceIndex >= cursor) text.Append(segment.Replacement);
                    segmentIndex++;
                }
            }

            result.Add(syllable with { Text = text.ToString() });
            cursor = end;
        }

        // The syllable ranges must cover the whole line so every restored character keeps a slot.
        return cursor == sourceText.Length && segmentIndex == segments.Count ? result : null;
    }

    protected override Task OnInitializeAsync()
    {
        var restorer = KanjiRestorer.Load();
        _restorer = restorer;
        Context.Logger.Info(
            $"Loaded {restorer.CharacterCount} character and {restorer.PhraseCount} phrase mappings.");
        return Task.CompletedTask;
    }

    protected override Task OnShutdownAsync()
    {
        _restorer = null;
        return Task.CompletedTask;
    }
}

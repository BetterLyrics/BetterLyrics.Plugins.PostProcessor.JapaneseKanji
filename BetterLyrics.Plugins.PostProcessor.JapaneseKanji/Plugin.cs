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

            var text = restorer.Restore(line.Text);
            if (string.Equals(text, line.Text, StringComparison.Ordinal)) continue;

            result ??= new List<LyricsPostProcessLine>(request.Lines);
            result[i] = line with { Text = text };
        }

        return Task.FromResult(result is null
            ? null
            : new LyricsPostProcessResult { Lines = result });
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

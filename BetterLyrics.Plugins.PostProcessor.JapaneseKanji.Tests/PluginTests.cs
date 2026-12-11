using BetterLyrics.Sdk.Enums;
using BetterLyrics.Sdk.Interfaces.Plugins;
using BetterLyrics.Sdk.Models.Lyrics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NLanguageTag;

namespace BetterLyrics.Plugins.PostProcessor.JapaneseKanji.Tests;

[TestClass]
public sealed class PluginTests
{
    private static LanguageTag? Tag(string code) => LanguageTag.TryParse(code, out var tag) ? tag : null;

    private static LyricsPostProcessRequest Request(string? tag, params LyricsPostProcessLine[] lines)
    {
        return new LyricsPostProcessRequest
        {
            LanguageTag = tag is null ? null : Tag(tag),
            Lines = lines
        };
    }

    private static async Task<Plugin> CreatePluginAsync()
    {
        var plugin = new Plugin();
        await plugin.InitializeAsync(new FakePluginContext());
        return plugin;
    }

    [TestMethod]
    public async Task RestoresJapaneseLinesAndKeepsTranslation()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("ja", new LyricsPostProcessLine
            {
                StartMs = 0,
                Text = "最后の夜",
                TranslationText = "最后一夜"
            }), CancellationToken.None);

        Assert.IsNotNull(result);
        Assert.IsNotNull(result.Lines);
        Assert.AreEqual("最後の夜", result.Lines[0].Text);
        Assert.AreEqual("最后一夜", result.Lines[0].TranslationText);
    }

    [TestMethod]
    public async Task SkipsChineseLyrics()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("zh", new LyricsPostProcessLine { Text = "最后" }), CancellationToken.None);

        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task UsesKanaWhenLanguageTagIsMissing()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request(null, new LyricsPostProcessLine { Text = "气持ちいい" }), CancellationToken.None);

        Assert.IsNotNull(result);
        Assert.AreEqual("気持ちいい", result!.Lines![0].Text);
    }

    [TestMethod]
    public async Task SkipsKanjiOnlyTextWithoutJapaneseTag()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request(null, new LyricsPostProcessLine { Text = "图书馆" }), CancellationToken.None);

        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task ProcessesKanjiOnlyTextWithJapaneseTag()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("ja", new LyricsPostProcessLine { Text = "图书馆" }), CancellationToken.None);

        Assert.IsNotNull(result);
        Assert.AreEqual("図書館", result!.Lines![0].Text);
    }

    [TestMethod]
    public async Task ReturnsNullForCorrectJapanese()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("ja", new LyricsPostProcessLine { Text = "最後の夜" }), CancellationToken.None);

        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task HonorsCancellation()
    {
        await using var plugin = await CreatePluginAsync();
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            plugin.PostProcessAsync(
                Request("ja", new LyricsPostProcessLine { Text = "最后" }), source.Token));
    }

    [TestMethod]
    public async Task KeepsWordByWordTimingWhenRestoring()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("ja", new LyricsPostProcessLine
            {
                StartMs = 1_000,
                Text = "发を",
                PrimarySyllables =
                [
                    new LyricsPostProcessSyllable { StartMs = 1_000, EndMs = 1_200, Text = "发" },
                    new LyricsPostProcessSyllable { StartMs = 1_200, EndMs = 1_800, Text = "を" }
                ]
            }), CancellationToken.None);

        Assert.IsNotNull(result);
        var line = result.Lines![0];
        Assert.AreEqual("髪を", line.Text);
        Assert.IsNotNull(line.PrimarySyllables);
        Assert.AreEqual(2, line.PrimarySyllables.Count);
        Assert.AreEqual("髪", line.PrimarySyllables[0].Text);
        Assert.AreEqual(1_000, line.PrimarySyllables[0].StartMs);
        Assert.AreEqual(1_200, line.PrimarySyllables[0].EndMs);
        Assert.AreEqual("を", line.PrimarySyllables[1].Text);
        Assert.AreEqual(1_200, line.PrimarySyllables[1].StartMs);
        Assert.AreEqual(1_800, line.PrimarySyllables[1].EndMs);
    }

    [TestMethod]
    public async Task MapsSyllablesWithWholeLineContext()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("ja", new LyricsPostProcessLine
            {
                StartMs = 0,
                Text = "发展",
                PrimarySyllables =
                [
                    new LyricsPostProcessSyllable { StartMs = 0, EndMs = 500, Text = "发" },
                    new LyricsPostProcessSyllable { StartMs = 500, EndMs = 1_000, Text = "展" }
                ]
            }), CancellationToken.None);

        Assert.IsNotNull(result);
        var line = result.Lines![0];
        Assert.AreEqual("発展", line.Text);
        Assert.AreEqual("発", line.PrimarySyllables![0].Text);
        Assert.AreEqual("展", line.PrimarySyllables[1].Text);
    }

    [TestMethod]
    public async Task AssignsGrowingPhraseToSyllableContainingItsStart()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("ja", new LyricsPostProcessLine
            {
                StartMs = 0,
                Text = "发饰",
                PrimarySyllables =
                [
                    new LyricsPostProcessSyllable { StartMs = 0, EndMs = 400, Text = "发" },
                    new LyricsPostProcessSyllable { StartMs = 400, EndMs = 800, Text = "饰" }
                ]
            }), CancellationToken.None);

        Assert.IsNotNull(result);
        var line = result.Lines![0];
        Assert.AreEqual("髪飾り", line.Text);
        Assert.AreEqual("髪飾り", line.PrimarySyllables![0].Text);
        Assert.AreEqual(string.Empty, line.PrimarySyllables[1].Text);
    }

    [TestMethod]
    public async Task DropsSyllablesThatDoNotCoverTheLine()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("ja", new LyricsPostProcessLine
            {
                StartMs = 0,
                Text = "发を",
                PrimarySyllables =
                [
                    new LyricsPostProcessSyllable { StartMs = 0, EndMs = 1_000, Text = "发" }
                ]
            }), CancellationToken.None);

        Assert.IsNotNull(result);
        var line = result.Lines![0];
        Assert.AreEqual("髪を", line.Text);
        Assert.IsNull(line.PrimarySyllables);
    }

    [TestMethod]
    public async Task RestoresKyuujitaiLineAndKeepsTranslation()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("ja", new LyricsPostProcessLine
            {
                StartMs = 0,
                Text = "學校の氣持ち",
                TranslationText = "school feelings"
            }), CancellationToken.None);

        Assert.IsNotNull(result);
        Assert.IsNotNull(result.Lines);
        Assert.AreEqual("学校の気持ち", result.Lines[0].Text);
        Assert.AreEqual("school feelings", result.Lines[0].TranslationText);
    }

    [TestMethod]
    public async Task KeepsSyllableTimingForKyuujitai()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("ja", new LyricsPostProcessLine
            {
                StartMs = 0,
                Text = "學校",
                PrimarySyllables =
                [
                    new LyricsPostProcessSyllable { StartMs = 0, EndMs = 400, Text = "學" },
                    new LyricsPostProcessSyllable { StartMs = 400, EndMs = 800, Text = "校" }
                ]
            }), CancellationToken.None);

        Assert.IsNotNull(result);
        var line = result.Lines![0];
        Assert.AreEqual("学校", line.Text);
        Assert.IsNotNull(line.PrimarySyllables);
        Assert.AreEqual(2, line.PrimarySyllables.Count);
        Assert.AreEqual("学", line.PrimarySyllables[0].Text);
        Assert.AreEqual(0, line.PrimarySyllables[0].StartMs);
        Assert.AreEqual(400, line.PrimarySyllables[0].EndMs);
        Assert.AreEqual("校", line.PrimarySyllables[1].Text);
        Assert.AreEqual(400, line.PrimarySyllables[1].StartMs);
        Assert.AreEqual(800, line.PrimarySyllables[1].EndMs);
    }

    [TestMethod]
    public async Task ShrinksSplitKanaIntoStartingSyllable()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("ja", new LyricsPostProcessLine
            {
                StartMs = 0,
                Text = "た\uFF9E",
                PrimarySyllables =
                [
                    new LyricsPostProcessSyllable { StartMs = 0, EndMs = 300, Text = "た" },
                    new LyricsPostProcessSyllable { StartMs = 300, EndMs = 600, Text = "\uFF9E" }
                ]
            }), CancellationToken.None);

        Assert.IsNotNull(result);
        var line = result.Lines![0];
        Assert.AreEqual("だ", line.Text);
        Assert.IsNotNull(line.PrimarySyllables);
        Assert.AreEqual(2, line.PrimarySyllables.Count);
        Assert.AreEqual("だ", line.PrimarySyllables[0].Text);
        Assert.AreEqual(string.Empty, line.PrimarySyllables[1].Text);
    }

    [TestMethod]
    public async Task ReturnsNullForGuardedKyuujitaiWord()
    {
        await using var plugin = await CreatePluginAsync();

        var result = await plugin.PostProcessAsync(
            Request("ja", new LyricsPostProcessLine { Text = "烏龍茶" }), CancellationToken.None);

        Assert.IsNull(result);
    }

    private sealed class FakePluginContext : IPluginContext
    {
        public string PluginDirectory => Path.GetTempPath();
        public Version? HostVersion => new(1, 3, 600);
        public IPluginLogger Logger { get; } = new FakeLogger();
        public IAIService? AIService => null;
        public ILocalizer Localizer { get; } = new FakeLocalizer();
        public IConfigurator Configurator { get; } = new FakeConfigurator();
    }

    private sealed class FakeLogger : IPluginLogger
    {
        public void Log(PluginLogLevel level, string message, Exception? exception = null)
        {
        }
    }

    private sealed class FakeLocalizer : ILocalizer
    {
        public string this[string key] => key;
        public string CurrentLanguage => "en";
        public string GetString(string key) => key;
    }

    private sealed class FakeConfigurator : IConfigurator
    {
        public object Get(string key, object defaultValue) => defaultValue;

        public void Set(string key, object value, ConfigChangedBy configChangedBy)
        {
        }

        public event EventHandler<string, ConfigChangedBy>? OnConfigChanged
        {
            add { }
            remove { }
        }
    }
}

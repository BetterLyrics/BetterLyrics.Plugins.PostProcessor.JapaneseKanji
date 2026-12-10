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

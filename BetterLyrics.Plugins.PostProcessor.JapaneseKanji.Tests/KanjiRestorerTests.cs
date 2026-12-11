using BetterLyrics.Plugins.PostProcessor.JapaneseKanji.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BetterLyrics.Plugins.PostProcessor.JapaneseKanji.Tests;

[TestClass]
public sealed class KanjiRestorerTests
{
    private static readonly KanjiRestorer Restorer = KanjiRestorer.Load();

    [TestMethod]
    [DataRow("最后の夜", "最後の夜")]
    [DataRow("气持ちいい", "気持ちいい")]
    [DataRow("乐しい", "楽しい")]
    [DataRow("图书馆", "図書館")]
    [DataRow("变わる", "変わる")]
    [DataRow("对する", "対する")]
    [DataRow("续ける", "続ける")]
    [DataRow("读む", "読む")]
    [DataRow("归る", "帰る")]
    [DataRow("广い", "広い")]
    [DataRow("単纯", "単純")]
    [DataRow("关わる", "関わる")]
    [DataRow("驿前", "駅前")]
    [DataRow("铁道", "鉄道")]
    [DataRow("县庁", "県庁")]
    [DataRow("样子", "様子")]
    [DataRow("传える", "伝える")]
    [DataRow("价値", "価値")]
    [DataRow("两手", "両手")]
    [DataRow("历史", "歴史")]
    [DataRow("觉える", "覚える")]
    [DataRow("边り", "辺り")]
    [DataRow("危险", "危険")]
    [DataRow("经验", "経験")]
    [DataRow("烧く", "焼く")]
    [DataRow("经济", "経済")]
    [DataRow("实は", "実は")]
    [DataRow("卖る", "売る")]
    [DataRow("转ぶ", "転ぶ")]
    [DataRow("泽山", "沢山")]
    [DataRow("译す", "訳す")]
    [DataRow("药", "薬")]
    [DataRow("赖る", "頼る")]
    public void RestoresSimplifiedKanji(string source, string expected)
    {
        Assert.AreEqual(expected, Restorer.Restore(source));
    }

    [TestMethod]
    [DataRow("发を抚でる", "髪を撫でる")]
    [DataRow("出发", "出発")]
    [DataRow("发型", "髪型")]
    [DataRow("干いた风", "乾いた風")]
    [DataRow("舍てた", "捨てた")]
    [DataRow("田舍", "田舎")]
    [DataRow("里切る", "裏切る")]
    [DataRow("勉强", "勉強")]
    [DataRow("绮丽", "綺麗")]
    [DataRow("结局", "結局")]
    [DataRow("气持ち恶い", "気持ち悪い")]
    [DataRow("松叶", "松葉")]
    [DataRow("言叶", "言葉")]
    [DataRow("广い", "広い")]
    public void RestoresPhrasesAndContext(string source, string expected)
    {
        Assert.AreEqual(expected, Restorer.Restore(source));
    }

    [TestMethod]
    [DataRow("最後の夜")]
    [DataRow("気持ちいい")]
    [DataRow("楽しい")]
    [DataRow("図書館")]
    [DataRow("髪を撫でる")]
    [DataRow("乾いた風")]
    [DataRow("捨てた")]
    [DataRow("田舎")]
    [DataRow("皇后")]
    [DataRow("云う")]
    [DataRow("叶う")]
    [DataRow("叶わない")]
    [DataRow("机の上")]
    [DataRow("里山")]
    [DataRow("裏切る")]
    [DataRow("戦う")]
    [DataRow("関係")]
    [DataRow("製品")]
    [DataRow("麺類")]
    [DataRow("台風")]
    [DataRow("言葉")]
    [DataRow("木の葉")]
    [DataRow("葉っぱ")]
    [DataRow("北斗")]
    [DataRow("様子")]
    [DataRow("伝える")]
    [DataRow("価値")]
    [DataRow("応援")]
    [DataRow("覚える")]
    [DataRow("辺り")]
    [DataRow("危険")]
    [DataRow("経験")]
    [DataRow("焼く")]
    [DataRow("経済")]
    [DataRow("実は")]
    [DataRow("売る")]
    [DataRow("転ぶ")]
    [DataRow("沢山")]
    [DataRow("訳す")]
    [DataRow("薬")]
    [DataRow("頼る")]
    [DataRow("１周年")]
    [DataRow("共和制")]
    [DataRow("禁制品")]
    [DataRow("遠征")]
    [DataRow("長征")]
    [DataRow("托鉢")]
    [DataRow("無碍")]
    [DataRow("几帳面")]
    [DataRow("游撃")]
    [DataRow("庄園")]
    [DataRow("里道")]
    [DataRow("干物")]
    [DataRow("制作")]
    [DataRow("気の向く侭に")]
    [DataRow("丑")]
    [DataRow("筝")]
    [DataRow("淀")]
    [DataRow("凛")]
    [DataRow("筑")]
    [DataRow("栖")]
    [DataRow("虱")]
    [DataRow("愈")]
    [DataRow("吃")]
    [DataRow("願ったり叶ったり")]
    public void LeavesCorrectJapaneseUntouched(string text)
    {
        Assert.AreEqual(text, Restorer.Restore(text));
    }

    [TestMethod]
    public void IsIdempotent()
    {
        foreach (var input in new[] { "最后の夜", "发を抚でる", "松叶", "气持ちいい", "田舍" })
        {
            var once = Restorer.Restore(input);
            Assert.AreEqual(once, Restorer.Restore(once));
        }
    }

    [TestMethod]
    public void ReturnsSegmentsCoveringEverySourceCharacter()
    {
        var result = Restorer.RestoreWithSegments("发を");

        Assert.AreEqual("髪を", result.Text);
        Assert.AreEqual(2, result.Segments.Count);
        Assert.AreEqual(new RestoreSegment(0, 1, "髪"), result.Segments[0]);
        Assert.AreEqual(new RestoreSegment(1, 1, "を"), result.Segments[1]);
    }

    [TestMethod]
    public void PhraseSegmentKeepsItsFullReplacement()
    {
        var result = Restorer.RestoreWithSegments("发饰");

        Assert.AreEqual("髪飾り", result.Text);
        Assert.AreEqual(1, result.Segments.Count);
        Assert.AreEqual(new RestoreSegment(0, 2, "髪飾り"), result.Segments[0]);
    }

    [TestMethod]
    [DataRow("學校の氣持ち", "学校の気持ち")]
    [DataRow("髮の毛を撫でる", "髪の毛を撫でる")]
    [DataRow("圖書館で讀む", "図書館で読む")]
    [DataRow("戰う", "戦う")]
    [DataRow("廣い", "広い")]
    [DataRow("櫻", "桜")]
    [DataRow("舊", "旧")]
    [DataRow("龍", "竜")]
    [DataRow("會津", "会津")]
    public void RestoresKyuujitaiGlyphs(string source, string expected)
    {
        Assert.AreEqual(expected, Restorer.Restore(source));
    }

    [TestMethod]
    [DataRow("烏龍茶")]
    [DataRow("龍神")]
    [DataRow("龍宮")]
    [DataRow("戰隊")]
    [DataRow("萬葉集")]
    [DataRow("恐龍")]
    public void LeavesKyuujitaiWordsListedByJMdictUntouched(string text)
    {
        Assert.AreEqual(text, Restorer.Restore(text));
    }

    [TestMethod]
    [DataRow("周に一度", "週に一度")]
    [DataRow("周に２回", "週に２回")]
    [DataRow("周に数回", "週に数回")]
    public void RestoresWeekCounterOnly(string source, string expected)
    {
        Assert.AreEqual(expected, Restorer.Restore(source));
    }

    [TestMethod]
    [DataRow("周に")]
    [DataRow("周に伝える")]
    [DataRow("周囲")]
    public void KeepsSurnameAndWeekWordsUntouched(string text)
    {
        Assert.AreEqual(text, Restorer.Restore(text));
    }

    [TestMethod]
    [DataRow("た\u3099", "だ")]
    [DataRow("た\uFF9E", "だ")]
    [DataRow("た\u309B", "だ")]
    [DataRow("\uFF80\uFF9E", "ダ")]
    [DataRow("\uFF8A\uFF9F", "パ")]
    [DataRow("\uFF73\uFF9E", "ヴ")]
    public void FoldsSplitKanaVoicing(string source, string expected)
    {
        Assert.AreEqual(expected, Restorer.Restore(source));
    }

    [TestMethod]
    public void KanaVoicingSegmentCoversBothCodeUnits()
    {
        var result = Restorer.RestoreWithSegments("た\uFF9E");

        Assert.AreEqual("だ", result.Text);
        Assert.AreEqual(1, result.Segments.Count);
        Assert.AreEqual(new RestoreSegment(0, 2, "だ"), result.Segments[0]);
    }

    [TestMethod]
    [DataRow("\uFA19", "神")]
    [DataRow("\uFA26", "都")]
    [DataRow("\uF979", "涼")]
    [DataRow("\uF984", "滬")]
    [DataRow("\uF9AC", "憐")]
    [DataRow("\uFA71", "況")]
    [DataRow("\uFAAE", "類")]
    public void RestoresCompatibilityIdeographs(string source, string expected)
    {
        Assert.AreEqual(expected, Restorer.Restore(source));
    }

    [TestMethod]
    public void KyuujitaiRestorationIsIdempotent()
    {
        foreach (var input in new[] { "學校の氣持ち", "髮の毛", "周に一度", "た\uFF9E", "烏龍茶", "\uF979" })
        {
            var once = Restorer.Restore(input);
            Assert.AreEqual(once, Restorer.Restore(once));
        }
    }
}

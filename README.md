# BetterLyrics.Plugins.PostProcessor.JapaneseKanji

Restores Japanese kanji that were replaced by Simplified Chinese characters in lyrics, and normalises
traditional/kyuujitai glyphs back to modern shinjitai.

A BetterLyrics plugin (Post-processor, `ILyricsPostProcessor`).

## What it restores

- Simplified → Japanese: `最后の夜` → `最後の夜`, `气持ち` → `気持ち`.
- Kyuujitai / traditional glyphs → shinjitai: `學校` → `学校`, `圖書館` → `図書館`, `髮` → `髪`,
  `戰う` → `戦う`.
- Split kana voicing: a base kana followed by a separate voicing mark is folded to the precomposed
  kana (`たﾞ` → `だ`), for fullwidth and halfwidth bases.
- A curated week counter: `周に一度` → `週に一度`. Bare `周に` is left alone so the surname 周 keeps
  its reading.

The plugin has no settings. It runs only for Japanese-tagged lyrics (or lines that contain kana) and
skips lines tagged as Chinese.

## Guard rules

A glyph is only rewritten when the result is still Japanese. A normal JMdict word that the
kyuujitai table would otherwise rewrite keeps its original spelling (`烏龍茶`, `龍宮`, `戰隊`,
`萬葉集`); this mirrors the base table's rule that a known Japanese word is never rewritten.
Standalone characters are still converted (`龍` → `竜`). The trade-off is that kyuujitai spellings
listed by JMdict as regular words are preserved rather than normalised.

Both character and phrase tables are generated — see `tools/generate-maps.mjs`.

## Requirements

- .NET 10 SDK
- BetterLyrics host assemblies for packing. `eng\get-host.ps1` reuses a sibling `BetterLyrics` checkout when present;
  otherwise it downloads `BetterLyrics.WinUI3.deps.json` from the latest BetterLyrics release and falls back to the
  release package.

## Build locally

```shell
eng\build.cmd
```

`eng\build.cmd` resolves the host manifest, computes the version with `eng\version.ps1`, builds the plugin and prints
the package path. If you prefer plain `dotnet build`, run
`powershell -ExecutionPolicy Bypass -File .\eng\get-host.ps1` once first.

`BetterLyrics.DevTools` runs after every build and:

- regenerates `Langs/*.json` from the `[Display]` attributes on `Config`;
- packs `Dist/BetterLyrics.Plugins.PostProcessor.JapaneseKanji.v<version>.blp` with the assemblies provided by the host removed.

Install the `.blp` from the BetterLyrics plugin settings page.

## GitHub Actions

The generated workflow in `.github/workflows/build.yml` runs on every push to `main` and on manual dispatch.
It resolves the version with `eng\version.ps1`, builds the plugin, uploads the `.blp` as a build artifact
and publishes a GitHub release when the run is triggered by a tag or by a manual dispatch with **Create a GitHub release** checked.

Run the workflow manually from the Actions tab and check **Create a GitHub release**.

## Versioning

The version comes from `<Version>` in `BetterLyrics.Plugins.PostProcessor.JapaneseKanji\BetterLyrics.Plugins.PostProcessor.JapaneseKanji.csproj`. Bump it before a release.

`eng\version.ps1` is the single source of truth for both CI and local builds. Edit the marked block to change the
rule; GitHub Actions calls the script on every run.

## Settings and localization

Settings are generated from the public properties of `Config`. Labels and descriptions resolve in this order:
`Langs/<language>.json` (`Settings.<Property>.Label`, `.Desc` and `.Button`), then the `[Display]` attribute, then the
property name.

The [SDK package page](https://www.nuget.org/packages/BetterLyrics.Sdk) documents the other capabilities and the
attributes that change how settings are rendered.

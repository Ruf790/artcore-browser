# Проприетарные кодеки H.264 / AAC (нативное видео в странице)

*(English below)*

## Зачем

CefSharp (и стандартные сборки CEF) поставляются **без H.264 и AAC** — из-за
патентных лицензий (MPEG-LA). Поэтому:

- обычные ролики YouTube (VP9 + Opus) играют;
- **прямые эфиры** и часть видео (H.264 + AAC) в странице **не играют**;
- стриминги с DRM (Widevine) — отдельная тема, этим файлом не решается.

Чтобы видео играло прямо в странице, как в Edge, нужен **libcef, собранный с
проприетарными кодеками**. Код браузера к этому уже готов — нужно только вложить
правильный бинарник.

## Как это устроено в проекте

- `src/Browser/ArtCoreBrowser.csproj` → цель **`OverlayProprietaryCef`**: после
  сборки накладывает файлы из `third_party/cef-proprietary/` поверх стандартного
  CEF в выходной папке. Папка пустая → обычная сборка, ничего не меняется.
- `third_party/cef-proprietary/` — сюда кладёшь бинарники (в репозиторий не
  коммитятся).
- Проверка результата: **Настройки → О программе → «Кодеки H.264/AAC»**.

## Шаги

### 1. Зафиксируй версию CEF

Открой `src/Browser/Directory.Build.props` и поставь точную версию вместо `*`:

```xml
<CefSharpVersion>156.0.120</CefSharpVersion>
```

Собери один раз как есть и посмотри точную версию движка: **Настройки → О
программе → Движок** (строка вида `Chromium 156.x.x · CEF 156.x.x+…`). Проприетарный
libcef нужен **ровно этой** версии CEF.

### 2. Достань сборку CEF с кодеками

Два пути:

**а) Собрать самому** (надёжно, но долго и тяжело — нужен быстрый ПК, ~100+ ГБ,
несколько часов). По инструкции CEF (`cef-project` / `automate-build.py`), с
флагами GN:

```
proprietary_codecs=true ffmpeg_branding=Chrome
```

Нужна ветка CEF той же версии, что и твой CefSharp.

**б) Взять готовую** проприетарную сборку CEF **точно твоей версии** у
доверенного источника. Проверь, что это именно `Standard`/`Minimal` distribution
той же версии.

### 3. Разложи файлы

В `third_party/cef-proprietary/` повтори раскладку, как рядом с `.exe`:

```
third_party/cef-proprietary/
  libcef.dll                 ← обязательно (в нём ffmpeg с кодеками)
  chrome_elf.dll
  v8_context_snapshot.bin
  icudtl.dat
  chrome_100_percent.pak
  chrome_200_percent.pak
  resources.pak
  d3dcompiler_47.dll
  libEGL.dll
  libGLESv2.dll
  vk_swiftshader.dll
  vulkan-1.dll
  locales/
    en-US.pak
    ru.pak
    …
```

Бери **весь набор одной и той же версии** (не мешай файлы из разных сборок).
Имена могут немного отличаться по версии CEF — копируй то, что реально есть в
дистрибутиве той версии.

### 4. Пересобери и проверь

```
build.bat
```

Открой **Настройки → О программе**:

- «Кодеки H.264/AAC: **есть**» → готово, видео играет в странице.
- «нет» → версия не совпала или файлы не те. Сверь версию CEF из строки «Движок»
  и возьми libcef ровно её.

Быстрая живая проверка: открой любой H.264 `.mp4` или прямой эфир YouTube.

## Важное

- **Совпадение версий критично.** libcef другой версии → Chromium падает при
  старте. Всегда фиксируй `CefSharpVersion` и бери libcef той же версии.
- **Селф-тест.** `build.bat` запускает `--selftest`; если подложить битый/не той
  версии libcef, тест упадёт — это и есть защита от кривой сборки.
- **Лицензии.** H.264/AAC защищены патентами (MPEG-LA). Включать их в
  распространяемый браузер — твоё решение по лицензионным обязательствам.
- **Fallback никуда не делся.** Даже без этих кодеков видео можно открыть в
  ArtCore Player (yt-dlp + mpv) кнопкой в адресной строке.

---

# Proprietary H.264 / AAC codecs (native in-page video)

## Why

CefSharp and standard CEF builds ship **without H.264 and AAC** (MPEG-LA patent
licensing). So normal YouTube (VP9 + Opus) plays, but **live streams** and some
H.264/AAC video won't play in the page. To play them natively (like Edge) you need
a **libcef built with proprietary codecs**. The browser is already wired for it —
you only supply the matching binary.

## How it works here

- `ArtCoreBrowser.csproj` target **`OverlayProprietaryCef`** overlays files from
  `third_party/cef-proprietary/` on top of the standard CEF after build. Empty
  folder → normal build, unchanged.
- Verify in **Settings → About → “H.264/AAC codecs”**.

## Steps

1. **Pin the CEF version** in `src/Browser/Directory.Build.props`
   (`<CefSharpVersion>156.0.120</CefSharpVersion>`). Build once and read the exact
   engine version in Settings → About → Engine.
2. **Get a CEF build with codecs** — either build it yourself
   (`proprietary_codecs=true ffmpeg_branding=Chrome`) for the **same** CEF version,
   or obtain a matching proprietary distribution.
3. **Drop the files** into `third_party/cef-proprietary/`, mirroring the layout
   next to the `.exe` (`libcef.dll` at minimum, plus the matching `*.pak`,
   `icudtl.dat`, other DLLs, and `locales/`). Use one single matching version — do
   not mix builds.
4. **Rebuild** (`build.bat`) and check Settings → About shows “H.264/AAC codecs:
   available”.

## Notes

- Version match is critical — a mismatched libcef crashes Chromium at startup.
- `build.bat` runs `--selftest`, which fails on a bad/mismatched libcef.
- H.264/AAC carry MPEG-LA patent licensing; shipping them is your decision.
- The ArtCore Player fallback (yt-dlp + mpv) still works without these codecs.

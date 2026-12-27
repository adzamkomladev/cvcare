# 12. Measure CVs with CushtyUI and export with PDFium

[Decision 13](0013-export-font-maps.md) extends the font maps to the primary faces and records the follow-up timings.

**Decision.** Adopt the [prototype](0011-prototype-pdfium.md) with shared font fallback. Keep the lightweight preview from [decision 9](0009-light-preview.md). Remove SkiaSharp from the package references, publish output and installer. The two remaining engines were already app dependencies.

The four Liberation faces still determine ordinary text widths. CushtyUI reads their unhinted advances in font units. For lines that need more coverage, split at grapheme boundaries, resolve bidirectional runs, and shape fallback text with CushtyUI. Keep Arabic and Hebrew phrases together even in justified paragraphs. Those lines keep natural spacing. A fallback face can be regular even inside a bold heading. Emoji print in monochrome.

Both renderers use the same files and positions from `PrintPlan`. The preview shows the first unsupported code point. Export checks a snapshot before opening the file picker and writes that same plan. Missing characters block export. A cancelled or failed export leaves the destination intact. The temporary file is in the destination directory.

PDFium embeds subsets and positions glyphs explicitly. Shaped runs use a glyph map and Unicode text. A marked span also carries the logical string when a cluster needs multiple UTF-16 units or has several glyphs. This preserves text such as joined emoji when subsetting rewrites the Unicode map. Readers can still differ in how they infer spaces and reading order, especially with mixed directions or columns. The output is searchable, with no claim of full PDF accessibility or support for every script.

On Linux, [PDFium's marked text reader](https://pdfium.googlesource.com/pdfium/+/refs/heads/main/core/fpdftext/cpdf_textpage.cpp#1068) drops supplementary code points. For affected UTF-16BE marks the importer places an object replacement character on the in-memory page, lets PDFium resolve reading order, then expands the slot only for the matching text object. The original file stays read-only. This covers the top-level text marks we export. Third-party PDFs with nested or different encodings can still lose characters.

**Costs.** Import and export serialize access to PDFium, including initialization and cleanup. Its position and subsetting APIs require retesting on upgrades. The Infrastructure project uses CushtyUI's font APIs without the window analyzers. Those checks remain active in Desktop. The font files add about 6.5 MiB to the [original experiment](../paper-benchmark.md). They keep layout independent of the fonts a user happens to have installed.

## Bundled fallback fonts

The files live under `src/CvCare.Infrastructure/Paper/Fonts`. Ship the corresponding notices in `licenses`.

| Source | Used for | Notice |
|---|---|---|
| [DejaVu Sans 2.37](https://github.com/dejavu-fonts/dejavu-fonts/releases/tag/version_2_37) | Arabic, Hebrew and symbols | DejaVu-LICENSE.txt |
| [Droid Sans Fallback](https://github.com/aosp-mirror/platform_frameworks_base/tree/android-4.4_r1/data/fonts) | East Asian characters | Droid-LICENSE.txt |
| [Noto Sans Devanagari](https://github.com/notofonts/noto-fonts/tree/main/hinted/ttf/NotoSansDevanagari) | Devanagari | Noto-LICENSE.txt |
| [Noto Emoji](https://github.com/google/fonts/tree/main/ofl/notoemoji) | Emoji, including joined sequences | NotoEmoji-LICENSE.txt |

## Verification

Against `583fc46`, the eight Windows template screenshots matched byte for byte. All 28 standard layouts and extracted texts matched. Poppler found 0.0078% of pixels changed by more than 32 levels in any channel across 44 pages at 144 dpi. The 28 files totalled 753,668 bytes, down from 12,019,585. The Windows x64 NativeAOT publish directory fell from 36.52 to 31.45 MiB excluding symbols, XML documentation and installer-only notices.

The follow-up used the same eight paired rounds as the original experiment. These medians include the bundled fallbacks. The standard corpus uses primary faces. Additional build and test activity on the machine varied during the run, so treat timings as indicative. The median individual export slowed in this run while the first export, slowest cases and total workload improved. The [desktop samples](../benchmarks/fallback-desktop.csv) and [engine samples](../benchmarks/fallback-paper.csv) are separate processes.

| Windows x64 NativeAOT | SkiaSharp | With fallback |
|---|---:|---:|
| Desktop tour elapsed / CPU (ms) | 1,597 / 844 | 1,500 / 711 |
| Desktop peak private / working set (MiB) | 55.86 / 77.40 | 56.59 / 75.29 |
| First layout / warm median / p95 (ms) | 19.08 / 1.01 / 2.31 | 1.62 / 0.49 / 1.00 |
| 700 layouts elapsed / CPU (ms) | 671 / 672 | 300 / 305 |
| Peak commit / working set through layout (MiB) | 9.59 / 19.63 | 10.05 / 17.64 |
| First export / warm median / p95 (ms) | 186.15 / 34.01 / 123.55 | 44.86 / 39.04 / 52.17 |
| 28 exports elapsed / CPU (ms) | 1,302 / 1,297 | 1,080 / 1,063 |
| Peak commit / working set through export (MiB) | 27.76 / 27.79 | 14.55 / 24.66 |
| Allocated bytes per layout / export | 111,998 / 131,265 | 112,737 / 113,432 |

All 12 multilingual sample strings survived export and reimport on Windows and Linux x64 NativeAOT. The Linux run under WSL matched the Windows layout and text for all 28 documents after normalizing line endings. The 44 rendered pages had no pixel differences above the same threshold. The Linux preview ran with Mesa software Vulkan. On Windows the validated MSI was extracted to a temporary directory. Its 28 files matched the published payload and the extracted executable passed the template tour. These checks do not cover upgrading an existing installation.

Run `dotnet test --no-build` after building. The tests cover preview feedback, exact text on reimport, shared subsets across pages, unsupported text, cancellation and concurrent imports and exports.

Publish `eng/PaperBench` for the target platform. Run the published executable with `fonts artifacts/fonts` for the multilingual checks. It compares each string with its reimported text and writes `all.pdf` for visual inspection. Run with just an output directory to generate the standard corpus. Use the [comparison procedure](../paper-benchmark.md#reproduce-the-comparison) to check the result against the previous engine.

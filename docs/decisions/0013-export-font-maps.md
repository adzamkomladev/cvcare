# 13. Limit PDF font maps to the CV and keep social icons decorative

**Decision.** Retain the shared plan and PDFium subsetting from [decision 12](0012-print-fonts.md). Prepare a character map for each face across all pages, then load it once with `FPDFText_LoadCidType2Font`. Keep nominal advances for the four primary faces and shaped runs for fallbacks. Each mapping identifies the original text as well as the glyph, which preserves distinct characters that share a glyph. Documents have independent maps and native handles.

**Why.** The previous primary font path passed whole fonts to PDFium's [composite font loader](https://pdfium.googlesource.com/pdfium/+/refs/heads/main/fpdfsdk/fpdf_edittext.cpp#270). It built width and character tables before saving the subset. A short CV paid much of the same setup cost as two pages. In a diagnostic Release run on the 28 sample CVs, the median time inside the two font loads fell from 12.94 to 1.34 ms. Preparing the maps took extra work in C#. The native timings below include that cost, layout and file replacement.

**Contact links.** The opt-in setting belongs to the template. A recognized host and profile path in the contact line get a monochrome mark before wrapping. The saved text, clipboard and visible URLs stay intact. A decorative mark maps to a space in the PDF, keeping private-use characters out of extracted URLs. The editor can also display supported pasted Font Awesome brand glyphs. Private-use codes from arbitrary icon sets have no universal meaning. We never fetch a URL to choose an icon.

The app ships the unmodified [Font Awesome Free Brands 6.7.2 font](https://github.com/FortAwesome/Font-Awesome/blob/6.7.2/webfonts/fa-brands-400.ttf) with its [license](https://github.com/FortAwesome/Font-Awesome/blob/6.7.2/LICENSE.txt) in `licenses/FontAwesome-LICENSE.txt`. It adds 210,792 bytes plus the notice. The [supported hosts](../../src/CvCare.Application/Export/ContactIcons.cs) limit automatic decoration. Only profile links that the user supplies are shown.

## Windows x64 NativeAOT comparison

The original retest in decision 12 had a slower warm median than SkiaSharp. This comparison did not reproduce that reversal. It did reproduce a substantial fixed cost in the original PDFium implementation.

| Metric | SkiaSharp | PDFium before | PDFium after |
|---|---:|---:|---:|
| First export (ms) | 163.54 | 30.49 | 20.07 |
| Warm export median (ms) | 29.86 | 25.24 | 12.76 |
| Warm export p95 (ms) | 107.94 | 34.49 | 19.61 |
| 28 exports elapsed (ms) | 1,186.80 | 758.23 | 386.10 |
| 28 exports CPU (ms) | 1,171.88 | 703.12 | 335.94 |
| Peak commit through export (MiB) | 27.74 | 14.65 | 13.22 |
| Peak working set through export (MiB) | 27.82 | 24.69 | 23.50 |
| Managed allocations per export (bytes) | 131,462 | 113,312 | 132,360 |
| Warm layout median (ms) | 0.872 | 0.388 | 0.393 |
| Combined PDF size (bytes) | 12,019,585 | 753,668 | 770,349 |

The median improved for every CV. The trade-offs are about 19 KB more temporary managed allocations per export and 596 extra bytes per PDF on average. Individual long pauses occurred across builds. The slowest after the change was 773 ms. The timing data alone cannot establish the cause of those pauses.

The two PDFium versions produced identical print plans and extracted text for all 28 documents. All 87,131,936 pixels matched across 44 pages rendered by Poppler at 144 dpi. Run the separate `fonts` check for multilingual examples and a visual proof of the social marks. The timing corpus uses the default setting with icons off.

## Method

Use the [benchmark build instructions](../paper-benchmark.md#reproduce-the-comparison) with `583fc46` for SkiaSharp, `3a818c6` for the original PDFium implementation, and the optimized checkout. Run each published `PaperBench` with its own output directory on the same disk. After one rehearsal per build, rotate all six possible build orders twice for twelve measured rounds. Compare the two PDFium output directories using `PaperBench compare`. The table reports medians of per-process measurements including the within-round median and nearest-rank p95, with a fresh process per build and round. It covers 336 timed warm exports per build. Memory peaks are for the benchmark process through export, including prior layout, and exclude desktop UI.

[Raw rounds](../benchmarks/export-rounds.csv) · [Per-document medians](../benchmarks/export-cases.csv)

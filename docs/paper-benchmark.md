# CvCare without SkiaSharp

This report describes the initial experiment at `c111722`. The [production decision](decisions/0012-print-fonts.md) covers subsequent font fallback, package size and cross-platform checks.

**Windows prototype on `prototype/cushty-pdfium`, compared with `583fc46`.** The strongest reasons to continue are smaller files and faster exports. The desktop preview was already efficient on the baseline. Its private memory rose slightly, while peak resident memory fell. The benchmark gives no reason to expect another large drop in desktop RAM.

## What changed

CushtyUI 0.2.0 reads glyph advances from the four Liberation fonts used in the CV. The existing wrapping, columns, pagination and native preview remain in place. PDFium 152.0.7961 writes the vector PDF with embedded subsets of the fonts it uses. SkiaSharp 4.150.1 and its native assets were removed from the prototype. [Decision and trade-offs](decisions/0011-prototype-pdfium.md).

## Desktop results

Each result is the median of eight fresh processes per variant. Ranges show the lowest and highest run. The Windows x64 NativeAOT desktop app loaded the bundled synthetic profile, opened Templates and visited eight templates with the same checks. The elapsed time includes launch and exit, simulated interaction and UI processing. The tour used a 1360 × 1000 headless GPU window. Screenshots were taken separately.

| Metric | SkiaSharp | Prototype | Change | SkiaSharp range | Prototype range |
|---|---:|---:|---:|---:|---:|
| Tour elapsed (ms) | 1137.62 | 1088.31 | -4.3% | 1031.40–1545.70 | 1007.59–1358.69 |
| Tour CPU (ms) | 523.44 | 523.43 | ≈0% | 453.12–859.38 | 437.50–640.62 |
| Sampled peak private (MiB) | 55.88 | 56.52 | +1.1% | 55.77–55.95 | 56.41–56.57 |
| Peak working set (MiB) | 77.46 | 75.23 | -2.9% | 77.38–77.53 | 75.10–75.29 |

The driver sampled private bytes and the OS peak working set about every 5 ms. Short spikes between samples may be missed. Working set includes shared, resident memory. Private bytes measure the process's own committed memory. The CPU results were effectively tied and the wall-time ranges overlap. [Desktop runs](benchmarks/desktop.csv).

## Layout and PDF engine

An independent NativeAOT executable exercised the real `Paper` adapter. Each fresh process planned one short Classic document, then ran 25 passes over 28 documents (700 warmed plans). It exported Classic once, then exported 28 documents to disk in fixed order, including layout and file replacement. First means the first operation in the process with OS caches potentially warm. The export path had already seen the fonts for layout. The first export warmed part of each backend, so per-template costs can include the first use of some fonts. Text extraction and the external renderer ran outside the timings.

| Metric | SkiaSharp | Prototype | Change | SkiaSharp range | Prototype range |
|---|---:|---:|---:|---:|---:|
| First plan (ms) | 17.212 | 1.827 | -89.4% | 13.726–26.442 | 1.293–1.947 |
| Warm plan median (ms) | 1.061 | 0.643 | -39.5% | 0.892–1.235 | 0.596–0.751 |
| Warm plan p95 (ms) | 2.075 | 1.146 | -44.8% | 1.378–2.867 | 0.835–1.558 |
| 700 plans elapsed (ms) | 626.05 | 370.44 | -40.8% | 504.71–837.71 | 322.59–505.72 |
| 700 plans CPU (ms) | 609.38 | 375.00 | -38.5% | 500.00–843.75 | 328.12–515.62 |
| Managed bytes per plan | 111997 | 112540 | +0.5% | 111984–111998 | 112540–112540 |
| Peak resident through layout (MiB) | 19.60 | 17.45 | -11.0% | 19.55–19.68 | 17.44–17.50 |
| Peak commit through layout (MiB) | 9.55 | 9.95 | +4.2% | 9.50–9.64 | 9.93–10.01 |
| First PDF (ms) | 188.20 | 42.50 | -77.4% | 147.84–228.40 | 32.77–47.84 |
| Warm PDF median (ms) | 38.66 | 30.73 | -20.5% | 29.06–49.60 | 29.48–36.62 |
| Warm PDF p95 (ms) | 130.72 | 39.54 | -69.7% | 105.20–176.21 | 33.10–52.82 |
| 28 exports elapsed (ms) | 1515.85 | 822.55 | -45.7% | 1146.06–1885.36 | 774.15–1035.09 |
| 28 exports CPU (ms) | 1492.19 | 804.69 | -46.1% | 1156.25–1812.50 | 765.62–984.38 |
| Managed bytes per export | 131187 | 112855 | -14.0% | 131187–131400 | 112855–112855 |
| Peak resident through export (MiB) | 27.74 | 24.38 | -12.1% | 27.68–27.91 | 24.32–24.65 |
| Peak commit through export (MiB) | 27.74 | 14.52 | -47.6% | 27.34–28.00 | 14.19–14.90 |

These are medians of per-process statistics. Each p95 uses the nearest rank within a run. CPU time includes all process threads and has coarse resolution. Managed allocations include temporary objects, measured with the .NET process allocation counter. Peaks use the Windows process peak working set and peak pagefile usage (commit) through each phase. The export readings include the preceding layout phase. They must not be added to the desktop readings. [Raw measurements](benchmarks/paper.csv).

## Disk space and PDFs

| Item | SkiaSharp | Prototype |
|---|---:|---:|
| Desktop executable | 16,258,048 B | 16,205,312 B |
| Native SkiaSharp library | 12,254,048 B | 0 B |
| Native PDFium library | 7,220,736 B | 7,220,736 B |
| Runtime payload with fonts and packaged licence files | 36.52 MiB | 24.79 MiB |
| Total for 28 exported PDFs | 12,019,585 B | 753,668 B |
| Mean PDF | 419.21 KiB | 26.29 KiB |
| Median PDF | 432,343.5 B | 28,308 B |
| Smallest to largest PDF | 421,667–434,883 B | 20,902–32,262 B |

The published runtime saves 12,306,784 bytes (32.1%). This counts files in the native publish directory excluding debug symbols and XML documentation. Installer compression and extra installer notices are outside the measurement. The PDF set saves 93.7% in aggregate. Subsetting avoids shipping most unused glyphs with every CV. Exact savings will depend on the fonts and characters used.

## Quality results

- All eight paired desktop screenshots were identical files after animations settled. [Preview hashes](benchmarks/hashes.csv).
- All 28 layout comparisons agreed on text, faces, colours, blocks, page breaks and text coordinates recorded to 0.001 pt. Both sets had 12 single-page A4 documents, 8 two-page A4 documents and 8 two-page Letter documents. Poppler confirmed the dimensions.
- Extracted strings matched between implementations for every PDF. After normalization and ignoring whitespace, every extraction also matched the planned text in order. Each exported file contained a TrueType font stream reference and a Unicode map. This checks extractability with the local importer. It does not certify compatibility with every ATS.
- Poppler 26.11.0 independently rasterized all 44 page pairs at 144 dpi. Of 87,131,936 pixels, 6,818 (0.0078%) differed by more than 32 levels in any 8-bit RGB channel. The mean absolute channel difference was 0.00542 on a 0–255 scale. The largest count was 966 on Editorial A4 page 1. This measure includes blank areas. It is a comparison threshold, not a perceptual quality score.
- In the first trial, default PDFium spacing changed 1.375% of pixels by the same rule. Supplying the individual character positions from the font metrics reduced that to the result above. [Page comparisons](benchmarks/comparison.csv).

## Each synthetic document

Times are the median across rounds in milliseconds. Layout is the median of 25 plans per case per round. Export is one write per case per round. All 28 cases had lower median layout and export times. The smallest difference in export time was Editorial A4. Results for individual timings can vary, particularly with this fixed template order.

| Case | Skia layout | CushtyUI layout | Skia PDF | PDFium PDF | Skia bytes | PDFium bytes |
|---|---:|---:|---:|---:|---:|---:|
| Classic-short | 0.094 | 0.052 | 33.56 | 21.21 | 421669 | 21471 |
| Classic-A4 | 1.193 | 0.845 | 110.35 | 39.24 | 423904 | 29829 |
| Classic-Letter | 1.177 | 0.776 | 34.89 | 33.45 | 423909 | 29804 |
| Modern-short | 0.095 | 0.053 | 130.72 | 21.14 | 432525 | 22127 |
| Modern-A4 | 1.031 | 0.63 | 82.24 | 31.77 | 434882 | 30163 |
| Modern-Letter | 1.051 | 0.65 | 37.72 | 32.07 | 434883 | 30146 |
| Technical-short | 0.095 | 0.055 | 39.08 | 21.51 | 432351 | 20925 |
| Technical-A4 | 1.173 | 0.767 | 37.37 | 33.1 | 434604 | 28442 |
| Technical-Letter | 1.166 | 0.78 | 39.63 | 32.64 | 434593 | 28426 |
| Executive-short | 0.099 | 0.05 | 175.76 | 23.9 | 422425 | 24030 |
| Executive-A4 | 1.208 | 0.673 | 76.52 | 36.01 | 424630 | 32262 |
| Executive-Letter | 1.207 | 0.682 | 36.31 | 31.52 | 424611 | 32241 |
| Compact-short | 0.094 | 0.051 | 36.22 | 22.14 | 432308 | 20976 |
| Compact-A4 | 1.196 | 0.79 | 40.6 | 33.07 | 434394 | 28210 |
| Compact-Letter | 1.236 | 0.821 | 37.68 | 34.58 | 434343 | 28077 |
| Graduate-short | 0.097 | 0.052 | 33.86 | 21.95 | 421667 | 21394 |
| Graduate-A4 | 1.182 | 0.761 | 37.97 | 32.58 | 423850 | 29650 |
| Graduate-Letter | 1.175 | 0.773 | 38.19 | 33.19 | 423855 | 29642 |
| Editorial-short | 0.096 | 0.052 | 35.05 | 22.04 | 421677 | 21337 |
| Editorial-A4 | 1.038 | 0.629 | 37.02 | 36.68 | 424018 | 29763 |
| Editorial-Letter | 1.073 | 0.643 | 37.26 | 31.6 | 424023 | 29765 |
| Portfolio-short | 0.099 | 0.054 | 35.95 | 20.71 | 432336 | 20902 |
| Portfolio-A4 | 1.176 | 0.762 | 42.35 | 32.87 | 434565 | 28430 |
| Portfolio-Letter | 1.208 | 0.769 | 40.28 | 31.11 | 434574 | 28406 |
| Edge-Left | 0.6 | 0.237 | 75.39 | 23.49 | 433191 | 26753 |
| Edge-Center | 0.397 | 0.231 | 36.68 | 22.96 | 433237 | 26805 |
| Edge-Right | 0.397 | 0.231 | 36.28 | 22.76 | 433242 | 26808 |
| Edge-Justify | 0.413 | 0.235 | 35.61 | 23.45 | 433319 | 26884 |

[Per-case medians](benchmarks/by-case.csv) · [All 448 case measurements](benchmarks/cases-raw.csv)

## Test coverage

All 374 baseline Release tests passed. All 377 prototype tests passed in both Debug and Release. Additional cases exercise overlapping PDF imports and exports, embedded text, and preservation of the original destination on an unsupported character.

## Limits of the initial prototype

At the time of this comparison, unsupported glyphs and supplementary characters caused an export error and left the existing file intact. The preview could still use a fallback. The managed Linux x64 cross-build succeeded. This experiment did not cover Linux execution, Linux NativeAOT or the Windows installer. PDFium's per-character positioning and subsetting APIs are experimental in these headers.

The measurements came from one Windows x64 machine (Intel Core i5-8265U, Intel UHD Graphics 620, .NET SDK 11.0.101), using the same local disk, sample inputs and Release NativeAOT settings. Each test had one rehearsal per build, then eight paired rounds with alternating order. No personal CVs or live AI services were used. The baseline was already using the lightweight preview from decision 9. The earlier measurements with a different CV are not comparable to this tour.

## Reproduce the comparison

Use a separate, clean checkout at `583fc46`. Copy just the source and project files in `eng/PaperBench` from `c111722` into the corresponding baseline directory. The later `fonts` command requires the new print plan. Use .NET 11 with the Windows x64 NativeAOT toolchain and Poppler's `pdftoppm` on PATH. From each checkout, publish both programs.

```
dotnet publish src/CvCare.Desktop -c Release -r win-x64 -p:CushtyDevTools=true -o artifacts/native
dotnet publish eng/PaperBench -c Release -r win-x64 -o artifacts/bench
```

Copy the baseline publish directories to `artifacts/baseline/native` and `artifacts/baseline/bench` under the prototype. Leave the prototype publish directories at their original paths. Run the following from the prototype root.

```
dotnet run eng/compare.cs
```

The script records the timed tours, workloads, per-case times, geometry, PDFs, extracted text and page comparisons under `artifacts/results`. It uses `eng/drive.cs` for the isolated desktop sample. For the separate screenshot check, use the same tour with an extra 0.3-second advance after selecting a template and settle before each shot. Compare the saved PNG files from both runs. The committed CSVs are a snapshot of this experiment.

# 9. A preview the window draws itself

[Decision 12](0012-print-fonts.md) keeps this preview and replaces the measurement and PDF engines.

**Decision.** `IPaper` lays a CV out as a `PrintPlan`: words, rules and blocks at exact places. The window draws
that plan with its own text and shapes. SkiaSharp still measures the text and writes the PDF, from the same plan,
so the preview and the file break lines in the same places. The four Liberation faces ship as files beside the
executable, which both read, rather than as resources that each had to copy into memory.

Before this, each preview page was recorded as a Skia picture and turned into a full-size bitmap. The same tour of the
templates took 408 MB at its peak with a real two-page CV, and 4 seconds of processor time. It now takes 64 MB and
0.7 seconds.

**Cost.** The window's text engine shapes words slightly differently from Skia, so each piece of text gets a little
slack in the preview. The PDF is exact. The fonts have to be in the installer.

**Why SkiaSharp and PDFium are here at all.** Skia writes a PDF with real, selectable text and embedded fonts, which
.NET can't. PDFium reads the text of a PDF that is imported, and does nothing else. Together they are about 19 MB on
disk, and PDFium is only loaded when a PDF is opened.

# 11. A prototype without SkiaSharp

**Status.** Completed experiment on `prototype/cushty-pdfium`. [Decision 12](0012-print-fonts.md) records the production choice.

**Question.** Can we retain the text-based preview, match existing layouts and export a smaller searchable PDF while dropping the SkiaSharp distribution?

**Decision.** Keep the application’s `PrintPlan` and the desktop’s text and shape rendering. Reference our existing CushtyUI package in Infrastructure for `CushtyUI.Text.Fonts`. Measure nominal advances of the same four Liberation files in font units and scale to points. This follows the existing typesetter’s unhinted widths. Do not replace that algorithm with a new wrapping or shaping policy during the comparison.

Use the existing PDFium 152 package to create pages, draw blocks and place text at the plan’s baselines. Supply character positions and request embedded font subsets. Use PDFium’s native save callback to write the temporary file before replacement. Both import and export use a single gate around library initialization, calls and teardown.

**Trade-offs.** API surface and native handle management grow. Font subsetting and explicit positions are experimental in the pinned PDFium headers. An upgrade must retest both. The font API and package now also affect Infrastructure. The UI-specific analyzer is removed for that project only. Changing an adapter still leaves the claim checker and its inputs alone.

This prototype rejects export if the font lacks a character or the text contains a supplementary code point. The preview may still display a fallback. A production implementation needs a policy for missing glyphs, combining marks and complex scripts, ideally before the user reaches the save dialog. Separate import and export operations must also wait for each other.

See the [measurements, limits and reproduction steps](../paper-benchmark.md).

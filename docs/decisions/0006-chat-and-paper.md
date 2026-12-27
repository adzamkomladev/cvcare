# 6. Chat, document rendering and import

**Decision.** Use Microsoft.Extensions.AI.Abstractions behind the model port. The built-in
chat providers exchange ChatMessage and a JSON schema via IChatClient. A small HTTP adapter
uses source-generated JSON and supports the Chat Completions protocol. The existing streaming
Claude client stays in place. No tools, conversation history, reflection-based schema inference,
prompt logging or autonomous agent can write a CV.

Use SkiaSharp with its Win32 and Linux native assets to measure text and draw vector PDF pages. Use bblanchon.PDFium.Win32
and bblanchon.PDFium.Linux via LibraryImport for local text extraction. DOCX uses the
framework's ZIP and XML readers. Imported text stays in an editable draft until saved.

How the preview is drawn, and where the fonts live, changed in [decision 9](0009-light-preview.md).

**Cost.** Native binaries ship beside the executable. Packaging must keep them together
and update the native parsers with the rest of the dependencies. Scanned PDFs need OCR
elsewhere. Ship the four Liberation 2.1.5 faces from the [upstream release](https://github.com/liberationfonts/liberation-fonts/releases/tag/2.1.5)
with their SIL Open Font License to keep wrapping consistent. Keeping SDKs and layout
libraries outside the domain makes provider and export changes independent of claim checks.

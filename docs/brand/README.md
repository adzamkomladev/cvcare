# The brand

![Light and dark](cv-care-style-guide.png)

The folded page is a CV; the heart is the care. People read the name as **CV Care**; in code it is `CvCare`.

| What | Where |
|---|---|
| Colours and type, as given | [cv-care-tokens.json](cv-care-tokens.json) |
| Colours in the app | `src/CvCare.Desktop/Look/Palette.cs`, held to the tokens by `BrandTests` |
| Typefaces in the app | `src/CvCare.Desktop/Look/Faces.cs`: Manrope 700 for headings, Inter for the rest |
| Logo, window icon and `.exe` icon | `src/CvCare.Desktop/Assets` |

- Burgundy is for what to press, coral for small touches. Coral isn't readable as text on white.
- A status colour always has a word or an icon with it.
- The CV itself stays black on white in dark mode, as it will be printed.
- `Inter.ttf` is the kit's `InterVariable.woff2` unpacked, since the text engine reads TrueType. Both typefaces are under
  the SIL Open Font License, which is shipped beside them.

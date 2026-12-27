---
description: Makes the native CvCare build and checks that it starts.
disable-model-invocation: true
argument-hint: "[runtime, such as win-x64]"
---

Publish for $ARGUMENTS (win-x64 if nothing is given). NativeAOT links on the system it's for: Windows needs the Visual Studio C++ Build Tools ("Desktop development with C++"), Linux needs `clang` and `zlib1g-dev`. If the linker is missing, say so and stop; don't install it.

1. Run `/check`.
2. `dotnet publish src/CvCare.Desktop -c Release -r <runtime> -o artifacts/publish/<runtime>`. An `IL2xxx` or `IL3xxx` warning means something won't work in the native build. Fix it; never suppress it.
3. Start the published program itself, on throwaway data: set `CVCARE_DATA` to an empty folder and run it with `--headless -c "check; shot artifacts/publish.png"`.
4. Report the size, any warnings, and whether it started. Don't upload or release it.

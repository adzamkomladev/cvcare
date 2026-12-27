using CvCare.Domain.Common;

namespace CvCare.Domain.Profiles;

/// <summary>Each entry stands on its own as evidence, including language and proficiency together.</summary>
public sealed record ProfileSection(string Title, IReadOnlyList<SectionEntry> Entries);

public sealed record SectionEntry(FactId Id, string Text);

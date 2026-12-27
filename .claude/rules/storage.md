---
paths:
  - "src/CvCare.Infrastructure/Storage/**"
  - "src/CvCare.Domain/Profiles/**"
  - "src/CvCare.Domain/Tailoring/**"
  - "src/CvCare.Domain/Applications/**"
  - "src/CvCare.Domain/Jobs/**"
---

# What is saved

The records in these domain folders are written to the user's disk as they are. Renaming, removing or retyping a property, or an enum's member, breaks files that already exist.

- A change of shape raises the version in `DocumentFile` and adds the step that brings an older file up to date, with a test that opens a file saved in the old shape. Before the first release the version may stay at 1.
- A new property is a change of shape: every constructor parameter is required when a file is read.
- A file that can't be read is reported and left alone. Nothing may save over it.
- A write goes to a draft and is moved into place.
- Get-only properties aren't saved. What is worked out stays worked out.

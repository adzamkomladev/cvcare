# 4. JSON files, not a database

**Decided.** A versioned JSON document for the profile and one for each application.

**Why.** One person's data is small and read whole. Files can be read, backed up and moved without CvCare, and one that is damaged takes nothing else with it. It needs no package and no native library.

**Costs.** No queries, and no transaction across files; nothing needs either yet. The domain's records are the format, so changing one means thinking about files already saved (`.claude/rules/storage.md`).

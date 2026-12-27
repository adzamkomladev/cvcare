# 7. Protect local documents

**Decision.** Store the profile, preferences (including custom templates and the general draft)
and applications as authenticated AES-256-GCM envelopes. Use a random 96-bit nonce for each
write, a 128-bit tag and the filename as associated data. A separate random key lives in
Windows Credential Manager or Linux Secret Service. Publish by atomic replacement. Existing
unencrypted JSON remains readable and gets encrypted on the next save of that record.

The test fixtures and the explicitly isolated sample drive use readable JSON. Exports belong
to the user and are readable by other programs.

**Costs.** Backups of protected files alone cannot be restored on another account. Losing
the key loses access. Linux installations need libsecret tools and an unlocked keyring.
This protects offline files. Processes running as the user may still be able to read them.

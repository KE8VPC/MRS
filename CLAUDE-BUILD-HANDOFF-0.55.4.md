# Claude build handoff: M.R.S. 0.55.4 (December 12, 2026)

Private, unsigned evaluation build. Nothing pushed; no website/API or signing change.

- outputs\MRS-0.55.4-win-x64.zip: 99,647,647 bytes, 627 entries, SHA-256 341F6E9DC0FCAC7CFAE7F34D32BF49141B335C3BE22E3AC4C30200967122B637
- MRS.exe SHA-256 BCD2E7D49D56D2AB42354198E8BF59D412A58FF810BE0A36277A4A24EA334272
- Clean publish: self-test 2,429 PASS / 0 FAIL; all six smokes exit 0. Extracted copy: EXE matches, self-test 2,429 PASS, lcn smoke exit 0.
- Commits: 8ccf373 (remote token fix), 2e1d7fa (RAS hint mode), fda6f16 (search debounce, save-map log), 3a214ca (version).

## Note for Codex
The Dec 8 "do not work around RAS" rule was Claude's, not the user's. The user overruled it on Dec 12. RAS hint mode reads repeated, clean-FEC Tier III grants from CRC-failed CSBKs as unverified hints. Evidence still comes only from validated voice LC on the probed carrier. The RAS key is never derived or used.

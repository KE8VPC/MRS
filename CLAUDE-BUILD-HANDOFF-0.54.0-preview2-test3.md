# Claude handoff — note 25 / test3 theme correction

November 26, 2026. Read ACTIVE-BASE.md. User reported lost button colours in test2. The test2 screenshot review also missed visibly unthemed controls; this correction adds runtime verification, not just source inspection.

## Diagnosis and fix

Current App.xaml references Themes/ClaudeTheme.xaml, and that theme was embedded, but test2's compiled application dictionary loaded 7 local resources, no merged dictionaries and no Mrs.PrimaryButton. App.baml was dated October 24 despite newer source. A clean Release build regenerated it: runtime probe now reports 4 local resources, one merged ClaudeTheme dictionary and 29 theme entries. This establishes stale compiled resources as the immediate failure; the specific historical cache/consolidation event was not isolated.

Commit 622026a53625873f15fb5f4543e85e5b8ec924af updates build.ps1 to clean before publish, adds seven compiled-resource/style checks to SelfTests, and labels the correction 0.54.0-preview2-test3. No palette redesign or RF behavior changes. All test2 functionality carries forward. Self-tests now fail if the merged theme, implicit control styles, dark button template/surface or primary/danger styles are missing.

## Artifact

- outputs/MRS-0.54.0-preview2-test3-win-x64.zip
- 99,551,820 bytes; 616 file entries.
- SHA256 6145CD47EFDC080727A0D547C4A4C9A05B85B28BA3D17DC400DEA6B42A3C696A.
- outputs/MRS-0.54.0-preview2-test3-SHA256SUMS.txt.
- Informational version: 0.54.0-preview2-test3+622026a53625873f15fb5f4543e85e5b8ec924af.
- Final publish: work/mrs-054-preview2-test3-final. Stage/extraction: work/MRS-0.54.0-preview2-test3-portable and work/MRS-0.54.0-preview2-test3-extracted.

## Verification

- 2,324 self-checks passed, including all seven new theme checks.
- Final radio-data UI smoke passed; clean-build render visually inspected with dark fields/tabs/buttons and green Start/red Stop styles restored.
- ZIP CRC and archived/extracted executable hash match passed.
- Extracted executable passed additional receive checks and radio-data UI smoke.
- Full --ui-smoke passed on the final executable. Extracted-package mesh screenshot also visually inspected with restored theme.

Tests use generated/local data; no physical SDR/GPS/TX operated. No raw user recordings, tracks, credentials, screenshots, PDBs or user settings in ZIP. Private unsigned correction only; test2 kept unchanged; no public upload or push performed. Extract to a new folder and retain backups; folders still share per-user data.

Sensor packet inspection/filtering, burst I/Q export, saved map regions and DPU decoding remain unimplemented. HOT/EOT and test2 custom Aviation targets/mesh tuning carry forward. The earlier task's Git push ended at b0de01e; this correction has not been pushed.
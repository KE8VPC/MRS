# Claude build handoff: M.R.S. 0.55.7 (December 12, 2026)

Private, unsigned evaluation build. Nothing pushed; no website/API or signing change.

- outputs\MRS-0.55.7-win-x64.zip: 99,656,900 bytes, 630 entries, SHA-256 1C1E6F179F3C56F7A4794DD9C9DAA295D308F0BF91D08B660D0257453D7AC49B; MRS.exe FB684D43E2F4B26DE4055A5FF3E0A50713C274E7F403A9ABEAEA44ED4BF91E15
- Clean publish: self-test 2,439 PASS / 0 FAIL; all six smokes exit 0. Extracted copy: EXE matches, self-test 2,439 PASS, lcn smoke exit 0.
- Installed on the user's PC and launched; the SDR still needs Find/Start on screen.
- Commits: f4b435a (carrier key-up, suggestions, Watching line), 5fcd0aa (test order, channel-plan prediction), 84cb98f (version).

## Audit follow-up found during this build
- A --self-test run wrote crash-20261212-211828-719.log into the user's real %LOCALAPPDATA%\MRS. It was an unobserved OperationCanceledException from a remote-control socket test. Two fixes are needed: CrashGuard should ignore unobserved cancellations, and argument/test launches should write crash logs to their own folder (M5 test isolation).

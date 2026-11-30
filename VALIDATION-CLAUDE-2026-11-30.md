# Claude follow-ups - November 30, 2026

The user approved three small follow-ups from Claude's reviews. Source only: no package, release, push, signing or hardware operation. Each is a separate commit for Codex to cross-check through `git show`.

| Commit | Note | Change |
| --- | --- | --- |
| 9761a8d | 23 | Decoder setup no longer adopts another workspace's frequency as the ADS-B/UAT target |
| 5e29908 | 17 | A repeated backlog overflow at the same rate stops reconnecting and recommends a lower rate |
| e1ae763 | 19 | Fox Hunt suggests 2.4 MS/s when a narrowband target is captured wider |

## 9761a8d - decoder setup target (note 23 follow-up)
- **Problem.** Choosing a profile in Check / setup clears `requestedSetupTarget`, so the target fell back to the receiver box. With the receiver on 774.306 MHz, choosing ADS-B set a 774.306 MHz ADS-B target. Before 7bfdfd0, ADS-B was fixed at 1090 MHz.
- **Fix.** `DecoderSetup.ChooseTarget` picks the target in this order:
  1. an explicitly requested target
  2. for profiles with a default, the receiver box only when it is within 5 MHz of the default (`DefaultTargetWindowHz`), so 1090.1 MHz still works
  3. otherwise the default (1090 / 978 MHz)
  4. for profiles without a default, the receiver box, as before
- **UI.** The setup report now starts with "Target ... MHz", noting when it is the profile default and what the receiver box shows. A "Use receiver frequency instead" button appears in that case.
- **Unchanged:** custom targets from the Aviation panel (`OpenDecoderSetup`) and the 7bfdfd0 custom-frequency smoke assertions.

## 5e29908 - backlog overflow handling (note 17)
- `ReceiverRecovery.IsBacklogOverflow` recognises the HackRF "receive backlog overflow" ending.
- `ReceiverRecovery.Overflow` counts repeats at the same rate:
  - The first overflow may still reopen once, because a passing load spike can cause it.
  - A repeat at the same rate, without 30 s of healthy I/Q in between (the existing `Health.Sustained` rule), stops reconnecting.
  - A rate change or healthy reception restarts the count. A manual Start deliberately does not, so a quick manual restart at the same rate still gets the advice.
  - A non-overflow ending clears the count and keeps the existing reconnect rules.
- `OverflowAdvice` names the next lower rate from the receiver's own supported list. For HackRF at 9.6 MS/s it suggests 2.4 MS/s, with its 1.75 MHz limit (enough for narrowband voice, data and Fox Hunt; too narrow for ADS-B or HDTV). It never changes the rate automatically.
- **Not done:** per-consumer queues off the read loop (REVIEW-CLAUDE-FIELD, note 17 item 2). An intermediate HackRF rate (4-6 MS/s) is still worth evaluating, if `mrs-aviation.exe` accepts it.

## e1ae763 - Fox Hunt rate advice (note 19)
- `FoxRateAdvice.For(scope)` returns a tip when the capture is above 2.4 MS/s and the channel filter is 200 kHz or less. `StartFoxHunt` appends it to the Fox status line.
- The reasons it gives: CPU load on the shared receive path, and the ADC INPUT evidence covering the whole capture (VALIDATION-FOX-KNOWN-SOURCE runs were at 9.6 MS/s for 12.5 kHz).
- Advisory only: nothing is blocked or changed.
- Help/fox-hunt.md is not updated; add a sentence when Help is next revised (note 14).

## Checks performed
- The SDK was `work/tooling/dotnet` (10.0.401). Clean, then Release self-contained publish to `work/claude-verify` (a scratch folder, not packaged), with no build errors or warnings.
- `--self-test`: **2,339 PASS, 0 FAIL.** This is 2,324 from test3 plus 15 new:
  - 6 decoder-target checks (including the 774.306 MHz ADS-B and UAT cases, and keeping 1090.1 MHz)
  - 6 overflow checks
  - 3 Fox advice checks
- `--ui-smoke`, `--fox-tools-smoke` and `--receive-modes-smoke`: exit 0, no error files. The UI smoke includes the 7bfdfd0 custom-target assertions.
- **Not checked:** live RF, real overflows, or a visual inspection of the new setup report line and button.

## Field checks
- With the receiver on a non-aviation frequency, open Check / setup and choose ADS-B. Expect "Target 1090 MHz (profile default; the receiver box shows ...)" and the "Use receiver frequency instead" button.
- Force a repeat overflow, for example HDTV at 9.6 MS/s on a loaded laptop. Expect one reopen, then the lower-rate advice with no further reconnects.
- Start a Fox Hunt at 9.6 MS/s on a narrowband signal. Expect the 2.4 MS/s tip on the status line.

# Claude build handoff - 0.55.1

December 11, 2026. The user wants Claude to be able to control M.R.S. directly. Computer use cannot attach to the portable exe because it isn't in the Start-menu app list. A Start-menu shortcut was added at %APPDATA%\Microsoft\Windows\Start Menu\Programs\MRS.lnk, but the desktop app did not pick it up without a restart. So a built-in localhost remote control was added. The user also chose shorter version names: 0.55.1, 0.55.2, and so on, replacing "-previewN-testN". Private unsigned evaluation: no push, release, website/API change or signing.

## Artifact
- ZIP: `outputs/MRS-0.55.1-win-x64.zip`. 99,598,213 bytes; 623 entries (test5's 621 plus Help/remote-control.md and UPDATE-0.55.1.md). UPDATE-*.md and VALIDATION-*.md are now in a `Build Notes` subfolder, not next to MRS.exe (user request); README-PORTABLE.txt points there.
- SHA-256: `BEDEDBC26B40E977988D1289E1B285AD81CDFC2628F628CE343A8B348C0100B5`. Checksums: `outputs/MRS-0.55.1-SHA256SUMS.txt`.
- Built from 3e0a9fd. Executable SHA-256 `103DECD36EAE6066C4A874D622FAC7E3D96445FB9AF941E08D1376E22D921A4A`.
- Scripts: `work/v0551-publish.ps1` (clean, publish to `work/mrs-0551-final`, self-test, six smokes) and `work/v0551-package.ps1` (stage from test5, zip, extract, verify).

## Contents since test5
| Commit | Change |
| --- | --- |
| be6e0de | RemoteControl.cs + tests; DmrPanel.DecodeToggle/RemoteRows; ReceiverFeatures.StartIqRecording; DiscoverFolder(id, merge?) |
| 3e0a9fd | Version 0.55.1 and UPDATE-0.55.1.md |

## Design
- **Listener and setting.** `RemoteControlServer.Shared` is a TcpListener on 127.0.0.1 with minimal HTTP/1.1, and one instance per process. It is off by default. The Session log checkbox persists `remote-control.json`, holding Enabled, Port (8765) and a 48-hex Token, in %LOCALAPPDATA%\MRS.
- **Startup.** It starts only on a normal launch, with no command-line args, so self-tests and smokes never open the port.
- **Auth.** Requires the `X-MRS-Token` header, compared in fixed time. A custom header also blocks cross-origin browser requests, because there is no OPTIONS/CORS handling.
- **Dispatch.** Handlers run on the UI dispatcher. Receivers are chosen by slot or profile name, defaulting to the main window. Each POST is logged to that window's Session log.
- **Commands.** The full list is in Help/remote-control.md. There are no transmit commands and no SDR start/select.
- **LCN start.** `/lcn/start` resolves the folder by path, unique name or unique ending (FrequencyPanel.RemoteFolder). It calls DiscoverFolder with merge true (`merge=yes`) or false, so no dialog appears. It then sets the camping receiver and seconds and calls StartLcnSurvey.
- **I/Q recording.** Writes to `<exe folder>\iq\MRS-IQ-<slot>-<time>-<label>.mrsiq`, with an optional auto-stop of up to 600 s.

## Verification
- Full self-test: 2,393 PASS / 0 FAIL. The 6 new checks include a loopback HTTP test: no token gives 401 before the handler, an authorized request reaches the handler, and stopping closes the port.
- All six smokes exit 0.
- The extracted package exe matches the tested publish. For the extracted self-test, see the package output.
- Not yet exercised against a live receiver window. The first field check is the user enabling the box while Claude reads /status and tunes.

## For Codex review
- RemoteControl.cs: request parsing limits (16 KB header, 10 s timeouts), body ignored, path normalization, and window lookup.
- Consider whether `/close` should require a confirm flag.

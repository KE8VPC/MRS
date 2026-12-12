# Remote control (localhost)

M.R.S. can be controlled from other programs on the same PC, such as Claude through PowerShell, or your own scripts. It is **off by default**.

## Turning it on
- Open **Session log** and check **Allow remote control from this PC**. The setting is shared by every receiver window and remembered.
- M.R.S. then listens on **127.0.0.1:8765** only. Other computers on your network cannot reach it.
- Every request needs the header `X-MRS-Token`. Its value is in `%LOCALAPPDATA%\MRS\remote-control.json`, which also holds the port. Delete the file to generate a new token.
- Every command is written to that receiver's Session log. There are **no transmit commands**.

## Commands
Choose the receiver with `receiver=A` (the slot or name). The main window is used when it is left out.

| Request | What it does |
| --- | --- |
| `GET /status` | All receivers: source, frequency, mode, decoders, I/Q recording, LCN discovery state |
| `GET /log?lines=80` | Session log tail |
| `GET /diagnostics?lines=80` | Digital voice diagnostics plus the DMR / LTR observation table |
| `GET /lcn` | LCN discovery rows and recent events |
| `GET /library?q=451.6` | Search saved frequencies by name, MHz, scope or tag (read-only) |
| `POST /tune?mhz=451.6` | Tune, like typing the frequency or clicking the spectrum |
| `POST /decode?dmr=on&cw=on&voice=off` | DMR/LTR decode, CW station ID, and digital voice (`off`, `dmr`, `nxdn48`, `nxdn96`) |
| `POST /lcn/start?folder=DMR/Capacity Plus/CC 7 group&camp=B&campSeconds=45` | Discover LCN map on a folder, given as a path, a unique name or a unique ending. Add `merge=yes` to allow merging mixed site scopes. Use `camp=` with no value for a single receiver. |
| `POST /lcn/stop` | Stop discovery and return to control |
| `POST /iq/start?seconds=20&label=test` | Record I/Q into the `iq` folder next to MRS.exe. Optional automatic stop after up to 600 s. |
| `POST /iq/stop` | Finish the I/Q recording |
| `POST /close?receiver=B` | Close a receiver window normally |
| `GET /p25` | Recent validated P25 identities (NAC, WACN-system, RFSS, site), grants with aliases, and the P25 talkgroup history |
| `GET /ids?system=&kind=&q=` | The IDs list (talkgroups and radios), filtered |
| `POST /ids/label?system=...&kind=Talkgroup&id=91&alias=Maintenance&tags=&notes=&confidence=Known` | Name or tag an ID |
| `POST /library/add?mhz=453.0125&name=&folder=Remote finds&notes=&tags=` | Add a saved frequency. The folder can be a path or a unique name; a new top-level folder is created otherwise. Undo removes it. |
| `POST /sweep/start?from=450&to=470&dwell=1.5&passes=2&minDb=12` | Step the receiver across a band and record active carriers. It runs in the background. |
| `GET /sweep` | Sweep progress, plus carriers matched against the library (or `NEW`) |
| `POST /sweep/stop` | Stop a sweep |

PowerShell example:
```
$t=(Get-Content "$env:LOCALAPPDATA\MRS\remote-control.json"|ConvertFrom-Json).Token
Invoke-RestMethod -Method Post -Headers @{'X-MRS-Token'=$t} 'http://127.0.0.1:8765/tune?receiver=A&mhz=451.6'
```
Starting the receiver hardware and transmitting stay manual.

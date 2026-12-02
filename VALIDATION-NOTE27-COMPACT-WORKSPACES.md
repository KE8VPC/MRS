# Note 27 — compact map and decoder workspaces

December 2, 2026. User screenshots show explanatory paragraphs and setup rows consuming Aviation/Fox map area, plus extensive permanent DMR guidance. Read ACTIVE-BASE.md and Claude November 30 follow-ups before changes; working tree was clean.

## Delivered source changes

- Aviation: removes redundant title and two permanent guidance paragraphs; Aviation help offers the setup guidance on hover and opens offline Help. Preserves status/errors and controls, including custom targets. Default map/table allocation becomes 3:1; divider remains adjustable.
- Fox Hunt: GPS/port/manual position, file destination, interval/squelch and indicator-size setup are inside collapsed GPS / log settings. Logging/export/analysis actions and all four indicators stay visible. Detailed signal trend and strongest sample are in Measurement details. Show measurements exposes the stored readings table and adjustable divider, hidden initially for map space; logging and retained observations are unchanged.
- Both maps: zoom/Fit stay visible; following, trails, file import/removal and attribution move into expandable Map options. Existing full status text remains available on hover; status lines no longer wrap long file paths into map space. No source/network/cache/export capability added.
- DMR/NXDN: replaces permanent voice/filter and discovery guidance paragraphs with compact Help buttons, retaining guidance in hover text and linking the offline manual. Decoder diagnostics/errors and evidence labels stay intact.
- Shared WorkspaceHelp helper centralizes tooltips/manual links. Help topics updated for new layout locations.

## Validation

Initial clean self-contained diagnostic publish: 2,339 self-checks passed. Initial small-window Fox map canvas was only 145.9 DIP, below the 160-DIP acceptance threshold; moved Map options onto the zoom/Fit row and republished. Final compact-map/Fox-tools smoke passed with measured canvas heights:

| Window | Aviation | Fox Hunt |
| --- | --- | --- |
| 1040x740 | 188.1 DIP | 168.2 DIP |
| 1366x768 | 233.6 DIP | 288.7 DIP |

Final screenshots visually inspected at laptop size; zoom, map controls and Fox indicators remain visible. Final --ui-smoke passed, including existing Aviation, DMR/NXDN and Fox views. Tests use synthetic/offline geometry and data; no live devices, GPS, RF transmit or map downloads. Initial/final diagnostic evidence: work/note27-compact-workspaces-check and work/note27-compact-workspaces-final. New minimum-size check is part of --fox-tools-smoke. Main-window screen dimensions are DIPs; a full DPI/monitor matrix is not claimed.

Source only. Existing test3 portable ZIP and public assets unchanged; no build version bump, package or push. Claude: review the git diff for note 27, especially mapped option access, splitter/toggle behavior and live errors. This pass targets the three reported workspaces; broader UI milestone remains open.
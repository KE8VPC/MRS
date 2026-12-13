# M.R.S. 0.55.8 — compact layout (UI audit, December 13, 2026)

Private, unsigned evaluation build. Item numbers match the "MRS UI audit and compact layout plan" doc.

## What changed

**Spectrum**
- Band-plan markers show short names (IR 13), hovering anywhere on a square shows its details, and the details popup actually opens. Plan names are friendly ("CISA NIFOG 2.02").
- The band-plan strip is information only: clicking it no longer tunes. Dragging still pans.
- The hover readout now shows where a click will tune, "Snap paused" when the snap step is wider than the view, saved-entry hints and "Center locked" notices (these were tooltips that never opened).
- Snap pauses when its step is wider than a quarter of the view, so clicks land where you click.
- Trigger label sits at the right end so it no longer overlaps Floor. The level scale shows "dB".
- The CSV band-plan strip is one row tall unless a second row is needed; markers that do not fit show "+N more — zoom in".
- Wheel zoom also works over the frequency-label gap.
- Toolbar: "Tuned MHz" label, tooltips on every button, "Center on tuned" (was Center view), Zoom buttons use the same step as one wheel notch.

**Header and Receiver panel**
- The empty band under the frequency bar is gone; trunk-following status shows in the header row.
- Click the clock to switch between UTC and local time (remembered).
- Receiver panel: frequency/mode copy removed (tune in the header), device row, offset row, HF filter + RF amp row, and Filter + Rate on one row. The misleading "HF: 9.6 MS/s" line is gone.
- Footer message shows its full text on hover.

**Left tabs**
- Scan: Start/Stop/Skip/Clear/Recalibrate/Hold on one row at the top; options two per row; Listen and Scan range on one row each; explanations moved to Help (Scanning page, "?" button).
- Frequencies: less-used buttons in a "⋯" menu, folder-scan controls collapsed, "?" opens the Frequencies Help page; the list gets most of the height.
- Display: two-column layout, number boxes instead of long sliders, manual levels hidden while Auto is on, toolbar duplicates removed. The **Bandplans manager now lives here** (it was Analysis → Bandplans), with friendly names grouped Reference / Custom / P25 sites / Railroad and a "Files and tools" section.
- Audio: input and output on one row each; "Test tone" button (plays a 12-second tone to check speakers and the spectrum); volume shows its value.
- Recording: I/Q buttons on one row; folder with "Change…"; number boxes (Pre-trigger, Tail, Max clip, Limit) step in round values; VOX row only for MP3/VOX modes.

**Everywhere**
- Message tables (AX.25, POCSAG, Signaling, NOAA, FT8 and others): Reset / Export / Inspect (and FT8 Rules / Tracked) in a "⋯" menu; details pane collapsed by default; "Last seen UTC" and "Count" no longer cut off.
- P25 Systems table is visible again (it was squeezed to nothing).
- Mouse wheel scrolls panels over sliders; click a slider first to fine-tune it with the wheel.
- Windows (Receivers, Help, About and others) stay inside the screen they open on.
- Help renders formatting and tables; stale page titles fixed.
- Frequencies shown with 6 decimals; Talkgroups dates as "2026-12-13 13:26 UTC"; DMR talkgroup systems shown readably.
- Presets sorted by frequency (FT8 160 m / 80 m no longer at the end).
- CTCSS/DCS strip hidden on AM/FM broadcast; Session log starts at the top; RTTY/CW/SSTV/WEFAX fields line up; Meshtastic coding-rate label explained; Fox Hunt map message no longer shows a file path.

## Not in this build (next round)
- Stop buttons greyed while idle and one Start/Stop wording on every decoder tab (#27, #39, #40).
- Merging duplicate DMR talkgroup sites (#33) and IDs column widths (#50).
- FT8 top controls condensed into one status strip (#59, top half), trunk-following and other long tab paragraphs to Help, unlabeled TG/label boxes (#44), Fox Hunt map opening on your area.
- JS8Call "Your call" is intentionally not pre-filled: it must match the callsign set in JS8Call before sending.

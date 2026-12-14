# M.R.S. 0.57.0: 0.56.0 field-test fixes + Round 2

This is a portable evaluation release built by Claude from the active outputs/MRS source tree. It combines the fixes found in the Dec 14 live tests of 0.56.0 with Round 2 of PLAN-NEXT-ROUND.md (items 2.1 to 2.7). It makes no website or API change and does not include the RF Atlas rename.

## Fixes from the 0.56.0 live tests

- **Header version.** The title bar now shows the real build version. It showed 0.55.9 because the label was typed into the layout.
- **Frequency display typing.** Typing digits or "." on the big frequency display opens the editor, and leaving the editor with a valid value tunes to it. Double-click also opens it. Escape still cancels.
- **DMR slot changes (Cap+).** A Capacity Plus conversation alternates slot 1 and slot 2 between transmissions. When the same talkgroup moves to another slot or channel, the voice receiver is released and reassigned to the new slot at once. The history shows "Released ... moved to slot N".
- **DMR control evidence rows.** The DMR trunk history hides the "DMR evidence" and "Observed" control rows by default. Tick "Show control evidence rows" to see them.
- **Railroad counters.** The valid / corrected / HOT / failed counts now add up over the whole run and stay visible while decoding is on.
- **Tune HOT/EOT** uses the 12.5 kHz filter again; 10 kHz is not a valid NFM width ("Unsupported channel mode or filter bandwidth").

## Round 2

- **2.1 Channel-grid snapping.** Discovered and automatically saved site channels are snapped to the published channel raster (2.5 kHz in 138-174 MHz, 5 kHz in 216-225 MHz, 6.25 kHz in 406-512 and 758-941 MHz). The measured value is kept as "last observed". A reading more than 1.5 kHz from any channel is snapped to 500 Hz and tagged "Off channel grid - review".
  - **One-time migration on first launch.** Discovered library entries and the LCN discovery files are moved onto the grid once. Entries you typed yourself are not touched. Backups are written first as `*.before-channel-grid-<time>.bak`, and the log lists each change.
- **2.2 CTCSS/DCS memory.** The subaudible readout keeps the last tone or code after the carrier drops ("last ..."). Each detection is logged and kept per frequency (first and last heard, count). Right-click the readout to clear the last value, clear the history or export CSV. The remote `/status` includes the subaudible state.
- **2.3 0.55.8 leftovers.**
  - DMR talkgroups seen before the system type was decoded merge into the decoded site instead of forming a separate "type unknown" site.
  - IDs: Notes follow Alias, narrower columns, long System / Notes / Related / Frequencies text ends in "..." with the full text in a tooltip.
  - Fox Hunt map: opens at the last view and shows short map errors (full text in the tooltip).
  - Trunk following tabs: labels on the profile, name, protocol, talkgroup and label boxes. The long explanation moved to Help (the "?" button opens Trunk following help).
  - Labels on the JS8 message box and the HD Radio decoder row; FT8 status and timing strip on one row.
- **2.4 WEFAX automatic recording.** In the WEFAX schedule, tick "Record the chart" so that "Arm auto-tune" also records the chart once the receiver confirms the tune: Audio WAV, I/Q, or both, for 1-60 minutes. Files go to Documents\MRS Recordings\WEFAX as `WEFAX-<station>-<UTC>Z-<kHz>kHz`. Recording stops at the set time or when the receiver changes.
- **2.5 Sensors and meters.**
  - The burst inspector shows each burst's own frequency (tuned frequency plus measured offset). Hopping meters land anywhere in the capture.
  - Bursts whose envelope stays steady while the carrier moves are labelled "FSK-like burst (not on/off keyed)".
  - Utility meters show a hint after many bursts with no decodes ("no supported meter protocol"; usually weak signal or an unsupported meter).
  - Utility meters on HackRF need 9.6 MS/s or more.
- **2.6 Capture offset for RTL-SDR.** The offset row is now in "Capture offset / HackRF gain" for both receiver families. On RTL-SDR it works on the tuner input (not direct sampling) and is limited to 40% of the sample rate (+/-96 kHz at 0.24 MS/s). It moves the RTL centre spike off the channel. It is saved per receiver. For RTL-SDR it starts off with 60 kHz filled in, because an offset does not leave room for wide FM at 0.24 MS/s; tick it for narrowband work.
- **2.7 Receiver panel.** "Reconnect" is now a compact checkbox on the receiver row (explanation in its tooltip). The other Receiver / Display items were already in 0.55.9.

## Evaluate

1. **Frequency display.** Click the big frequency, type 462.5625 and press Enter; also try clicking away instead of Enter.
2. **Cap+ dual receiver (CC 6, 451.9875).** A on control, B as voice. During a TG 3 conversation that alternates slots, B should follow each slot change without a long gap. Untick / tick "Show control evidence rows".
3. **Library after first launch.** Check the log for the channel-grid migration lines and look at a few LCN entries that were off grid (e.g. 452.7510 -> 452.7500).
4. **Subaudible.** Listen to a GMRS repeater with a tone; after the carrier drops the readout should show "last ...". Right-click it.
5. **WEFAX.** Tick "Record the chart" (Audio (WAV), 20 min) and press "Arm auto-tune" before an NMG chart.
6. **Meters.** Run Utility meters on the RTL at 911.6 and watch the burst rows for different frequencies and FSK-like notes.
7. **RTL offset.** Stop the RTL, open "Capture offset / HackRF gain", tick Capture offset (60 kHz), start on a narrowband channel; the spectrum centre should sit 60 kHz above the channel.

## Still queued
- **DMR "Stop / return" on the live test did not respond to clicks.** The new automated test clicks it successfully, so the cause is not found yet. Stopping the SDR works as a fallback.
- Modular architecture (plan idea, after this round); software notch and transient blanker (notes only).
- HOT check bits and command meanings.

## Boundaries
Receive only. No private station library, I/Q, MP3, GPX, credentials or receiver serial numbers are included. Unsigned evaluation package; not published to GitHub. Automated tests do not establish live RF performance.

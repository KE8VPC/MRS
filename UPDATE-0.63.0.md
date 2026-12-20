# M.R.S. 0.63.0: railroad auto-tracking timing and AAR channel list

Portable evaluation release built by Claude from the active outputs/MRS source tree. It covers the owner's Dec 19-20 railroad notes. Earlier 0.6x notes still apply.

## Railroad auto-tracking (changed)
- **Back to HOT after 5 minutes** without an EOT frame (was 10). The **EOT minutes** box still lets you choose 1-60.
- **HOT wait:** after the first HOT frame, MRS now stays on HOT for **5 seconds** (box **HOT wait s**, 0-10) before switching to EOT, to catch a repeat or a second train's HOT. 0 switches at once, as before.
- Based on the night of Dec 19-20: trains' EOT reports ran 6-12 minutes, and the EOT-only 54011 at 6:13 AM would likely have had its HOT caught with a 5-minute return.

## AAR channel list (new)
- Railroad tab: **Tune HOT** and **Tune EOT** are shorter (frequencies are in their tooltips). To their right is a drop-down with **AAR 07-97** (160.215-161.565 MHz, 15 kHz steps) and the two **DPU** channels, then **Tune** and **Edit presets**.
- It opens on **AAR 08 · 160.230 MHz** (your CSX detector channel).
- Add your own road, dispatcher, yard or detector channels with **Edit presets** using protocol **Railroad**. They appear in the list marked "(yours)".
- Tuning a channel stops auto-tracking, as the HOT / EOT buttons do.

## Evaluate
1. Start auto-tracking with the defaults (HOT wait 5 s, EOT 5 min) and check the log line "after 5 s on HOT ... back to HOT after 5 min".
2. Pick AAR 08 and press Tune; the receiver should go to 160.230 MHz NFM.
3. Add a Railroad preset in Edit presets and check it appears in the list.

## Boundaries
Receive only. No private library, I/Q, unit history, IDs, call log, heard stations, alert settings, passcodes, credentials or receiver serial numbers are included in the package. Unsigned evaluation package. Automated tests do not establish live RF performance.

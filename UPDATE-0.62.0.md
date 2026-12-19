# M.R.S. 0.62.0: MRS alert tones, Select all, no duplicate sharing

Portable evaluation release built by Claude from the active outputs/MRS source tree. It covers the owner's Dec 18-19 notes. 0.60.0 and 0.61.0 notes still apply.

## Alerts no longer need Windows sounds (changed)
- Alerts play **MRS's own tones** through the same output you listen on, so they work with Windows system sounds turned off.
- **Call log > Alert sound:** Chime, Two-tone, Beep, Urgent or Off (banner only), an **Alert volume** slider, **Flash taskbar** and **Test**.
- Each alert also shows a **gold banner** in MRS for 10 seconds (click to close) and is added to the **alert history** list under the sound settings.
- Your earlier choice carries over (Exclamation becomes Two-tone, Critical stop becomes Urgent).

## Sharing: Select all, any number of items, no duplicates
- **Select all** buttons on Railroad > Units heard and Broadcast > Heard stations (Ctrl+A also works).
- **Share** now sends any number of items. Big lists go in groups of 200 with one combined summary.
- **No duplicates:** MRS sends each unit or station once even if it is selected twice. The website now enforces one entry per member and item: re-sharing shows "unchanged", a newer sighting shows "updated", and any duplicates already on the site were removed (newest kept). Other members sharing the same unit or station still have their own rows, by design.

## Evaluate
1. Alerts: in Call log > Alert sound pick Chime, set the volume and press Test. You should hear it with Windows sounds off and see the gold banner.
2. Railroad: Units heard > Select all > Share selected. Then share again: the summary should say unchanged.
3. Broadcast: Heard stations > Select all > Share selected, then check Broadcast stations on ke8vpc.net.

## Boundaries
Receive only. No private library, I/Q, unit history, IDs, call log, heard stations, alert settings, passcodes, credentials or receiver serial numbers are included in the package. Unsigned evaluation package. Automated tests do not establish live RF performance.

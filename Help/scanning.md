# Scanning and saved-folder scans
Context: Scan
Keywords: resume hold delay control frequency folder discover auto add birdies

Use Scan for signal discovery. Set noise-floor margin, channel width and discovery/save options before starting. Signals require repeat evidence before automatic addition. Birdie exclusions can suppress known receiver artifacts.

In Frequencies, right-click a folder and choose Scan to visit its saved channels. Use the folder scan hold/resume settings to prevent a continuous control carrier from holding indefinitely. Manual receiver tuning stops the scan. Review both squelch threshold and hold timing if scanning pauses too often or skips weak channels. P25/DMR trunk following is not implemented by folder scanning.

## How the RF activity scanner works

- **Start** locks the current visible RF span and uses the selected receiver mode and filter. It goes to the strongest qualified signal first and stays until it goes quiet. One listening channel at a time. Live SDR only; replay and audio scanning are not available.
- **Skip** ignores that channel until Stop/Start or **Clear ignored**. **Hold** stays on the current frequency.
- **Manual tuning stops the scanner**, including Listen MHz → Tune.
- **Scan from / to** limits the scan in MHz. Leave both blank to use the visible capture. Apply while stopped; Start also applies edits.
- Starting enables **Auto RF squelch**. Uncheck it to use the Receiver tab's manual threshold. Disable RF squelch there to bypass audio muting.
- Energy detection does not identify modulation or protocol. Capture-center artifacts and filter-overrun edges are excluded.

## Threshold, timing and channel grid

- **Above floor** is the margin over the measured noise floor that counts as activity. **Min activity** is how long a signal must last; **Resume after quiet** is how long to wait before moving on.
- **Grid** snaps discoveries to a channel grid. Use the correct spacing for your band; it is independent of the receive filter width. Snapping applies only near an estimated center; otherwise the measured frequency is kept.
- **Offset** shifts the grid, e.g. 6.25 kHz for centers halfway between 12.5 kHz multiples.

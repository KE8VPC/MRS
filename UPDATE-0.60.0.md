# M.R.S. 0.60.0: one Squelch slider, cellular band graph, paging presets, heard stations

Portable evaluation release built by Claude from the active outputs/MRS source tree. It covers the owner's Dec 16 evening notes.

## Squelch: one slider (new)
- **Receiver > RF squelch** now has a single **Squelch** slider. It sets how many dB above the measured noise floor a signal must be to open audio, and it keeps following the noise floor, so one setting works on every band.
  - **Left = open / weak signals, right = tight / strong only.** 0 is open (no squelch). Guide: weak signals 3-6, normal 8-10, strong only 15+.
  - **Hold level** keeps the old behaviour: a fixed threshold, with the RF threshold slider shown again.
- The top-bar slider (it was labelled "Audio sql" but moved the RF threshold) is now called **Squelch** and moves the same slider.
- The noise floor is also measured while playing an I/Q recording. For an audio source (radio on a sound card) the panel says the radio's own squelch is used.
- **Your setting carries over:** a manual threshold becomes the same gap above the floor the first time the floor is measured (about 7 dB for your -35 / -41.7 setting).

## Cellular survey: finds the carriers, and draws them (new)
- The survey now works in 100 kHz slices and ignores single-bin spikes, so a 10 MHz LTE/5G downlink shows as **one carrier with its width** instead of a list of spurs.
- **Band graph:** level across the whole band, noise floor and threshold lines, carriers shaded with their width, parts not captured in grey, and a history strip underneath.
- **Table:** start-end, width, level, over floor, first and last seen. Double-click a row to tune to that carrier. **Export CSV** saves the table.
- **Sweep whole band:** tick it to step the HackRF across a band wider than one capture (850 MHz in two steps at 20 MS/s). It retunes the receiver while it runs.
- Narrow spikes under 25 kHz (HackRF spurs) are counted and hidden. Signal energy only: no cell, operator or phone identity.

## POCSAG / FLEX preset frequencies (new)
- The POCSAG / FLEX tab has a frequency list with **Tune**: 117 US paging channels, likely-active first.
  - 152.0075 hospital paging.
  - Nationwide carriers from RadioReference: American Messaging 929.9375 / 931.0625, SkyTel 931.9375, USA Mobility / Spok 929.5875 / 929.6125 / 929.6625 / 931.2125.
  - The FCC paging channels: 152.24, 152.84, 158.10, 158.70, the 929 MHz private channels, all 40 channels at 931 MHz, and the 35 / 43 MHz low band (mostly unused today).
- Activity depends on the area. Add your own with **Edit presets** (protocol Paging).

## Broadcast: Heard stations and sharing (new)
- **Broadcast > Heard stations** builds a list as you listen:
  - **FM:** added when RDS or a stereo pilot shows a real station, with the RDS name, programme type and stereo. US callsigns are worked out from the RDS code.
  - **TV:** added when HDTV reads the programs on a capture (RF channel and program names).
  - **AM:** use **Add current station**, then type the callsign in the Callsign column.
  - Each has a **strong / fair / weak** rating from the signal above the noise floor.
- **Share selected to ke8vpc.net** sends kind, frequency or RF channel, names, rating and last-heard time to a members-only **Broadcast stations** page. The website adds your grid square. No levels, receiver details or position are sent. Railroad sharing is unchanged.
- **The website page is built but not live yet.** It goes live when you say to push it; until then Share reports that the site does not know the request.

## Other changes
- **AM below 1 MHz on the HackRF:** 530-990 kHz now tune, marked "outside HackRF rated range (1 MHz), reduced sensitivity". Strong local AM stations are usually audible. A Tune outside any receiver's range now says which range applies.
- **APRS:** the From and To columns are wide enough for SSIDs (KE8VPC-15) and show the full value on hover. The Label column is hidden in the APRS view only.
- **Railroad units table and Call log** are dark again (they turned white in 0.59.0).

## Evaluate
1. Squelch: on a quiet NFM channel, move the Squelch slider until noise mutes (about 6-10). Tune to another band: it should stay muted without touching the slider. Try 0 (open) and Hold level.
2. Cellular survey: HackRF at 20 MS/s on 881.5 MHz, Cellular 850 downlink, Start survey. Expect a carrier near 880-890 MHz about 10 MHz wide. Then tick Sweep whole band and start again.
3. POCSAG / FLEX: pick 152.0075 or a nationwide carrier and press Tune.
4. Broadcast: listen to two or three FM stations, then open Heard stations. Check callsigns and names. Tune an AM station (for example 1150) and use Add current station.
5. AM 530 kHz: tune it from the Broadcast tab on the HackRF and check the warning in the status line.

## Not in this build (planned, waiting)
Transmit (external radio first), offline map areas and the DPU decoder have approved designs but are separate rounds.

## Boundaries
Receive only. No private library, I/Q, unit history, IDs, call log, heard stations, alert settings, passcodes, credentials or receiver serial numbers are included in the package. Unsigned evaluation package. Automated tests do not establish live RF performance.

# M.R.S. 0.61.0: band scan for FM, AM and HDTV, overload warning

Portable evaluation release built by Claude from the active outputs/MRS source tree. It covers the owner's Dec 17 notes. 0.60.0 notes still apply.

## Band scan (new)
- **Broadcast > Heard stations > Scan** finds stations across a whole band and adds them to the list. Pick **FM**, **AM** or **TV** and press **Scan band**. Press it again to stop. The receiver returns to your frequency at the end.
  - **FM:** measures all 100 channels (two steps on the HackRF at 20 MS/s, about 13 on a 2.4 MS/s RTL-SDR). Then it listens to each station found for the **FM RDS wait** time (5, 8 or 12 s) for the RDS name, callsign and stereo. A station counts as confirmed by RDS or a stereo pilot.
  - **AM (HackRF):** one capture covers 530-1700 kHz. No names (AM has no data); type callsigns in the list.
  - **TV (HackRF, 9.6 MS/s or more):** checks RF channels 2-36 in about 18 steps. Normal digital TV (ATSC 1.0) is confirmed by its pilot tone. A full channel with no pilot is listed as **likely ATSC 3.0** (MRS cannot decode it). **Read TV names (slow)** runs the HDTV decoder for about 25 s per channel to read program names (needs the HDTV decoder set up).
- **Include unconfirmed** also lists FM signals with no RDS or stereo, and stations right beside a much stronger one. Those can be HD Radio sidebands, images or overload products, so they are marked "unconfirmed".
- Results go into Heard stations only. Sharing is still your choice with **Share selected**.

## Overload warning (new)
- **Receiver > RF squelch** now shows the ADC input: **OK**, **HIGH** or **CLIPPING**, with which gain to lower first: the RF amp, then LNA in 8 dB steps, then VGA (RTL-SDR: RF gain). This is the same check Fox Hunt uses. Overload is why the RF amp could make signals weaker.

## Fixes
- **Heard stations FM details:** always US (RBDS) programme types and callsigns, whatever the RDS / RBDS display setting. Entries saved earlier with RDS names are corrected the next time the station is heard.

## Website
- The members-only **Broadcast stations** page on ke8vpc.net is now live, so **Share selected** works.

## Evaluate
1. FM scan: HackRF at 20 MS/s, any frequency, Heard stations > Scan FM > Scan band. Expect local stations with names and callsigns in about 2-4 minutes. Check that MRS returns to where you were.
2. TV scan: HackRF at 20 MS/s, Scan TV. Expect your local RF channels as ATSC 1.0, possibly some "likely ATSC 3.0". Try Read TV names if the HDTV decoder is set up.
3. AM scan: works best at night with a long wire or larger antenna.
4. Overload: turn the RF amp on with LNA 40 and watch the warning under RF squelch.
5. Share a few stations and open Broadcast stations on ke8vpc.net.

## Boundaries
Receive only. No private library, I/Q, unit history, IDs, call log, heard stations, alert settings, passcodes, credentials or receiver serial numbers are included in the package. Unsigned evaluation package. Automated tests do not establish live RF performance.

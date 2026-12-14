# HOT (head-of-train) on-air bit structure — research notes, Dec 13 2026

Source: owner's automatic I/Q clips, Receiver A (HackRF), 452.9375 MHz, 9.6 MS/s, capture center 453.1875 MHz.
Files: `C:\Users\wapak\OneDrive\Desktop\mrs\MRS-AUTO-A-20261214-*.mrsiq` (keep as test data). Pre-trigger raised to 0.5 s from the 001723 clip on.

Method (offline Python, not shipped): mix to 452.9375, 12 kHz boxcar, decimate to 48 kS/s, FM discriminator, 1200 Hz vs 1800 Hz energy per 40-sample bit (1200 baud), best of 16 clock phases. Bit = 1 when 1200 Hz dominates (same convention as RailDecoder.cs). Confidence high: 3–16 low-confidence bits per ~650.

## Structure (same in every clean clip)
1. Bit-sync preamble: alternating 0101… for ~450 bits (~0.38 s).
2. Lead-in / frame sync (24 bits after the dotting): `100011110001000100101001` (shown with the last dotting bits: `…0101 1000 1111 0001 0001 0010 1001`).
3. A 64-bit message block, repeated 3 times back-to-back (exact repeats).
Burst length ~0.53–0.58 s.

Two distinct 64-bit messages seen:
- M1 (clips 001321, 001522, 001723): `1100010000100111100110101010100000111101111000010011100110010000`
- M2 (clips 001254, 001554):         `1100010000100011101010001110001001101010101000110101010000000111`
Both begin `11000100001000…`; they differ in the later bits (likely command/status or unit fields).

## Checks tried (no match yet)
EOT BCH from RailDecoder.cs (poly 0b1111001101000001111, XOR mask 0b101011011101110000, 45 data + 18 check) over every 63-bit window of the cyclic block, both polarities, LSB-first (MRS) and MSB-first data, with and without mask; also NRZI-decoded versions. Zero hits. So HOT does not use the EOT frame sync (`11100010010`) or the EOT check layout — explains zero HOT decodes in MRS.

## Next
- Identify the 64-bit layout (fields, check bits) — test other BCH/CRC polynomials, 64 = 63+parity, bit order; compare M1 vs M2; collect more clips (different trains/commands).
- Reference: US patent 5,377,938 (railroad telemetry, head/rear units); PyEOT (EOT format); SoftEOT behavior.
- MRS: separate HOT decoder: dotting → 24-bit HOT sync → 3×64-bit repeats; majority-vote the three copies; show as "HOT frame (check unresolved)" with raw hex until the check is known; regression tests from these clips.

## Related work
- traintap (https://github.com/trickv/traintap, GPL-3.0-or-later): EOT/HOT/DPU decoder in Python. Its EOT constants match MRS (sync 10101011100010010, 45+18, same generator). It treats HOT and DPU as EOT-format, marked "provisional pending real captures" — our clips show HOT differs (24-bit lead-in, 3×64-bit repeats). Has BCH error correction.
- SoftEOT (groups.io/g/SoftEOT, members-only): screenshot shows EOT columns ID, PSI, Motion, Marker, Main Batt, Marker Batt, Cmd, Chain, Msg Type, Discr, Valve, Conf, a per-unit "Movements" log, and status counters (example shows H:0 — HOT rare).
- Universal Radio Hacker (https://github.com/jopohl/urh, GPL-3.0): option for later — interactive demod, message comparison/field labelling and checksum/CRC search for the HOT/DPU 64-bit blocks. Needs a small .mrsiq → .complex16u converter (narrowed to the HOT channel, ~48 kS/s). Possible future MRS feature: "Export for URH" on I/Q clips. Not started (owner: later).
- FISSURE (https://github.com/ainfosec/FISSURE): Linux/GNU Radio RF framework — signal detection/classification and protocol-discovery tooling bundled with many third-party tools (it also has transmit/attack features we would not use). Reference only for receive-side ideas (classifying unknown bursts); heavy setup, not a Windows component. Check its license before borrowing anything. Option for later.


## Overnight capture armed (Dec 14 ~05:08Z / 00:08 ET) — for next session
Location context (owner): ~1/2 mile from CSX Toledo Sub (busy mainline). Road/dispatch voice 160.230 MHz; a couple of defect detectors on the sub (range unknown).
Channel correction: HOT (head of train) transmits 452.9375 MHz; EOT (rear) transmits 457.9375 MHz. (MRS Railroad tab buttons are correct.)
Receiver A (HackRF, 9.6 MS/s): tuned 452.9375 (HOT) with capture offset +2500 kHz -> capture center 455.4375 (~450.9-459.9 MHz) so the EOT channel 457.9375 is inside every clip. Automatic I/Q (RF trigger) armed: pre-trigger 0.5 s, tail 2 s, max clip 6 s, limit 16384 MB. Clips -> C:\Users\wapak\OneDrive\Desktop\mrs\MRS-AUTO-A-*.mrsiq. Decode HOT/EOT left OFF (HOT decoder known wrong).
Receiver B (RTL): 160.230 NFM, automatic MP3 VOX armed (VOX -30 dBFS, pre 1 s, tail 2 s, max clip 30 s, limit 1024 MB) -> C:\Users\wapak\OneDrive\Documents\MRS Recordings\Automatic. Purpose: defect-detector announcements and dispatcher traffic with timestamps to tie each I/Q clip to a specific train.
Analysis goals: (1) pair each HOT burst (452.9375) with the EOT reply (457.9375) in the same clip; decode the EOT unit ID with the working EOT decoder and search the HOT 64-bit message for that ID to locate the unit-address field (HOT sync 100011110001000100101001, 64-bit message x3). (2) Collect EOT bursts that fail BCH as test data for EOT error correction. (3) Use detector MP3 timestamps (axles/speed) to group clips per train.
Private data: clips/MP3s stay local; never commit or package.
Update 05:11Z: Receiver A automatic I/Q limit lowered to 4096 MB at owner's request (was 16384). Re-armed, 0 clips at that time.


## OVERNIGHT RESULTS (analyzed Dec 14 ~12:15Z) — HOT unit-address field FOUND
Capture: 33 auto I/Q clips (~3 s each, 1.8 GB) from Receiver A, 02:13-06:43 ET. Receiver B (160.230 MP3 VOX): 0 recordings (no detector/dispatch audio reached VOX threshold at this location).
Analyzer: %TEMP%\rail_an\rail_an.py (channelize 452.9375/457.9375 to 48 kS/s, MRS RailDecoder tone logic: FM disc -> avg 4 -> 12 kHz, 10-sample symbols, bit=1 when P(1200)>P(1800); EOT sync/BCH exactly as RailDecoder; HOT sync 100011110001000100101001 + 64-bit msg x3, majority vote). Report: %TEMP%\rail_an\report.json; summary script summ.py. Runs ~9 s/clip on the PC.

Trains identified (UTC):
- 07:13-07:18  unit 64197 (HOT + EOT: 89 psig, motion 1, marker 1)
- 08:46-08:52  unit 3205 (HOT + EOT: 89 psig) AND unit 54287 (HOT only) -> two trains (the two interleaved series)
- 09:22-09:29  unit 54547 (HOT every ~60 s) AND unit 54564 (HOT every ~2 min, different command bits) -> two units/trains, HOT only
- 11:39-11:43  unit 4642 (HOT + EOT: 86 psig)

HOT 64-bit message layout (polarity same as EOT decoder; majority of the 3 repeats):
- bits 0-4   : 11000 in every message (header / message type)
- bits 5-21  : EOT UNIT ADDRESS, 17 bits, LSB first  <-- CONFIRMED on 3 independent trains (64197, 3205, 4642 match the EOT frames on 457.9375 in the same clips)
- bits 22-30 : 101010101 in all but one; unit 54564 shows 101010100 -> likely command field (different command)
- bits 31-63 : 33 bits, unknown (probably check bits). NOT the EOT BCH(63,45) generator 1111001101000001111 for any data length 20-46, with/without EOT mask, offset 0/1.
Example messages:
  64197: 11000 10100011010111110 101010101 001010111100001101100110100000001
  3205 : 11000 10100001001100000 101010101 100110110010010111010000011101011
  4642 : 11000 01000100010010000 101010101 011101010101000011100100011110001
  54564: 11000 00100100101010110 101010100 111101101010001001110100011010101
HOT transmissions repeat periodically (~60 s, or ~2 min for 54564) while the train is in range; same message each time.

Implementation guidance for RailDecoder HOT (next build):
- Replace HOT framing: HOT uses its own 24-bit sync (above), NOT the EOT 17-bit sync; read 3x64 bits and majority-vote.
- Report "HOT -> EOT unit N" from bits 5-21 (LSB first); show bits 0-4 and 22-30 raw as type/command until meanings are confirmed.
- Validation: until the 33-bit check is solved, require 2-of-3 repeat agreement >= 60/64 bits (all confirmed messages had 61-64/64) and label "unverified check".
- Cross-link: when an EOT frame with the same unit arrives within ~1 s on 457.9375, mark the pair as "HOT/EOT exchange".

EOT error-correction test data (16 failed frames whose unit matches a valid frame, 1-4 bit errors):
- 07:17:05 clip t=1.168 s (unit 64197) and 11:43:21 clip t=1.127 s (unit 4642): EVERY sample phase failed BCH, yet the correct frame is known from the neighbouring repeat -> real repeats MRS currently drops; 1-bit correction would recover them.
- Others are the same transmissions sampled at a worse phase (1-2 bit errors).
Use these as fixtures for BCH(63,45) correction (expected ~2-bit correction capability; verify against true frames before enabling).
Observation to check: EOT "battery charge" field (bits 31-37) decoded 0% on all three units while pressure/motion/marker look plausible -> verify the battery field mapping.
Private data: clips stay local; do not commit or package.

Interpretation note (owner, Dec 14): one train may have 2-3 locomotives but only one EOT. HOT bits 5-21 are the ADDRESSED EOT's unit ID (equal to the EOT's own ID on 3 trains), not the locomotive's ID. Multiple HOTs on one train would therefore carry the SAME unit ID; last night's paired series carried different IDs (3205/54287, 54547/54564), so they addressed different EOTs (most likely two trains; 54547/54564 held loosely). Normally only the controlling locomotive's HOT is armed. The HOT message has no locomotive ID, so locomotive count cannot be derived from it.
Decoder/UI design: group HOT/EOT activity by EOT unit ID (= train), not by HOT transmitter; show several HOT sources with the same unit as one train.

CORRECTION (Dec 14 12:30Z) — "two trains" interpretation withdrawn. Owner: the line is SINGLE TRACK for at least 3 miles either side, so no meet/pass. Signal-level analysis (levels.py, peak 10 ms power per clip, dBFS) shows it was 4 trains, two of them with 2 HOT-equipped locomotives:
- Train A 07:13-07:18Z: HOT 64197 peaks -10.3 dBFS (07:16), EOT 64197 peaks -11.3 (07:18) -> head then tail passing.
- Train B 08:46-08:52Z: HOT 3205 (-10.5/-10.7) and HOT 54287 (-9.9/-6.9) both strong in the SAME minutes (08:48-08:49) -> same consist; EOT 3205 peaks -6.3 at 08:51:31 (tail). 54287 never got an EOT reply -> its HOT is armed to an EOT not on this train.
- Train C 09:22-09:29Z: HOT 54547 (-10.7/-10.8) and HOT 54564 (-6.2) strong in the same minutes; tail at 09:29:01 is EOT unit 54564 (88 psig, motion 1, marker 1) — every sample phase FAILED BCH but the unit is consistent across phases (raw e.g. 175C586A920F/3770B). So 54564 is the real pair; 54547 is a second locomotive's HOT armed to an absent EOT.
- Train D 11:39-11:43Z: HOT/EOT 4642.
Decoder/UI implications: (1) group by EOT unit = train; (2) a HOT whose addressed unit never answers while another HOT on the same pass is answered should be shown as "HOT addressing absent EOT N" (secondary/unarmed or stale arm), not as a separate train; (3) the Train C tail frames (unit 54564, all phases fail) are prime EOT error-correction fixtures — a real rear-end report MRS currently loses.
Command field note: bits 22-30 = 101010100 only for HOT 54564 (the paired one on train C); 3205 (paired, train B) and the unpaired 54287/54547 all show 101010101 — so that bit difference is not simply paired vs unpaired. Meaning still open.
## LIVE 0.56.0 TEST (Dec 14 2026, Wapakoneta, owner + Claude)
- HOT 7100 and HOT 4606 decoded live at 64/64 bits (all three copies agree). HOT 7100 got no EOT reply; HOT 4606 was answered by EOT 4606 (same train).
- EOT 4606: 9 frames, 2 BCH-corrected, 87 psig. The "conf" bit read 1 only on the off-schedule frame at 15:22:20; all regular frames read 0. Hypothesis: conf = 1 marks an EOT reply to a HOT command. Needs more passes to confirm.
- The 2-3 bit correction rule rejected two miscorrections in the field (units 12792 and 4574, neither heard otherwise), as designed.
- The offline analyzer is weaker than the live decoder on the same signal; use the live decoder results as the reference.

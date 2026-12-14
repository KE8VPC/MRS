# M.R.S. 0.55.9 - P25 late entry, meters and workspace cleanup

Portable evaluation release, built from the active outputs/MRS source tree. No website/API deployment or RF Atlas rename.

## Changes

- Dedicated P25 voice startup is atomic. A matching received control grant can refresh the external call's hang timer without resetting its maximum duration or reviving a terminated call. Assignment logs include actual tune-ack elapsed time.
- A late-arriving P25 receiver can decode the first clear LDU2 after it has verified matching talkgroup identity in LDU1. Missing/failed encryption metadata, encrypted voice, wrong NAC and wrong talkgroup still mute. No requirement was removed from identity verification. The prior external worker already decoded synthetic I/Q; this is not proof of a universally broken feed.
- Control status distinguishes current voice assignments from started voice receivers. Independent and dedicated paths still require field comparison; short calls, retune delay, poor reception and unsupported simulcast modulation can still prevent audio.
- Utility meters now enables the bundled rtl_433 Gridstream 9.6/19.2/38.4 kbaud decoders (271/272/273). Gridstream, Landis and SilverSpring results go to the meter table. Encrypted payloads are not turned into invented consumption readings.
- Sensor/burst raw-result and diagnostics boxes use dark colors. Raw details start collapsed, leaving more space for tables.
- Mesh presets: US Meshtastic LongFast slot 20, MediumFast slot 45, and MeshCore USA 910.525 MHz. Presets configure parameters; use Tune receiver explicitly, then Start. Local networks can use different settings.
- Bandplans is its own left-panel third-row tab. Existing Receiver/Scan/Frequencies/Display/Audio/Recording positions are retained. The grouped Plans list has one outer scrollbar, and Files and tools contains the folder path. Manager shortcuts open the new location.
- Receiver duplicate Start/Stop row removed; Save is beside the device selector. Audio AGC is on Audio. HackRF offset/gain starts collapsed; live input diagnostics are available on the gain-row tooltip. Sample rates have compact values with explanatory tooltips. Header squelch is labelled Audio sql.
- Display numeric boxes support wheel adjustment only while focused; automatic spectrum/waterfall switches share a row. Help bandplan navigation updated.

## Evaluate

1. Compare a clear P25 call using an independent receiver and a dedicated voice receiver. Confirm actual audio, decoded samples and tune elapsed time; compare early and mid-call entry. Check that encrypted calls stay muted, Stop releases the receiver, and expired grants are not repeatedly reassigned.
2. Start a supported meter recording or live sensor profile. Confirm Gridstream/SilverSpring results appear under Utility meters and raw JSON stays readable. Unknown bursts still need a supported protocol and enough signal quality; enabling a decoder does not guarantee a meter is present.
3. On a laptop-size window, check all three sidebar rows, Bandplans scrolling and shortcuts, Receiver controls and Audio AGC. Verify the spectrum/map workspace remains usable.
4. Select each mesh preset, verify its fields, then Tune and Start only when ready. An empty receive table alone is not a decoder failure.

## Still queued

This is an incremental release, not completion of PLAN-NEXT-ROUND.md. Remaining items include coordinated frequency-raster/library/discovery migration, CTCSS/DCS history, remaining DMR/TG/FT8 cleanup, HOT check/field research and decoder, expanded EOT fields/error correction/movement logs, scheduled WEFAX tune+record, and remaining Receiver/Display refinements. Larger UAT, dsd-neo, coverage mapping, helper-receiver cards and RF Atlas rename remain separate work.

## Boundaries

Automated checks use local generated/replay data and isolated diagnostic workspaces. They do not establish live RF, sustained hardware throughput, GPS, transmitter or fleet field acceptance. No physical transmitter was operated. This private test ZIP is unsigned; code signing remains pending. Extract into a new folder and keep 0.55.8 for rollback. Different executable folders share normal per-user station settings.

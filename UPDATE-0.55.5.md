# M.R.S. 0.55.5 - RAS control without site ID, decoder diagnostics

December 12, 2026. Private, unsigned test build. It carries everything in 0.55.4, plus the changes below.

## Fixed
- **LCN discovery now holds on a quiet RAS control channel.** Network 2 / Site 1 (463.6875) sends no site-ID message while idle, only a steady stream of ALOHA control messages whose check fails because of RAS. Discovery used to keep hopping between frequencies there. Now many clean ALOHA messages on the selected control frequency count as the control channel and turn on RAS hint mode. Weak or noisy signals still can't trigger it.
- **The decoder diagnostics box is no longer empty without digital voice.** It now also lists what the built-in DMR/LTR decoder hears (time, frequency, color code, slot, message type, control-message opcode, and check result such as "CRC failed (RAS or weak)"), newest last, up to 200 lines. The voice decoder's log still appears above it when voice is on, and the box only follows new lines when you're at the bottom.
- **Remote control:** a GET sent to a command that changes the receiver now says to use POST, instead of "Unknown command".

## Added
- Remote `/diagnostics` includes the built-in decoder lines (`dmrLog`).
- `--dmr-iq-test` (for recordings) lists control-message opcodes, unverified Tier III grants and site-ID messages.

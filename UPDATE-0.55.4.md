# M.R.S. 0.55.4 - LCN discovery on RAS sites, remote control fix

December 12, 2026. Private, unsigned test build. It carries everything in 0.55.3, plus the changes below.

## New
- **LCN discovery works on RAS-protected Tier III sites.** RAS (Motorola Restricted Access System) scrambles the check on control messages, but what they say is still readable. Discovery no longer stops there:
  - It reads each voice-channel assignment from a clean, error-free control burst, and uses it only when the same assignment repeats within 3 seconds.
  - It then tunes the candidate frequency. A match counts only when a normally decoded call with the same talkgroup and color code is heard there. A carrier still needs 3 separate calls to pass.
  - MRS never works out or uses the RAS key, and nothing is transmitted.

## Fixed
- **Remote control ignored the saved key in 0.55.3.** Every request was refused, and the status read "token in .". The saved remote-control.json is read again.
- **Frequency search lost letters when you typed fast.** The list now updates a moment after you stop typing.
- **Save map to frequencies** now writes a line to the Session log.

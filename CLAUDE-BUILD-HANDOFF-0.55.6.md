# Claude build handoff: M.R.S. 0.55.5 and 0.55.6 (December 12, 2026)

Private, unsigned evaluation builds. Nothing pushed; no website/API or signing change.

- 0.55.6: outputs\MRS-0.55.6-win-x64.zip, 99,655,175 bytes, 629 entries, SHA-256 3406F76B1807C680649AFFA92A5806962BC4957A4913040D1CFFBC5AE010F104; MRS.exe 955829589333F3FE0F78E1652CB803884CD12BF37A4AFE50350AC1D83D873417
- 0.55.5: outputs\MRS-0.55.5-win-x64.zip, SHA-256 84E46CA43895B4F694C2F109AEAEFE9E723F0A5C4D25399DE1BE8CA6085EBCCB. Superseded the same day: it has the close crash fixed in 0.55.6.
- Checks for both: clean publish self-test 2,431 PASS / 0 FAIL; all six smokes exit 0; extracted EXE matches; extracted self-test and lcn smoke pass.
- Installed on the user's PC (Desktop\mrs). Field: Network 2 / Site 1 (463.6875) is now held as a RAS control channel; the diagnostics box shows the ALOHA CSBKs live. No grants had been seen yet (quiet Saturday).
- Commits from 892818e to f9d4ee7.

## Backlog added
CTCSS/DCS persistence for unattended monitoring: see PLAN-DSD-PARITY.

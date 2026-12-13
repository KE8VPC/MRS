# Claude build handoff: M.R.S. 0.55.8 (December 13, 2026)

Private, unsigned evaluation build. Nothing pushed; no website/API or signing change.

- outputs\MRS-0.55.8-win-x64.zip: 99,680,611 bytes, 631 entries, SHA-256 CFF9316C76C43138C56AA6478E9B30E1679258F7692315FF10A555CFA2FEF5D7; MRS.exe 6E47FB162D873C156C67FBEF6B004A91EB2F192B7F8AF60B2F0C1465C28E2CC4
- Clean publish (work\v0558-publish.ps1): self-test 2,447 PASS / 0 FAIL; lcn, ui, fleet, dmr-follow, receive-modes, fox-tools smokes exit 0. Extracted copy: EXE matches, self-test 2,447 PASS, lcn smoke exit 0.
- Installed to the user's OneDrive\Desktop\mrs and launched (opened on the built-in display); the SDR still needs Find/Start.
- Commits: b9e2930 (plan markers), 3f888ed (UI audit part 1), d09730a (part 2 + version).
- Plan: "MRS UI audit and compact layout plan" (claude.ai doc). UPDATE-0.55.8.md lists what changed and what is deferred.

## Notes for the next session
- Deferred: Start/Stop enable + wording on decoder tabs (#27/#39/#40), DMR talkgroup site merge (#33), IDs columns (#50), FT8 top strip (#59 top), long tab paragraphs to Help, unlabeled TG/label boxes (#44), Fox Hunt map initial view.
- Test geometry: built-in reference strips keep 44 px; only the CSV strip shrinks to one row (NifogTests hover at y=45).
- AviationUpdateSmoke trail threshold lowered to 27 of 30 after the header row was removed (29 drawn).
- Build tooling: work\claude-0558-check.ps1 (-CompileOnly / -Smokes); the PC has no global .NET SDK, use work\tooling\dotnet.

# Note 26 — stable trunk-following activity strip

November 30, 2026. User reports the entire workspace jumps vertically as the Following P25 header appears/disappears during trunk following (test3, voice Receiver B).

Cause: P25 and DMR summary TextBlocks were direct children of the auto-sized HeaderPanel, used Visibility.Collapsed while idle and TextWrapping.Wrap while active. Both activity changes and long names could change header height and move all navigation/content.

Change: reserve one fixed 26-DIP activity strip plus a constant 4-DIP top margin below the tuning bar. P25 and DMR text remains independently controlled by existing call-state code inside a one-row UniformGrid; a single active summary uses the row, simultaneous summaries share it. Each is single-line, ellipsis trimmed, with full text available as a tooltip. Idle rows retain the same space. No receiver, call routing, timing or decoding behavior changed.

Regression: fleet UI smoke checks header height and sidebar navigation Y remain constant across idle, P25, DMR, both and return-to-idle states with long strings at 1040x740 and 1366x768. Original size, text and visibility are restored before existing synthetic fleet checks. DMR-following smoke also verifies existing assignment/header behavior.

Clean self-contained Release diagnostic publish succeeded. --fleet-smoke passed, including the new measured layout checks at both window sizes; --dmr-follow-smoke passed. Git whitespace check passed. Evidence: work/note26-trunk-status-check/ui-smoke-result.txt. Tests use synthetic receiver fixtures, not live RF. Local diagnostic build only; no portable replacement, GitHub push, website/API change or live receiver/TX operation.
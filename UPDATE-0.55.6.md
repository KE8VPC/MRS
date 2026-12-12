# M.R.S. 0.55.6 - close crash and diagnostics during discovery

December 12, 2026. Private, unsigned test build. It carries everything in 0.55.5, plus the changes below.

## Fixed
- **Crash when closing MRS with the spectrum in its own window.** The error read "Cannot set Owner property to a Window that has been closed." A spectrum placement queued during close ran after the window had closed.
- **The diagnostics box stayed empty during LCN discovery.** Discovery uses its own decoder, so the built-in decoder lines never reached the box. They now show while discovery runs.
- **Clearer RAS message.** It no longer claims the site-ID message was seen, since quiet sites like Network 2 are now recognized from their steady ALOHA control messages instead.

## Field check of 0.55.5
Network 2 / Site 1 (463.6875) is now recognized as a RAS control channel, and discovery holds there in hint mode instead of hopping. It flagged the site after more than 5,000 clean, CRC-failed ALOHA messages.

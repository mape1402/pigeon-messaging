# Pigeon control panel sketch review

EC-376 is the PIG-F01 design checkpoint for Mario Perez (Jason). Open [index.html](index.html) in a browser to try the sketch. It runs offline from the file.

| Requested area | Review interaction |
| --- | --- |
| Consumer list and details | Search the three mock consumers by display name, handler, message type, or destination. Select a row to see its details and switch the payload editor to its message type. |
| Broker and simulator mode | Switch between Simulator and Broker and run a preview in each. The results identify the selected route. |
| Payload editor and sample | Load the selected consumer’s example, edit the JSON, and validate it. Invalid JSON gets inline feedback and blocks the preview. Validation checks JSON syntax. |
| Result and history | Run a preview, then select a previous run to inspect its consumer and mode. Reload to start a fresh session. |

The sketch uses the Krackend light palette, the Zoorce sidebar and top bar pattern, compact selected-row and status treatments, and a navy code surface. Discovery uses fixtures. Both routes generate browser-only results. The preview has no broker connection, message execution, authentication, or durable history.

The intended delivery remains a NuGet package. The proposed simulator runs in the host process, and authentication comes from the host, with WolfAuth preferred. The sample action shows where KnOwl generation from the consumer message type could fit. The session history shows the starting point for persisted runs and a future test matrix.

Mario’s approval or revision requests should cover the layout and the consumer-to-result flow. Construction stories EC-367 through EC-375 await explicit sketch approval.

## Verification

Chrome 158.0.8127.108 passed offline checks for consumer filtering and selection, message-specific sample loading, invalid JSON rejection and recovery, both mode previews, history selection, and clearing history on reload. At 390 CSS pixels wide the panels stacked without horizontal overflow and a preview still completed. The browser recorded zero HTTP(S) requests, console errors, or uncaught JavaScript errors.

- [Desktop at 1440 × 960](artifacts/desktop.png)
- [Mobile at 390 × 844](artifacts/mobile.png)

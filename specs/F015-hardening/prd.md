# F015 — Hardening: Product Requirements

| | |
|---|---|
| Status | PRD complete |
| Spec | [spec.md](spec.md) |

| ID | Requirement | Spec | Acceptance criteria | Priority |
|----|-------------|------|---------------------|----------|
| FR-1 | No known-vulnerable packages | S-1 | NuGet audit (including transitive) reports none; no NU1903 in the build | Must |
| FR-2 | Existing configurations keep working after the upgrade | S-1 | A `plc_config.db` with data blocks and simulated variables loads, runs and saves | Must |
| FR-3 | Startup messages in the log panel | S-2 | "Configuration loaded…", "Client connection parameters…" and, with auto-start, the start lines appear in the panel with their original times | Must |
| FR-4 | One instance per app folder | S-3 | Starting the app again from the same folder brings the running window to the front; the second process exits within a few seconds and leaves no session marker | Must |
| FR-5 | No silent port sharing | S-4 | A copy from another folder configured for a port already in use refuses to start the PLC, with a message naming the port and *Network Config* | Must |
| FR-6 | Restart unaffected | S-4 | Stop → Start with clients connected starts normally | Must |

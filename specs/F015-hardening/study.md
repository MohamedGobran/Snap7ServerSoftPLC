# F015 — Hardening: SQLite advisory, startup log, single instance: Study

| | |
|---|---|
| Status | Approved (owner request, 2026-11-27) |
| Date | 2026-11-27 |
| Origin | Three follow-ups listed after F014; the owner asked to fix them |

## 1. Findings
| ID | Finding | Evidence | Impact |
|----|---------|----------|--------|
| H1 | **Security advisory** in the bundled SQLite library | `dotnet list package --vulnerable`: `SQLitePCLRaw.lib.e_sqlite3 2.1.10`, **High**, GHSA-2m69-gcr7-jv3q. It comes in through `Microsoft.Data.Sqlite 9.0.0`; 11.0.0 is available | A known-vulnerable native library ships with every build |
| H2 | **Startup messages missing from the log panel** | `PLCManager`'s constructor loads the configuration and may auto-start the PLC. It reports "Configuration loaded…", "Auto-starting PLC…" and so on *before* `Form1` can subscribe to its events | Those lines only reach the log file; the panel starts empty |
| H3 | **A second copy can run against the same configuration and port** | F001 testing: a second instance from the same folder started, and snap7 let it listen on the same port (address reuse). Only a log warning resulted | Two processes write one `plc_config.db`, and clients may connect to either |

## 2. Options for H3
| Option | Description | Pros | Cons |
|--------|-------------|------|------|
| A. One instance per machine | Global lock | Simplest | Prevents running two soft PLCs on different ports from different folders, which is useful for testing multi-PLC setups |
| **B. One instance per app folder, plus a port check at Start** | A lock named after the exe folder (that folder holds the config, logs and layout). A second start from the same folder brings the running window to the front and exits. Starting the PLC refuses a port that another program already listens on | Protects the shared config; still allows several soft PLCs on different ports | Slightly more code |
| C. Port check only | Refuse at Start | Small | Two copies could still edit the same config |

## 3. Recommendation
- **H1:** upgrade `Microsoft.Data.Sqlite` to 11.0.0, and confirm with the NuGet audit that no vulnerable package remains.
- **H2:** `PLCManager` keeps the status reports raised before anyone listens, with their original time, and the window shows them once it subscribes.
- **H3:** option B.

# Snap7 Soft PLC Server

A Windows desktop application that emulates a Siemens S7 PLC. S7 clients (HMIs, SCADA, test tools) connect to it over the S7 protocol and read and write data blocks, with no PLC hardware.

![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-lightgrey.svg)
![.NET](https://img.shields.io/badge/.NET-10-purple.svg)
![Status](https://img.shields.io/badge/status-Active-green.svg)

## Overview

The soft PLC runs an S7 server (via the native [Snap7](https://snap7.sourceforge.net/) library) and serves the data blocks you define. Values can be **simulated** (counters, random values, waveforms), so clients see realistic, changing process data. Everything is saved in a local SQLite database.

### Key features

- **S7 server:** clients connect with IP, port (default 102) and rack/slot. Bind to all interfaces or one address.
- **Data blocks and variables:** BOOL (bit addressing), BYTE, WORD, DWORD, INT, DINT, REAL, STRING. Includes group creation, copy, resize and validation against overlaps.
- **Value simulation:** per variable or for a whole data block (*Start DB Sim*). Modes: counter, random, random walk, sine, triangle, sawtooth, square.
- **Set / reset values:** for one or many variables, to the simulation's start value or a typed value. The simulation continues from the new value.
- **Values survive restarts:** simulated values and waveform positions are saved every 5 s and on stop or close.
- **Stable for long runs:** crash fixes for the native server callbacks. Stopping and closing never freeze.
- **Diagnostics:**
  - log files next to the exe (daily, 14 days) and a health line every minute,
  - a crash trail: the next start tells you if the previous session ended unexpectedly.
- **Modern window:**
  - icon buttons and a live status strip (state, endpoint, clients, simulation),
  - data block badges (online/offline, simulating), S7 addresses (`DBX8.0`, `DBW10`, `DBD0`),
  - log rows with level icons,
  - resizable, with splitters, and it remembers its layout.
- **One copy per folder:** a second start brings the running window to the front. Starting the PLC refuses a port that another program already uses.

## Repository layout

```
Snap7ServerSoftPLC/                     repository root
├── SnapServerSoftPLC.sln               solution
├── README.md                           this file
├── specs/                              spec-driven development: process, tracking, one folder per feature
├── SnapServerSoftPLC/                  main application (WinForms, net10.0-windows)
│   ├── Program.cs                      startup: logging, global error handling, single instance
│   ├── Form1.cs / Form1.Designer.cs    main window
│   ├── PLCManager.cs                   server control, data blocks, variables, simulation wiring
│   ├── PLCDataBlock.cs                 data block / variable model and S7 encoding
│   ├── PLCDatabase.cs                  SQLite persistence
│   ├── SimulationEngine.cs, VariableSimulation.cs, VariableValueResolver.cs
│   ├── BitAddressingHelper.cs, MemoryManager.cs
│   ├── Snap7.cs                        Snap7 .NET wrapper (P/Invoke)
│   ├── *Dialog.cs                      dialogs (data blocks, variables, group add, simulation, set value, network)
│   ├── Diagnostics/                    logging, paths, session marker, health monitor, single instance, DLL check
│   ├── UI/                             icons, colours, button style, value formatting
│   ├── WindowLayout.cs                 saved window size/splitters
│   ├── Directory.Build.targets         publish safeguards
│   ├── snap7.dll, Native/snap7.dll     Snap7 native library (x64, included)
│   └── docs/                           USER_GUIDE.md, DEVELOPER_GUIDE.md
└── Shrp7Client/                        sample S7 client (WinForms, Sharp7)
```

## Documentation

- **[User Guide](SnapServerSoftPLC/docs/USER_GUIDE.md):** setup, the window, data blocks and variables, simulation, set/reset values, client connection, logs and troubleshooting, publishing.
- **[Developer Guide](SnapServerSoftPLC/docs/DEVELOPER_GUIDE.md):** architecture, threading model, components, database schema, building, testing, deployment.
- **[Specs and roadmap](specs/README.md):** every feature is studied, planned and approved before its spec, PRD and tasks are written. The status of all features is in **[TRACKING.md](specs/TRACKING.md)**.

## Quick start

### Prerequisites
- Windows 10 or 11, 64-bit.
- To build: the .NET 10 SDK (or Visual Studio with .NET 10). To run a framework-dependent build: the .NET 10 Desktop Runtime. Published builds are self-contained.
- No administrator rights are needed. Remote clients need a Windows Firewall rule for the port you use (default 102).

### Build and run
```powershell
git clone https://github.com/MohamedGobran/Snap7ServerSoftPLC.git
cd Snap7ServerSoftPLC
dotnet build SnapServerSoftPLC.sln
dotnet run --project SnapServerSoftPLC/Snap7ServerSoftPLC.csproj
```
`snap7.dll` (x64) is already in the repository.

> **Windows 11 note:** if *Smart App Control* is on, Windows can block your own unsigned builds ("An Application Control policy has blocked this file"). There is no per-app exception. Either turn Smart App Control off on development PCs, or sign the builds (planned in F010). The [User Guide](SnapServerSoftPLC/docs/USER_GUIDE.md#troubleshooting) has details.

### Publish
Use the *FolderProfile* publish profile (Visual Studio *Publish*, or `dotnet publish SnapServerSoftPLC/Snap7ServerSoftPLC.csproj -p:PublishProfile=FolderProfile`). It produces a self-contained 64-bit Release build in `SnapServerSoftPLC/bin/publish/`. To install on another PC, replace the whole folder.

### First use
1. Start the app; the window opens with the PLC stopped.
2. **Add DB**, then **Add Variable** or **Add Group**.
3. Optionally **Simulation…** or **Start DB Sim** for changing values.
4. **Start PLC**, then connect clients to your PC's IP address, port 102 (or the port set in **Network Config**).

## Projects

### SnapServerSoftPLC (main application)
The soft PLC server described above.

### Shrp7Client (sample client)
A small WinForms S7 client (Sharp7) for connecting to the soft PLC and reading and writing data while testing.

## Roadmap

A new WPF version is planned beside the WinForms app, on a shared, tested core library (feature F002 and its roadmap F003–F011 in [TRACKING.md](specs/TRACKING.md)). Both apps will be kept.

## License

The project was described as MIT-licensed, but **no LICENSE file is in the repository yet**. Add one before distributing.

## Support

- **Documentation:** the [User Guide](SnapServerSoftPLC/docs/USER_GUIDE.md) and the [Developer Guide](SnapServerSoftPLC/docs/DEVELOPER_GUIDE.md).
- **Diagnostics:** the log files in `logs\` next to the exe (*Open log folder* in the status bar).
- **Issues:** report bugs or request features via GitHub Issues.

# Snap7 Soft PLC Server - User Guide

## Table of Contents
1. [Overview](#overview)
2. [Installation](#installation)
3. [Getting Started](#getting-started)
4. [User Interface](#user-interface)
5. [Data Block Management](#data-block-management)
6. [Variable Management](#variable-management)
7. [Client Connection](#client-connection)
8. [Configuration Persistence](#configuration-persistence)
9. [Troubleshooting](#troubleshooting)

---

## Overview

The Snap7 Soft PLC Server is a Windows desktop application that emulates a Siemens S7 PLC. It acts as a virtual PLC that can accept connections from S7 clients such as TIA Portal, WinCC, SCADA systems, and other industrial automation software.

### Key Features
- ✅ **S7 Server Emulation** - Full compatibility with S7 protocol clients
- ✅ **Data Block Management** - Create, edit, copy, and delete data blocks
- ✅ **Advanced Variable Management** - Define variables with different data types
- ✅ **Bit-Level Addressing** - Precise BOOL variable positioning with bit addressing
- ✅ **Group Variable Creation** - Mass creation of variables with custom naming patterns
- ✅ **Network Configuration** - Advanced network binding and server settings
- ✅ **Memory Optimization** - Intelligent memory usage and conflict detection
- ✅ **Real-time Monitoring** - View client connections and server status
- ✅ **Persistent Configuration** - SQLite database for configuration storage
- ✅ **Professional UI** - Intuitive Windows Forms interface

---

## Installation

### Prerequisites
- Windows 10/11, 64-bit.
- A published build is self-contained and needs nothing else. A framework-dependent build needs the .NET 10 Desktop Runtime.
- No administrator rights are needed.

### Steps
1. **Copy the published folder** (from `bin\publish\`) to a folder you can write to, for example `C:\Tools\Snap7SoftPLC\`. The database, logs and window layout are kept next to the exe, so avoid Program Files.
2. `snap7.dll` (64-bit) is already included; nothing has to be downloaded.
3. **Windows Firewall:** for clients on other PCs, allow the app (or TCP port 102, or the port you set) when Windows asks, or add an inbound rule.
4. **Smart App Control (Windows 11):** if Windows blocks the app as unsigned, see [Troubleshooting](#troubleshooting).

---

## Getting Started

### First Launch
1. **Start** the application (`SnapServerSoftPLC.exe`)
2. The application will create a configuration database (`plc_config.db`)
3. **Configure** your first data block (see Data Block Management)
4. **Start the PLC** by clicking the green "Start PLC" button

### Quick Setup Example
1. Click **"Start PLC"** to start the server
2. Click **"Add DB"** to create your first data block
   - DB Number: `100`
   - Name: `Motors`
   - Size: `1024` bytes
3. Click **"Add Variable"** to add variables:
   - Name: `MotorStart`, Type: `BOOL`, Offset: `0`
   - Name: `MotorSpeed`, Type: `REAL`, Offset: `4`
4. Your soft PLC is now ready for client connections!

---

## User Interface

### Main Window Layout

```
┌──────────────────────────────────────────────────────────────────────────────┐
│ [▶ Start PLC] [■ Stop PLC] [⚙ Network Config]   ● Running │ 0.0.0.0:102 │ 👥 2 │ ∿ 4 │
├──────────────────────────────┬───────────────────────────────────────────────┤
│ Data Blocks                  │ Variables                                     │
│ DB100  Motors   1024 B  [Online][Sim]│ Name │Type│Address│Value│Sim│Comment    │
│ DB200  Sensors   512 B  [Online]     │ MotorStart │BOOL│DBX0.0│False│   │       │
│ [Add DB][Edit][Copy][Remove]  │ [Add Variable][Add Group][Edit][Set Value]…   │
│ [Start DB Sim][Stop DB Sim]   │ [Simulation…][Delete]                         │
├──────────────────────────────┴───────────────────────────────────────────────┤
│ Log   ⓘ [19:34:00] PLC Started Successfully                                  │
│       ⓘ [19:35:15] Client connected from 192.168.1.50                        │
├──────────────────────────────────────────────────────────────────────────────┤
│ status bar                                               Open log folder     │
└──────────────────────────────────────────────────────────────────────────────┘
```
(Simplified; button names and badges are described in [Icons and Status](#icons-and-status) and the sections below.)

### Resizing the Window
- **Resize or maximize** the window freely. The lists and the log use the extra space; the top bar keeps its size. **Start PLC**, **Stop PLC** and **Network Config** sit side by side; the status strip sits beside them, or below them when the window is narrow.
- **Drag the splitters:**
  - the bar between *Data Blocks* and *Variables* shares the width,
  - the bar above *Log* sets the log height. The log keeps that height when you resize the window.
- **Buttons wrap onto a second row** when a panel gets narrow, so they never overlap.
- **The Comment column widens** to fill the Variables list.
- **Default size:** the first start opens at 1456 × 649 (Data Blocks about 40 % of the width, log about 160 px high). On a smaller screen it shrinks to fit.
- **Minimum window size:** 800 × 520.
- **The window opens the way you left it.** Size, position, maximized state and both splitters are saved in `window-layout.json` next to the exe. Delete that file to go back to the default layout. If the saved position is on a monitor that is no longer connected, the window opens centred instead.

### Icons and Status at a Glance

Colour always means something: **green** = running / start, **red** = stop / delete / error, **blue** = information / simulation, **amber** = warning. Everything else is neutral grey.

| Where | What you see |
|---|---|
| **Start PLC / Stop PLC** | The action you can take now is filled: green **Start PLC** while stopped, red **Stop PLC** while running. The other one is greyed out |
| **Status strip** | ● **Running** (green) or ● **Stopped** (grey), the endpoint (`IP : port`), the number of connected clients, and *Simulation on* (blue) or *off* |
| **Data Blocks list** | Database icon, **DB number and name**, size, a chart badge when the block is simulating (grey when its simulation is stopped), and ✓ **online** (registered with the server) or ✗ **offline** |
| **Variables list** | A chart icon for simulated variables, a tag icon for static ones. **Address** in S7 notation: `DBX8.0` (BOOL), `DBB` (BYTE, STRING), `DBW` (WORD, INT), `DBD` (DWORD, DINT, REAL). **Values:** REAL with 2–4 decimals, BOOL as TRUE/FALSE |
| **Log** | ⓘ information, ⚠ warning (amber), ⊗ error (red, with red text). Select rows and press Ctrl+C (or right-click → *Copy*); Ctrl+A selects all. New lines follow automatically unless you've scrolled up to read |
| **Status bar** | The latest message with its level icon, and **Open log folder** |

Hover over any button for a short description.

### Control Elements

**Server Controls:**
- 🟢 **Start PLC** - Start the S7 server (Port 102)
- 🔴 **Stop PLC** - Stop the S7 server
- 🌐 **Network Config** - Port, bind address, rack/slot and auto-start
- 📊 **Status strip** - Server state, endpoint, connected clients and simulation state

**Data Block Controls:**
- ➕ **Add DB** - Create new data block
- ❌ **Remove DB** - Delete selected data block
- ✏️ **Edit DB** - Modify data block properties
- 📋 **Copy DB** - Duplicate data block with variables

**Variable Controls:**
- ➕ **Add Variable** - Create new variable in selected data block
- ➕ **Add Group** - Create multiple variables at once with patterns
- 🎯 **Bit-Aware Add** - Add BOOL variables with precise bit addressing
- 🔄 **Set Value...** - Set or reset the value of one or more selected variables (right-click for quick reset)
- ✏️ **Edit Variable** - Modify variable properties
- 🗑️ **Delete Variable** - Remove variable from data block

---

## Data Block Management

### Creating Data Blocks

1. **Click "Add DB"** button
2. **Enter Details**:
   - **DB Number**: Unique identifier (1-65535)
   - **Name**: Descriptive name (e.g., "Motors", "Sensors")
   - **Size**: Memory size in bytes (1-65536)
   - **Comment**: Optional description
3. **Click "OK"** to create

### Editing Data Blocks

1. **Select data block** from list
2. **Click "Edit DB"** button
3. **Modify properties**:
   - Change name or comment
   - Resize data block (⚠️ warning if reducing size)
4. **Click "OK"** to save changes

### Copying Data Blocks

1. **Select source data block**
2. **Click "Copy DB"** button
3. **Specify**:
   - **Target DB Number**: New unique number
   - **New Name**: Name for copied data block
4. **Click "Copy"** - All variables and values are duplicated

### Data Block Status Indicators
- ✅ **online** (green check) - Registered with the server: S7 clients can read and write it
- ❌ **offline** (grey cross) - Not registered. This is normal while the PLC is stopped: data blocks are registered when you press **Start PLC** and released on **Stop PLC**. If a block shows *offline* while the PLC is running, registration failed; check the log for details.
- 📈 **Chart badge** - The block's simulation is on (blue) or stopped (grey).

---

## Variable Management

### Supported Data Types
- **BOOL** - Boolean (1 bit) - `true`/`false` - Supports precise bit addressing (e.g., 5.3)
- **BYTE** - Unsigned 8-bit (1 byte) - `0-255`
- **WORD** - Unsigned 16-bit (2 bytes) - `0-65535`
- **DWORD** - Unsigned 32-bit (4 bytes) - `0-4294967295`
- **INT** - Signed 16-bit (2 bytes) - `-32768 to 32767`
- **DINT** - Signed 32-bit (4 bytes) - `-2147483648 to 2147483647`
- **REAL** - 32-bit float (4 bytes) - Decimal numbers
- **STRING** - Text string (256 bytes) - Text data

### Adding Variables

#### Single Variable Addition
1. **Select data block** first
2. **Click "Add Variable"** button
3. **Enter Details**:
   - **Name**: Variable identifier (e.g., "MotorStart")
   - **Data Type**: Select from dropdown
   - **Offset**: Byte position in data block (must not overlap)
   - **Bit Offset**: For BOOL variables only (0-7)
   - **Comment**: Optional description
4. **Click "Auto"** to automatically find next available address
5. **Click "OK"** to create

#### Bit-Aware Variable Addition
1. **Select data block** first
2. **Click "Add Variable"** → **"Bit-Aware Add"**
3. **Advanced Features**:
   - **Real-time conflict detection** - Shows conflicts as you type
   - **Available address suggestions** - Lists all free addresses
   - **Byte usage visualization** - See which bits are occupied
   - **Auto-offset calculation** - Automatically finds optimal placement
4. **Address Display**: Shows full address (e.g., "5.3" for byte 5, bit 3)
5. **Validation**: Real-time validation with error messages

#### Group Variable Addition
1. **Select data block** first
2. **Click "Add Variable"** → **"Add Group"**
3. **Configure Group**:
   - **Base Name**: Starting name for variables
   - **Data Type**: Type for all variables in group
   - **Count**: Number of variables to create (1-1000)
   - **Start Offset**: Starting memory address
   - **Auto-calculate offset**: Let system find optimal placement
4. **Naming Patterns**:
   - **Numbered**: Var1, Var2, Var3...
   - **Indexed**: Var[0], Var[1], Var[2]...
   - **Custom Pattern**: Use {BaseName}_{Index} or {BaseName}{Index1}
5. **BOOL-Specific Options**:
   - **Sequential bits**: Pack bits efficiently (0.0, 0.1, 0.2...)
   - **Separate bytes**: Each BOOL gets own byte (0.0, 1.0, 2.0...)
6. **Preview**: See all variables before creating
7. **Validation**: Ensures no conflicts with existing variables

### Editing Variables

1. **Select data block and variable**
2. **Click "Edit Variable"** button
3. **Modify properties**:
   - Change name, type, offset, or comment
   - System validates against conflicts and size limits
4. **Click "OK"** to save

### Setting and Resetting Variable Values

Set one variable or many at once, either back to where its simulation starts or to a value you type.

1. **Select the variables** in the list: click one, Ctrl/Shift-click several, or press **Ctrl+A** for all.
2. **Click "Set Value..."** (or right-click → *Set value...*).
3. **Choose:**
   - **Start value (default)**: each variable goes back to where its simulation begins (table below).
   - **This value**: one value for all selected variables. Use `.` as the decimal separator; BOOL accepts TRUE/FALSE or 1/0.
4. **Check the preview.** It shows exactly what each variable will get. **Apply** stays disabled until the value is valid for every selected variable, and the message names the one that isn't.

For one-click resets: right-click → **Reset to start value**. No dialog; the selection stays, so you can repeat it.

| Simulation | Start value |
|---|---|
| Counter | Minimum (Maximum when it counts down) |
| Random walk | Middle of its range |
| Random | Minimum (the next update draws a new random value) |
| Sine | Middle of its range: the cycle restarts |
| Triangle, Sawtooth | Minimum: the cycle restarts |
| Square | Maximum: the cycle restarts |
| BOOL toggle | FALSE |
| Not simulated | 0, 0.0, FALSE or empty text |

**After a set or reset:**
- The **simulation continues from the new value.** Counters count on from it; random walks drift from it.
- **Waveforms continue from the point in their cycle that gives that value.** A waveform can only show values on its curve, so a value outside its range is limited to the range, and a square wave takes its nearer level. The preview shows this.
- The new value is **held for one update interval** before the simulation moves on.
- S7 clients see the new value immediately, and it is **saved**, so it survives a restart.
- This works with the PLC running or stopped.

### Simulating Variable Values

Any BOOL, BYTE, WORD, DWORD, INT, DINT or REAL variable can generate its own value so that
clients read live-looking process data (counters, sensor readings, waveforms) without a real
process behind it.

1. **Select one or more variables** in the list (Ctrl/Shift-click; all must share the same data type)
2. **Click "Simulation..."**
3. **Pick a simulation mode** and its parameters:

| Mode | What it does | Parameters |
|------|--------------|------------|
| **None** | Static value (default) | – |
| **Counter** | Adds *Step* every interval, wraps from *Maximum* back to *Minimum* (or the other way for a negative step) | Min, Max, Step, Interval |
| **Random** | New random value between *Minimum* and *Maximum* every interval | Min, Max, Interval |
| **Random walk** | Drifts by at most ±*Max change* every interval, staying in range – looks like a real temperature, level or pressure sensor | Min, Max, Max change, Interval |
| **Sine wave** | Smooth wave between *Minimum* and *Maximum* | Min, Max, Period, Sample interval |
| **Triangle wave** | Ramps Min → Max → Min over one period | Min, Max, Period, Sample interval |
| **Sawtooth (ramp)** | Ramps Min → Max over one period, then jumps back to Min | Min, Max, Period, Sample interval |
| **Square wave** | *Maximum* for half the period, *Minimum* for the other half | Min, Max, Period, Sample interval |

For **BOOL** variables the modes are *Toggle* (flip every interval), *Random* (random on/off) and
*Square wave* (on for half the period).

4. **Click "OK"** – the *Simulation* column shows the active setting

#### Simulating a whole data block

To simulate every variable of a data block without selecting them:

1. **Select the data block** in the Data Blocks list
2. **Click "Start DB Sim"**
   - Variables that already have a simulation keep it
   - Variables without one get a default for their type (you are shown the list first):

| Type | Default |
|------|---------|
| BOOL | Toggle every 1000 ms |
| BYTE, WORD, DWORD, INT, DINT | Counter 0..100, step 1, every 1000 ms |
| REAL | Random walk 0..100, ±1, every 500 ms |

3. **Click "Stop DB Sim"** to freeze the block. Values stay where they are and the settings are
   kept, so **Start DB Sim** continues from the same point.

The Data Blocks list shows `Sim: ON` / `Sim: OFF` for blocks with simulated variables, and the
*Simulation* column marks variables of a stopped block with *(DB sim stopped)*.

#### Values are kept between restarts

The last simulated values are saved to the database every 5 seconds while the PLC runs, when
the PLC or a DB simulation is stopped, and when the application closes. On the next start the
values are restored and the simulation continues from them: counters keep counting, random
walks keep drifting from where they were, and waveforms resume at the same point of their
cycle. At most the last 5 seconds are lost if the application is killed or crashes.

**Notes**
- Values are generated **only while the PLC is running** and are written straight into the data
  block memory, so every S7 client sees them. The *Value* column updates live.
- Counter and random walk continue from the value currently in the data block, so a client can
  reset a counter by writing to it.
- Generated values are clamped to the data type's range (e.g. 0–255 for BYTE).
- The smallest update interval is 50 ms.
- To stop simulating a variable, open **Simulation...** again and choose **None**.
- Simulation settings are saved with the variable and survive restarts and **Copy DB**.

### Variable Validation
- ✅ **Name uniqueness** - No duplicate names in same data block
- ✅ **Address validation** - No overlapping memory regions
- ✅ **Bit-level conflict detection** - Prevents BOOL variable conflicts
- ✅ **Size checking** - Variables must fit within data block
- ✅ **Type safety** - Values validated against data type
- ✅ **Real-time feedback** - Immediate validation with descriptive messages
- ✅ **Memory optimization** - Suggests optimal placement for variables

---

## Client Connection

### Connection Information
**Clients connect using these parameters:**
- **IP Address**: Your computer's IP address (e.g., `192.168.1.100`)
- **Port**: `102` (standard S7 port)
- **Rack**: `0` (default)
- **Slot**: `1` or `2` (common values)

### Finding Your IP Address
1. **Windows**: Run `ipconfig` in Command Prompt
2. **Look for**: "IPv4 Address" under your network adapter
3. **Example**: `192.168.1.100`

### Client Examples

**TIA Portal:**
```
Connection Type: S7 Connection
IP Address: 192.168.1.100
Rack: 0
Slot: 1
```

**WinCC/SCADA:**
```
Driver: Siemens S7 TCP/IP
Station: 192.168.1.100:102
PLC Type: S7-300/400/1200/1500
```

**Python (python-snap7):**
```python
import snap7
client = snap7.client.Client()
client.connect('192.168.1.100', 0, 1)
```

### Connection Monitoring
- **Client Counter** - Shows active connections in status panel
- **Connection Log** - All connections logged with timestamps
- **Real-time Updates** - Status updates every second

---

## Configuration Persistence

### Automatic Saving
- **SQLite Database** - All configuration stored in `plc_config.db`
- **Auto-save** - Changes automatically saved when made
- **Backup** - Simply copy the `.db` file for backup

### What Gets Saved
- ✅ **Server settings** (port, auto-start)
- ✅ **Data blocks** (number, name, size, comment)
- ✅ **Variables** (name, type, offset, current values, simulation settings)
- ✅ **Simulation state** (last simulated values, waveform position, DB simulation on/off)
- ✅ **Timestamps** (creation and modification dates)

### Manual Database Access
- **Tool**: DB Browser for SQLite (free download)
- **File**: `plc_config.db` in the application folder (next to `Snap7ServerSoftPLC.exe`), whatever folder the app is started from. If an older copy exists only in the folder the app was started from, that copy is used and the log says so; move it next to the exe to make that permanent.
- **Tables**: `ServerConfig`, `DataBlocks`, `Variables`

### Configuration Restore
1. **Application restart** - Configuration automatically loaded
2. **Auto-start** - PLC can start automatically if configured
3. **Data blocks** - All blocks and variables restored
4. **Values** - Last saved variable values restored

---

## Troubleshooting

### Common Issues

**❌ PLC Won't Start: "port … is already in use by another program"**
- Another program, often another copy of the soft PLC started from a different folder, already listens on that port.
- **Solution:** close that program, or choose a different port in **Network Config**. To see which process uses port 102: `Get-NetTCPConnection -LocalPort 102 -State Listen | Select-Object OwningProcess` in PowerShell.

**ℹ The app doesn't open a second window**
- Only one copy runs per folder. Starting it again brings the running window to the front, and the new start closes by itself (see the log: *"Another instance is already running from this folder"*).
- To run several soft PLCs, copy the app into separate folders and give each its own port.

**❌ Windows blocks the app ("An Application Control policy has blocked this file")**
- *Smart App Control* (Windows 11) blocks unsigned programs, including new builds. There is no per-app exception.
- **Solution:** turn Smart App Control off (Windows Security → App & browser control → Smart App Control), or use a signed build.

**❌ PLC Won't Start (other reasons)**
- **Check:** the log panel and the log file for the error.
- **Verify:** `snap7.dll` is in the application folder; the bind address in **Network Config** exists on this PC.

**❌ Clients Can't Connect**
- **Check**: Windows Firewall settings
- **Verify**: Correct IP address and port 102
- **Solution**: Add firewall exception for application

**❌ Data Block Registration Failed**
- **Check**: Log messages for error details
- **Verify**: Data block size is reasonable (≤ 65KB)
- **Solution**: Try smaller data block or restart PLC

**❌ Database Errors**
- **Check**: `plc_config.db` file permissions
- **Verify**: Disk space available
- **Solution**: Move the app folder to a folder you can write to (not Program Files)

### Performance Tips
- 🎯 **Limit data block size** to 8KB or less for best performance
- 🎯 **Use appropriate data types** - BOOL for simple flags, REAL for decimal values
- 🎯 **Optimize BOOL placement** - Use sequential bit addressing for efficiency
- 🎯 **Group similar variables** - Use group creation for better memory layout
- 🎯 **Monitor memory usage** - Check bit and byte usage displays
- 🎯 **Organize variables** by offset to avoid gaps in memory
- 🎯 **Monitor client count** - Too many clients can slow performance

### Log Files and Crash Diagnostics

The on-screen log shows the last 1,000 lines. Everything is also written to **log files**, which survive a crash.

| | |
|---|---|
| **Where** | `logs\` next to `Snap7ServerSoftPLC.exe`. If that folder can't be written (for example, under Program Files): `%LOCALAPPDATA%\Snap7SoftPLC\logs` |
| **Open it** | Click **Open log folder** at the right of the status bar, or right-click the log panel → *Open log folder* |
| **Files** | `softplc-YYYYMMDD.log`, a new file each day (and every 10 MB). Kept for 14 days. |
| **Contents** | Startup details (version, .NET, paths), PLC start/stop, every client connect and disconnect with its IP address, data block and variable changes, warnings and errors with full details, and a **health line every minute** (uptime, clients, memory, handles, threads) |

**After a crash.** If the app crashed, was killed, or the debugger was stopped, the next start says so:
- a warning in the log panel,
- *"⚠ Previous session ended unexpectedly"* in the status bar.

If the crash was an error the app could record, a message box also shows the error. Open the log folder and look at the last lines before the restart.

**Unexpected errors while running.** An error in the window shows a message and the PLC **keeps running**; the details are in the log. Errors on background threads are logged before the app closes.

**Diagnostics switches** (environment variables, set before starting the app):

| Variable | Effect |
|---|---|
| `SNAP7SOFTPLC_LOG_LEVEL=Debug` | More detail, including every client request (large logs; for troubleshooting only) |
| `SNAP7SOFTPLC_GC_STRESS=1` | Forces a garbage collection every second. Used to verify stability fixes; not for normal use |

**Publishing a build.** Use the *FolderProfile* publish profile (Visual Studio *Publish*, or `dotnet publish -p:PublishProfile=FolderProfile`).
- It produces a 64-bit Release build in `bin\publish\`.
- Every publish empties that folder first and always copies the native DLLs. A 32-bit `e_sqlite3.dll` left over from an older publish used to make the published app close at startup.
- To install on another PC, **replace the whole folder** rather than copying over an old one. Keep `plc_config.db` if it holds a configuration you want.

If a DLL next to the exe is built for the wrong architecture, the app now says so at startup, in the log and in the error message, for example *"e_sqlite3.dll is built for X86, but the app runs as X64"*. Publish again and replace the folder.

### Log Analysis
**Success Messages:**
- `PLC Started Successfully` - Server running
- `Data Block DB100 registered successfully` - DB ready for clients
- `Configuration loaded: X data blocks` - Startup successful

**Warning Messages:**
- `Failed to register DB100: Unknown Area code` - Check snap7.dll
- `Variable 'X' already exists` - Duplicate variable names
- `Warning: Failed to save to database` - Database permission issues

**Error Messages:**
- `Failed to start PLC: port 102 on 0.0.0.0 is already in use by another program` - Port busy (see Troubleshooting)
- `Failed to bind to IP address` - Invalid network configuration
- `Error loading configuration` - Database corruption
- `Cannot resize DB100: Variables exceed new size` - Size conflict
- `Address X.Y conflicts with variable` - Bit-level addressing conflict
- `No available bit addresses` - Data block memory full
- `Variable name already exists` - Duplicate variable names

### Getting Help
- **Log files** - `logs\` next to the exe (**Open log folder** in the status bar); include the relevant file when reporting a problem
- **Application Log** - Check log panel for detailed error messages
- **Memory Usage Display** - Real-time memory and bit usage information
- **Address Validation** - Use bit-aware dialogs for conflict detection
- **Network Configuration Tool** - Test binding before applying settings
- **Database Tool** - Use DB Browser to inspect saved configuration
- **Network Tools** - Use `netstat -ano | findstr :102` to check port usage and the owning process ID
- **Windows Event Viewer** - Check for system-level errors

---

## Advanced Features

### Network Configuration
- **Advanced Network Dialog** - Configure server binding and connection parameters
- **Bind Address Options**:
  - `0.0.0.0` - All network interfaces (default)
  - `127.0.0.1` - Localhost only
  - Specific IP addresses - Bind to particular network adapter
- **Connection Parameters**:
  - **Port**: Default 102, configurable 1-65535
  - **Rack/Slot**: S7 addressing parameters (Rack 0, Slot 1/2)
  - **Server Name**: Custom identification string
- **Auto-Start**: Automatic server startup when application launches
- **Binding Test**: Test network configuration before applying

### Bit-Level Memory Management
- **Intelligent Bit Addressing** - Optimal placement of BOOL variables
- **Memory Usage Visualization** - Real-time display of byte and bit usage
- **Conflict Prevention** - Advanced validation prevents memory overlaps
- **Address Optimization** - Automatic suggestions for efficient memory use
- **Multi-level Validation** - Byte-level and bit-level conflict detection

### Group Operations
- **Mass Variable Creation** - Create hundreds of variables efficiently
- **Flexible Naming Patterns** - Multiple naming conventions supported
- **Sequential Addressing** - Automatic address calculation
- **Custom Patterns** - User-defined naming with placeholders
- **Preview and Validation** - See results before committing changes

### Auto-Start Configuration
- Configure PLC to start automatically when application launches
- Useful for production environments
- Setting saved in database and network configuration

### Network Security
- **Configurable Binding** - Control which interfaces accept connections
- **IP Address Validation** - Ensures valid network configuration
- **Port Configuration** - Non-standard ports for security
- Consider network segmentation for industrial environments
- Use Windows Firewall to restrict client connections

### Data Backup Strategy
- **Regular backups** of `plc_config.db`
- **Export configurations** using database tools
- **Version control** for configuration changes
- **Memory layout preservation** - Bit-level addressing maintained across backups

---

*This user guide covers the essential features of the Snap7 Soft PLC Server. For technical details and development information, see the Developer Documentation.*
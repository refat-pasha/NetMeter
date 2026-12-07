# Net Meter

A Windows desktop app that watches your internet download and upload speed in real time,
written from scratch in .NET 10 WinForms.

It lives in the notification area, shows live speed on two gauges with a scrolling traffic
graph, records what you have transferred, and warns you before you pass a download limit.

![The main window](docs/screenshot.png)

## Running it

```powershell
dotnet run --project src\NetMeter.App
```

The first launch registers the app for sign-in and starts polling. Closing the window hides
it to the tray; **Exit** from the tray menu stops it for real.

Launch it hidden (as sign-in does) with:

```powershell
NetMeter.exe --quiet
```

Or start straight into the compact readout with `--compact`.

### Building a standalone exe

```powershell
.\build\Publish-Standalone.ps1
```

This writes **`dist\NetMeter.exe`** — one file, about 50 MB, carrying its own .NET runtime.
Copy it anywhere on 64-bit Windows and run it. Nothing needs installing: no runtime, no
SDK, no redistributable.

That is deliberately *not* what `dotnet publish` gives you by default. The default build
needs the matching .NET runtime already present and leaves a folder of assemblies behind,
which is not something you can drop into a Downloads folder and double-click.

If the target machine already has the .NET desktop runtime, a plain `dotnet publish` gives
a much smaller exe that depends on it instead of carrying it.

The script is a build script rather than a publish profile on purpose. The runtime
identifier has to be passed as a *global* property so MSBuild flows it to the referenced
data project; without that, EF Core restores architecture-neutral SQLite assets and the
native `e_sqlite3.dll` goes missing from the bundle.

Two things are left off on purpose. **Trimming** breaks WinForms, which resolves types
reflectively in ways the trimmer cannot see. **ReadyToRun** would grow the file by roughly a
third to save startup time nobody would notice on something that lives in the tray.

Settings and history live in `%APPDATA%\NetMeter`, so a copied exe shares them with any
other copy of the app.

### Building an installer

```powershell
.\build\Build-Installer.ps1
```

This publishes the standalone exe and then compiles it into
`dist\installer\NetMeter-1.1.0-setup.exe` with [Inno Setup](https://jrsoftware.org/isdocs.php),
a per-user install available through the package manager:

```powershell
winget install JRSoftware.InnoSetup
```

The setup program installs to `%LOCALAPPDATA%\Programs\Net Meter`, adds a Start menu entry
and an uninstaller, optionally a desktop shortcut, and can register the app to start at
sign-in. It installs per-user by default, because the app only ever writes to its own
AppData and an elevation prompt for that is noise; the wizard still offers a machine-wide
install.

It compiles the exe first rather than trusting whatever is already in `dist`, so the
installer can never ship yesterday's build under today's version number.

### The icon

`build\NetMeter.ico` is drawn by `build\New-Icon.ps1` rather than checked in as an opaque
binary, so it stays in step with the colours in `Theme.cs` and its construction is
reviewable. Re-run that script after changing the palette.

It is a single 64 px image rather than seven sizes. Windows scales whatever it is not
given, and it is the small sizes it actually asks for — so the alternative is a container
that only half the tools on a machine can read, for sharpness nobody would notice.

## What it does

| Feature | Behaviour |
|---|---|
| **Speed gauges** | Live download and upload, needle plus arc, with a dashed peak marker |
| **Compact mode** | A small pill in the lower right showing just the two rates, always on top, draggable |
| **Full-screen aware** | Hides itself while a video player or full-screen browser is presenting |
| **Tray-only** | No taskbar button — the app lives in the notification area |
| **Connection picker** | One card naming the adapter being watched; click to switch connection. The dropdown is offered only when there is more than one adapter to choose between |
| **Traffic graph** | Scrolling download/upload trace with an auto-scaled axis |
| **Daily totals** | Downloaded, uploaded and peak speed for the day, from stored history |
| **History window** | Day-by-day bars over 7, 30 or 90 days — or all time, from the first day history was kept — with totals, daily average and busiest day |
| **Download limits** | Optional daily and monthly allowances, warned about when passed. A "day" is your calendar day — the allowance and the "Downloaded today" card run from local midnight, not UTC midnight |
| **Tray icon** | Live arrows in the notification area, rebuilt as rates change |
| **History** | Per-minute buckets in SQLite, pruned on a configurable retention |
| **Settings** | Sampling, graph window, limits, retention, notifications, start-at-sign-in |
| **Single instance** | A second launch wakes the first instead of starting a copy |

The history window is reachable from the tray menu, from the compact pill's menu, and from
the chart button in the main window's header.

## Layout of the solution

```
NetMeter/
├── NetMeter.slnx
├── src/
│   ├── NetMeter.Core/      no UI, no WinForms: probe adapters, compute rates, poll
│   ├── NetMeter.Data/      EF Core + SQLite history store
│   └── NetMeter.App/       WinForms front end: gauges, graph, tray, settings
└── tests/
    ├── NetMeter.Core.Tests/  127 tests: formatting, rates, monitor, settings
    └── NetMeter.App.Tests/    176 tests: forms build, layout at every scale, settings, Win32
```

The layering follows the Clean Architecture style used by the other projects in this
workspace: `Core` has no dependency on the UI or the database, `Data` only knows `Core`,
and `App` wires the two together.

## Design notes worth knowing

**Speed is a difference, not a reading.** `NetworkInformation` counters are cumulative, so
the rate is the delta between samples over a monotonic clock. A counter that resets — an
adapter cycling, a driver reloading — would otherwise produce an enormous one-off spike, so
a negative delta is clamped to zero.

**Adapters are grouped by MAC address, not by name.** Windows exposes one physical Wi-Fi
card as several virtual adapters, all sharing one MAC. Summing them counted the same bytes
five times; the probe collapses each MAC group to a single entry.

**History is stored per minute, not per poll.** Writing a row every second is a lot of I/O
for data nobody reads at that resolution. Each scope upserts one bucket a minute instead.

**Gauge needles are logarithmic.** On a linear scale a quiet 10 KB/s and a busy 10 MB/s both
sit in the bottom-left corner of the arc. The scale runs from 1 KB/s to 125 MB/s so both are
legible.

**DPI is applied by hand, not by WinForms.** Both forms set `AutoScaleMode.None` and express
every fixed pixel in design space, converted through `Theme.Px`. WinForms' auto-scaling does
not reach geometry a control draws itself: the gauge would stay 150 px wide on a 4K display
and end up a millimetre across. Font sizes need no such treatment — point sizes are already
DPI-relative. Layout tests run at 100%, 125%, 150% and 200%.

**Paint text through `Theme.DrawText`.** `TextRenderer` also has an overload taking a
background colour, and passing the foreground twice fills the layout rectangle with an
opaque block and paints the glyphs on top in the same colour — the string becomes a solid
rectangle the size of the text. `Theme.DrawText` has no background parameter, so that
mistake does not compile.

**The tray icon handle is released explicitly.** `Icon.FromHandle` does not take ownership
of the handle it wraps, so each replaced icon is destroyed with `DestroyIcon`. Skipping that
leaks a GDI object on every refresh. Icon redraws are also bucketed to 16 KB/s steps, since
rebuilding the bitmap for a change nobody can see just burns CPU.

**The compact bar carries no captions.** Download and upload are told apart by colour alone.
At that size a word like "upload" costs about as much room as the number it labels, and the
two colours already make the meaning obvious.

**Compact mode is always-on-top, and can always be got out of.** A minimised window that
sinks behind the app you just opened is clutter, not a readout. Double-click brings the full
window back, and right-click opens the tray menu — there is no way to reach a state you
cannot leave.

**The readout hides itself during full-screen video.** Keeping itself above a full-screen
player means covering the thing the user is watching, which is worse than being covered.
Instead it checks whether the foreground window covers the whole monitor *including* the
taskbar — which a video player or a full-screen browser does and a merely maximised window
does not — and gets out of the way until the video ends. The check is on window geometry
rather than a list of player processes, so it also works for whatever is installed next.

**The compact readout's rate shrinks rather than clips.** The segments are only about 65 px
wide, and "119.2 MB/s" does not fit at the normal size. Dropping a decimal and stepping the
font down beats truncating: a cut-off number reads as a different, wrong speed, while
"119 MB/s" is merely less precise.

**Only the compact view's strip drags the window.** `DragWindow` hands off to the system's
modal move loop on mouse-down, which consumes the second click of a double-click. Making the
whole widget a drag handle would therefore break the most obvious way of restoring it, so the
top few pixels are an invisible drag zone and the rest of the bar is free for a double-click.

**The compact readout remembers where it was put.** It is pinned above other windows, so
where it sits matters; re-snapshotting it to the right edge on every minimise would make
dragging pointless. The position is saved to settings and restored on launch, and clamped
into the working area rather than trusted — unplugging the monitor it was on would otherwise
put it somewhere unreachable.

**Settings are copied, not rebuilt.** Saving from the settings dialog starts from a clone of
the live settings rather than a hand-written field list, so a setting added later is carried
across instead of silently dropped.

**No stock input controls anywhere.** `NumericUpDown` and `CheckBox` cannot be themed:
setting their `BackColor` paints only the client area, while the border, the spin arrows
and the tick are drawn by Windows in system colours. On the dark surface that left five
white boxes and three grey checkboxes sitting in the middle of the settings dialog. They
are replaced by `NumberField` and `CheckRow`, both hand-painted, and a test fails if either
stock type ever reappears.

**Settings rows are stacked from one running offset.** The dialog computes each row's
position from a running `top` rather than hand-placed coordinates, so the two columns stay
aligned and changing one row's height cannot silently push another off the dialog.

**The floating dialogs wear their own edge and shadow.** The Settings and History
windows are borderless and the same flat colour as the main window, so a dialog centred
over the main form is otherwise separated from it by nothing at all: the two surfaces
merge, the settings page reads as a page of the main window, and the slice of the traffic
graph showing under the dialog's bottom edge reads as a broken layout rather than as the
window behind. A one-pixel frame in the border colour plus the system drop shadow
(`CS_DROPSHADOW`) restores the "dialog floating above a window" reading. The frame draws
as filled rectangles rather than a pen: GDI+ centres a pen on its path, so a one-pixel pen
at the window's outer boundary lands half off the surface and comes out as a half-strength
smear.

**"All time" is as far back as the history goes.** The History window's fourth range is
not a fixed span: it queries from the beginning of recorded history, so the chart runs
from the first retained day to today and the footer names the date your history began.
It is bounded by the retention setting — days older than "Keep history" are pruned, so
raise that setting in Settings to keep the tail the all-time view walks back through.

**The connection dropdown is a window of the app's own — and only appears when there
is a choice to make.** The picker lists network *adapters* (cards), not Wi-Fi networks:
SSIDs are what the operating system connects the card to, while this app measures the
bytes each card moves. Most machines have exactly one real card, and a menu of one
reads as though the list failed to load — so with a single adapter the card drops its
chevron and hand cursor and becomes a plain statement, opening nothing when clicked.
The list itself used to be a hidden native combo box made visible for the duration of
a click, its rectangle stretched to 220 px inside a 56 px card — so Windows dropped
the unthemeable native list wherever that rectangle happened to end, over the gauges,
with no edge and no shadow. The picker
now opens `InterfaceFlyout` instead: a borderless window that opens exactly under the
trigger (flipping above it when there is no room), rounded like the trigger, edged and
shadowed like the dialogs, hand-painted in the theme, and keyboard-driven the way a
combo box is — arrows to move, Enter or Space to choose, Escape to dismiss, click
outside to close. Clicking the trigger while the list is open closes it rather than
closing and reopening it.

**Adapters with no identity are dropped.** A machine with one Wi-Fi card also lists several
"Local Area Connection" adapters with no MAC, no description and no traffic. They are
Windows placeholders; harmless to the totals, but noise in a picker whose whole job is to
show the one connection you care about. An adapter with no MAC that *has* moved bytes is
still listed, because that is a real connection.

## Verifying it

```powershell
dotnet test            # 303 tests
```

The App tests run on a dedicated STA thread (`StaRunner`), because WinForms controls must be
created and painted on an STA thread and xUnit uses MTA.

Layout is verified from realised geometry rather than from screenshots. `Control.DrawToBitmap`
drives `WM_PRINT`, which hand-painted controls do not handle — it returns a blank bitmap for
a control that draws perfectly, and a control that draws a solid block looks identical to one
that draws nothing. Asserting on that image proves nothing either way. The layout tests
compare actual control bounds against the client area at 100%, 125%, 150% and 200%, which is
deterministic and catches what a picture cannot.

GitHub Actions runs the same thing on every push and pull request: `.github/workflows/ci.yml`
builds and tests the solution on a Windows runner, then publishes the standalone exe with
`build\Publish-Standalone.ps1` and attaches it to the run as an artifact.

To see the running app in a screenshot:

```powershell
dotnet publish src\NetMeter.App -c Release -o publish
powershell tools\capture-app.ps1 `
  -ExePath  (Resolve-Path publish\NetMeter.exe) `
  -OutputDir "$env:TEMP\nm-capture"
```

It pins the window top-most for the duration, so a browser or console that takes focus does
not end up in the screenshot instead, and it moves the window without resizing it, so the
capture shows the proportions a user actually sees. Kill any leftover `NetMeter` process
first: the single-instance mutex makes a second launch exit silently with nothing in the log.

## Where it keeps files

| Path | Contents |
|---|---|
| `%APPDATA%\NetMeter\settings.json` | sampling, limits, retention, flags |
| `%APPDATA%\NetMeter\traffic.db` | SQLite history |
| `%APPDATA%\NetMeter\netmeter.log` | diagnostics, rolled at 1 MB |

Settings are written atomically (temp file then move), so a crash mid-save cannot leave an
empty file that stops the app from starting. A corrupt settings file falls back to defaults.

Start-up registration uses the per-user `HKCU\...\Run` key with the value name
`NetMeter.NetMeter`, namespaced so it cannot collide with another application's entry.
# Windows Scancode Map Fixer (`REG_SZ` & Malformed Keyboard Remapping Tool)

[![Build & Release](https://github.com/mmashn/win-scancode-map-fixer/actions/workflows/build.yml/badge.svg)](https://github.com/mmashn/win-scancode-map-fixer/actions/workflows/build.yml)
[![Latest Release](https://img.shields.io/github/v/release/mmashn/win-scancode-map-fixer?label=download)](https://github.com/mmashn/win-scancode-map-fixer/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

Open-source diagnostic and repair tool with a **ready-to-run Windows executable (`ScancodeMapFixer.exe`)** for keyboard bugs where **arbitrary keys type the wrong characters on every physical keyboard**—often persisting in Safe Mode and after reinstalling Windows—because of a malformed, wrong-type (`REG_SZ`), or unwanted `Scancode Map` registry entry.

**[English](README.md) | [فارسی](README.fa.md)**

---

## Download Ready-to-Run `.exe`

Download **`ScancodeMapFixer.exe`** (and its matching `.sha256` checksum) directly from the **[Releases page](https://github.com/mmashn/win-scancode-map-fixer/releases/latest)**:

- **Zero dependencies:** Runs directly on Windows 10/11 (uses the built-in .NET Framework 4.x).
- **Transparent builds:** Releases are compiled automatically from `src/ScancodeMapFixer.cs` via [GitHub Actions](.github/workflows/build.yml)—no opaque local binaries.
- **Verify integrity (optional):**
  ```cmd
  certutil -hashfile ScancodeMapFixer.exe SHA256
  ```
  Compare the output with `ScancodeMapFixer.exe.sha256`.
- **SmartScreen notice:** Because open-source releases are unsigned, Windows SmartScreen may show an unrecognized app prompt. You can verify the SHA-256 hash or double-click `build.bat` to compile it locally in about a second.

> **Read-only by default:** Running `ScancodeMapFixer.exe` without Administrator privileges performs a safe scan with no changes. If you choose a repair action, it can relaunch elevated via UAC and automatically exports a timestamped `.reg` backup before modifying anything.

---

## Common Symptoms

This tool helps diagnose and fix issues matching any of these patterns:

- Pressing certain keys types **completely different keys** (for example, `.` typing `b`, letters swapped, or unexpected keys disabled/remapped).
- The problem occurs on **multiple physical keyboards**.
- It persists in **Safe Mode**, yet typing works normally in **Windows Recovery Environment (WinRE / Troubleshoot → Command Prompt)** or via the **On-Screen Keyboard (`osk`)**.
- Reinstalling Windows did not solve it (or it returned right after applying an optimization script, tweak guide, custom ISO, or backup).
- You want to inspect, remove, or safely reset leftover remappings from tools like SharpKeys, KeyTweak, or manual `reg add` commands.

---

## Why This Happens

Windows reads machine-wide scan code remappings from:

```text
HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layout
    Scancode Map    (must be REG_BINARY)
```

Three common mistakes cause broken keyboard behavior:

1. **Wrong registry value type (e.g., `REG_SZ`, `REG_EXPAND_SZ`, `REG_MULTI_SZ`, `REG_DWORD`):**
   Some optimization scripts or guides run `reg add` **without `/t REG_BINARY`** (which defaults to `REG_SZ`), or import a `.reg` file with `"Scancode Map"="..."` instead of `"Scancode Map"=hex:...`. When stored as a string, Windows can interpret the raw **UTF-16LE bytes** of the text characters as scan code mappings. Depending on the characters inside that string, **completely different keys can break** (not just one specific key).
2. **Malformed `REG_BINARY` buffer:**
   Truncated hex data, non-zero header fields, wrong entry count, or a missing `00000000` null terminator.
3. **Unwanted or forgotten remappings / stray keys / filter drivers:**
   Old `REG_BINARY` entries left behind by remapping tools, stray `Scancode Map` entries mistakenly written to `HKCU\Keyboard Layout`, non-default `Substitutes` layout overrides, or third-party `UpperFilters` / `LowerFilters` attached to the Keyboard or HID device classes.

---

## What `ScancodeMapFixer.exe` Checks & Fixes

- **Main `Scancode Map` check (`HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layout` — 64-bit view):**
  - Detects missing, valid `REG_BINARY`, malformed `REG_BINARY`, string types (`REG_SZ`, `REG_EXPAND_SZ`, `REG_MULTI_SZ`), and numeric/other wrong types (`REG_DWORD`, `REG_QWORD`, etc.).
  - Decodes active, disabled, self-mapped, and shadowed remappings using a built-in PC/AT Set 1 key name table.
  - For wrong string types, decodes the raw **UTF-16LE bytes** to show which keys may be accidentally remapped.
  - Checks whether a wrong string value is actually a structurally valid hex `Scancode Map` string so you can choose between **deleting it** (recommended) or **converting it cleanly to `REG_BINARY`**.
- **Stray `HKCU\Keyboard Layout\Scancode Map` check:** Detects entries mistakenly placed under the current user hive and offers backup + removal.
- **Other `ControlSet00X` check (read-only):** Inspects non-active control sets (e.g., `ControlSet002`) for leftover `Scancode Map` values.
- **Keyboard & HID class filter audit (read-only):** Warns if `UpperFilters` on Keyboard Class (`{4d36e96b-e325-11ce-bfc1-08002be10318}`) is missing `kbdclass` or contains extra drivers, or if `LowerFilters` / HID class filters exist. *(Never modifies filter drivers automatically.)*
- **Layout `Substitutes` audit (read-only):** Flags non-empty entries under `HKCU` or `HKU\.DEFAULT\Keyboard Layout\Substitutes`.
- **Fast Startup check (`HiberbootEnabled`):** Reminds you to use a full **Restart** rather than **Shut down** when Fast Startup is enabled.
- **Safety guarantees by design:** Always exports a timestamped `.reg` backup before modifying the registry, asks for confirmation before deleting a valid `REG_BINARY` map, supports safe UAC elevation when double-clicked, and re-reads the registry after every write to verify the change.

### Command-Line Options

| Flag | Behavior |
|---|---|
| *(none)* | Interactive scan + guided repair menu |
| `--scan` / `-s` | Read-only diagnostic scan with no prompts (exit `0` = clean, `2` = issue/warning found, `1` = error) |
| `--report` / `-r` | Full read-only report suitable for pasting into GitHub Issues or support forums |
| `--version` / `-v` | Prints tool version |
| `--help` / `-h` | Prints usage information |

---

## Real-World Case Study (Example: Period `.` Key Typing `b`)

One confirmed instance of this bug occurred on **Windows 11 Pro 25H2 (Build `26200.9974`, `win32kbase.sys` `10.0.26100.9818`)**, where a tweak meant to disable PrintScreen had been stored as **`REG_SZ`** instead of `REG_BINARY`:

```text
HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layout
    Scancode Map    REG_SZ    00000000000000000400000000002AE0000037E00000540000000000
```

Interpreting that 56-character string (112 bytes in **UTF-16LE**, where `'0'` = `0x30 0x00` and `'4'` = `0x34 0x00`) as `[Target WORD, Source WORD]` pairs from byte offset `12` onward explains the scrambled behavior (first matching source wins):

| Text Chars | Byte Offset (UTF-16LE) | Raw Bytes | Decoded Mapping (`Source → Target`) | Status |
|---|---|---|---|---|
| `00` | `12..15` | `30 00 30 00` | `0x0030` (`B`) → `0x0030` (`B`) | Self-map (shadows later `0x0030` entries) |
| `00` (×4) | `16..31` | `30 00 30 00` | `0x0030` → `0x0030` | Shadowed |
| **`04`** | **`32..35`** | **`30 00 34 00`** | **`0x0034` (`.`) → `0x0030` (`B`)** | **Confirmed in live testing** |
| `00` (×5) | `36..55` | `30 00 30 00` | `0x0030` → `0x0030` | Shadowed |
| `2A` | `56..59` | `32 00 41 00` | `0x0041` (`F7`) → `0x0032` (`M`) | Predicted from decoding (untested) |
| `E0` | `60..63` | `45 00 30 00` | `0x0030` → `0x0045` | Shadowed by earlier `0x0030` self-map |
| `37` | `72..75` | `33 00 37 00` | `0x0037` (`Numpad *`) → `0x0033` (`,`) | Predicted from decoding (untested) |
| `E0` | `76..79` | `45 00 30 00` | `0x0030` → `0x0045` | Shadowed by earlier `0x0030` self-map |
| `54` | `88..91` | `35 00 34 00` | `0x0034` → `0x0035` (`/`) | Shadowed by earlier `0x0034 → 0x0030` |

In that live session, pressing the main `.` key produced `RAW SC=0x34 → VK=0x42` and `CHAR 'b'` while `MapVirtualKeyEx(0x34, 1)` returned `0xBE`, `SendInput(0x34)` produced `.`, and WinRE typed `.` normally. Deleting the `REG_SZ` entry and performing a full `Restart` immediately restored normal typing.

> **Why other users may see completely different broken keys:** A different hex string (or lowercase vs. uppercase hex, e.g., `'a'` = `0x61` vs. `'A'` = `0x41`) changes the UTF-16LE bytes and can remap entirely different keys. Behavior may also vary across Windows 10/11 builds; test reports via GitHub Issues are welcome.

---

## Quick Manual Reset (No Download Required)

Open **Command Prompt** or **PowerShell** as **Administrator**:

```cmd
:: 1. Inspect current entry and value type
reg query "HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layout" /v "Scancode Map"

:: 2. Export a backup to your Desktop
reg export "HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layout" "%USERPROFILE%\Desktop\kl_backup.reg" /y /reg:64

:: 3. Delete the Scancode Map entry to restore default mappings
reg delete "HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layout" /v "Scancode Map" /f /reg:64

:: 4. Perform a full Restart (important when Fast Startup is enabled)
shutdown /r /t 0
```

> **Tip:** Once your keyboard works properly again, delete `kl_backup.reg` from your Desktop so it cannot be accidentally double-clicked and re-imported.

---

## Properly Writing a `Scancode Map` (Avoid This Bug)

Always specify `/t REG_BINARY` when using `reg add` (or `hex:...` in `.reg` files). Example for disabling PrintScreen properly:

```cmd
reg add "HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layout" /v "Scancode Map" /t REG_BINARY /d 00000000000000000400000000002AE0000037E00000540000000000 /f /reg:64
```

Then perform a full **Restart**.

---

## Build From Source (One Click, No Visual Studio Required)

Double-click **`build.bat`**, or run:

```cmd
mkdir dist
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /optimize+ /target:exe /platform:anycpu /out:dist\ScancodeMapFixer.exe src\ScancodeMapFixer.cs
```

`build.bat` automatically compiles `dist\ScancodeMapFixer.exe`, runs smoke tests (`--version`, `--help`, `--scan`), and generates `dist\ScancodeMapFixer.exe.sha256`.

---

## FAQ

**Why did reinstalling Windows not fix the keyboard?**
Running a post-install tweak script again, using a custom Windows image, or restoring a backup/Reset state can re-create the exact same broken `Scancode Map` entry.

**Why did the On-Screen Keyboard and WinRE still work?**
Clicking the On-Screen Keyboard bypasses physical scan code translation, and WinRE boots its own minimal registry hive rather than your installed OS's `Keyboard Layout\Scancode Map`.

**Does this tool fix hardware damage or AutoHotkey / PowerToys remaps?**
No. It targets registry-based `Scancode Map` entries and audits related registry settings (`UpperFilters`, `LowerFilters`, `Substitutes`). If the wrong keys still appear inside WinRE or BIOS, the cause is more likely hardware or firmware.

---

## Contributing & License

Encountered a different broken `Scancode Map` or Windows build? Open an issue with the output of `ScancodeMapFixer.exe --report`.

Released under the [MIT License](LICENSE).

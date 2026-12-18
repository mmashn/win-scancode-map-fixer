using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace ScancodeMapFixer
{
    internal enum RepairKind
    {
        DeleteHklm,
        ConvertHklmToBinary,
        DeleteHkcu
    }

    internal class RepairAction
    {
        public RepairKind Kind;
        public string Label;
        public bool RequiresAdmin;
        public bool NeedsConfirm;
        public byte[] BinaryPayload;
    }

    internal class MappingEntry
    {
        public ushort Source;
        public ushort Target;
        public bool Shadowed;
    }

    internal class Program
    {
        private const string AppVersion = "1.0.0";
        private const string LayoutSubKey = @"SYSTEM\CurrentControlSet\Control\Keyboard Layout";
        private const string LayoutFullKey = @"HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layout";
        private const string UserLayoutSubKey = @"Keyboard Layout";
        private const string UserLayoutFullKey = @"HKCU\Keyboard Layout";
        private const string KbdClassSubKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e96b-e325-11ce-bfc1-08002be10318}";
        private const string HidClassSubKey = @"SYSTEM\CurrentControlSet\Control\Class\{745a17a0-74d3-11d0-b6fe-00a0c90f57da}";
        private const string PowerSubKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\Power";
        private const string CurrentVersionSubKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        private const string ValueName = "Scancode Map";
        private const int MaxDisplayedEntries = 25;

        private static readonly Dictionary<ushort, string> KeyNames = new Dictionary<ushort, string>
        {
            { 0x0000, "Disabled (No-Op)" },
            { 0x0001, "Esc" },
            { 0x0002, "1 (!)" },
            { 0x0003, "2 (@)" },
            { 0x0004, "3 (#)" },
            { 0x0005, "4 ($)" },
            { 0x0006, "5 (%)" },
            { 0x0007, "6 (^)" },
            { 0x0008, "7 (&)" },
            { 0x0009, "8 (*)" },
            { 0x000A, "9 (()" },
            { 0x000B, "0 ())" },
            { 0x000C, "- (_)" },
            { 0x000D, "= (+)" },
            { 0x000E, "Backspace" },
            { 0x000F, "Tab" },
            { 0x0010, "Q" },
            { 0x0011, "W" },
            { 0x0012, "E" },
            { 0x0013, "R" },
            { 0x0014, "T" },
            { 0x0015, "Y" },
            { 0x0016, "U" },
            { 0x0017, "I" },
            { 0x0018, "O" },
            { 0x0019, "P" },
            { 0x001A, "[ ({)" },
            { 0x001B, "] (})" },
            { 0x001C, "Enter" },
            { 0x001D, "Left Ctrl" },
            { 0x001E, "A" },
            { 0x001F, "S" },
            { 0x0020, "D" },
            { 0x0021, "F" },
            { 0x0022, "G" },
            { 0x0023, "H" },
            { 0x0024, "J" },
            { 0x0025, "K" },
            { 0x0026, "L" },
            { 0x0027, "; (:)" },
            { 0x0028, "' (\")" },
            { 0x0029, "` (~)" },
            { 0x002A, "Left Shift" },
            { 0x002B, "\\ (|)" },
            { 0x002C, "Z" },
            { 0x002D, "X" },
            { 0x002E, "C" },
            { 0x002F, "V" },
            { 0x0030, "B" },
            { 0x0031, "N" },
            { 0x0032, "M" },
            { 0x0033, ", (<)" },
            { 0x0034, ". (>)" },
            { 0x0035, "/ (?)" },
            { 0x0036, "Right Shift" },
            { 0x0037, "Numpad *" },
            { 0x0038, "Left Alt" },
            { 0x0039, "Space" },
            { 0x003A, "Caps Lock" },
            { 0x003B, "F1" },
            { 0x003C, "F2" },
            { 0x003D, "F3" },
            { 0x003E, "F4" },
            { 0x003F, "F5" },
            { 0x0040, "F6" },
            { 0x0041, "F7" },
            { 0x0042, "F8" },
            { 0x0043, "F9" },
            { 0x0044, "F10" },
            { 0x0045, "Num Lock / Pause" },
            { 0x0046, "Scroll Lock" },
            { 0x0047, "Numpad 7 / Home" },
            { 0x0048, "Numpad 8 / Up" },
            { 0x0049, "Numpad 9 / PgUp" },
            { 0x004A, "Numpad -" },
            { 0x004B, "Numpad 4 / Left" },
            { 0x004C, "Numpad 5" },
            { 0x004D, "Numpad 6 / Right" },
            { 0x004E, "Numpad +" },
            { 0x004F, "Numpad 1 / End" },
            { 0x0050, "Numpad 2 / Down" },
            { 0x0051, "Numpad 3 / PgDn" },
            { 0x0052, "Numpad 0 / Ins" },
            { 0x0053, "Numpad . / Del" },
            { 0x0054, "SysRq" },
            { 0x0056, "ISO \\ / | (OEM_102)" },
            { 0x0057, "F11" },
            { 0x0058, "F12" },
            { 0xE010, "Media Previous Track" },
            { 0xE019, "Media Next Track" },
            { 0xE01C, "Numpad Enter" },
            { 0xE01D, "Right Ctrl" },
            { 0xE020, "Volume Mute" },
            { 0xE022, "Media Play / Pause" },
            { 0xE024, "Media Stop" },
            { 0xE02A, "PrintScreen (E02A)" },
            { 0xE02E, "Volume Down" },
            { 0xE030, "Volume Up" },
            { 0xE032, "Web / Home" },
            { 0xE035, "Numpad /" },
            { 0xE037, "PrintScreen (E037)" },
            { 0xE038, "Right Alt" },
            { 0xE046, "Break (Ctrl+Pause)" },
            { 0xE047, "Home" },
            { 0xE048, "Up Arrow" },
            { 0xE049, "Page Up" },
            { 0xE04B, "Left Arrow" },
            { 0xE04D, "Right Arrow" },
            { 0xE04F, "End" },
            { 0xE050, "Down Arrow" },
            { 0xE051, "Page Down" },
            { 0xE052, "Insert" },
            { 0xE053, "Delete" },
            { 0xE05B, "Left Windows" },
            { 0xE05C, "Right Windows" },
            { 0xE05D, "Menu (Apps)" },
            { 0xE05E, "Power" },
            { 0xE05F, "Sleep" },
            { 0xE063, "Wake" }
        };

        private static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch { }

            bool readOnlyMode = false;
            bool reportMode = false;

            if (args != null)
            {
                foreach (string arg in args)
                {
                    if (string.Equals(arg, "--scan", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(arg, "-s", StringComparison.OrdinalIgnoreCase))
                    {
                        readOnlyMode = true;
                    }
                    else if (string.Equals(arg, "--report", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(arg, "-r", StringComparison.OrdinalIgnoreCase))
                    {
                        readOnlyMode = true;
                        reportMode = true;
                    }
                    else if (string.Equals(arg, "--version", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(arg, "-v", StringComparison.OrdinalIgnoreCase))
                    {
                        Console.WriteLine("ScancodeMapFixer " + AppVersion);
                        return 0;
                    }
                    else if (string.Equals(arg, "--help", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(arg, "-h", StringComparison.OrdinalIgnoreCase))
                    {
                        PrintHelp();
                        return 0;
                    }
                }
            }

            Console.WriteLine("================================================================");
            Console.WriteLine("  Windows Scancode Map Fixer v" + AppVersion + " (64-bit Registry View)");
            Console.WriteLine("================================================================");
            Console.WriteLine();

            RegistryKey hklm = null;
            List<RepairAction> actions = new List<RepairAction>();
            int issuesFound = 0;

            try
            {
                hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

                bool fastStartupOn = IsFastStartupEnabled(hklm);
                Console.WriteLine("OS Info     : " + GetOsVersionInfo(hklm));
                Console.WriteLine("Fast Startup: " + (fastStartupOn ? "ENABLED (HiberbootEnabled=1) - use Restart, not Shut down" : "Disabled / Not set"));
                Console.WriteLine("Admin Rights: " + (IsAdministrator() ? "Yes" : "No (read-only scan available)"));
                Console.WriteLine();

                Console.WriteLine("[1] Machine Scancode Map (" + LayoutFullKey + ")");
                issuesFound += InspectMachineScancodeMap(hklm, reportMode, actions);
                Console.WriteLine();

                Console.WriteLine("[2] Stray User Scancode Map (" + UserLayoutFullKey + ")");
                issuesFound += InspectUserScancodeMap(actions);
                Console.WriteLine();

                Console.WriteLine("[3] Other ControlSets (read-only)");
                issuesFound += InspectOtherControlSets(hklm);
                Console.WriteLine();

                Console.WriteLine("[4] Keyboard & HID Class Filters (read-only audit)");
                issuesFound += InspectClassFilters(hklm, KbdClassSubKey, "Keyboard Class", true);
                issuesFound += InspectClassFilters(hklm, HidClassSubKey, "HID Class", false);
                Console.WriteLine();

                Console.WriteLine("[5] Keyboard Layout Substitutes (read-only audit)");
                issuesFound += InspectSubstitutes(Registry.CurrentUser, @"Keyboard Layout\Substitutes", "HKCU");
                issuesFound += InspectSubstitutes(Registry.Users, @".DEFAULT\Keyboard Layout\Substitutes", @"HKU\.DEFAULT");
                Console.WriteLine();

                Console.WriteLine("----------------------------------------------------------------");
                if (issuesFound == 0)
                {
                    Console.WriteLine("Result: No Scancode Map anomalies or extra filter drivers found.");
                }
                else
                {
                    Console.WriteLine("Result: " + issuesFound + " finding(s) require attention (review details above).");
                }

                if (readOnlyMode)
                {
                    return issuesFound > 0 ? 2 : 0;
                }

                if (actions.Count == 0)
                {
                    if (issuesFound > 0)
                    {
                        Console.WriteLine("Note: Read-only audit findings above are NOT auto-modified for safety.");
                    }
                    PauseIfInteractive();
                    return issuesFound > 0 ? 2 : 0;
                }

                Console.WriteLine();
                Console.WriteLine("Available Repair Actions:");
                for (int i = 0; i < actions.Count; i++)
                {
                    string adminTag = actions[i].RequiresAdmin ? " [Admin]" : "";
                    Console.WriteLine(string.Format("  [{0}] {1}{2}", i + 1, actions[i].Label, adminTag));
                }
                Console.WriteLine("  [0] Exit without changes");
                Console.Write("Selection: ");

                string input = Console.ReadLine();
                int choice;
                if (!int.TryParse(input, out choice) || choice < 1 || choice > actions.Count)
                {
                    Console.WriteLine("Exited without making changes.");
                    PauseIfInteractive();
                    return 0;
                }

                RepairAction selected = actions[choice - 1];
                int execResult = ExecuteAction(hklm, selected, fastStartupOn);
                if (execResult != 0)
                {
                    PauseIfInteractive();
                }
                return execResult;
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ERROR] " + ex.Message);
                if (!readOnlyMode)
                {
                    PauseIfInteractive();
                }
                return 1;
            }
            finally
            {
                if (hklm != null)
                {
                    hklm.Dispose();
                }
            }
        }

        private static void PrintHelp()
        {
            Console.WriteLine("Windows Scancode Map Fixer v" + AppVersion);
            Console.WriteLine("Diagnoses and fixes malformed, wrong-type (REG_SZ), or unwanted Scancode Map");
            Console.WriteLine("registry entries and audits keyboard/HID class filters and layout substitutes.");
            Console.WriteLine();
            Console.WriteLine("Usage: ScancodeMapFixer.exe [--scan | --report | --version | --help]");
            Console.WriteLine("  --scan, -s    Read-only diagnostic scan without prompts (exit 0 clean, 2 issues)");
            Console.WriteLine("  --report, -r  Read-only verbose report for bug reports and troubleshooting");
            Console.WriteLine("  --version, -v Show version");
            Console.WriteLine("  --help, -h    Show this help");
        }

        private static int InspectMachineScancodeMap(RegistryKey hklm, bool reportMode, List<RepairAction> actions)
        {
            using (RegistryKey key = hklm.OpenSubKey(LayoutSubKey, false))
            {
                if (key == null)
                {
                    Console.WriteLine("  [ERROR] Unable to open " + LayoutFullKey);
                    return 1;
                }

                object rawVal = key.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (rawVal == null)
                {
                    Console.WriteLine("  [OK] Not present (Windows default keyboard mapping).");
                    return 0;
                }

                RegistryValueKind kind = key.GetValueKind(ValueName);
                Console.WriteLine("  Status    : FOUND");
                Console.WriteLine("  Value Type: " + kind.ToString());

                if (kind == RegistryValueKind.Binary)
                {
                    byte[] binData = rawVal as byte[];
                    if (reportMode && binData != null)
                    {
                        Console.WriteLine("  Raw Hex   : " + BytesToHex(binData));
                    }

                    bool hasStructuralError = PrintDecodedBinary(binData, false);
                    if (hasStructuralError)
                    {
                        Console.WriteLine("  [WARNING] This REG_BINARY Scancode Map has structural errors.");
                        actions.Add(new RepairAction
                        {
                            Kind = RepairKind.DeleteHklm,
                            Label = "Backup & DELETE malformed HKLM Scancode Map (Recommended)",
                            RequiresAdmin = true,
                            NeedsConfirm = false
                        });
                        return 1;
                    }

                    Console.WriteLine("  [INFO] Valid REG_BINARY Scancode Map. No automatic change will be made.");
                    actions.Add(new RepairAction
                    {
                        Kind = RepairKind.DeleteHklm,
                        Label = "Backup & DELETE valid HKLM Scancode Map (removes all listed remappings)",
                        RequiresAdmin = true,
                        NeedsConfirm = true
                    });
                    return 0;
                }

                if (kind == RegistryValueKind.String ||
                    kind == RegistryValueKind.ExpandString ||
                    kind == RegistryValueKind.MultiString)
                {
                    string textData = rawVal is string[]
                        ? string.Join("\0", (string[])rawVal)
                        : Convert.ToString(rawVal);

                    Console.WriteLine("  Raw Text  : " + textData);
                    Console.WriteLine("  [WARNING] Wrong registry value type! Expected REG_BINARY, found " + kind.ToString() + ".");
                    Console.WriteLine("  Windows may interpret the raw UTF-16LE bytes as broken key remappings.");

                    byte[] utf16Bytes = Encoding.Unicode.GetBytes(textData);
                    Console.WriteLine("  --- Decoded as raw UTF-16LE bytes (" + utf16Bytes.Length + " bytes) ---");
                    PrintDecodedBinary(utf16Bytes, true);

                    byte[] validHexBytes;
                    string hexError;
                    bool canConvert = TryParseValidScancodeHex(textData, out validHexBytes, out hexError);

                    actions.Add(new RepairAction
                    {
                        Kind = RepairKind.DeleteHklm,
                        Label = "Backup & DELETE malformed HKLM Scancode Map (Recommended - restores defaults)",
                        RequiresAdmin = true,
                        NeedsConfirm = false
                    });

                    if (canConvert)
                    {
                        Console.WriteLine("  [NOTE] Text matches a valid binary Scancode Map (" + validHexBytes.Length + " bytes).");
                        actions.Add(new RepairAction
                        {
                            Kind = RepairKind.ConvertHklmToBinary,
                            Label = "Backup & CONVERT HKLM Scancode Map to proper REG_BINARY",
                            RequiresAdmin = true,
                            NeedsConfirm = false,
                            BinaryPayload = validHexBytes
                        });
                    }
                    else
                    {
                        Console.WriteLine("  [NOTE] Cannot safely convert text to REG_BINARY: " + hexError);
                    }
                    return 1;
                }

                Console.WriteLine("  Raw Value : " + Convert.ToString(rawVal));
                Console.WriteLine("  [WARNING] Wrong registry value type! Expected REG_BINARY, found " + kind.ToString() + ".");

                byte[] numericBytes = TryGetNonStringBytes(rawVal, kind);
                if (numericBytes != null)
                {
                    Console.WriteLine("  Raw Bytes : " + BytesToHex(numericBytes));
                }

                actions.Add(new RepairAction
                {
                    Kind = RepairKind.DeleteHklm,
                    Label = "Backup & DELETE wrong-type HKLM Scancode Map (Recommended)",
                    RequiresAdmin = true,
                    NeedsConfirm = false
                });
                return 1;
            }
        }

        private static int InspectUserScancodeMap(List<RepairAction> actions)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UserLayoutSubKey, false))
            {
                if (key == null)
                {
                    Console.WriteLine("  [OK] Not present.");
                    return 0;
                }

                object rawVal = key.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (rawVal == null)
                {
                    Console.WriteLine("  [OK] Not present.");
                    return 0;
                }

                RegistryValueKind kind = key.GetValueKind(ValueName);
                Console.WriteLine("  [WARNING] Found stray HKCU Scancode Map (Type=" + kind.ToString() + ").");
                Console.WriteLine("  Windows typically ignores Scancode Map under HKCU; usually left by a buggy script.");
                actions.Add(new RepairAction
                {
                    Kind = RepairKind.DeleteHkcu,
                    Label = "Backup & DELETE stray HKCU Scancode Map",
                    RequiresAdmin = false,
                    NeedsConfirm = false
                });
                return 1;
            }
        }

        private static int InspectOtherControlSets(RegistryKey hklm)
        {
            int found = 0;
            int currentSet = -1;
            try
            {
                using (RegistryKey selectKey = hklm.OpenSubKey(@"SYSTEM\Select", false))
                {
                    if (selectKey != null)
                    {
                        object cur = selectKey.GetValue("Current", -1);
                        currentSet = Convert.ToInt32(cur);
                    }
                }

                using (RegistryKey sysKey = hklm.OpenSubKey("SYSTEM", false))
                {
                    if (sysKey == null)
                    {
                        Console.WriteLine("  [OK] Unable to enumerate SYSTEM subkeys.");
                        return 0;
                    }

                    foreach (string name in sysKey.GetSubKeyNames())
                    {
                        if (!name.StartsWith("ControlSet", StringComparison.OrdinalIgnoreCase) || name.Length != 13)
                        {
                            continue;
                        }

                        int setNum;
                        if (int.TryParse(name.Substring(10), out setNum) && setNum == currentSet)
                        {
                            continue;
                        }

                        using (RegistryKey kl = hklm.OpenSubKey(@"SYSTEM\" + name + @"\Control\Keyboard Layout", false))
                        {
                            if (kl != null && kl.GetValue(ValueName, null) != null)
                            {
                                RegistryValueKind kind = kl.GetValueKind(ValueName);
                                Console.WriteLine("  [WARNING] " + name + " contains Scancode Map (Type=" + kind.ToString() + ").");
                                found++;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("  [NOTE] Skipped ControlSet check: " + ex.Message);
                return 0;
            }

            if (found == 0)
            {
                Console.WriteLine("  [OK] No leftover Scancode Map found in inactive ControlSets.");
            }
            return found;
        }

        private static int InspectClassFilters(RegistryKey hklm, string subKeyPath, string displayName, bool expectKbdclass)
        {
            int issues = 0;
            try
            {
                using (RegistryKey key = hklm.OpenSubKey(subKeyPath, false))
                {
                    if (key == null)
                    {
                        Console.WriteLine("  [NOTE] " + displayName + " registry key not found.");
                        return 0;
                    }

                    string[] upper = ReadMultiOrSingleString(key, "UpperFilters");
                    string[] lower = ReadMultiOrSingleString(key, "LowerFilters");

                    if (expectKbdclass)
                    {
                        bool hasKbdclass = false;
                        List<string> extras = new List<string>();
                        foreach (string s in upper)
                        {
                            if (string.Equals(s, "kbdclass", StringComparison.OrdinalIgnoreCase))
                            {
                                hasKbdclass = true;
                            }
                            else
                            {
                                extras.Add(s);
                            }
                        }

                        if (!hasKbdclass)
                        {
                            Console.WriteLine("  [WARNING] " + displayName + " UpperFilters is missing 'kbdclass'!");
                            issues++;
                        }
                        if (extras.Count > 0)
                        {
                            Console.WriteLine("  [WARNING] " + displayName + " UpperFilters has extra driver(s): " + string.Join(", ", extras.ToArray()));
                            issues++;
                        }
                        if (hasKbdclass && extras.Count == 0)
                        {
                            Console.WriteLine("  [OK] " + displayName + " UpperFilters = kbdclass");
                        }
                    }
                    else if (upper.Length > 0)
                    {
                        Console.WriteLine("  [WARNING] " + displayName + " UpperFilters present: " + string.Join(", ", upper));
                        issues++;
                    }
                    else
                    {
                        Console.WriteLine("  [OK] " + displayName + " UpperFilters = (none)");
                    }

                    if (lower.Length > 0)
                    {
                        Console.WriteLine("  [WARNING] " + displayName + " LowerFilters present: " + string.Join(", ", lower));
                        issues++;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("  [NOTE] Skipped " + displayName + " filter check: " + ex.Message);
            }
            return issues;
        }

        private static int InspectSubstitutes(RegistryKey root, string subKeyPath, string rootLabel)
        {
            int issues = 0;
            try
            {
                using (RegistryKey key = root.OpenSubKey(subKeyPath, false))
                {
                    if (key == null)
                    {
                        Console.WriteLine("  [OK] " + rootLabel + " Substitutes = (none)");
                        return 0;
                    }

                    string[] names = key.GetValueNames();
                    if (names.Length == 0)
                    {
                        Console.WriteLine("  [OK] " + rootLabel + " Substitutes = (empty)");
                        return 0;
                    }

                    Console.WriteLine("  [INFO] " + rootLabel + " Substitutes has override(s):");
                    foreach (string n in names)
                    {
                        Console.WriteLine("    " + n + " = " + Convert.ToString(key.GetValue(n)));
                    }
                    issues = names.Length;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("  [NOTE] Skipped " + rootLabel + " Substitutes check: " + ex.Message);
            }
            return issues;
        }

        private static bool PrintDecodedBinary(byte[] bytes, bool isRawWrongType)
        {
            bool structuralError = false;
            if (bytes == null || bytes.Length == 0)
            {
                Console.WriteLine("  (Empty buffer)");
                return true;
            }

            if (bytes.Length < 12)
            {
                Console.WriteLine("  (Buffer too short to contain a 12-byte Scancode Map header)");
                return true;
            }

            uint version = BitConverter.ToUInt32(bytes, 0);
            uint flags = BitConverter.ToUInt32(bytes, 4);
            uint count = BitConverter.ToUInt32(bytes, 8);
            Console.WriteLine(string.Format("  Header    : Version=0x{0:X8} Flags=0x{1:X8} DeclaredCount=0x{2:X8}", version, flags, count));

            if (!isRawWrongType)
            {
                if (bytes.Length < 16 || bytes.Length % 4 != 0)
                {
                    Console.WriteLine("  [ERROR] Invalid byte length (" + bytes.Length + "). Expected >= 16 and multiple of 4.");
                    structuralError = true;
                }
                if (version != 0 || flags != 0)
                {
                    Console.WriteLine("  [ERROR] Header version/flags are non-zero.");
                    structuralError = true;
                }
                uint expectedCount = (uint)((bytes.Length - 12) / 4);
                if (count == 0 || count != expectedCount)
                {
                    Console.WriteLine("  [ERROR] DeclaredCount (" + count + ") does not match actual DWORD slots (" + expectedCount + ").");
                    structuralError = true;
                }
                if (bytes.Length >= 4)
                {
                    uint tail = BitConverter.ToUInt32(bytes, bytes.Length - 4);
                    if (tail != 0)
                    {
                        Console.WriteLine("  [ERROR] Missing trailing null terminator (00000000).");
                        structuralError = true;
                    }
                }
            }

            HashSet<ushort> seenSources = new HashSet<ushort>();
            List<MappingEntry> effective = new List<MappingEntry>();
            List<MappingEntry> shadowed = new List<MappingEntry>();
            int selfMapCount = 0;
            bool hitNullEarly = false;

            for (int offset = 12; offset + 4 <= bytes.Length; offset += 4)
            {
                ushort target = BitConverter.ToUInt16(bytes, offset);
                ushort source = BitConverter.ToUInt16(bytes, offset + 2);
                if (target == 0 && source == 0)
                {
                    if (offset + 4 < bytes.Length)
                    {
                        hitNullEarly = true;
                    }
                    break;
                }

                MappingEntry entry = new MappingEntry { Source = source, Target = target };
                if (!seenSources.Contains(source))
                {
                    seenSources.Add(source);
                    if (source == target)
                    {
                        selfMapCount++;
                    }
                    else
                    {
                        effective.Add(entry);
                    }
                }
                else
                {
                    entry.Shadowed = true;
                    shadowed.Add(entry);
                }
            }

            if (!isRawWrongType && hitNullEarly)
            {
                Console.WriteLine("  [WARNING] Null terminator appears before end of buffer (extra trailing bytes present).");
                structuralError = true;
            }

            if (effective.Count == 0 && selfMapCount == 0)
            {
                Console.WriteLine("  No active key mapping entries decoded.");
                return structuralError;
            }

            if (effective.Count > 0)
            {
                Console.WriteLine(isRawWrongType
                    ? "  Potential accidental remappings (first match wins):"
                    : "  Active remappings (first match wins):");
                int limit = Math.Min(effective.Count, MaxDisplayedEntries);
                for (int i = 0; i < limit; i++)
                {
                    MappingEntry e = effective[i];
                    Console.WriteLine(string.Format("    0x{0:X4} ({1}) -> 0x{2:X4} ({3})",
                        e.Source, GetKeyName(e.Source), e.Target, GetKeyName(e.Target)));
                }
                if (effective.Count > limit)
                {
                    Console.WriteLine("    ... (" + (effective.Count - limit) + " more)");
                }
            }

            if (selfMapCount > 0)
            {
                Console.WriteLine("  Self-map entries (key mapped to itself): " + selfMapCount);
            }

            if (shadowed.Count > 0)
            {
                Console.WriteLine("  Shadowed entries (ignored because source appeared earlier): " + shadowed.Count);
                int limit = Math.Min(shadowed.Count, 10);
                for (int i = 0; i < limit; i++)
                {
                    MappingEntry e = shadowed[i];
                    Console.WriteLine(string.Format("    0x{0:X4} ({1}) -> 0x{2:X4} ({3})",
                        e.Source, GetKeyName(e.Source), e.Target, GetKeyName(e.Target)));
                }
                if (shadowed.Count > limit)
                {
                    Console.WriteLine("    ... (" + (shadowed.Count - limit) + " more)");
                }
            }

            return structuralError;
        }

        private static bool TryParseValidScancodeHex(string text, out byte[] bytes, out string error)
        {
            bytes = null;
            error = "";
            if (string.IsNullOrEmpty(text))
            {
                error = "String is empty.";
                return false;
            }

            StringBuilder clean = new StringBuilder();
            foreach (char c in text)
            {
                if (c == ' ' || c == '\t' || c == '-' || c == ',' || c == '\r' || c == '\n')
                {
                    continue;
                }
                bool isHex = (c >= '0' && c <= '9') ||
                             (c >= 'a' && c <= 'f') ||
                             (c >= 'A' && c <= 'F');
                if (!isHex)
                {
                    error = "Contains non-hex character '" + c + "'.";
                    return false;
                }
                clean.Append(c);
            }

            if (clean.Length < 32 || clean.Length % 8 != 0)
            {
                error = "Hex length must be at least 32 characters (16 bytes) and a multiple of 8 hex chars.";
                return false;
            }

            byte[] parsed = new byte[clean.Length / 2];
            for (int i = 0; i < parsed.Length; i++)
            {
                parsed[i] = Convert.ToByte(clean.ToString(i * 2, 2), 16);
            }

            for (int i = 0; i < 8; i++)
            {
                if (parsed[i] != 0)
                {
                    error = "Header version/flags DWORDs are not zero.";
                    return false;
                }
            }

            uint count = BitConverter.ToUInt32(parsed, 8);
            uint expectedCount = (uint)((parsed.Length - 12) / 4);
            if (count == 0 || count != expectedCount)
            {
                error = "Entry count mismatch.";
                return false;
            }

            if (BitConverter.ToUInt32(parsed, parsed.Length - 4) != 0)
            {
                error = "Missing null terminator DWORD (00000000) at end.";
                return false;
            }

            bytes = parsed;
            return true;
        }

        private static int ExecuteAction(RegistryKey hklm, RepairAction action, bool fastStartupOn)
        {
            if (action.RequiresAdmin && !IsAdministrator())
            {
                Console.WriteLine();
                Console.WriteLine("[REQUIRED] Administrator privileges are required for this action.");
                Console.Write("Relaunch ScancodeMapFixer as Administrator now? (y/N): ");
                string elev = Console.ReadLine();
                if (string.Equals(elev, "y", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(elev, "yes", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        string exePath = Process.GetCurrentProcess().MainModule.FileName;
                        ProcessStartInfo psi = new ProcessStartInfo
                        {
                            FileName = exePath,
                            UseShellExecute = true,
                            Verb = "runas"
                        };
                        Process.Start(psi);
                        return 0;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("[ERROR] Could not relaunch elevated: " + ex.Message);
                        Console.WriteLine("Right-click ScancodeMapFixer.exe and choose 'Run as administrator'.");
                        return 3;
                    }
                }
                Console.WriteLine("Cancelled. Right-click ScancodeMapFixer.exe and choose 'Run as administrator'.");
                return 3;
            }

            if (action.NeedsConfirm)
            {
                Console.WriteLine();
                Console.Write("Confirm deleting the valid REG_BINARY Scancode Map? (y/N): ");
                string confirm = Console.ReadLine();
                if (!string.Equals(confirm, "y", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(confirm, "yes", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("Cancelled. No changes were made.");
                    PauseIfInteractive();
                    return 0;
                }
            }

            string exportKey = action.Kind == RepairKind.DeleteHkcu ? UserLayoutFullKey : LayoutFullKey;
            string backupPrefix = action.Kind == RepairKind.DeleteHkcu ? "scancode_map_hkcu_backup_" : "scancode_map_hklm_backup_";
            string backupPath = ExportBackup(exportKey, backupPrefix);
            if (backupPath == null)
            {
                Console.WriteLine("[ABORTED] Backup failed. No registry changes were made.");
                return 4;
            }
            Console.WriteLine("[BACKUP] Saved to: " + backupPath);

            try
            {
                if (action.Kind == RepairKind.DeleteHklm)
                {
                    using (RegistryKey key = hklm.OpenSubKey(LayoutSubKey, true))
                    {
                        if (key == null) return 5;
                        key.DeleteValue(ValueName, false);
                    }
                    using (RegistryKey verify = hklm.OpenSubKey(LayoutSubKey, false))
                    {
                        if (verify != null && verify.GetValue(ValueName, null) != null)
                        {
                            Console.WriteLine("[ERROR] Verification failed: value still exists after delete.");
                            return 5;
                        }
                    }
                }
                else if (action.Kind == RepairKind.ConvertHklmToBinary)
                {
                    using (RegistryKey key = hklm.OpenSubKey(LayoutSubKey, true))
                    {
                        if (key == null) return 5;
                        key.SetValue(ValueName, action.BinaryPayload, RegistryValueKind.Binary);
                    }
                    using (RegistryKey verify = hklm.OpenSubKey(LayoutSubKey, false))
                    {
                        if (verify == null || verify.GetValueKind(ValueName) != RegistryValueKind.Binary)
                        {
                            Console.WriteLine("[ERROR] Verification failed: value is not REG_BINARY after conversion.");
                            return 5;
                        }
                    }
                }
                else if (action.Kind == RepairKind.DeleteHkcu)
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UserLayoutSubKey, true))
                    {
                        if (key == null) return 5;
                        key.DeleteValue(ValueName, false);
                    }
                    using (RegistryKey verify = Registry.CurrentUser.OpenSubKey(UserLayoutSubKey, false))
                    {
                        if (verify != null && verify.GetValue(ValueName, null) != null)
                        {
                            Console.WriteLine("[ERROR] Verification failed: HKCU value still exists after delete.");
                            return 5;
                        }
                    }
                }
            }
            catch (SecurityException ex)
            {
                Console.WriteLine("[ERROR] Access denied: " + ex.Message);
                return 5;
            }
            catch (UnauthorizedAccessException ex)
            {
                Console.WriteLine("[ERROR] Access denied: " + ex.Message);
                return 5;
            }

            Console.WriteLine();
            Console.WriteLine("[SUCCESS] Registry updated and verified.");
            if (action.Kind != RepairKind.DeleteHkcu)
            {
                if (fastStartupOn)
                {
                    Console.WriteLine("[IMPORTANT] Fast Startup is enabled. Use RESTART (not Shut down) to apply changes.");
                }
                else
                {
                    Console.WriteLine("Restart Windows to apply the change.");
                }
                Console.WriteLine("Once your keyboard works normally, delete the backup .reg file so it is not re-imported.");
                Console.WriteLine();
                Console.Write("Restart Windows now? (y/N): ");
                string restartChoice = Console.ReadLine();
                if (string.Equals(restartChoice, "y", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(restartChoice, "yes", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        Process.Start("shutdown.exe", "/r /t 0");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("[ERROR] Could not trigger restart: " + ex.Message);
                        PauseIfInteractive();
                    }
                    return 0;
                }
            }
            PauseIfInteractive();
            return 0;
        }

        private static string ExportBackup(string fullKeyPath, string prefix)
        {
            string dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                dir = AppDomain.CurrentDomain.BaseDirectory;
            }
            string fileName = prefix + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".reg";
            string fullPath = Path.Combine(dir, fileName);

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = "reg.exe",
                Arguments = string.Format("export \"{0}\" \"{1}\" /y /reg:64", fullKeyPath, fullPath),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (Process proc = Process.Start(psi))
            {
                proc.WaitForExit();
                if (proc.ExitCode == 0 && File.Exists(fullPath))
                {
                    return fullPath;
                }
                string err = proc.StandardError.ReadToEnd();
                Console.WriteLine("[ERROR] reg export failed: " + err);
                return null;
            }
        }

        private static string[] ReadMultiOrSingleString(RegistryKey key, string valueName)
        {
            object val = key.GetValue(valueName, null);
            if (val == null) return new string[0];
            string[] arr = val as string[];
            if (arr != null)
            {
                List<string> list = new List<string>();
                foreach (string s in arr)
                {
                    if (!string.IsNullOrWhiteSpace(s))
                    {
                        list.Add(s.Trim());
                    }
                }
                return list.ToArray();
            }
            string single = Convert.ToString(val);
            return string.IsNullOrWhiteSpace(single) ? new string[0] : new string[] { single.Trim() };
        }

        private static byte[] TryGetNonStringBytes(object rawVal, RegistryValueKind kind)
        {
            try
            {
                if (kind == RegistryValueKind.DWord)
                {
                    return BitConverter.GetBytes(Convert.ToInt32(rawVal));
                }
                if (kind == RegistryValueKind.QWord)
                {
                    return BitConverter.GetBytes(Convert.ToInt64(rawVal));
                }
                if (rawVal is byte[])
                {
                    return (byte[])rawVal;
                }
            }
            catch { }
            return null;
        }

        private static string GetOsVersionInfo(RegistryKey hklm)
        {
            try
            {
                using (RegistryKey key = hklm.OpenSubKey(CurrentVersionSubKey, false))
                {
                    if (key == null) return "Unknown";
                    string displayVer = Convert.ToString(key.GetValue("DisplayVersion", ""));
                    string build = Convert.ToString(key.GetValue("CurrentBuild", ""));
                    string ubr = Convert.ToString(key.GetValue("UBR", ""));
                    string product = Convert.ToString(key.GetValue("ProductName", ""));
                    string buildFull = string.IsNullOrEmpty(ubr) ? build : build + "." + ubr;
                    return string.Format("Build {0} ({1}, registry ProductName: {2})", buildFull, displayVer, product);
                }
            }
            catch
            {
                return "Unknown";
            }
        }

        private static bool IsFastStartupEnabled(RegistryKey hklm)
        {
            try
            {
                using (RegistryKey key = hklm.OpenSubKey(PowerSubKey, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue("HiberbootEnabled", 0);
                    return Convert.ToInt32(val) == 1;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool IsAdministrator()
        {
            try
            {
                WindowsIdentity id = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(id);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        private static string GetKeyName(ushort sc)
        {
            string name;
            if (KeyNames.TryGetValue(sc, out name))
            {
                return name;
            }
            return "Unknown scan code";
        }

        private static string BytesToHex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes)
            {
                sb.AppendFormat("{0:X2}", b);
            }
            return sb.ToString();
        }

        private static void PauseIfInteractive()
        {
            if (!Console.IsInputRedirected)
            {
                Console.WriteLine();
                Console.Write("Press Enter to exit...");
                Console.ReadLine();
            }
        }
    }
}

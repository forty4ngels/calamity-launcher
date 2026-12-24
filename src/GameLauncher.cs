using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace ZodiarkLauncher
{
    internal sealed class LaunchException : Exception
    {
        public LaunchException(string message) : base(message) { }
    }

    /// <summary>
    /// Starts the user's own installed 1.23b ffxivgame.exe against a private lobby server.
    ///
    /// The game file on disk is never changed. The process is created suspended, two values are
    /// set in its memory, the optional CPU limit is applied, and only then is it allowed to run:
    ///   1. the lobby host name the client connects to (a 20-byte string, "lobby01.ffxiv.com");
    ///   2. the clock value used for the lobby handshake, which is fixed so that it agrees with
    ///      the SERVER_UTC value in the launch argument.
    /// Both places are checked first, so a different game version is refused instead of damaged.
    /// </summary>
    internal static class GameLauncher
    {
        public const string GameExeName = "ffxivgame.exe";
        public const string BootExeName = "ffxivboot.exe";
        public const int MaxLobbyHostLength = 19;        // 20 bytes including the terminator
        public const int CoreLimitThreshold = 16;        // the client fails with 16 or more usable cores

        // Addresses inside the 1.23b ffxivgame.exe (image base 0x400000, not relocatable).
        private const uint ImageBase = 0x00400000;
        private const uint LobbyHostRva = 0x00B90110;
        private const int LobbyHostSize = 0x14;
        private const string OriginalLobbyHost = "lobby01.ffxiv.com";
        private const uint HandshakeTimeRva = 0x009A15E3;   // a 5-byte "call time" instruction
        private const uint FixedTime = 0x50E0E812;          // replaced by "mov eax, FixedTime"
        private const uint ServerUtc = 1356916742;

        // At the start of WinMain the client calls SetProcessAffinityMask(GetCurrentProcess(), -1),
        // asking for every CPU. With 16 to 31 logical CPUs Windows refuses that mask, but with 32 or
        // more it succeeds and undoes the core limit, and the game can fail again. The 15 bytes of that
        // call are replaced by a 2-byte jump over them; the per-thread affinity call after it stays,
        // and Windows keeps it inside the process limit.
        private const uint AffinityResetRva = 0x00003698;
        private static readonly byte[] AffinityResetCode =
        {
            0x6A, 0xFF,                               // push -1
            0xFF, 0x15, 0xCC, 0xE1, 0xF3, 0x00,       // call [GetCurrentProcess]
            0x50,                                     // push eax
            0xFF, 0x15, 0xA8, 0xE1, 0xF3, 0x00        // call [SetProcessAffinityMask]
        };
        private static readonly byte[] AffinityResetSkip = { 0xEB, 0x0D };  // jmp +13, past the call

        public static string FindGameExe(string gameFolder)
        {
            if (string.IsNullOrWhiteSpace(gameFolder)) return null;
            try
            {
                string path = Path.Combine(gameFolder.Trim().Trim('"'), GameExeName);
                return File.Exists(path) ? path : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>
        /// True for a folder that holds the game, whether patched or not. A fresh installation
        /// from the disc has no ffxivgame.exe yet (the first game patch adds it), only the boot
        /// programs.
        /// </summary>
        public static bool IsGameFolder(string gameFolder)
        {
            if (FindGameExe(gameFolder) != null) return true;
            try
            {
                return !string.IsNullOrWhiteSpace(gameFolder) && File.Exists(Path.Combine(gameFolder.Trim().Trim('"'), BootExeName));
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        // The game's installer registers it under this uninstall key. On 64-bit Windows it lands in
        // the 32-bit view (WOW6432Node), so both views are read.
        private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{F2C4E6E0-EB78-4824-A212-6DF6AF0E8E82}";

        /// <summary>
        /// The game folder the game's own installer recorded in the registry, or null. The installer
        /// stores the parent folder (InstallLocation, e.g. ...\SquareEnix) and the product name
        /// (DisplayName, "FINAL FANTASY XIV"), which together name the game folder.
        /// </summary>
        public static string FindRegisteredGameFolder()
        {
            foreach (RegistryView view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                try
                {
                    using (RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                    using (RegistryKey key = root.OpenSubKey(UninstallKey))
                    {
                        if (key == null) continue;
                        string found = GameFolderFromInstallEntry(key.GetValue("InstallLocation") as string, key.GetValue("DisplayName") as string);
                        if (found != null) return found;
                    }
                }
                catch (Exception)
                {
                    // No access to the key: try the other view.
                }
            }
            return null;
        }

        /// <summary>
        /// The game folder named by an uninstall entry's InstallLocation and DisplayName, if it holds
        /// the game; otherwise null. Tries the two joined, then the usual folder name, then the
        /// location itself. Values that are not usable paths are skipped.
        /// </summary>
        internal static string GameFolderFromInstallEntry(string location, string displayName)
        {
            if (string.IsNullOrWhiteSpace(location)) return null;
            location = location.Trim().Trim('"').Trim();
            string[] names = { displayName, "FINAL FANTASY XIV", null };
            foreach (string name in names)
            {
                try
                {
                    string candidate = name == null ? location : string.IsNullOrWhiteSpace(name) ? null : Path.Combine(location, name.Trim());
                    if (candidate != null && IsGameFolder(candidate)) return Path.GetFullPath(candidate);
                }
                catch (Exception)
                {
                    // An invalid character or a path Windows cannot use: try the next one.
                }
            }
            return null;
        }

        /// <summary>Builds the "sqex0002..." launch argument for a session id.</summary>
        public static string BuildArgument(string sessionId, uint tickCount)
        {
            string plain = string.Format(" T ={0} /LANG =en-us /REGION =2 /SERVER_UTC ={1} /SESSION_ID ={2}", tickCount, ServerUtc, sessionId);
            byte[] data = new byte[Encoding.ASCII.GetByteCount(plain) + 1];      // with terminator
            Encoding.ASCII.GetBytes(plain, 0, plain.Length, data, 0);

            string key = (tickCount & 0xFFFF0000u).ToString("x8");
            new Blowfish(Encoding.ASCII.GetBytes(key)).EncipherLittleEndian(data);

            string encoded = Convert.ToBase64String(data).Replace('+', '-').Replace('/', '_');
            return "sqex0002" + encoded + KeyCheck[(int)((tickCount >> 16) & 15)] + "////";
        }

        // The client makes the key from its own tick count, and the key changes every 65.5 seconds. This
        // character tells it which key was used: when it does not fit the current one, the client takes the
        // key before. The table is the client's own. (With "!" it never looks back, and a start that
        // crossed a change of the key ended without a word.)
        private const string KeyCheck = "fX1pGtdS5CAP4_VL";

        /// <summary>
        /// What is wrong with a server address, or null when the client can use it: a host name or an
        /// IPv4 address of at most 19 characters, without http:// and without a port.
        /// </summary>
        public static string ServerAddressProblem(string address)
        {
            if (string.IsNullOrEmpty(address)) return "Enter the server address.";
            foreach (char c in address)
            {
                bool allowed = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '.' || c == '-' || c == '_';
                if (!allowed)
                    return c == ':' || c == '/'
                        ? "Enter the server address without http:// and without a port. A login page of its own goes under Advanced settings."
                        : "The server address contains a character that is not allowed.";
            }
            if (address.Length > MaxLobbyHostLength)
                return "The server address is too long: the game takes at most " + MaxLobbyHostLength + " characters. Use the server's IP address instead.";
            return null;
        }

        /// <summary>
        /// Starts the game. coreLimit is the number of logical CPUs the game may use
        /// (0 = no limit). Returns the process id.
        /// </summary>
        public static int Launch(string gameFolder, string lobbyHost, string sessionId, int coreLimit)
        {
            return Launch(gameFolder, lobbyHost, sessionId, coreLimit, false);
        }

        /// <summary>
        /// With checkOnly, everything is done except letting the game run: the process is created
        /// suspended, prepared, read back to confirm the values arrived, and then ended.
        /// </summary>
        public static int Launch(string gameFolder, string lobbyHost, string sessionId, int coreLimit, bool checkOnly)
        {
            string exe = FindGameExe(gameFolder);
            if (exe == null) throw new LaunchException(GameExeName + " was not found in the game folder.");
            string workingDirectory = Path.GetDirectoryName(exe);

            string problem = ServerAddressProblem(lobbyHost);
            if (problem != null) throw new LaunchException(problem);
            if (sessionId == null || sessionId.Length != 56) throw new LaunchException("The session id is not valid.");

            // In quotes: the client looks for its argument after the first space, so a folder name must not get in the way.
            string commandLine = "\"" + exe + "\" " + BuildArgument(sessionId, unchecked((uint)Environment.TickCount));

            STARTUPINFO startup = new STARTUPINFO();
            startup.cb = Marshal.SizeOf(typeof(STARTUPINFO));
            PROCESS_INFORMATION process;
            if (!CreateProcess(exe, new StringBuilder(commandLine), IntPtr.Zero, IntPtr.Zero, false, CREATE_SUSPENDED, IntPtr.Zero, workingDirectory, ref startup, out process))
            {
                int error = Marshal.GetLastWin32Error();
                if (error == ERROR_ELEVATION_REQUIRED)
                    throw new LaunchException("Windows wants administrator rights to start the game. Start the launcher with \"Run as administrator\".");
                if (error == ERROR_BAD_EXE_FORMAT)
                    throw new LaunchException(GameExeName + " is damaged: Windows cannot start it. Put the original 1.23b file back.");
                throw new LaunchException("Could not start the game: " + new Win32Exception(error).Message.Replace("%1", GameExeName));
            }

            try
            {
                // The affinity is set while the process is still suspended, so it is already in
                // place when the game counts its cores.
                if (coreLimit > 0)
                {
                    UIntPtr processMask, systemMask;
                    if (!GetProcessAffinityMask(process.hProcess, out processMask, out systemMask))
                        throw new LaunchException("Could not read the CPU affinity: " + LastError());
                    ulong mask = LowestBits(processMask.ToUInt64(), coreLimit);
                    if (mask != 0 && !SetProcessAffinityMask(process.hProcess, new UIntPtr(mask)))
                        throw new LaunchException("Could not limit the CPU cores: " + LastError());
                }

                // Check that this really is the 1.23b client before touching anything.
                byte[] host = Read(process.hProcess, ImageBase + LobbyHostRva, LobbyHostSize);
                byte[] expectedHost = Encoding.ASCII.GetBytes(OriginalLobbyHost + "\0");
                byte[] call = Read(process.hProcess, ImageBase + HandshakeTimeRva, 5);
                bool hostOk = true;
                for (int i = 0; i < expectedHost.Length; i++) hostOk &= host[i] == expectedHost[i];
                if (!hostOk || call[0] != 0xE8)
                    throw new LaunchException("This " + GameExeName + " is not the 1.23b client this launcher supports (the expected data was not found). Nothing was changed.");

                byte[] newHost = new byte[LobbyHostSize];
                Encoding.ASCII.GetBytes(lobbyHost, 0, lobbyHost.Length, newHost, 0);
                Write(process.hProcess, ImageBase + LobbyHostRva, newHost);

                // Keep the core limit: skip the client's own "use every CPU" call. Only done when a
                // limit is set and the call is exactly where 1.23b has it; otherwise left as it is.
                bool skipAffinityReset = false;
                if (coreLimit > 0)
                {
                    byte[] code = Read(process.hProcess, ImageBase + AffinityResetRva, AffinityResetCode.Length);
                    skipAffinityReset = SameBytes(code, AffinityResetCode);
                    if (skipAffinityReset)
                    {
                        Write(process.hProcess, ImageBase + AffinityResetRva, AffinityResetSkip);
                        FlushInstructionCache(process.hProcess, new IntPtr(ImageBase + AffinityResetRva), new UIntPtr((uint)AffinityResetSkip.Length));
                    }
                }

                byte[] movEax = new byte[5];
                movEax[0] = 0xB8;
                Buffer.BlockCopy(BitConverter.GetBytes(FixedTime), 0, movEax, 1, 4);
                Write(process.hProcess, ImageBase + HandshakeTimeRva, movEax);
                FlushInstructionCache(process.hProcess, new IntPtr(ImageBase + HandshakeTimeRva), new UIntPtr(5));

                if (checkOnly)
                {
                    byte[] hostNow = Read(process.hProcess, ImageBase + LobbyHostRva, LobbyHostSize);
                    byte[] codeNow = Read(process.hProcess, ImageBase + HandshakeTimeRva, 5);
                    bool same = true;
                    for (int i = 0; i < newHost.Length; i++) same &= hostNow[i] == newHost[i];
                    for (int i = 0; i < movEax.Length; i++) same &= codeNow[i] == movEax[i];
                    UIntPtr nowMask, sysMask;
                    GetProcessAffinityMask(process.hProcess, out nowMask, out sysMask);
                    if (coreLimit > 0) same &= CountBits(nowMask.ToUInt64()) <= coreLimit;
                    if (coreLimit > 0)
                        same &= skipAffinityReset && SameBytes(Read(process.hProcess, ImageBase + AffinityResetRva, AffinityResetSkip.Length), AffinityResetSkip);
                    TerminateProcess(process.hProcess, 0);
                    if (!same) throw new LaunchException("The values did not arrive in the game's memory.");
                }
                else if (ResumeThread(process.hThread) == 0xFFFFFFFF)
                    throw new LaunchException("Could not resume the game: " + LastError());
            }
            catch
            {
                TerminateProcess(process.hProcess, 1);
                throw;
            }
            finally
            {
                CloseHandle(process.hThread);
                CloseHandle(process.hProcess);
            }
            return process.dwProcessId;
        }

        /// <summary>Keeps the lowest "count" set bits of a mask.</summary>
        internal static ulong LowestBits(ulong mask, int count)
        {
            ulong result = 0;
            for (int bit = 0; bit < 64 && count > 0; bit++)
            {
                ulong b = 1UL << bit;
                if ((mask & b) != 0)
                {
                    result |= b;
                    count--;
                }
            }
            return result;
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static int CountBits(ulong mask)
        {
            int count = 0;
            for (; mask != 0; mask &= mask - 1) count++;
            return count;
        }

        private static string LastError()
        {
            return new Win32Exception(Marshal.GetLastWin32Error()).Message;
        }

        private static byte[] Read(IntPtr process, uint address, int size)
        {
            byte[] buffer = new byte[size];
            UIntPtr read;
            if (!ReadProcessMemory(process, new IntPtr(address), buffer, new UIntPtr((uint)size), out read) || read.ToUInt32() != size)
                throw new LaunchException("Could not read the game's memory: " + LastError());
            return buffer;
        }

        private static void Write(IntPtr process, uint address, byte[] data)
        {
            IntPtr target = new IntPtr(address);
            UIntPtr size = new UIntPtr((uint)data.Length);
            uint oldProtect;
            if (!VirtualProtectEx(process, target, size, PAGE_EXECUTE_READWRITE, out oldProtect))
                throw new LaunchException("Could not unlock the game's memory: " + LastError());
            UIntPtr written;
            if (!WriteProcessMemory(process, target, data, size, out written) || written.ToUInt32() != data.Length)
                throw new LaunchException("Could not write the game's memory: " + LastError());
            uint ignored;
            VirtualProtectEx(process, target, size, oldProtect, out ignored);
        }

        private const uint CREATE_SUSPENDED = 0x00000004;
        private const uint PAGE_EXECUTE_READWRITE = 0x40;
        private const int ERROR_BAD_EXE_FORMAT = 193;
        private const int ERROR_ELEVATION_REQUIRED = 740;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb;
            public string lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcess(string applicationName, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes,
            bool inheritHandles, uint creationFlags, IntPtr environment, string currentDirectory, ref STARTUPINFO startupInfo, out PROCESS_INFORMATION processInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(IntPtr process, IntPtr baseAddress, [Out] byte[] buffer, UIntPtr size, out UIntPtr read);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteProcessMemory(IntPtr process, IntPtr baseAddress, byte[] buffer, UIntPtr size, out UIntPtr written);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualProtectEx(IntPtr process, IntPtr address, UIntPtr size, uint newProtect, out uint oldProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FlushInstructionCache(IntPtr process, IntPtr baseAddress, UIntPtr size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessAffinityMask(IntPtr process, out UIntPtr processMask, out UIntPtr systemMask);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessAffinityMask(IntPtr process, UIntPtr mask);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint ResumeThread(IntPtr thread);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(IntPtr process, uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}

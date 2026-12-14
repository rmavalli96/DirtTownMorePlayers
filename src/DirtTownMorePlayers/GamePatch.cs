using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace DirtTownMorePlayers
{
    internal enum PatchState
    {
        NotRunning,
        NoAccess,
        WrongVersion,
        Ready
    }

    internal enum RainMode
    {
        Normal,
        Off,
        On,
        Unavailable
    }

    internal sealed class GamePatch : IDisposable
    {
        internal sealed class Site
        {
            public string Name { get; }
            public long Rva { get; }
            public byte?[] Pattern { get; }
            public int ValueAt { get; }
            public int Bias { get; }

            public Site(string name, long rva, byte?[] pattern, int valueAt, int bias)
            {
                Name = name;
                Rva = rva;
                Pattern = pattern;
                ValueAt = valueAt;
                Bias = bias;
            }
        }

        internal sealed class Section
        {
            public string Name { get; }
            public long Rva { get; }
            public int Size { get; }
            public int RawAt { get; }
            public int RawSize { get; }

            public Section(string name, long rva, int size, int rawAt, int rawSize)
            {
                Name = name;
                Rva = rva;
                Size = size;
                RawAt = rawAt;
                RawSize = rawSize;
            }
        }

        internal sealed class RainSites
        {
            public long StepWeatherRva { get; }
            public long[] CallRvas { get; }
            public long CaveRva { get; }
            public byte PadByte { get; }

            public RainSites(long stepWeatherRva, long[] callRvas, long caveRva, byte padByte = 0x00)
            {
                StepWeatherRva = stepWeatherRva;
                CallRvas = callRvas;
                CaveRva = caveRva;
                PadByte = padByte;
            }
        }

        internal const int Normal = 4;
        internal const int Min = 2;
        internal const int Max = 8;
        internal const string ProcessName = "dirttown";
        private const string RefusalLog = "net: a joiner is turned away, the session holds %d players";
        private const string WelcomeLog = "net: the host's welcome gives player %u, and a session holds %d: its game is modified";
        private const string RosterLog = "net: the host's roster names player %u, and a session holds %d: its game is modified, %zu past the walkers left out";
        private const string FullText = "the game is full: ";
        private const string WeatherLog = "season: %s turns %s at tick %d for %d tick(s), rain %.1f mm/h, snow %.2f m/h";
        private const int RainStubLen = 24;
        private const int RainCallOffset = 4;
        private const int RainMovOffset = 9;
        private const int RainImmOffset = 15;
        private const int RainEpilogueOffset = 19;
        private const int CallRel32Len = 5;
        private const uint RainOffFloatBits = 0x00000000u;
        private const uint RainOnFloatBits = 0x41200000u;
        private static readonly byte[] RainStubPrologue = { 0x48, 0x83, 0xEC, 0x28 };
        private static readonly byte[] RainStubMovPrefix = { 0xC7, 0x83, 0x50, 0x08, 0x00, 0x00 };
        private static readonly byte[] RainStubEpilogue = { 0x48, 0x83, 0xC4, 0x28, 0xC3 };
        private static readonly byte[] KnownRainPrologue = { 0x48, 0x81, 0xEC, 0xB8, 0x00, 0x00, 0x00 };
        private static readonly RainSites KnownRain20261210 = new RainSites(
            0xC728E0,
            new long[] { 0xEE859A, 0xEEC1DD },
            0x1BACE40,
            0x00);

        // Steam build 27345207 (Dirt Town 0.2.0, 3c3449b46d64), released 2026-12-13.
        private static readonly RainSites KnownRain20261213 = new RainSites(
            0xCDAC60,
            new long[] { 0xF5189A, 0xF554DD },
            0x1C25C00,
            0x00);

        private static readonly Site[] Known20261213 = new[]
        {
            new Site("cap", 0xBC567E, new byte?[] { 0x41, 0x83, 0xFA, null, 0x7E, 0x09, 0x40, 0x84, 0xF6, 0x0F, 0x85, 0x3F, 0x53, 0x00, 0x00 }, 3, -1),
            new Site("log", 0xBCA9CC, new byte?[] { 0xBA, null, 0x00, 0x00, 0x00, 0x48, 0x8D, 0x0D, 0x30, 0x20, 0x14, 0x01 }, 1, 0),
            new Site("text", 0xBCA9F5, new byte?[] { 0xBA, null, 0x00, 0x00, 0x00, 0x48, 0x89, 0xF9, 0xE8, 0x0E, 0x56, 0xCB, 0xFF }, 1, 0),
            new Site("welcome_cap", 0xBA1AB0, new byte?[] { 0x83, 0xF8, null, 0x0F, 0x87, 0x8B, 0x02, 0x00, 0x00 }, 2, -2),
            new Site("welcome_log", 0xBA1D44, new byte?[] { 0x41, 0xB8, null, 0x00, 0x00, 0x00, 0x44, 0x89, 0xCA, 0x48, 0x8D, 0x0D, 0x84, 0xA1, 0x16, 0x01 }, 2, 0),
            new Site("roster_cap", 0xBC4CE5, new byte?[] { 0x41, 0x83, 0xFC, null, 0x76, 0x15 }, 3, -1),
            new Site("roster_log", 0xBC4CEB, new byte?[] { 0x41, 0xB8, null, 0x00, 0x00, 0x00, 0x44, 0x89, 0xE2, 0x48, 0x8D, 0x0D, 0x95, 0x80, 0x14, 0x01 }, 2, 0)
        };

        private static readonly Site[] Known20261210 = new[]
        {
            new Site("cap", 0xB51108, new byte?[] { 0x41, 0x83, 0xF8, null, 0x0F, 0x8F, 0x3A, 0x57, 0x00, 0x00 }, 3, -1),
            new Site("log", 0xB5684C, new byte?[] { 0xBA, null, 0x00, 0x00, 0x00, 0x48, 0x8D, 0x0D, 0x00, 0x44, 0x13, 0x01 }, 1, 0),
            new Site("text", 0xB56866, new byte?[] { 0xC7, 0x46, 0x08, 0xFF, 0xFF, 0xFF, 0xFF, 0xBA, null, 0x00, 0x00, 0x00 }, 8, 0),
            new Site("welcome_cap", 0xB2EE8E, new byte?[] { 0x83, 0xF8, null, 0x0F, 0x87, 0x81, 0x03, 0x00, 0x00 }, 2, -2),
            new Site("welcome_log", 0xB2F218, new byte?[] { 0x41, 0xB8, null, 0x00, 0x00, 0x00, 0x89, 0xF2, 0x48, 0x8D, 0x0D, 0xA9, 0xAE, 0x15, 0x01 }, 2, 0),
            new Site("roster_cap", 0xB51A87, new byte?[] { 0x41, 0x83, 0xFC, null, 0x76, 0x15 }, 3, -1),
            new Site("roster_log", 0xB51A8D, new byte?[] { 0x41, 0xB8, null, 0x00, 0x00, 0x00, 0x44, 0x89, 0xE2, 0x48, 0x8D, 0x0D, 0x63, 0x94, 0x13, 0x01 }, 2, 0)
        };

        private static readonly Site[] Known010 = new[]
        {
            new Site("cap", 0xB53D8B, new byte?[] { 0x41, 0x83, 0xF8, null, 0x0F, 0x8F, 0xED, 0x1C, 0x00, 0x00 }, 3, -1),
            new Site("log", 0xB55A82, new byte?[] { 0xBA, null, 0x00, 0x00, 0x00, 0x48, 0x8D, 0x0D, 0x4A, 0xDC, 0x07, 0x01 }, 1, 0),
            new Site("text", 0xB55A98, new byte?[] { 0xC7, 0x43, 0x08, 0xFF, 0xFF, 0xFF, 0xFF, 0xBA, null, 0x00, 0x00, 0x00 }, 8, 0)
        };

        private Process proc;
        private IntPtr handle;
        private long exeBase;
        private Site[] sites;
        private string how = "-";
        private RainSites rainSites;
        private string rainHow = "-";

        public int Pid => proc != null ? proc.Id : 0;
        public int CurrentMax { get; private set; }
        public RainMode CurrentRain { get; private set; } = RainMode.Unavailable;

        public PatchState Refresh()
        {
            if (proc != null)
            {
                bool exited;
                try { exited = proc.HasExited; }
                catch { exited = true; }
                if (exited) Detach();
            }

            if (proc == null)
            {
                var procs = Process.GetProcessesByName(ProcessName);
                if (procs.Length == 0)
                {
                    CurrentMax = 0;
                    CurrentRain = RainMode.Unavailable;
                    return PatchState.NotRunning;
                }

                var p = procs[0];
                foreach (var extra in procs.Skip(1))
                    extra.Dispose();

                const uint access = 0x0438; // PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION
                var h = Native.OpenProcess(access, false, p.Id);
                if (h == IntPtr.Zero)
                {
                    p.Dispose();
                    return PatchState.NoAccess;
                }

                long baseAddr;
                try
                {
                    baseAddr = p.MainModule.BaseAddress.ToInt64();
                }
                catch
                {
                    Native.CloseHandle(h);
                    p.Dispose();
                    return PatchState.NoAccess;
                }

                proc = p;
                handle = h;
                exeBase = baseAddr;
                sites = Find((rva, len) => ReadBytes(exeBase + rva, len), out how);
                rainSites = FindRain((rva, len) => ReadBytes(exeBase + rva, len), out rainHow);
            }

            CurrentRain = ReadRainMode(rainSites, (rva, len) => ReadBytes(exeBase + rva, len));

            var vals = sites != null ? ReadValues(sites, (rva, len) => ReadBytes(exeBase + rva, len)) : null;
            if (vals == null)
            {
                CurrentMax = 0;
                return PatchState.WrongVersion;
            }

            CurrentMax = EffectiveMax(sites, vals);
            return PatchState.Ready;
        }

        internal static int EffectiveMax(Site[] list, int[] vals)
        {
            int min = int.MaxValue;
            for (int i = 0; i < list.Length; i++)
            {
                int eff = vals[i] - list[i].Bias;
                if (eff < min) min = eff;
            }
            return min;
        }

        internal static int[] ReadValues(Site[] list, Func<long, int, byte[]> readRva)
        {
            var vals = new int[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                var s = list[i];
                var buf = readRva(s.Rva, s.Pattern.Length);
                if (buf == null || buf.Length < s.Pattern.Length) return null;
                for (int j = 0; j < s.Pattern.Length; j++)
                {
                    if (s.Pattern[j].HasValue && buf[j] != s.Pattern[j].Value)
                        return null;
                }
                vals[i] = buf[s.ValueAt];
                int eff = vals[i] - s.Bias;
                if (eff < 1 || eff > 127) return null;
            }

            return vals;
        }

        internal static Site[] Find(Func<long, int, byte[]> readRva, out string how, bool forceLocate = false)
        {
            if (!forceLocate)
            {
                if (ReadValues(Known20261213, readRva) != null)
                {
                    how = "2026-12-13";
                    return Known20261213;
                }

                if (ReadValues(Known20261210, readRva) != null)
                {
                    how = "2026-12-10";
                    return Known20261210;
                }

                if (ReadValues(Known010, readRva) != null)
                {
                    how = "0.1.0";
                    return Known010;
                }
            }

            var located = Locate(readRva);
            how = located == null ? "not found" : "found by search";
            return located;
        }

        private static Site[] Locate(Func<long, int, byte[]> readRva)
        {
            var secs = Sections(readRva);
            if (secs == null) return null;
            var textSec = secs.FirstOrDefault(s => s.Name == ".text");
            var rdataSec = secs.FirstOrDefault(s => s.Name == ".rdata");
            if (textSec == null || rdataSec == null) return null;

            var code = readRva(textSec.Rva, textSec.Size);
            var rdata = readRva(rdataSec.Rva, rdataSec.Size);
            if (code == null || rdata == null) return null;

            // Host sites: cap, log, text
            int strOff = IndexOf(rdata, Encoding.ASCII.GetBytes(RefusalLog + "\0"));
            if (strOff < 0) return null;
            long strRva = rdataSec.Rva + strOff;

            int logAt = -1;
            for (int i = 0; i + 12 <= code.Length; i++)
            {
                if (code[i] == 0xBA &&
                    code[i + 2] == 0x00 && code[i + 3] == 0x00 && code[i + 4] == 0x00 &&
                    code[i + 5] == 0x48 && code[i + 6] == 0x8D && code[i + 7] == 0x0D)
                {
                    long target = textSec.Rva + i + 12 + BitConverter.ToInt32(code, i + 8);
                    if (target == strRva)
                    {
                        if (logAt >= 0) return null;
                        logAt = i;
                    }
                }
            }
            if (logAt < 0) return null;

            // "text": the count shown in "the game is full: N players are in".
            // Up to 2026-12-10:  mov dword [reg+8], -1 ; mov edx, N
            // 2026-12-13:        mov edx, N ; mov rcx, reg ; call fullText
            Site textSite = null;
            for (int i = logAt + 12; i < logAt + 96 && i + 12 <= code.Length; i++)
            {
                if (code[i] == 0xC7 &&
                    (code[i + 1] & 0xF8) == 0x40 &&
                    code[i + 2] == 0x08 &&
                    code[i + 3] == 0xFF && code[i + 4] == 0xFF && code[i + 5] == 0xFF && code[i + 6] == 0xFF &&
                    code[i + 7] == 0xBA &&
                    code[i + 9] == 0x00 && code[i + 10] == 0x00 && code[i + 11] == 0x00)
                {
                    if (textSite != null) return null;
                    textSite = MakeSite("text", textSec.Rva, code, i, 12, 8, 0);
                }
            }
            if (textSite == null)
            {
                int fullStrOff = IndexOf(rdata, Encoding.ASCII.GetBytes(FullText + "\0"));
                if (fullStrOff < 0) return null;
                long fullStrRva = rdataSec.Rva + fullStrOff;

                for (int i = logAt + 12; i < logAt + 96 && i + 13 <= code.Length; i++)
                {
                    // BA imm8 00 00 00 | 48 89 (11 src 001) | E8 rel32
                    if (code[i] == 0xBA && code[i + 2] == 0x00 && code[i + 3] == 0x00 && code[i + 4] == 0x00 &&
                        code[i + 5] == 0x48 && code[i + 6] == 0x89 && (code[i + 7] & 0xC7) == 0xC1 &&
                        code[i + 8] == 0xE8)
                    {
                        long callee = textSec.Rva + i + 13 + BitConverter.ToInt32(code, i + 9);
                        if (!FunctionReferences(code, textSec.Rva, callee, 0x400, fullStrRva)) continue;
                        if (textSite != null) return null;
                        textSite = MakeSite("text", textSec.Rva, code, i, 13, 1, 0);
                    }
                }
            }
            if (textSite == null) return null;

            // "cap": the host refuses a joiner's slot past N-1.
            // Up to 2026-12-10:  cmp r, N-1 ; jg log
            // 2026-12-13:        cmp r, N-1 ; jle short ok ; test r8, r8 ; jne log
            Site capSite = null;
            for (int i = 4; i + 6 <= code.Length; i++)
            {
                if (code[i] != 0x0F || (code[i + 1] != 0x8F && code[i + 1] != 0x85)) continue;
                int target = i + 6 + BitConverter.ToInt32(code, i + 2);
                if (target != logAt) continue;

                Site found = null;
                if (code[i + 1] == 0x8F)
                {
                    if (code[i - 3] == 0x83 && (code[i - 2] & 0xF8) == 0xF8)
                    {
                        int at = code[i - 4] == 0x41 ? i - 4 : i - 3;
                        found = MakeSite("cap", textSec.Rva, code, at, (i + 6) - at, (i - 1) - at, -1);
                    }
                }
                else
                {
                    // test r8, r8 is 84 /r (2 bytes) or 40|41..47 84 /r (3 bytes); the jle must skip just past this jne.
                    bool isTest = code[i - 2] == 0x84 && (code[i - 1] & 0xC0) == 0xC0;
                    int testLen = !isTest ? 0 : (code[i - 3] & 0xF0) == 0x40 ? 3 : 2;
                    int jle = i - testLen - 2;
                    if (testLen > 0 && jle >= 4 && code[jle] == 0x7E && jle + 2 + (sbyte)code[jle + 1] == i + 6 &&
                        code[jle - 3] == 0x83 && (code[jle - 2] & 0xF8) == 0xF8)
                    {
                        int at = code[jle - 4] == 0x41 ? jle - 4 : jle - 3;
                        found = MakeSite("cap", textSec.Rva, code, at, (i + 6) - at, (jle - 1) - at, -1);
                    }
                }

                if (found == null) continue;
                if (capSite != null) return null;
                capSite = found;
            }
            if (capSite == null) return null;

            var hostSites = new[]
            {
                capSite,
                MakeSite("log", textSec.Rva, code, logAt, 12, 1, 0),
                textSite
            };

            // Client sites (introduced in 2026-12-10 build)
            int welcomeStrOff = IndexOf(rdata, Encoding.ASCII.GetBytes(WelcomeLog + "\0"));
            if (welcomeStrOff < 0)
                return hostSites; // Legacy pre-2026-12-10 build

            long welcomeStrRva = rdataSec.Rva + welcomeStrOff;
            int wLeaAt = FindUniqueLeaRcx(code, textSec.Rva, welcomeStrRva);
            if (wLeaAt < 0) return null;

            int wMovAt = FindUniqueMovR8Imm8(code, Math.Max(0, wLeaAt - 16), wLeaAt);
            if (wMovAt < 0) return null;
            var welcomeLogSite = MakeSite("welcome_log", textSec.Rva, code, wMovAt, (wLeaAt + 7) - wMovAt, 2, 0);

            int wJaAt = -1;
            for (int i = 6; i + 6 <= code.Length; i++)
            {
                if (code[i] == 0x0F && code[i + 1] == 0x87)
                {
                    int target = i + 6 + BitConverter.ToInt32(code, i + 2);
                    if (target >= wMovAt - 8 && target <= wLeaAt)
                    {
                        if (wJaAt >= 0) return null;
                        wJaAt = i;
                    }
                }
            }
            if (wJaAt < 6 ||
                code[wJaAt - 6] != 0x8D || (code[wJaAt - 5] & 0xC0) != 0x40 || code[wJaAt - 4] != 0xFF ||
                code[wJaAt - 3] != 0x83 || (code[wJaAt - 2] & 0xF8) != 0xF8)
                return null;

            int wCmpAt = wJaAt - 3;
            var welcomeCapSite = MakeSite("welcome_cap", textSec.Rva, code, wCmpAt, (wJaAt + 6) - wCmpAt, 2, -2);

            int rosterStrOff = IndexOf(rdata, Encoding.ASCII.GetBytes(RosterLog + "\0"));
            if (rosterStrOff < 0) return null;
            long rosterStrRva = rdataSec.Rva + rosterStrOff;

            int rLeaAt = FindUniqueLeaRcx(code, textSec.Rva, rosterStrRva);
            if (rLeaAt < 0) return null;

            int rMovAt = FindUniqueMovR8Imm8(code, Math.Max(0, rLeaAt - 20), rLeaAt);
            if (rMovAt < 0) return null;
            var rosterLogSite = MakeSite("roster_log", textSec.Rva, code, rMovAt, (rLeaAt + 7) - rMovAt, 2, 0);

            int rCapAt = -1;
            int rCapLen = 0;
            int rCapValAt = 0;
            for (int i = Math.Max(1, rMovAt - 16); i + 5 <= rMovAt; i++)
            {
                if (code[i] == 0x83 && (code[i + 1] & 0xF8) == 0xF8 && code[i + 3] == 0x76)
                {
                    int jbeTarget = i + 5 + (sbyte)code[i + 4];
                    if (jbeTarget > rLeaAt)
                    {
                        if (rCapAt >= 0) return null;
                        bool hasRex = code[i - 1] == 0x41;
                        rCapAt = hasRex ? i - 1 : i;
                        rCapLen = (i + 5) - rCapAt;
                        rCapValAt = (i + 2) - rCapAt;
                    }
                }
            }
            if (rCapAt < 0) return null;
            var rosterCapSite = MakeSite("roster_cap", textSec.Rva, code, rCapAt, rCapLen, rCapValAt, -1);

            return new[]
            {
                hostSites[0],
                hostSites[1],
                hostSites[2],
                welcomeCapSite,
                welcomeLogSite,
                rosterCapSite,
                rosterLogSite
            };
        }

        // True if some RIP-relative LEA in [funcRva, funcRva + span) loads targetRva.
        private static bool FunctionReferences(byte[] code, long textRva, long funcRva, int span, long targetRva)
        {
            long start = funcRva - textRva;
            if (start < 0 || start >= code.Length) return false;
            long end = Math.Min(code.Length - 7, start + span);
            for (long i = start; i < end; i++)
            {
                // REX.W or REX.WR, 8D, modrm with mod=00 rm=101 (RIP-relative)
                if ((code[i] == 0x48 || code[i] == 0x4C) && code[i + 1] == 0x8D && (code[i + 2] & 0xC7) == 0x05)
                {
                    if (textRva + i + 7 + BitConverter.ToInt32(code, (int)i + 3) == targetRva)
                        return true;
                }
            }
            return false;
        }

        private static int FindUniqueLeaRcx(byte[] code, long textRva, long targetRva)
        {
            int hit = -1;
            for (int i = 0; i + 7 <= code.Length; i++)
            {
                if (code[i] == 0x48 && code[i + 1] == 0x8D && code[i + 2] == 0x0D)
                {
                    long target = textRva + i + 7 + BitConverter.ToInt32(code, i + 3);
                    if (target == targetRva)
                    {
                        if (hit >= 0) return -1;
                        hit = i;
                    }
                }
            }
            return hit;
        }

        private static int FindUniqueMovR8Imm8(byte[] code, int start, int end)
        {
            int hit = -1;
            for (int i = start; i + 6 <= end; i++)
            {
                if (code[i] == 0x41 && code[i + 1] == 0xB8 &&
                    code[i + 3] == 0x00 && code[i + 4] == 0x00 && code[i + 5] == 0x00)
                {
                    if (hit >= 0) return -1;
                    hit = i;
                }
            }
            return hit;
        }

        internal static RainSites FindRain(Func<long, int, byte[]> readRva, out string how, bool forceLocate = false)
        {
            if (!forceLocate)
            {
                foreach (var known in new[] { Tuple.Create("2026-12-13", KnownRain20261213), Tuple.Create("2026-12-10", KnownRain20261210) })
                {
                    var prologue = readRva(known.Item2.StepWeatherRva, KnownRainPrologue.Length);
                    if (BytesEqual(prologue, 0, KnownRainPrologue) &&
                        ReadRainMode(known.Item2, readRva) != RainMode.Unavailable)
                    {
                        how = known.Item1;
                        return known.Item2;
                    }
                }
            }

            var located = LocateRain(readRva);
            how = located == null ? "not found" : "found by search";
            return located;
        }

        internal static RainSites LocateRain(Func<long, int, byte[]> readRva)
        {
            var secs = Sections(readRva);
            if (secs == null) return null;
            var textSec = secs.FirstOrDefault(s => s.Name == ".text");
            var rdataSec = secs.FirstOrDefault(s => s.Name == ".rdata");
            var pdataSec = secs.FirstOrDefault(s => s.Name == ".pdata");
            if (textSec == null || rdataSec == null || pdataSec == null) return null;

            var code = readRva(textSec.Rva, textSec.Size);
            var rdata = readRva(rdataSec.Rva, rdataSec.Size);
            var pdata = readRva(pdataSec.Rva, pdataSec.Size);
            if (code == null || rdata == null || pdata == null) return null;

            int strOff = IndexOf(rdata, Encoding.ASCII.GetBytes(WeatherLog + "\0"));
            if (strOff < 0) return null;
            long strRva = rdataSec.Rva + strOff;

            int leaOff = FindUniqueLeaRcx(code, textSec.Rva, strRva);
            if (leaOff < 0) return null;

            long stepWeatherRva = FindPdataFunctionStart(pdata, textSec.Rva + leaOff);
            if (stepWeatherRva < 0) return null;

            long textEnd = textSec.Rva + textSec.Size;
            long caveRva = (textEnd + 15L) & ~15L;
            // The loader maps .text up to the next section, so even when the file has no tail padding
            // (2026-12-13: VirtualSize == SizeOfRawData) the rest of the last page is zeroed and executable.
            if (caveRva + RainStubLen > MappedEnd(secs, textSec)) return null;

            var cave = readRva(caveRva, RainStubLen);
            if (cave == null || cave.Length < RainStubLen) return null;
            bool allZero = cave.All(b => b == 0x00);
            bool allCc = !allZero && cave.All(b => b == 0xCC);
            bool caveIsPad = allZero || allCc;
            bool caveIsStub = !caveIsPad && ReadStubMode(cave, caveRva, stepWeatherRva) != RainMode.Unavailable;
            if (!caveIsPad && !caveIsStub) return null;

            byte padByte = allCc ? (byte)0xCC : (byte)0x00;

            var callRvas = new List<long>();
            for (int i = 0; i + CallRel32Len <= code.Length; i++)
            {
                if (code[i] == 0xE8)
                {
                    long target = textSec.Rva + i + CallRel32Len + BitConverter.ToInt32(code, i + 1);
                    if (target == stepWeatherRva || (caveIsStub && target == caveRva))
                        callRvas.Add(textSec.Rva + i);
                }
            }
            if (callRvas.Count == 0 || callRvas.Count > 16) return null;

            var rain = new RainSites(stepWeatherRva, callRvas.ToArray(), caveRva, padByte);
            return ReadRainMode(rain, readRva) != RainMode.Unavailable ? rain : null;
        }

        // End of a section's memory mapping: the next section's start, or its size rounded up to a page.
        private static long MappedEnd(List<Section> secs, Section sec)
        {
            long next = secs.Where(s => s.Rva > sec.Rva).Select(s => s.Rva).DefaultIfEmpty(long.MaxValue).Min();
            long paged = (sec.Rva + Math.Max(sec.Size, sec.RawSize) + 0xFFFL) & ~0xFFFL;
            return Math.Min(next, paged);
        }

        private static long FindPdataFunctionStart(byte[] pdata, long rva)
        {
            long hit = -1;
            for (int i = 0; i + 12 <= pdata.Length; i += 12)
            {
                uint begin = BitConverter.ToUInt32(pdata, i);
                uint end = BitConverter.ToUInt32(pdata, i + 4);
                if (rva >= begin && rva < end)
                {
                    if (hit >= 0) return -1;
                    hit = begin;
                }
            }
            return hit;
        }

        internal static RainMode ReadRainMode(RainSites rain, Func<long, int, byte[]> readRva)
        {
            if (rain == null || rain.CallRvas == null || rain.CallRvas.Length == 0)
                return RainMode.Unavailable;

            var cave = readRva(rain.CaveRva, RainStubLen);
            if (cave == null || cave.Length < RainStubLen)
                return RainMode.Unavailable;

            long expectedTarget = -1;
            foreach (var callRva in rain.CallRvas)
            {
                var callBuf = readRva(callRva, CallRel32Len);
                if (callBuf == null || callBuf.Length < CallRel32Len || callBuf[0] != 0xE8)
                    return RainMode.Unavailable;

                long target = callRva + CallRel32Len + BitConverter.ToInt32(callBuf, 1);
                if (expectedTarget < 0)
                    expectedTarget = target;
                else if (expectedTarget != target)
                    return RainMode.Unavailable;
            }

            if (expectedTarget == rain.StepWeatherRva)
            {
                bool allZero = cave.All(b => b == 0x00);
                bool allCc = !allZero && cave.All(b => b == 0xCC);
                return (allZero || allCc) ? RainMode.Normal : RainMode.Unavailable;
            }

            if (expectedTarget == rain.CaveRva)
                return ReadStubMode(cave, rain.CaveRva, rain.StepWeatherRva);

            return RainMode.Unavailable;
        }

        private static RainMode ReadStubMode(byte[] cave, long caveRva, long stepWeatherRva)
        {
            if (cave == null || cave.Length < RainStubLen)
                return RainMode.Unavailable;

            if (!BytesEqual(cave, 0, RainStubPrologue) || cave[RainCallOffset] != 0xE8)
                return RainMode.Unavailable;

            long stepTarget = caveRva + RainCallOffset + CallRel32Len + BitConverter.ToInt32(cave, RainCallOffset + 1);
            if (stepTarget != stepWeatherRva)
                return RainMode.Unavailable;

            if (!BytesEqual(cave, RainMovOffset, RainStubMovPrefix) || !BytesEqual(cave, RainEpilogueOffset, RainStubEpilogue))
                return RainMode.Unavailable;

            uint bits = BitConverter.ToUInt32(cave, RainImmOffset);
            if (bits == RainOffFloatBits) return RainMode.Off;
            if (bits == RainOnFloatBits) return RainMode.On;
            return RainMode.Unavailable;
        }

        private static bool BytesEqual(byte[] buf, int offset, byte[] expected)
        {
            if (buf == null || offset < 0 || offset + expected.Length > buf.Length)
                return false;
            for (int i = 0; i < expected.Length; i++)
            {
                if (buf[offset + i] != expected[i])
                    return false;
            }
            return true;
        }

        private static byte[] BuildCallBytes(long fromRva, long targetRva)
        {
            var buf = new byte[CallRel32Len];
            buf[0] = 0xE8;
            Buffer.BlockCopy(BitConverter.GetBytes(checked((int)(targetRva - (fromRva + CallRel32Len)))), 0, buf, 1, 4);
            return buf;
        }

        private static byte[] BuildRainStub(RainSites rain, uint floatBits)
        {
            var stub = new byte[RainStubLen];
            Buffer.BlockCopy(RainStubPrologue, 0, stub, 0, RainStubPrologue.Length);
            Buffer.BlockCopy(BuildCallBytes(rain.CaveRva + RainCallOffset, rain.StepWeatherRva), 0, stub, RainCallOffset, CallRel32Len);
            Buffer.BlockCopy(RainStubMovPrefix, 0, stub, RainMovOffset, RainStubMovPrefix.Length);
            Buffer.BlockCopy(BitConverter.GetBytes(floatBits), 0, stub, RainImmOffset, 4);
            Buffer.BlockCopy(RainStubEpilogue, 0, stub, RainEpilogueOffset, RainStubEpilogue.Length);
            return stub;
        }

        internal static bool TryParseRainMode(string value, out RainMode mode)
        {
            switch ((value ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "normal":
                    mode = RainMode.Normal;
                    return true;
                case "off":
                    mode = RainMode.Off;
                    return true;
                case "on":
                    mode = RainMode.On;
                    return true;
                default:
                    mode = RainMode.Unavailable;
                    return false;
            }
        }

        private static string FormatRain(RainSites rain, RainMode mode, string how)
        {
            string label = mode.ToString().ToLowerInvariant();
            if (rain == null) return "rain " + label;
            return string.Format(
                "rain {0} ({1}: step@{2:X}, calls={3}, cave@{4:X})",
                label,
                how,
                rain.StepWeatherRva,
                string.Join("/", rain.CallRvas.Select(c => c.ToString("X"))),
                rain.CaveRva);
        }

        private static Site MakeSite(string name, long textRva, byte[] code, int at, int len, int valueAt, int bias)
        {
            var pat = new byte?[len];
            for (int i = 0; i < len; i++)
                pat[i] = i == valueAt ? (byte?)null : code[at + i];
            return new Site(name, textRva + at, pat, valueAt, bias);
        }

        private static List<Section> Sections(Func<long, int, byte[]> readRva)
        {
            var dos = readRva(0, 64);
            if (dos == null || dos[0] != (byte)'M' || dos[1] != (byte)'Z') return null;
            int peOff = BitConverter.ToInt32(dos, 60);
            var pe = readRva(peOff, 24);
            if (pe == null || BitConverter.ToUInt32(pe, 0) != 0x00004550) return null;
            ushort numSec = BitConverter.ToUInt16(pe, 6);
            ushort optSize = BitConverter.ToUInt16(pe, 20);
            var tbl = readRva(peOff + 24 + optSize, numSec * 40);
            if (tbl == null) return null;

            var list = new List<Section>();
            for (int i = 0; i < numSec; i++)
            {
                int o = i * 40;
                string name = Encoding.ASCII.GetString(tbl, o, 8).TrimEnd('\0');
                long rva = BitConverter.ToUInt32(tbl, o + 12);
                int vsize = BitConverter.ToInt32(tbl, o + 8);
                int rawAt = BitConverter.ToInt32(tbl, o + 20);
                int rawSize = BitConverter.ToInt32(tbl, o + 16);
                list.Add(new Section(name, rva, vsize, rawAt, rawSize));
            }
            return list;
        }

        private static int IndexOf(byte[] hay, byte[] needle)
        {
            for (int i = 0; i + needle.Length <= hay.Length; i++)
            {
                int j = 0;
                while (j < needle.Length && hay[i + j] == needle[j]) j++;
                if (j == needle.Length) return i;
            }
            return -1;
        }

        public static string ScanFile(string path, bool forceLocate = false)
        {
            var file = File.ReadAllBytes(path);
            byte[] Slice(long at, int len)
            {
                if (at < 0 || at + len > file.Length) return null;
                var b = new byte[len];
                Buffer.BlockCopy(file, (int)at, b, 0, len);
                return b;
            }

            var secs = Sections(Slice);
            if (secs == null) return "not an exe";
            long headerEnd = secs.Where(s => s.RawAt > 0).Select(s => (long)s.RawAt).DefaultIfEmpty(0).Min();

            byte[] ReadRva(long rva, int len)
            {
                if (rva >= 0 && rva < headerEnd) return Slice(rva, len);
                foreach (var s in secs)
                {
                    // Model the loader: raw bytes, then zeros up to the end of the section's mapping.
                    if (s.RawAt > 0 && rva >= s.Rva && rva + len <= MappedEnd(secs, s))
                    {
                        var b = new byte[len];
                        long rel = rva - s.Rva;
                        int avail = (int)Math.Max(0, Math.Min(len, s.RawSize - rel));
                        if (avail > 0)
                            Buffer.BlockCopy(file, s.RawAt + (int)rel, b, 0, Math.Min(avail, file.Length - (s.RawAt + (int)rel)));
                        return b;
                    }
                }
                return null;
            }

            var found = Find(ReadRva, out var findHow, forceLocate);
            var rain = FindRain(ReadRva, out var rHow, forceLocate);
            var rainState = ReadRainMode(rain, ReadRva);
            string rainPart = FormatRain(rain, rainState, rHow);

            if (found == null) return "not found: this build isn't supported | " + rainPart;
            var vals = ReadValues(found, ReadRva);
            if (vals == null) return "not found: this build isn't supported | " + rainPart;
            return $"{findHow}: {string.Join(", ", found.Select((s, i) => $"{s.Name}@{s.Rva:X}={vals[i]}({vals[i] - s.Bias})"))}  -> {EffectiveMax(found, vals)} players | {rainPart}";
        }

        internal static ValueTuple<bool, string> ApplySites(
            Site[] targetSites,
            int players,
            Func<long, int, byte[]> readRva,
            Func<long, byte, bool> writeByte)
        {
            if (players < Min || players > Max)
                return ValueTuple.Create(false, string.Format("Pick {0} to {1} players.", Min, Max));

            foreach (var s in targetSites)
            {
                int raw = players + s.Bias;
                if (raw < 0 || raw > 255)
                    return ValueTuple.Create(false, "Value out of byte range (" + s.Name + ").");
                if (!writeByte(s.Rva + s.ValueAt, (byte)raw))
                    return ValueTuple.Create(false, "Writing to the game failed (" + s.Name + ").");
            }

            var verify = ReadValues(targetSites, readRva);
            if (verify == null)
                return ValueTuple.Create(false, "The change didn't stick.");

            for (int i = 0; i < targetSites.Length; i++)
            {
                if (verify[i] != players + targetSites[i].Bias)
                    return ValueTuple.Create(false, "The change didn't stick.");
            }

            return ValueTuple.Create(true, players == Normal
                ? "Back to the normal 4 players."
                : string.Format("Session now allows {0} players.", players));
        }

        public ValueTuple<bool, string> Apply(int players)
        {
            if (players < Min || players > Max)
                return ValueTuple.Create(false, string.Format("Pick {0} to {1} players.", Min, Max));

            if (Refresh() != PatchState.Ready)
                return ValueTuple.Create(false, "Dirt Town isn't running, or this version isn't supported.");

            var result = ApplySites(
                sites,
                players,
                (rva, len) => ReadBytes(exeBase + rva, len),
                (rva, value) =>
                {
                    var addr = (IntPtr)(exeBase + rva);
                    var data = new[] { value };
                    return Native.WriteProcessMemory(handle, addr, data, (IntPtr)1, out var written) && written == (IntPtr)1;
                });

            Refresh();
            return result;
        }

        internal static ValueTuple<bool, string> ApplyRainSites(
            RainSites rain,
            RainMode mode,
            Func<long, int, byte[]> readRva,
            Func<long, byte[], bool> writeBytes)
        {
            if (mode != RainMode.Normal && mode != RainMode.Off && mode != RainMode.On)
                return ValueTuple.Create(false, "Pick normal, off, or on for rain.");

            if (rain == null || ReadRainMode(rain, readRva) == RainMode.Unavailable)
                return ValueTuple.Create(false, "Rain control isn't available on this Dirt Town version.");

            if (mode == RainMode.Normal)
            {
                foreach (var callRva in rain.CallRvas)
                {
                    if (!writeBytes(callRva, BuildCallBytes(callRva, rain.StepWeatherRva)))
                        return ValueTuple.Create(false, "Restoring rain call sites failed.");
                }

                var clear = new byte[RainStubLen];
                if (rain.PadByte != 0)
                {
                    for (int i = 0; i < clear.Length; i++)
                        clear[i] = rain.PadByte;
                }
                if (!writeBytes(rain.CaveRva, clear))
                    return ValueTuple.Create(false, "Clearing rain hook failed.");
            }
            else
            {
                uint bits = mode == RainMode.Off ? RainOffFloatBits : RainOnFloatBits;
                if (!writeBytes(rain.CaveRva, BuildRainStub(rain, bits)))
                    return ValueTuple.Create(false, "Writing rain hook failed.");

                foreach (var callRva in rain.CallRvas)
                {
                    if (!writeBytes(callRva, BuildCallBytes(callRva, rain.CaveRva)))
                        return ValueTuple.Create(false, "Redirecting rain call sites failed.");
                }
            }

            if (ReadRainMode(rain, readRva) != mode)
                return ValueTuple.Create(false, "The rain change didn't stick.");

            if (mode == RainMode.Off)
                return ValueTuple.Create(true, "Rain is now permanently off (0.0 mm/h).");
            if (mode == RainMode.On)
                return ValueTuple.Create(true, "Rain is now permanently on (10.0 mm/h).");
            return ValueTuple.Create(true, "Rain is back to normal.");
        }

        public ValueTuple<bool, string> ApplyRain(RainMode mode)
        {
            if (mode != RainMode.Normal && mode != RainMode.Off && mode != RainMode.On)
                return ValueTuple.Create(false, "Pick normal, off, or on for rain.");

            var st = Refresh();
            if (st == PatchState.NotRunning || st == PatchState.NoAccess)
                return ValueTuple.Create(false, "Dirt Town isn't running, or can't be reached.");

            var result = ApplyRainSites(
                rainSites,
                mode,
                (rva, len) => ReadBytes(exeBase + rva, len),
                WriteBytes);

            Refresh();
            return result;
        }

        public string Describe()
        {
            if (proc == null) return "-";
            string playerDesc = sites == null
                ? how
                : how + ": " + string.Join(", ", sites.Select(s =>
                {
                    var buf = ReadBytes(exeBase + s.Rva, s.Pattern.Length);
                    if (buf == null) return s.Name + "=unreadable";
                    int raw = buf[s.ValueAt];
                    return string.Format("{0}@{1:X}={2}({3})", s.Name, s.Rva, raw, raw - s.Bias);
                }));
            return playerDesc + " | " + FormatRain(rainSites, CurrentRain, rainHow);
        }

        private bool WriteBytes(long rva, byte[] data)
        {
            return Native.WriteProcessMemory(handle, (IntPtr)(exeBase + rva), data, (IntPtr)data.Length, out var written)
                && written == (IntPtr)data.Length;
        }

        private byte[] ReadBytes(long addr, int len)
        {
            var buf = new byte[len];
            if (!Native.ReadProcessMemory(handle, (IntPtr)addr, buf, (IntPtr)len, out var read) || read != (IntPtr)len)
                return null;
            return buf;
        }

        private void Detach()
        {
            if (handle != IntPtr.Zero) Native.CloseHandle(handle);
            handle = IntPtr.Zero;
            proc?.Dispose();
            proc = null;
            sites = null;
            how = "-";
            rainSites = null;
            rainHow = "-";
            CurrentMax = 0;
            CurrentRain = RainMode.Unavailable;
        }

        public void Dispose() => Detach();
    }
}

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

        internal const int Normal = 4;
        internal const int Min = 2;
        internal const int Max = 8;
        internal const string ProcessName = "dirttown";
        private const string RefusalLog = "net: a joiner is turned away, the session holds %d players";
        private const string WelcomeLog = "net: the host's welcome gives player %u, and a session holds %d: its game is modified";
        private const string RosterLog = "net: the host's roster names player %u, and a session holds %d: its game is modified, %zu past the walkers left out";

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

        public int Pid => proc != null ? proc.Id : 0;
        public int CurrentMax { get; private set; }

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
            }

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

            int textAt = -1;
            for (int i = logAt + 12; i < logAt + 96 && i + 12 <= code.Length; i++)
            {
                if (code[i] == 0xC7 &&
                    (code[i + 1] & 0xF8) == 0x40 &&
                    code[i + 2] == 0x08 &&
                    code[i + 3] == 0xFF && code[i + 4] == 0xFF && code[i + 5] == 0xFF && code[i + 6] == 0xFF &&
                    code[i + 7] == 0xBA &&
                    code[i + 9] == 0x00 && code[i + 10] == 0x00 && code[i + 11] == 0x00)
                {
                    if (textAt >= 0) return null;
                    textAt = i;
                }
            }
            if (textAt < 0) return null;

            int jgAt = -1;
            for (int i = 4; i + 6 <= code.Length; i++)
            {
                if (code[i] == 0x0F && code[i + 1] == 0x8F)
                {
                    int target = i + 6 + BitConverter.ToInt32(code, i + 2);
                    if (target == logAt)
                    {
                        if (jgAt >= 0) return null;
                        jgAt = i;
                    }
                }
            }
            if (jgAt < 0 || code[jgAt - 3] != 0x83 || (code[jgAt - 2] & 0xF8) != 0xF8)
                return null;

            int capAt = code[jgAt - 4] == 0x41 ? jgAt - 4 : jgAt - 3;

            var hostSites = new[]
            {
                MakeSite("cap", textSec.Rva, code, capAt, (jgAt + 6) - capAt, (jgAt - 1) - capAt, -1),
                MakeSite("log", textSec.Rva, code, logAt, 12, 1, 0),
                MakeSite("text", textSec.Rva, code, textAt, 12, 8, 0)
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
                    if (rva >= s.Rva && rva < s.Rva + s.Size)
                    {
                        int off = s.RawAt + (int)(rva - s.Rva);
                        int avail = Math.Min(len, s.RawAt + s.RawSize - off);
                        if (avail <= 0) return null;
                        var b = new byte[len];
                        Buffer.BlockCopy(file, off, b, 0, Math.Min(avail, file.Length - off));
                        return b;
                    }
                }
                return null;
            }

            var found = Find(ReadRva, out var findHow, forceLocate);
            if (found == null) return "not found: this build isn't supported";
            var vals = ReadValues(found, ReadRva);
            if (vals == null) return "not found: this build isn't supported";
            return $"{findHow}: {string.Join(", ", found.Select((s, i) => $"{s.Name}@{s.Rva:X}={vals[i]}({vals[i] - s.Bias})"))}  -> {EffectiveMax(found, vals)} players";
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

        public string Describe()
        {
            if (proc == null) return "-";
            if (sites == null) return how;
            return how + ": " + string.Join(", ", sites.Select(s =>
            {
                var buf = ReadBytes(exeBase + s.Rva, s.Pattern.Length);
                if (buf == null) return s.Name + "=unreadable";
                int raw = buf[s.ValueAt];
                return string.Format("{0}@{1:X}={2}({3})", s.Name, s.Rva, raw, raw - s.Bias);
            }));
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
            CurrentMax = 0;
        }

        public void Dispose() => Detach();
    }
}

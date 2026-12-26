using System.Runtime.InteropServices;

namespace MaxaPCStatus.Core;

/// <summary>Само процесорът и паметта: най-лекото мерене. Процесорът е средното от предишното питане насам.</summary>
public sealed class LoadMeter
{
    [StructLayout(LayoutKind.Sequential)]
    struct MemStatus { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, Ext; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemStatus m);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    (long Idle, long Total) _was;

    /// <summary>Първия път процесорът е null: няма с какво да се сравни.</summary>
    public (double? Cpu, double? Memory) Read()
    {
        var m = new MemStatus { Length = (uint)Marshal.SizeOf<MemStatus>() };
        double? memory = GlobalMemoryStatusEx(ref m) && m.TotalPhys > 0 ? 100.0 * (m.TotalPhys - m.AvailPhys) / m.TotalPhys : null;
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) return (null, memory);
        long total = kernel + user, span = total - _was.Total;
        double? cpu = _was.Total == 0 || span <= 0 ? null : Math.Clamp(100.0 * (span - (idle - _was.Idle)) / span, 0, 100);
        _was = (idle, total);
        return (cpu, memory);
    }
}

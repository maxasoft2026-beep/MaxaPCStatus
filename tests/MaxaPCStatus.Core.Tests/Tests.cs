using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using MaxaPCStatus.Core;
using Xunit;

public class EvaluatorTests
{
    static readonly Readings Normal = new()
    {
        Cpu = 20, Threads = 8, MemTotal = 1000, MemUsed = 500, Disks = [new("A", 0, 1, "SSD")],
        Drives = [new("C:", "", 1000, 400, false)], NetBitsPerSecond = 10, NetLinkBits = 100, NetConnected = true,
    };
    static Snapshot Run(Readings r) => Evaluator.Build(r, []);
    static Ring Get(Snapshot s, string id) => s.Rings.Single(r => r.Id == id);

    [Theory]
    [InlineData(@"\Device\HarddiskVolume8", true)]
    [InlineData(@"\Device\HarddiskDmVolumes\PcDg0\Volume1", true)]
    [InlineData(@"\Device\Volume{042dcf0d-1a8b-3c45-87b7-1a3469d2a54b}", false)]
    [InlineData(@"\Device\VeraCryptVolumeX", false)]
    [InlineData("", false)]
    public void DynamicDisksAreRealDrives(string target, bool real) => Assert.Equal(real, Sensors.IsWindowsVolume(target));

    [Fact] public void NoProblemsButUnknownIsReported()
    {
        var s = Run(Normal);
        Assert.Empty(s.Problems);
        Assert.Equal(["gpu", "cpuTemp", "fans", "raid"], s.Unknown);
        Assert.Equal(RingState.Unknown, Get(s, "raid").State);
        Assert.Equal("cannotCheck", Get(s, "gpu").Sub.Key);
    }

    [Fact] public void HighLoadIsHotNotBroken()
    {
        var s = Run(TestScenarios.Apply(Normal, "load"));
        Assert.Empty(s.Problems);
        Assert.Equal(RingState.Hot, Get(s, "cpu").State);
        Assert.Equal(RingState.Hot, Get(s, "mem").State);
    }

    [Theory]
    [InlineData("split", "raid", "p.raidSplit")] [InlineData("lost", "raid", "p.raidLost")]
    [InlineData("raid", "raid", "p.raid")] [InlineData("diskBad", "disk", "p.diskBad")] [InlineData("fan", "cpu", "p.fan")]
    [InlineData("temp", "cpu", "p.temp")] [InlineData("diskFull", "disk", "p.diskFull")] [InlineData("diskTemp", "disk", "p.diskTemp")]
    public void ScenarioBreaksItsRing(string scenario, string ring, string key)
    {
        var s = Run(TestScenarios.Apply(Normal, scenario));
        Assert.Equal(key, Assert.Single(s.Problems).Key);
        Assert.Equal(RingState.Broken, Get(s, ring).State);
        Assert.Single(s.Rings, r => r.State == RingState.Broken);
    }

    [Fact] public void MostSeriousIsFirst()
    {
        var s = Run(TestScenarios.Apply(Normal, "many"));
        Assert.Equal(["p.diskBad", "p.raid", "p.fan"], s.Problems.Select(p => p.Key));
    }

    [Theory]
    [InlineData("Google Drive", @"\Device\Volume{042dcf0d}", "cloud")]
    [InlineData("MEGA", @"\Device\Volume{1}", "cloud")]
    [InlineData("Omega", @"\Device\VeraCryptVolumeX", "virtual")]
    [InlineData("", @"\Device\HarddiskVolume9", "virtual")]
    [InlineData("Google Drive", @"\??\C:\Work", "link")]
    public void CloudIsKnownByItsName(string label, string target, string kind) => Assert.Equal(kind, Sensors.VirtualKind(label, target));

    [Fact] public void VirtualFullDriveIsIgnored() =>
        Assert.Empty(Run(Normal with { Drives = [new("V:", "", 100, 0, true), new("C:", "", 100, 50, false)] }).Problems);

    [Fact] public void UnknownDiskHealthIsNotHealthy() =>
        Assert.Contains("diskHealth", Run(Normal with { Disks = [new("A", 5, 1, "")] }).Unknown);

    [Fact] public void GpuByProcessTakesTheBusiestEngine()
    {
        var r = GpuCounter.ByProcess([
            ("pid_10_luid_0x0_0x1_phys_0_eng_0_engtype_3D", 30), ("pid_10_luid_0x0_0x1_phys_0_eng_5_engtype_VideoDecode", 45),
            ("pid_20_luid_0x0_0x1_phys_0_eng_0_engtype_3D", 0), ("pid_30_luid_0x0_0x1_phys_0_eng_0_engtype_3D", 130), ("_Total", 99), ("pid_x_luid", 9)]);
        Assert.Equal(new() { [10] = 45, [30] = 100 }, r);
    }

    [Fact] public void GpuSumsProcessesPerEngine() =>
        Assert.Equal(50, GpuCounter.Busiest([
            ("pid_1_luid_0x0_0x1_phys_0_eng_0_engtype_3D", 20), ("pid_2_luid_0x0_0x1_phys_0_eng_0_engtype_3D", 30),
            ("pid_1_luid_0x0_0x1_phys_0_eng_1_engtype_Copy", 40)]));

    static GpuAdapter Card(long id, string name, uint vendor, uint device, long memory, int year = 2024) => new(id, name, vendor, device, memory, "PCI", new DateTime(year, 1, 1));
    static readonly GpuAdapter Hd3000 = Card(0xA37E, "Intel(R) HD Graphics 3000", 0x8086, 0x0116, 64L << 20, 2016), Gt540 = Card(0xBB59, "NVIDIA GeForce GT 540M", 0x10DE, 0x0DF4, 2L << 30, 2017);
    static HardwareReading Hw(int service, params GpuTemp[] t) => new(service, true, 50, 54, [], [], null, t);
    static readonly Dictionary<long, GpuUse> OnlyNvidia = new() { [0xBB59] = new(0, new Dictionary<int, double>()) };

    [Fact] public void CountersAreSplitByCard()
    {
        var r = GpuCounter.ByCard([("pid_1_luid_0x00000000_0x0000BB59_phys_0_eng_0_engtype_3D", 20), ("pid_1_luid_0x00000001_0x0000A37E_phys_0_eng_0_engtype_3D", 70), ("junk", 5)]);
        Assert.Equal([0xBB59L, 0x10000A37EL], r.Keys.Order());
        Assert.Equal(20, r[0xBB59].Load);
        Assert.Equal(70, r[0x10000A37E].Processes[1]);
    }

    [Fact] public void CardMissingFromWindowsIsUnknownNotZero()
    {
        var c = GpuCards.Build([Gt540, Hd3000], OnlyNvidia, null, Hw(2), _ => false);
        Assert.Equal(0, c[0].Load);
        Assert.Null(c[0].Advice);
        Assert.Null(c[1].Load);
        Assert.Equal("service", c[1].Advice);
        Assert.Null(GpuCards.Load(c)); // свободната NVIDIA не значи, че и другата е свободна
    }

    [Fact] public void ServiceFillsTheMissingCard()
    {
        var c = GpuCards.Build([Gt540, Hd3000], OnlyNvidia, new Dictionary<long, GpuUse> { [0xA37E] = new(26, new Dictionary<int, double> { [7] = 26 }) }, Hw(3, new GpuTemp("NVIDIA GeForce GT 540M", 54)), a => a == Gt540);
        Assert.True(c[0].Asleep);
        Assert.Equal(54, c[0].Temp);
        Assert.Null(c[1].Temp);
        Assert.Equal(26, GpuCards.Load(c));
        var r = GpuCards.WithPrograms(Normal with { Gpus = c }, [new("Google Chrome", "chrome.exe", 7, 1, 0, 0, 0, false)]);
        Assert.Equal(new GpuProgram("Google Chrome", 26, "chrome.exe"), Assert.Single(r.Gpus[1].Programs));
    }

    [Fact] public void TraceWithoutTheCardYetStaysUnknown() =>
        Assert.Null(GpuCards.Build([Hd3000], new Dictionary<long, GpuUse>(), new Dictionary<long, GpuUse>(), Hw(3), _ => false)[0].Load);

    [Theory]
    [InlineData(0x8086u, 0x0116u, 2016, 3, "old")] [InlineData(0x8086u, 0x0166u, 2013, 3, "old")] [InlineData(0x8086u, 0x3E92u, 2014, 3, "update")]
    [InlineData(0x10DEu, 0x1F91u, 2024, 3, "check")] [InlineData(0x10DEu, 0x1F91u, 2024, 2, "service")] [InlineData(0x1414u, 0u, 2006, 3, "basic")]
    public void AdviceFitsTheCard(uint vendor, uint device, int year, int service, string advice) =>
        Assert.Equal(advice, GpuCards.Advice(Card(1, "X", vendor, device, 0, year), false, false, service));

    [Fact] public void RingShowsLoadAndTemperatureOfTheSameCard()
    {
        GpuCard intel = new("1", "Intel", "intel", true, 40, null, null, 0, false, null, null), nvidia = new("2", "NVIDIA", "nvidia", false, 0, 58, null, 0, false, null, null);
        var r = Normal with { Gpu = 40, GpuTemp = 58, Gpus = [intel, nvidia] };
        Assert.Equal("sub.gpu", Get(Run(r), "gpu").Sub.Key); // 58 °C са на другата карта
        Assert.Equal("sub.temp", Get(Run(r with { Gpu = 70, Gpus = [intel, nvidia with { Load = 70 }] }), "gpu").Sub.Key);
    }

    [Fact] public void FoundCardIsNotListedAsImpossibleToCheck()
    {
        var s = Run(TestScenarios.Apply(Normal, "gpuOld"));
        Assert.DoesNotContain("gpu", s.Unknown);
        Assert.Equal("sub.temp", Get(s, "gpu").Sub.Key);
        Assert.Null(Get(s, "gpu").Value);
    }

    [Fact] public void BusyTimeDoesNotCountOverlapTwice()
    {
        var b = new GpuBusy();
        b.Card(1, 0xA37E); b.Device(10, 1, 7); b.Device(11, 1, 8); b.Context(100, 10, 0); b.Context(110, 11, 0); b.Context(101, 10, 1);
        b.Start(100, 1, 0); b.Start(110, 2, 50); b.Stop(100, 1, 100); b.Stop(110, 2, 300); // втората чака първата: 100 + 200
        b.Start(101, 3, 0); b.Stop(101, 3, 100); // друга част на картата върви едновременно
        b.Stop(999, 9, 500);
        var c = Assert.Single(b.Take(1000));
        Assert.Equal((0xA37EL, 30.0), (c.Luid, c.Load));
        Assert.Equal(new() { [7] = 10, [8] = 20 }, c.Processes);
        Assert.Equal(0, Assert.Single(b.Take(1000)).Load);
    }

    static NetDrive Net(string path, long total, long free, string state = "on") => new(path, "", NetDisks.HostOf(path), state, total, free, 5, false);

    [Theory]
    [InlineData(@"\\NAS\Снимки\", @"\\NAS\Снимки")] [InlineData("//nas/a/b", @"\\nas\a\b")] [InlineData("smb://nas/a", @"\\nas\a")] [InlineData(@"\\192.168.1.5\Public", @"\\192.168.1.5\Public")]
    [InlineData(@"\\NAS", null)] [InlineData(@"C:\x", null)] [InlineData(@"\\NAS\..", null)] [InlineData(@"\\?\C:\x", null)] [InlineData("", null)]
    public void NetworkFolderAddressIsCleaned(string text, string? path) => Assert.Equal(path, NetDisks.Clean(text));

    [Fact] public void SameNetworkDiskWarnsOnceAndAMissingOneDoesNot()
    {
        long tb = 1_000_000_000_000;
        var r = Normal with { NetDrives = [Net(@"\\nas\a", tb, 9_000_000_000), Net(@"\\NAS\b", tb, 9_100_000_000), Net(@"\\nas\c", tb, 500_000_000_000), Net(@"\\pc\d", 0, 0, "off")] };
        var p = Assert.Single(Evaluator.FindProblems(r), p => p.Key.StartsWith("p.net"));
        Assert.True(p.Notice);
        Assert.Equal(@"\\nas\a, \\NAS\b", p.Args!["d"]);
    }

    [Fact] public void EveryNasSpeaksItsOwnWay()
    {
        var s = Nas.FromSynology("n", new() { ["2.0"] = "Drive 1", ["3.0"] = "WD", ["5.0"] = 1L, ["6.0"] = 38L, ["2.1"] = "Drive 2", ["3.1"] = "WD", ["5.1"] = 5L, ["6.1"] = 0L }, new() { ["2.0"] = "Volume 1", ["3.0"] = 11L });
        Assert.Equal([new NasDisk("Drive 1", "WD", 38, 0), new("Drive 2", "WD", null, 2)], s.Disks);
        Assert.Equal(1, s.Raids[0].Health);
        var q = Nas.FromQnap("n", new() { ["2.1"] = "HDD1", ["3.1"] = "35 C/95 F", ["4.1"] = 0L, ["5.1"] = "WD", ["7.1"] = "GOOD", ["2.2"] = "HDD2", ["4.2"] = -5L }, new() { ["2.1"] = "Volume", ["6.1"] = "Ready" });
        Assert.Equal(new NasDisk("HDD1", "WD", 35, 0), Assert.Single(q.Disks));
        Assert.Equal(0, q.Raids[0].Health);
        var old = Nas.FromAsustor("n", new() { ["2.1"] = "Disk 1", ["3.1"] = "WD", ["5.1"] = "Healthy", ["6.1"] = 41L, ["7.1"] = 1863L }, []);
        var now = Nas.FromAsustor("n", new() { ["2.1"] = "Disk 1", ["3.1"] = "WD", ["5.1"] = "Good", ["6.1"] = "Risky", ["7.1"] = 41L, ["8.1"] = 1863L }, new() { ["2.1"] = "Volume 1", ["3.1"] = "Raid1", ["4.1"] = "degraded" });
        Assert.Equal(new NasDisk("Disk 1", "WD", 41, 0), old.Disks[0]);
        Assert.Equal(new NasDisk("Disk 1", "WD", 41, 1), now.Disks[0]);
        Assert.Equal(new NasRaid("Volume 1", "Raid1", 1), now.Raids[0]);
    }

    /// <summary>Отговор с една стойност; питането носи същия номер.</summary>
    static byte[] SnmpAnswer(byte id, params byte[] value) { byte[] row = [6, 7, 0x2B, 6, 1, 2, 1, 1, 1, .. value]; byte[] list = [0x30, (byte)(row.Length + 2), 0x30, (byte)row.Length, .. row]; byte[] pdu = [2, 1, id, 2, 1, 0, 2, 1, 0, .. list]; byte[] all = [2, 1, 1, 4, 1, 120, 0xA2, (byte)pdu.Length, .. pdu]; return [0x30, (byte)all.Length, .. all]; }

    [Fact] public void SnmpReadsAnswersAndDropsBrokenOnes()
    {
        Assert.Equal("302902010104067075626C6963A51C020412345678020100020114300E300C06082B060102010101000500", Convert.ToHexString(Snmp.Request(0x12345678, "public", "1.3.6.1.2.1.1.1.0")));
        Assert.Equal(("1.3.6.1.2.1.1.1", (object?)-5L), Assert.Single(Snmp.Response(SnmpAnswer(9, 2, 1, 0xFB), 9)!));
        Assert.Equal("ok", Snmp.Response(SnmpAnswer(9, 4, 2, 111, 107), 9)![0].Value);
        Assert.Null(Snmp.Response(SnmpAnswer(9, 2, 1, 5), 8)); // чужд отговор
        var good = SnmpAnswer(9, 4, 2, 111, 107);
        for (int i = 0; i < good.Length; i++) { Assert.Null(Snmp.Response(good[..i], 9)); var bad = (byte[])good.Clone(); bad[i] ^= 0xFF; Snmp.Response(bad, 9); }
    }

    /// <summary>Истински разговор по мрежата с измислен ASUSTOR, който дава по една стойност на въпрос.</summary>
    [Fact] public async Task NasIsReadOverTheNetwork()
    {
        (string Oid, object Value)[] tree = [("1.3.6.1.2.1.1.1.0", "NAS"), ("1.3.6.1.4.1.44738.4.1.1.2.1", "Disk 1"), ("1.3.6.1.4.1.44738.4.1.1.3.1", "TEST"), ("1.3.6.1.4.1.44738.4.1.1.5.1", "Good"), ("1.3.6.1.4.1.44738.4.1.1.6.1", "Healthy"), ("1.3.6.1.4.1.44738.4.1.1.7.1", 36L), ("1.3.6.1.4.1.44738.5.1.1.2.1", "Volume 1"), ("1.3.6.1.4.1.44738.5.1.1.4.1", "healthy")];
        static byte[] T(int tag, byte[] b) => b.Length < 128 ? [(byte)tag, (byte)b.Length, .. b] : [(byte)tag, 0x81, (byte)b.Length, .. b];
        static byte[] Part(string oid) { var q = Snmp.Request(1, "x", oid); int i = q.Length - 2; int at = Array.LastIndexOf(q, (byte)6, i - 1); while (at + 2 + q[at + 1] != i) at = Array.LastIndexOf(q, (byte)6, at - 1); return q[at..i]; }
        using var nas = new System.Net.Sockets.UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 0));
        using var stop = new CancellationTokenSource(50_000);
        var parts = tree.Select(t => (Oid: Part(t.Oid), t.Value)).ToList();
        _ = Task.Run(async () =>
        {
            while (true)
            {
                var q = await nas.ReceiveAsync(stop.Token);
                var d = q.Buffer;
                if (!System.Text.Encoding.ASCII.GetString(d).Contains("taen")) continue; // грешна дума: мълчи като истински
                int pdu = Array.IndexOf(d, (byte)0xA5); byte[] id = d[(pdu + 2)..(pdu + 4 + d[pdu + 3])];
                string asked = tree.Select(t => t.Oid).Concat(["1.3.6.1.2.1.1", "1.3.6.1.4.1.6574.2.1.1", "1.3.6.1.4.1.24681.1.2.11.1", "1.3.6.1.4.1.44738.4.1.1", "1.3.6.1.4.1.44738.5.1.1"]).First(o => d.AsSpan().EndsWith((byte[])[.. Part(o), 5, 0]));
                static long[] N(string o) => [.. o.Split('.').Select(long.Parse)];
                int next = Array.FindIndex(tree, t => N(t.Oid).AsSpan().SequenceCompareTo(N(asked)) > 0);
                byte[] row = next < 0 ? [.. Part(asked), 0x82, 0] : [.. parts[next].Oid, .. parts[next].Value is long l ? T(2, [(byte)l]) : T(4, System.Text.Encoding.ASCII.GetBytes((string)parts[next].Value))];
                if (asked.Contains(".44738.5.")) await Task.Delay(3000, stop.Token); // истински AS1002T: 3,5–4 секунди
                await nas.SendAsync(T(0x30, [2, 1, 1, .. T(4, "taen"u8.ToArray()), .. T(0xA2, [.. id, 2, 1, 0, 2, 1, 0, .. T(0x30, T(0x30, row))])]), q.RemoteEndPoint, stop.Token);
            }
        });
        int port = ((System.Net.IPEndPoint)nas.Client.LocalEndPoint!).Port;
        var n = await Nas.ReadAsync("127.0.0.1", "taen", stop.Token, port);
        Assert.Equal(("on", "ASUSTOR"), (n.State, n.Vendor));
        Assert.Equal(new NasDisk("Disk 1", "TEST", 36, 0), Assert.Single(n.Disks));
        Assert.Equal(0, Assert.Single(n.Raids).Health);
        Assert.Equal("silent", (await Nas.ReadAsync("127.0.0.1", "greshna", stop.Token, port)).State);
        stop.Cancel();
    }

    [Fact] public void RealSensorsWork()
    {
        using var s = new Sensors();
        s.Read(); Thread.Sleep(300);
        var r = s.Read();
        Assert.InRange(r.Cpu!.Value, 0, 100);
        Assert.True(r.MemUsed > 0 && r.MemUsed < r.MemTotal);
        Assert.NotEmpty(r.Drives);
        var p = new ProcessSampler();
        p.Sample(); Thread.Sleep(300);
        var rows = p.Sample();
        Assert.Contains(rows, x => x.Pid == Environment.ProcessId && x.Memory > 0);
        Assert.InRange(rows.Sum(x => x.Cpu), 0, 130);
    }
}

public class DiskLayoutTests
{
    const long TB2 = 2_000_381_018_112;
    static PhysicalDisk D(int n, bool inside = true, bool pool = false) => new("D" + n, 0, 2_000_398_934_016, "HDD", n, inside, pool);
    static VolumeState V(string? l, uint s, params int[] d) => new(l, s, TB2, d);

    // Точно както е на сървъра с разделеното огледало (24.12.2026).
    [Fact] public void SplitMirrorIsFoundOnceAndNotAlsoAsUnused()
    {
        VolumeState[] v = [V("C:", 1, 2), V("E:", 0xEAFB3763, 0), V(null, 0xEAFB3763, 1)];
        PhysicalDisk[] d = [D(0), D(1), D(2)];
        Assert.Equal(["E:"], DiskLayout.SplitMirrors(v, d));
        Assert.Empty(DiskLayout.Unused(v, d));
    }

    [Fact] public void WorkingMirrorIsQuiet()
    {
        VolumeState[] v = [new("E:", 7, 2 * TB2, [0, 1])];
        Assert.Empty(DiskLayout.SplitMirrors(v, [D(0), D(1)]));
        Assert.Empty(DiskLayout.Unused(v, [D(0), D(1)]));
    }

    [Fact] public void OrdinaryDisksExternalCloneAndMissingSerialAreNotMirrors()
    {
        Assert.Empty(DiskLayout.SplitMirrors([V("D:", 1, 0), V("E:", 2, 1)], [D(0), D(1)]));
        Assert.Empty(DiskLayout.SplitMirrors([V("D:", 1, 0), V("E:", 1, 1)], [D(0), D(1, inside: false)]));
        Assert.Empty(DiskLayout.SplitMirrors([V("D:", 0, 0), V("E:", 0, 1)], [D(0), D(1)]));
        Assert.Empty(DiskLayout.SplitMirrors([V("D:", 1, 0), V("E:", 1, 0)], [D(0)]));
    }

    [Fact] public void UnusedIsOnlyInternalAndOutsideAPool()
    {
        VolumeState[] v = [V("C:", 1, 0), V(null, 2, 1)];
        Assert.Equal(["D1"], DiskLayout.Unused(v, [D(0), D(1), D(2, inside: false), D(3, pool: true)]));
        Assert.Empty(DiskLayout.Unused(null, [D(0), D(1)]));
    }

    [Fact] public void UnusedIsANoticeAndNothingIsBroken()
    {
        var s = Evaluator.Build(TestScenarios.Apply(new Readings(), "unused"), []);
        Assert.True(Assert.Single(s.Problems).Notice);
        Assert.DoesNotContain(s.Rings, r => r.State == RingState.Broken);
    }

    [Fact] public void MirrorIsToldApartFromStripeAndSpan()
    {
        Assert.True(DiskLayout.IsMirror([(0, TB2), (1, TB2)], TB2 - 4096));
        Assert.False(DiskLayout.IsMirror([(0, TB2), (1, TB2)], 2 * TB2 - 4096));
        Assert.False(DiskLayout.IsMirror([(0, TB2), (1, TB2 / 2)], TB2));
        Assert.False(DiskLayout.IsMirror([(0, TB2), (0, TB2)], TB2 - 4096));
        Assert.False(DiskLayout.IsMirror([(0, TB2)], TB2 - 4096));
        Assert.False(DiskLayout.IsMirror([(0, TB2), (1, TB2)], 0));
    }

    [Fact] public void HealthyMirrorIsShownAndMissingDiskIsAProblem()
    {
        VolumeState[] v = [new("E:", 7, 2 * TB2, [0, 1], true)];
        var ok = Evaluator.Build(new Readings { Raids = Mirrors.Healthy(v, [D(0), D(1)]) }, []);
        Assert.Equal(RingState.Ok, ok.Rings.Single(r => r.Id == "raid").State);
        Assert.DoesNotContain("raid", ok.Unknown);
        var bad = Evaluator.Build(new Readings { Raids = Mirrors.Healthy(v, [D(0)]) }, []);
        Assert.Equal("p.raidWeak", Assert.Single(bad.Problems).Key);
        Assert.Equal(RingState.Broken, bad.Rings.Single(r => r.Id == "raid").State);
        Assert.Empty(Mirrors.Healthy(null, []));
    }

    [Fact] public void LostMirrorIsRememberedAndForgottenAfterTwoWeeks()
    {
        var t = new DateTime(2026, 12, 25);
        var (lost, known) = Mirrors.Compare([], [new("E:", 7, 2 * TB2, [0, 1], true)], t);
        Assert.Empty(lost);
        (lost, known) = Mirrors.Compare(known, null, t);                         // нечетливо – нищо не се променя
        Assert.Empty(lost); Assert.Single(known);
        (lost, known) = Mirrors.Compare(known, [V("E:", 7, 0)], t.AddDays(1));
        Assert.Equal(["E:"], lost);
        Assert.Equal(["E:"], Mirrors.Compare(known, [V("E:", 7, 0)], t.AddDays(10)).Lost);
        Assert.Empty(Mirrors.Compare(known, [V("E:", 7, 0)], t.AddDays(16)).Lost);
        Assert.Empty(Mirrors.Compare(known, [new("E:", 7, 2 * TB2, [0, 1], true)], t.AddDays(2)).Lost); // направено отново
    }

    // Балчо: два еднакви диска с едно и също име не бива да се бъркат.
    [Fact] public void EveryDiskHasItsOwnCard()
    {
        PhysicalDisk[] d = [new("ST", 0, TB2, "HDD", 0, true), new("ST", 2, TB2, "HDD", 1, true), new("NV", 0, TB2, "SSD", 2, true), new("USB", 0, 0, "", 3)];
        var s = Evaluator.Build(new Readings { Disks = d, Drives = [new("C:", "", 100, 40, false, [2]), new("E:", "", 100, 5, false, [0]), new("F:", "", 100, 50, false, [0])], DiskTemps = [new(1, "ST", 44, [44], 60, false)] }, []);
        Assert.Equal([0, 1, 2], s.DiskCards.Select(c => c.Number));
        Assert.Equal([RingState.Hot, RingState.Broken, RingState.Ok], s.DiskCards.Select(c => c.State));
        Assert.Equal(["E:", "F:"], s.DiskCards[0].Letters);
        Assert.Equal(72.5, s.DiskCards[0].Percent);
        Assert.Null(s.DiskCards[1].Percent);
        Assert.Equal(44, s.DiskCards[1].Temp);
    }

    [Fact] public void RealVolumesAreRead()
    {
        var v = DiskLayout.Read();
        Assert.NotNull(v);
        Assert.Contains(v, x => x.Letter == Path.GetPathRoot(Environment.SystemDirectory)!.TrimEnd('\\') && x is { Serial: not 0, Disks.Count: > 0 });
        Assert.Contains(Sensors.ReadDisks(), d => d is { Internal: true, Number: >= 0 });
    }
}

public class BlackBoxTests
{
    static BoxRecord At(long unix, params BoxProcess[] top) => new(unix, 12.5, 70, 60, null, top);

    [Fact] public void OldestIsReplacedAndTheSizeStaysTheSame()
    {
        var path = Path.GetTempFileName();
        try
        {
            const long start = 1_800_000_000;
            using (var f = new BoxFile(path, BoxFile.CrashSlots)) for (int i = 0; i < BoxFile.CrashSlots + 50; i++) f.Write(At(start + i * 10, new BoxProcess("игра.exe", 50, 900)));
            var r = BoxFile.Read(path);
            Assert.Equal(BoxFile.CrashSlots, r.Count);
            Assert.Equal(start + 500, r[0].Unix);
            Assert.Equal(start + (BoxFile.CrashSlots + 49) * 10, r[^1].Unix);
            Assert.Equal("игра.exe", r[^1].Top[0].Name);
            Assert.Equal(BoxFile.Slot * BoxFile.CrashSlots, new FileInfo(path).Length);
        }
        finally { File.Delete(path); }
    }

    [Fact] public void KeepsAWeek() => Assert.Equal(7 * 86400, BoxFile.Slots * BoxFile.StepSeconds);

    [Fact] public void BrokenAndOldRecordsAreSkippedAndLongOnesFit()
    {
        var path = Path.GetTempFileName();
        try
        {
            using (var f = new BoxFile(path))
            {
                f.Write(At(1_799_000_000));
                f.Write(At(1_800_100_010, [.. Enumerable.Range(0, 5).Select(i => new BoxProcess(new string('ж', 40), i, i))]));
                f.Write(At(1_800_100_020));
            }
            using (var raw = new FileStream(path, FileMode.Open)) { raw.Position = 1_800_100_020 / 10 % BoxFile.Slots * BoxFile.Slot + 5; raw.Write([1, 2, 3]); }
            var r = Assert.Single(BoxFile.Read(path));
            Assert.Equal(1_800_100_010, r.Unix);
            Assert.InRange(r.Top.Count, 1, 4);
        }
        finally { File.Delete(path); }
    }

    [Fact] public void TheTwoHourFileFromOlderVersionsIsCarriedOver()
    {
        var path = Path.GetTempFileName();
        try
        {
            const long start = 1_800_000_000;
            using (var f = new BoxFile(path, BoxFile.CrashSlots)) for (int i = 0; i < 900; i++) f.Write(At(start + i * 10));
            Assert.Equal(BoxFile.Slot * BoxFile.CrashSlots, new FileInfo(path).Length);
            using (var f = new BoxFile(path)) f.Write(At(start + 9000));
            Assert.Equal((long)BoxFile.Slot * BoxFile.Slots, new FileInfo(path).Length);
            var r = BoxFile.Read(path);
            Assert.Equal((721, start + 1800, start + 9000), (r.Count, r[0].Unix, r[^1].Unix));
            Assert.Equal(new BoxInfo(start + 1800, start + 9000, 721, (long)BoxFile.Slot * BoxFile.Slots), BoxFile.Info(path));
        }
        finally { File.Delete(path); }
    }

    [Fact] public void ViewShowsTheBusiestMomentOfEveryPart()
    {
        var path = Path.GetTempFileName();
        try
        {
            // Най-старото вече е презаписано, а редът във файла започва по средата.
            const int slots = 2880;
            const long start = 1_800_000_000, count = slots + 700, end = start + (count - 1) * 10, peak = end - 15_000;
            using (var f = new BoxFile(path, slots)) for (long i = 0; i < count; i++) { long t = start + i * 10; f.Write(new(t, t == peak ? 99 : 5, 40, null, null, [new(t == peak ? "igra.exe" : "x.exe", 1, 1)])); }
            var week = BoxFile.View(path, end - slots * 10 + 10, end);
            Assert.InRange(week.Rows.Count, 700, 720);
            Assert.Equal(40, week.Step);
            Assert.True(week.Rows.Zip(week.Rows.Skip(1)).All(p => p.First.Unix < p.Second.Unix));
            var top = Assert.Single(week.Rows, r => r.Cpu > 50);
            Assert.Equal((peak, "igra.exe"), (top.Unix, top.Top[0].Name));
            var near = BoxFile.View(path, peak - 3600, peak + 3600);
            Assert.Equal((10, 720), (near.Step, near.Rows.Count > 719 ? 720 : near.Rows.Count));
            Assert.Empty(BoxFile.View(path, start, start + 3600).Rows);
            Assert.Empty(BoxFile.View(path + ".none", start, end).Rows);
        }
        finally { File.Delete(path); }
    }

    [Fact] public void OnlyABlackBoxIsOpened()
    {
        var path = Path.GetTempFileName();
        try
        {
            Assert.Null(BoxFile.Info(path));
            File.WriteAllBytes(path, new byte[1000]); Assert.Null(BoxFile.Info(path));
            File.WriteAllBytes(path, new byte[1024]); Assert.Null(BoxFile.Info(path));
            File.WriteAllText(path, new string('x', 1024)); Assert.Null(BoxFile.Info(path));
        }
        finally { File.Delete(path); }
    }

    [Fact] public void KeepsOnlyWhatWasBeforeTheSuddenStop()
    {
        string path = Path.GetTempFileName(), copy = path + ".2";
        try
        {
            Assert.Null(BoxFile.Keep(path, copy, DateTimeOffset.UtcNow));
            Assert.False(File.Exists(copy));
            const long stop = 1_800_000_000;
            using (var f = new BoxFile(path)) { for (int i = 0; i < 30; i++) f.Write(At(stop - i * 10)); f.Write(At(stop + 90_000)); }
            Assert.Equal(stop, BoxFile.Keep(path, copy, DateTimeOffset.FromUnixTimeSeconds(stop + 60_000)));
            var r = BoxFile.Read(copy);
            Assert.Equal((30, stop), (r.Count, r[^1].Unix));
            Assert.Null(BoxFile.Keep(path, copy, DateTimeOffset.FromUnixTimeSeconds(stop - 5000)));
        }
        finally { File.Delete(path); File.Delete(copy); }
    }

    [Fact] public void SumsByNameAndCountsNewProcesses()
    {
        List<RawProcess> now = [new(1, 0, "a.exe", 1, 300, 10 << 20, 0), new(2, 0, "a.exe", 1, 100, 10 << 20, 0), new(3, 0, "new.exe", 9, 500, 1 << 20, 0), new(4, 0, "big.exe", 1, 0, 99 << 20, 0)];
        var (top, seen) = BoxSampler.Top(now, new() { [(1, 1)] = 200, [(2, 1)] = 0, [(4, 1)] = 0 }, 1000);
        Assert.Equal([("new.exe", 50.0), ("a.exe", 20.0), ("big.exe", 0.0)], top.Select(x => (x.Name, x.Cpu)));
        Assert.Equal(20, top[1].MemoryMb);
        Assert.Equal(4, seen.Count);
    }

    [Fact] public void RealComputerGivesARecord()
    {
        var s = new BoxSampler();
        Assert.Null(s.Next(DateTimeOffset.UtcNow));
        Thread.Sleep(300);
        Assert.InRange(s.Next(DateTimeOffset.UtcNow)!.Cpu, 0, 100);
    }
}

public class DiskLifeTests
{
    static byte[] Smart(params (int Id, int Now, uint Raw)[] a)
    {
        var b = new byte[512];
        for (int i = 0; i < a.Length; i++) { int at = 2 + i * 12; b[at] = (byte)a[i].Id; b[at + 3] = (byte)a[i].Now; BitConverter.TryWriteBytes(b.AsSpan(at + 5), a[i].Raw); }
        return b;
    }

    // Истинските отчети на дисковете, с които е проверено.
    [Fact] public void RealDisks()
    {
        Assert.Equal(new DiskLife(1, 95, 20516, 0), DiskLife.FromSmart(Smart((5, 100, 0), (9, 95, 20516), (177, 95, 85)), 1, "Samsung SSD 860 EVO 250GB", true));
        Assert.Equal(new DiskLife(0, 91, 21224, null), DiskLife.FromSmart(Smart((9, 100, 21224), (231, 100, 91)), 0, "SPCC Solid State Disk", true));
        Assert.Equal(new DiskLife(0, null, 34197, 0), DiskLife.FromSmart(Smart((5, 100, 0), (9, 61, 34197), (231, 50, 50)), 0, "ST2000DM008-2UB102", false));
    }

    [Fact] public void UnsureIsUnknownNotHealthy()
    {
        Assert.Null(DiskLife.FromSmart(Smart((9, 100, 5), (231, 100, 3)), 0, "NEW SSD", true)!.Left);
        Assert.Null(DiskLife.FromSmart(Smart((9, 100, 5)), 0, "Samsung SSD", true)!.Left);
        Assert.Null(DiskLife.FromSmart(new byte[512], 0, "A", true));
        Assert.Null(DiskLife.FromSmart(new byte[10], 0, "A", true));
        Assert.Null(DiskLife.FromNvme(new byte[512], 0));
    }

    [Fact] public void Nvme()
    {
        var b = new byte[512]; b[1] = 60; b[2] = 1; b[5] = 4; b[128] = 200;
        Assert.Equal(new DiskLife(0, 96, 200, null), DiskLife.FromNvme(b, 0));
        b[5] = 130;
        Assert.Equal(0, DiskLife.FromNvme(b, 0)!.Left);
    }

    [Fact] public void WornDiskIsAProblemOnItsOwnCard()
    {
        var r = new Readings { Disks = [new("A", 0, 100_000_000_000, "SSD", 0, true), new("B", 0, 100_000_000_000, "SSD", 1, true)], DiskLives = [new(0, 11, 1, 0), new(1, 10, 1, 0)] };
        var s = Evaluator.Build(r, []);
        Assert.Equal(1, Assert.Single(s.Problems, p => p.Key == "p.diskWorn").Disk);
        Assert.Equal([RingState.Ok, RingState.Broken], s.DiskCards.Select(c => c.State));
        Assert.Equal(11, s.DiskCards[0].Life!.Left);
    }

    [Fact] public void OldServiceWithoutLivesStillReads() =>
        Assert.Null(System.Text.Json.JsonSerializer.Deserialize<HardwareReading>("{\"service\":1,\"driver\":true,\"fans\":[],\"disks\":[]}", HardwareReading.Json)!.Lives);
}

public class DiskTemperatureTests
{
    static byte[] Health(byte warning, int main, params int[] sensors)
    {
        var b = new byte[512];
        b[0] = warning;
        BitConverter.TryWriteBytes(b.AsSpan(1), (ushort)(main + 273));
        for (int i = 0; i < sensors.Length; i++) BitConverter.TryWriteBytes(b.AsSpan(200 + i * 2), (ushort)(sensors[i] + 273));
        return b;
    }

    [Fact] public void ReadsKelvinAndOnlyRealSensors()
    {
        var t = DiskTemperature.Parse(Health(0, 61, 61, 76), 0, "A", 81)!;
        Assert.Equal(61, t.Celsius);
        Assert.Equal([61, 76], t.Sensors);
        Assert.False(t.Hot);
    }

    [Fact] public void HotByItsOwnLimitOrItsOwnWarning()
    {
        Assert.True(DiskTemperature.Parse(Health(0, 81), 0, "A", 81)!.Hot);
        Assert.False(DiskTemperature.Parse(Health(0, 95), 0, "A", null)!.Hot);
        Assert.True(DiskTemperature.Parse(Health(2, 60), 0, "A", null)!.Hot);
        Assert.False(DiskTemperature.Parse(Health(4, 60), 0, "A", null)!.Hot);
    }

    [Fact] public void EmptyOrShortReportIsUnknown()
    {
        Assert.Null(DiskTemperature.Parse(new byte[512], 0, "A", 81));
        Assert.Null(DiskTemperature.Parse(new byte[10], 0, "A", 81));
    }

    [Fact] public void UnknownSaysExactlyWhatIsMissing()
    {
        PhysicalDisk nvme = new("A", 0, 1, "SSD", 0, true, false, true), hdd = new("B", 0, 1, "HDD", 1, true);
        var r = new Readings { Disks = [nvme], DiskTemps = [new(0, "A", 50, [], null, false)], Drives = [new("C:", "", 100, 50, false, [0])] };
        Assert.Contains("cpuTemp", Evaluator.Build(r, []).Unknown);
        Assert.Contains("temps", Evaluator.Build(r with { Disks = [nvme, hdd] }, []).Unknown);
        Assert.Contains("diskTemps", Evaluator.Build(r with { Disks = [nvme, hdd], CpuTemp = 50 }, []).Unknown);
        Assert.Equal("sub.diskTemp", Evaluator.Build(r, []).Rings.Single(x => x.Id == "disk").Sub.Key);
        Assert.Equal("sub.disk", Evaluator.Build(r with { DiskTemps = [] }, []).Rings.Single(x => x.Id == "disk").Sub.Key);
    }

    [Fact] public void RealNvmeDisksAnswer()
    {
        foreach (var d in Sensors.ReadDisks().Where(d => d.Nvme && d.Number >= 0))
            Assert.InRange(DiskTemperature.Read(d.Number, d.Name, DiskTemperature.ReadLimit(d.Number))!.Celsius, 5, 110);
    }
}

public class AlertTests
{
    static readonly DateTime T0 = new(2026, 12, 25, 8, 0, 0);
    static Problem Bad(int disk = 0) => new("disk", 100, "p.diskBad", new() { ["name"] = "ST" }, Disk: disk);
    static Problem Full(long free) => new("disk", 60, "p.diskFull", new() { ["d"] = "E:", ["free"] = free });

    [Fact] public void TellsOnceAfterTwoChecksAndRemindsLater()
    {
        var a = new Alerts();
        Assert.Empty(a.Next([Bad()], T0));
        var due = a.Next([Bad()], T0.AddMinutes(1));
        Assert.Single(due);
        a.Told(due, T0.AddMinutes(1));
        Assert.Empty(a.Next([Bad()], T0.AddMinutes(2)));
        Assert.Equal(1, Assert.Single(a.Next([Bad(), Bad(1)], T0.AddMinutes(3)).Concat(a.Next([Bad(), Bad(1)], T0.AddMinutes(4)))).Disk);
        Assert.Contains(a.Next([Bad()], T0.AddDays(1).AddMinutes(2)), p => p.Disk == 0);
    }

    [Fact] public void ShortProblemNoticeAndChangingNumbersDoNotNag()
    {
        var a = new Alerts();
        a.Next([Bad()], T0); a.Next([], T0.AddMinutes(1));
        Assert.Empty(a.Next([Bad()], T0.AddMinutes(2)));
        var note = Bad() with { Notice = true };
        a.Next([note], T0); Assert.Empty(a.Next([note], T0));
        a.Next([Full(5)], T0); a.Told(a.Next([Full(4)], T0), T0);
        Assert.Empty(a.Next([Full(3)], T0.AddDays(2)));
        Assert.Single(a.Next([Full(3)], T0.AddDays(8)));
    }

    [Fact] public void RemembersAfterRestart()
    {
        string f = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "a.json");
        new Alerts(f).Told([Bad()], T0);
        var b = new Alerts(f);
        b.Next([Bad()], T0.AddHours(1));
        Assert.Empty(b.Next([Bad()], T0.AddHours(1)));
        Directory.Delete(Path.GetDirectoryName(f)!, true);
    }
}

public class HardwareTests
{
    static readonly PhysicalDisk Hdd = new("B", 0, 1, "HDD", 1, true);

    [Fact] public void PicksTheMainCpuSensor()
    {
        Assert.Equal(62.5, HardwareReading.PickCpu([("Core #1", 70f), ("Core (Tctl/Tdie)", 62.5f)]));
        Assert.Equal(70, HardwareReading.PickCpu([("Core #1", 70f), ("Core #2", 60f), ("Core #1 Distance to TjMax", 90f)]));
        Assert.Null(HardwareReading.PickCpu([("Core (Tctl/Tdie)", 0f), ("CPU Package", null)]));
    }

    [Fact] public void ServiceDisksFillOnlyTheMissingOnes()
    {
        DiskTemp own = new(0, "A", 50, [50], 81, false);
        var all = DiskTemperature.Merge([own], [new(0, 44), new(1, 60), new(9, 30)], [Hdd]);
        Assert.Equal([0, 1], all.Select(t => t.Number));
        Assert.Equal(50, all[0].Celsius);
        Assert.True(all[1].Hot);
        Assert.False(DiskTemperature.Merge([], [new(1, 59)], [Hdd])[0].Hot);
    }

    [Fact] public void ShortCpuPeakIsNotAProblem()
    {
        var r = new Readings { CpuTemp = 96 };
        Assert.DoesNotContain(Evaluator.FindProblems(r), p => p.Key == "p.temp");
        Assert.Contains(Evaluator.FindProblems(r with { CpuTempSustained = true }), p => p.Key == "p.temp");
        Assert.DoesNotContain("fans", Evaluator.Build(r with { Fans = [new("CPU Fan", 900)] }, []).Unknown);
    }

    [Fact] public async Task LinkReadsAndForgetsWhenTheServiceStops()
    {
        string name = "MaxaPCStatus.Test." + Guid.NewGuid().ToString("N");
        using var link = new HardwareLink(name);
        Assert.Null(link.Latest);
        async Task<bool> Until(Func<HardwareReading?, bool> ok) { for (int i = 0; i < 100; i++) { if (ok(link.Latest)) return true; await Task.Delay(100); } return false; }
        await using (var p = new System.IO.Pipes.NamedPipeServerStream(name, System.IO.Pipes.PipeDirection.Out, 1, System.IO.Pipes.PipeTransmissionMode.Byte, System.IO.Pipes.PipeOptions.Asynchronous))
        {
            await p.WaitForConnectionAsync().WaitAsync(TimeSpan.FromSeconds(10));
            await p.WriteAsync(System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new HardwareReading(1, true, 61, null, [], [new(1, 34)]), HardwareReading.Json) + "\n"));
            Assert.True(await Until(r => r is { CpuTemp: 61, Driver: true, Disks: [{ Celsius: 34 }] }));
        }
        Assert.True(await Until(r => r is null));
    }

    [Fact] public void UpdateReopensTheWayItWas()
    {
        var u = new Updater(@"C:\x", @"C:\y", new(0, 5, 0), _ => { });
        Assert.Contains("-ArgumentList '--fon'", u.Script("s.exe", "0.6.0", null, "--fon"));
        Assert.EndsWith("Start-Process -FilePath $exe", u.Script("s.exe", "0.6.0", null, "").TrimEnd());
        Assert.DoesNotContain("--fon", u.Script("s.exe", "0.6.0", null, null));
    }
}

public class NetworkTests
{
    static byte[] Event(int pid, int size, params byte[] remote) => [.. BitConverter.GetBytes(pid), .. BitConverter.GetBytes(size), .. remote, .. new byte[32]];

    [Fact] public void CountsDownAndUpPerProcess()
    {
        var c = new NetCounter();
        c.Add(11, Event(7, 1000, 8, 8, 8, 8)); c.Add(43, Event(7, 500, 8, 8, 8, 8)); c.Add(10, Event(7, 200, 8, 8, 8, 8));
        c.Add(27, Event(9, 400, [0x20, 1, .. new byte[13], 1])); c.Add(58, Event(9, 40, [0x20, 1, .. new byte[13], 1]));
        var r = c.Take(2);
        Assert.Equal([750, 100], r[7]);
        Assert.Equal([200, 20], r[9]);
        Assert.Empty(c.Take(1));
    }

    [Fact] public void IgnoresLoopbackOtherEventsAndShortData()
    {
        var c = new NetCounter();
        c.Add(10, Event(7, 100, 127, 0, 0, 1)); c.Add(26, Event(7, 100, [.. new byte[15], 1]));
        c.Add(12, Event(7, 100, 8, 8, 8, 8)); c.Add(14, Event(7, 100, 8, 8, 8, 8)); c.Add(11, [1, 0, 0]);
        Assert.Empty(c.Take(1));
    }

    [Fact] public async Task MeterReadsHelperPausesAndNoticesItsEnd()
    {
        byte got = 0;
        using var m = new NetMeter(name => _ = Task.Run(async () =>
        {
            await using var p = new System.IO.Pipes.NamedPipeClientStream(".", name, System.IO.Pipes.PipeDirection.InOut, System.IO.Pipes.PipeOptions.Asynchronous);
            await p.ConnectAsync(5000);
            await p.WriteAsync("{\"7\":[750,100]}\n"u8.ToArray());
            var b = new byte[1];
            await p.ReadExactlyAsync(b);
            got = b[0];
        }));
        Assert.Null(m.Rates);
        m.Watch("window", true);
        var run = m.RunAsync(TimeSpan.FromSeconds(5));
        for (int i = 0; i < 50 && m.State != NetState.On; i++) await Task.Delay(50);
        Assert.Equal((750, 100), m.Rates![7]);
        m.Watch("phone", true);
        m.Watch("window", false);
        await Task.Delay(200);
        Assert.Equal((byte)0, got); // телефонът още гледа
        m.Watch("phone", false);
        await run.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal((byte)'p', got);
        Assert.Equal(NetState.Failed, m.State);
    }

    [Fact] public async Task RefusedPermissionIsDenied()
    {
        using var m = new NetMeter(_ => throw new System.ComponentModel.Win32Exception(1223));
        await m.RunAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(NetState.Denied, m.State);
    }

    [Fact] public async Task HelperWithoutRightsFailsCleanly()
    {
        if (Environment.IsPrivilegedProcess) return;
        string said = "";
        using var m = new NetMeter(name => _ = Task.Run(() => NetHelper.Run(name)), s => said += s);
        await m.RunAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(NetState.Failed, m.State);
        Assert.Contains("NetHelper", said);
    }
}

public class UpdateTests
{
    static (byte[] File, UpdateSignature Sig, string Pub) Make(string version = "9.0.0")
    {
        using var key = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        byte[] f = [1, 2, 3];
        return (f, UpdatePackage.Sign(f, version, key), Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
    }

    [Fact] public void OnlyOurUnchangedFileIsAccepted()
    {
        var (f, s, pub) = Make();
        Assert.Null(UpdatePackage.Check(f, s, [pub]));
        Assert.NotNull(UpdatePackage.Check([1, 2, 4], s, [pub]));
        Assert.NotNull(UpdatePackage.Check([], s, [pub]));
        Assert.NotNull(UpdatePackage.Check(f, null, [pub]));
        Assert.NotNull(UpdatePackage.Check(f, s, UpdatePackage.TrustedKeys));
        Assert.NotNull(UpdatePackage.Check(f, s with { Version = "9.0.1" }, [pub]));
        Assert.NotNull(UpdatePackage.Check(f, s with { Product = "MaxaBackup" }, [pub]));
        Assert.NotNull(UpdatePackage.Check(f, s with { Signature = "???" }, [pub]));
    }

    [Theory]
    [InlineData("0.4.0", "https://x/y.exe", true)] [InlineData("0.3.0", "https://x/y.exe", false)] [InlineData("0.2.9", "https://x/y.exe", false)]
    [InlineData("0.4.0", "http://x/y.exe", false)] [InlineData("abc", "https://x/y.exe", false)]
    public void OnlyNewerOverHttps(string v, string url, bool ok) =>
        Assert.Equal(ok, Updater.Parse("{\"apps\":{\"MaxaPCStatus\":{\"version\":\"" + v + "\",\"url\":\"" + url + "\",\"sha256\":\"\",\"size\":1}}}", new(0, 3, 0)) != null);

    [Fact] public void OtherProgramsAreIgnored() => Assert.Null(Updater.Parse("""{"apps":{"MaxaScan":{"version":"9.0.0","url":"https://x"}}}""", new(0, 3, 0)));

    [Fact] public void ChecksOnceADayAndDoesNotRepeatAFailedVersion()
    {
        var now = DateTime.UtcNow;
        Assert.True(Updater.Due(new(), now));
        Assert.False(Updater.Due(new() { CheckedUtc = now.AddHours(-19) }, now));
        Assert.True(Updater.Due(new() { CheckedUtc = now.AddHours(-21) }, now));
        Assert.True(Updater.TriedLately(new() { TriedVersion = "1.0.0", TriedUtc = now.AddDays(-1) }, "1.0.0", now));
        Assert.False(Updater.TriedLately(new() { TriedVersion = "1.0.0", TriedUtc = now.AddDays(-1) }, "1.0.1", now));
    }
}

/// <summary>Само върху процеси, които самият тест е пуснал.</summary>
public class ProcessControlTests
{
    static (System.Diagnostics.Process P, ProcessKey Key) Start()
    {
        var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping.exe", "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        return (p, new(p.Id, p.StartTime.ToFileTimeUtc()));
    }

    [Fact] public void ForceStopsOnlyTheSameProcess()
    {
        var (p, key) = Start();
        using (p)
            try
            {
                Assert.Equal(StopResult.Gone, ProcessControl.Run(StopAction.Force, [key with { Created = key.Created - 1 }]));
                Assert.False(p.HasExited);
                Assert.Equal(StopResult.NoWindow, ProcessControl.Run(StopAction.Gentle, [key]));
                Assert.False(p.HasExited);
                Assert.Equal(StopResult.Done, ProcessControl.Run(StopAction.Slow, [key]));
                Assert.Equal(System.Diagnostics.ProcessPriorityClass.BelowNormal, p.PriorityClass);
                Assert.True(new ProcessSampler().Sample().Single(x => x.Pid == p.Id).Slow);
                Assert.Equal(StopResult.Done, ProcessControl.Run(StopAction.Normal, [key]));
                p.Refresh();
                Assert.Equal(System.Diagnostics.ProcessPriorityClass.Normal, p.PriorityClass);
                Assert.Equal(StopResult.Done, ProcessControl.Run(StopAction.Force, [key]));
                Assert.True(p.WaitForExit(3000));
                Assert.Equal(StopResult.Gone, ProcessControl.Run(StopAction.Force, [key]));
            }
            finally { if (!p.HasExited) p.Kill(); }
    }

    // Пробва се само „обичаен приоритет“: дори защитата да не работи, нищо не се разваля.
    [Fact] public void ProtectedProcessKeepsTheWholeGroupUntouched()
    {
        var (p, key) = Start();
        using (p)
            try
            {
                p.PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal;
                using var me = System.Diagnostics.Process.GetCurrentProcess();
                Assert.Equal(StopResult.Guarded, ProcessControl.Run(StopAction.Normal, [key, new(me.Id, me.StartTime.ToFileTimeUtc())]));
                Assert.Equal(StopResult.Guarded, ProcessControl.Run(StopAction.Normal, [key, new(4, 0)]));
                p.Refresh();
                Assert.Equal(System.Diagnostics.ProcessPriorityClass.BelowNormal, p.PriorityClass);
            }
            finally { p.Kill(); }
    }

    [Fact] public void PickMatchesNameAndRefusesProtected()
    {
        var s = new ProcessSampler();
        var rows = s.Sample();
        var guard = rows.First(r => r.Exe == "svchost.exe");
        Assert.Null(s.Pick(guard.Name, [guard.Pid]));
        Assert.True(rows.Single(r => r.Pid == Environment.ProcessId).Protected);
        var free = rows.First(r => !r.Protected);
        Assert.Equal([free.Pid], s.Pick(free.Name, [free.Pid, free.Pid])!.Select(x => x.Pid));
        Assert.Empty(s.Pick(free.Name + "?", [free.Pid])!);
        Assert.Contains("explorer.exe", new[] { "explorer.exe", "vmwp.exe", "lsass.exe" }.Where(ProcessSampler.IsProtected));
    }

    [Theory] [InlineData("Force", "x")] [InlineData("Nope", "1:2")] [InlineData("Force", "1:2:3")] [InlineData("7", "1:2")]
    public void HelperRefusesBadArguments(string action, string list) => Assert.Equal(StopResult.Failed, ProcessHelper.RunElevatedPart(action, list));

    [Fact] public void ArgumentsReadBack() => Assert.Equal("--spri Force 5:6,7:8", ProcessHelper.Arguments(StopAction.Force, [new(5, 6), new(7, 8)]));
}

public class SharedTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("maxapc").FullName;
    public void Dispose() => Directory.Delete(_dir, true);
    static readonly DateTimeOffset T0 = new(2026, 12, 25, 8, 0, 0, TimeSpan.Zero);
    const string A = "AAAAAAAA", B = "BBBBBBBB";
    SharedFolder Open(string id, string name) => new(_dir, id, name, k => k != "p.fromTheFuture");
    static SharedStatus Status(string id, string name, DateTimeOffset at, params Problem[] p) =>
        SharedStatus.From(id, name, "1.0.0", at, new() { Drives = [new("C:", "secret label", 100, 40, false)] }, 12.4, 50, p);
    static Problem Full(long free) => new("disk", 60, "p.diskFull", new() { ["d"] = "E:", ["free"] = free });

    [Fact] public void TwoComputersSeeEachOther()
    {
        var (a, b) = (Open(A, "PC-A"), Open(B, "PC-B"));
        a.Exchange(Status(A, "PC-A", T0));
        var (health, all) = b.Exchange(Status(B, "PC-B", T0, Full(7)));
        Assert.Equal(ShareHealth.Ok, health);
        Assert.Equal(["PC-A", "PC-B"], all.Select(s => s.Name));
        Assert.Equal(60, all[0].Drives[0].Percent);
        Assert.Equal(7L, all[1].Problems[0].Args!["free"]);
        Assert.DoesNotContain("secret label", string.Concat(Directory.GetFiles(_dir).Select(File.ReadAllText)));
    }

    [Fact] public void WritesEveryTwoMinutesOrWhenProblemsChange()
    {
        var a = Open(A, "PC-A");
        long At(SharedStatus s) => a.Exchange(s).All[0].At - T0.ToUnixTimeSeconds();
        Assert.Equal(0, At(Status(A, "PC-A", T0)));
        Assert.Equal(0, At(Status(A, "PC-A", T0.AddSeconds(60))));
        Assert.Equal(70, At(Status(A, "PC-A", T0.AddSeconds(70), Full(5))));
        Assert.Equal(70, At(Status(A, "PC-A", T0.AddSeconds(130), Full(4))));
        Assert.Equal(190, At(Status(A, "PC-A", T0.AddSeconds(190), Full(4))));
    }

    [Fact] public void WritesOftenOnlyWhileSomeoneIsLooking()
    {
        SharedFolder a = new(_dir, A, "PC-A", _ => true), b = new(_dir, B, "PC-B", _ => true);
        a.Exchange(Status(A, "PC-A", T0)); b.Exchange(Status(B, "PC-B", T0));
        int measured = 0;
        (double?, double?) Load() { measured++; return (77.4, 50); }
        SharedStatus Of(string id) => a.Exchange(null).All.Single(s => s.Id == id);
        Assert.Null(b.Live(false, Load, T0.AddSeconds(5)));
        Assert.Equal((0, T0.ToUnixTimeSeconds()), (measured, Of(B).At));
        var all = a.Live(true, Load, T0.AddSeconds(10));
        Assert.Equal(2, all!.Count);
        b.Live(false, Load, T0.AddSeconds(12));
        Assert.Equal((77d, T0.AddSeconds(12).ToUnixTimeSeconds()), (Of(B).Cpu, Of(B).At));
        // Знакът не се сменя повече (срив): след половин минута другите спират.
        measured = 0;
        b.Live(false, Load, T0.AddSeconds(60));
        Assert.Equal(0, measured);
        a.Live(false, Load, T0.AddSeconds(61));
        Assert.Empty(Directory.GetFiles(_dir, "*gleda*"));
        // Пълното записване не се бави от честите.
        b.Exchange(Status(B, "PC-B", T0.AddSeconds(125)));
        Assert.Equal(T0.AddSeconds(125).ToUnixTimeSeconds(), Of(B).At);
        var state = new ShareState(ShareHealth.Ok, [new(Status(B, "PC-B", T0), false, true)]).With(a.Exchange(null).All);
        Assert.False(state.Computers[0].Silent);
    }

    [Fact] public void BadFilesAreIgnoredAndTheLastGoodOneStays()
    {
        var (a, b) = (Open(A, "PC-A"), Open(B, "PC-B"));
        b.Exchange(Status(B, "PC-B", T0));
        Assert.Single(a.Exchange(null).All);
        File.WriteAllText(Directory.GetFiles(_dir)[0], "{\"id\":\"BBBB");
        File.WriteAllText(Path.Combine(_dir, "MaxaPCStatus_big.json"), new string(' ', SharedFolder.MaxBytes + 1));
        File.WriteAllText(Path.Combine(_dir, "MaxaPCStatus_null.json"), "null");
        File.WriteAllText(Path.Combine(_dir, "MaxaPCStatus_id.json"), """{"id":"../../x","name":"x","at":1,"state":"on"}""");
        File.WriteAllText(Path.Combine(_dir, "other.json"), "{}");
        Assert.Equal("PC-B", Assert.Single(a.Exchange(null).All).Name);
        Assert.Equal(ShareHealth.NoFolder, new SharedFolder(Path.Combine(_dir, "none"), A, "PC-A", _ => true).Exchange(Status(A, "PC-A", T0)).Health);
    }

    [Fact] public void ForeignContentIsLimited()
    {
        var s = SharedFolder.Parse("""{"id":"BBBBBBBB","name":"a\u0007b","at":5,"state":"on","cpu":900,"problems":[{"key":"<b>","severity":1},{"key":"p.fromTheFuture","severity":999},null],"drives":[null]}""", k => k != "p.fromTheFuture")!;
        Assert.Equal("ab", s.Name);
        Assert.Equal(100, s.Cpu);
        Assert.Equal(("p.other", 100), (Assert.Single(s.Problems).Key, s.Problems[0].Severity));
        Assert.Empty(s.Drives);
        Assert.Null(SharedFolder.Parse("""{"id":"BBBBBBBB","name":"a","at":5,"state":"x"}""", _ => true));
    }

    [Fact] public void LeavingSleepingComingBackAndForgetting()
    {
        var a = Open(A, "PC-A");
        a.Exchange(Status(A, "PC-A", T0));
        a.Leave(SharedStatus.Sleep);
        Assert.Equal("sleep", a.Exchange(Status(A, "PC-A", T0.AddHours(1))).All[0].State);
        a.Back();
        Assert.Equal("on", a.Exchange(Status(A, "PC-A", T0.AddHours(2))).All[0].State);
        a.Forget();
        Assert.Empty(a.Exchange(Status(A, "PC-A", T0.AddHours(3))).All);
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact] public void RemoveDeletesOnlyThatComputer()
    {
        var (a, b) = (Open(A, "PC-A"), Open(B, "PC-B"));
        a.Exchange(Status(A, "PC-A", T0)); b.Exchange(Status(B, "PC-B", T0));
        File.WriteAllText(Path.Combine(_dir, "mine.txt"), "x");
        a.Exchange(null);
        a.Remove(A); a.Remove("*"); a.Remove(B);
        Assert.Equal("PC-A", Assert.Single(a.Exchange(null).All).Name);
        Assert.True(File.Exists(Path.Combine(_dir, "mine.txt")));
    }

    [Fact] public void SilenceIsAProblemButSwitchingOffIsNot()
    {
        var board = new SharedBoard(A);
        SharedStatus[] all = [Status(A, "PC-A", T0), Status(B, "PC-B", T0, Full(1)), Status("CCCCCCCC", "PC-C", T0) with { State = "off" }];
        var first = board.Update(all, T0);
        Assert.True(first.Computers[0].Mine);
        Assert.Equal(("PC-B", "p.diskFull"), (Assert.Single(first.Problems).Computer, first.Problems[0].Key));
        for (int i = 1; i < SharedBoard.SilentChecks; i++) Assert.DoesNotContain(board.Update(all, T0).Problems, p => p.Key == "p.silent");
        var later = board.Update(all, T0);
        Assert.Equal(("PC-B", "p.silent"), (Assert.Single(later.Problems).Computer, later.Problems[0].Key));
        Assert.Equal([false, true, false], later.Computers.Select(c => c.Silent));
        all[1] = Status(B, "PC-B", T0.AddHours(1));
        Assert.Empty(board.Update(all, T0.AddHours(1)).Problems);
    }

    [Fact] public void SameProblemOnTwoComputersIsTwoNotices()
    {
        var p = Full(1);
        Assert.NotEqual(Alerts.KeyOf(p with { Computer = "X" }), Alerts.KeyOf(p with { Computer = "Y" }));
        Assert.Equal("p.diskFull|-1|E:", Alerts.KeyOf(p));
    }
}

public sealed class PhoneTests : IDisposable
{
    const string Host = "pc.example.ts.net:47816", Owner = "me@example.com";
    readonly string _www = Directory.CreateTempSubdirectory().FullName;
    readonly PhoneServer _server;

    public PhoneTests()
    {
        File.WriteAllText(Path.Combine(_www, "index.html"), "<script type=\"module\" src=\"js/app.js\"></script>");
        _server = new(0, Host, Owner, _www, r => Task.FromResult(r.Path == "/api/x" ? PhoneReply.Json("{\"q\":\"" + r.Query.GetValueOrDefault("page") + "\"}") : PhoneReply.NotFound));
    }

    public void Dispose() { _server.Dispose(); Directory.Delete(_www, true); }

    async Task<string> Ask(string path, string? host = Host, string? login = Owner, string method = "GET", string more = "")
    {
        using var c = new System.Net.Sockets.TcpClient();
        await c.ConnectAsync(System.Net.IPAddress.Loopback, _server.Port);
        await c.GetStream().WriteAsync(System.Text.Encoding.ASCII.GetBytes($"{method} {path} HTTP/1.1\r\nHost: {host}\r\n{(login is null ? "" : $"Tailscale-User-Login: {login}\r\n")}{more}\r\n"));
        return await new StreamReader(c.GetStream()).ReadToEndAsync();
    }

    [Fact] public async Task OwnerSeesThePageAndTheData()
    {
        Assert.Contains("js/phone.js", await Ask("/"));
        Assert.EndsWith("{\"q\":\"disks\"}", await Ask("/api/x?page=disks"));
    }

    [Theory]
    [InlineData(Host, null, "")]
    [InlineData(Host, "other@example.com", "")]
    [InlineData("evil.example", Owner, "")]
    [InlineData("127.0.0.1", Owner, "")]
    [InlineData(Host, Owner, "Tailscale-Funnel-Request: ?1\r\n")]
    [InlineData(Host, "other@example.com", "Tailscale-User-Login: me@example.com\r\n")]
    public async Task EveryoneElseIsRefused(string host, string? login, string more)
    {
        Assert.StartsWith("HTTP/1.1 403", await Ask("/", host, login, more: more));
        Assert.StartsWith("HTTP/1.1 403", await Ask("/api/x", host, login, more: more));
    }

    [Fact] public async Task OnlyReadsAndNeverLeavesTheFolder()
    {
        Assert.StartsWith("HTTP/1.1 405", await Ask("/api/x", method: "POST"));
        foreach (var p in new[] { "/../x", "/..%5cx", "/C:/Windows/win.ini", "//index.html" }) Assert.StartsWith("HTTP/1.1 404", await Ask(p));
    }

    [Fact] public void OnlyMyOwnWindowsComputersAreListed()
    {
        static string P(string dns, int user, string os, bool on = true) => $$"""{"DNSName":"{{dns}}","HostName":"PC","OS":"{{os}}","UserID":{{user}},"Online":{{(on ? "true" : "false")}}}""";
        var json = $$"""{"BackendState":"Running","Self":{"UserID":7},"Peer":{"a":{{P("one.tail.ts.net.", 7, "windows")}},"b":{{P("two.tail.ts.net.", 8, "windows")}},"c":{{P("phone.tail.ts.net.", 7, "android")}},"d":{{P("evil.example/x", 7, "windows")}},"e":{{P("off.tail.ts.net.", 7, "windows", false)}} } }""";
        Assert.Equal([("one.tail.ts.net", true), ("off.tail.ts.net", false)], Peer.Parse(json).Select(p => (p.Host, p.Online)).OrderByDescending(p => p.Online));
        Assert.Empty(Peer.Parse("""{"BackendState":"Stopped","Self":{"UserID":7}}"""));
        Assert.Empty(Peer.Parse("""{"BackendState":"Running","Self":{"UserID":7},"Peer":null}"""));
    }

    sealed class Fake(Func<Uri, string?> answer) : HttpMessageHandler
    {
        public readonly List<string> Asked = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken stop)
        {
            lock (Asked) Asked.Add(r.RequestUri!.ToString());
            return answer(r.RequestUri!) is { } s ? Task.FromResult(new HttpResponseMessage { Content = new StringContent(s, System.Text.Encoding.UTF8, "application/json") }) : throw new HttpRequestException();
        }
    }

    [Fact] public async Task AnotherComputerIsAskedOnlyIfItIsInTheList()
    {
        Peer[] all = [new("a.x.ts.net", "a", true), new("b.x.ts.net", "b", true), new("c.x.ts.net", "c", true), new("d.x.ts.net", "d", false)];
        var fake = new Fake(u => u.Host switch { "a.x.ts.net" => u.AbsolutePath == "/api/init" ? """{"computer":"OFFICE","version":"0.14.0"}""" : "{\"ok\":1}", "b.x.ts.net" => """{"computer":"OLD","version":"0.12.1"}""", _ => null });
        using var o = new OtherPcs(() => Task.FromResult<IReadOnlyList<Peer>>(all), fake);
        Assert.Equal([new("a.x.ts.net", "OFFICE", "on"), new("b.x.ts.net", "OLD", "old"), new("c.x.ts.net", "c", "closed"), new("d.x.ts.net", "d", "off")], await o.ListAsync());
        Assert.Equal("{\"ok\":1}", await o.AskAsync("a.x.ts.net", "/api/data", [new("page", "a&pc=z")]));
        Assert.Equal("https://a.x.ts.net:47816/api/data?page=a%26pc%3Dz", fake.Asked[^1].Replace("%3d", "%3D"));
        int n = fake.Asked.Count;
        Assert.Null(await o.AskAsync("evil.example", "/api/data"));
        Assert.Null(await o.AskAsync("a.x.ts.net@evil.example", "/api/data"));
        Assert.Equal(n, fake.Asked.Count);
    }

    [Fact] public void ReadsTailscaleStatus()
    {
        static string J(string state, string domains) => """{"BackendState":"STATE","Self":{"DNSName":"pc.example.ts.net.","UserID":7},"User":{"7":{"LoginName":"me@example.com"}},"CertDomains":DOMAINS}""".Replace("STATE", state).Replace("DOMAINS", domains);
        Assert.Equal(new TailscaleStatus("pc.example.ts.net", Owner, true), TailscaleStatus.Parse(J("Running", "[\"pc.example.ts.net\"]")));
        Assert.False(TailscaleStatus.Parse(J("Running", "null"))!.Https);
        Assert.Null(TailscaleStatus.Parse(J("NeedsLogin", "null")));
        Assert.Null(TailscaleStatus.Parse(J("Stopped", "null")));
    }

    [Fact] public void OnlyATailscalePageIsOpenedForPermission()
    {
        Assert.Equal("https://login.tailscale.com/f/serve?node=abc-1", TailscaleStatus.ConsentLink("Serve is not enabled on your tailnet.\nTo enable, visit:\n\n\t https://login.tailscale.com/f/serve?node=abc-1\n"));
        Assert.Equal("https://login.tailscale.com/admin/dns", TailscaleStatus.ConsentLink("see https://login.tailscale.com.evil.example/x"));
    }

    [Fact] public void NoOwnerMeansNobody()
    {
        using var s = new PhoneServer(0, Host, "", _www, _ => Task.FromResult(PhoneReply.NotFound));
        Assert.False(s.Allowed(PhoneRequest.Parse($"GET / HTTP/1.1\r\nHost: {Host}\r\nTailscale-User-Login: ")!));
    }
}

public class TextTests
{
    static string Root([CallerFilePath] string f = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f)!, "..", ".."));

    [Fact] public void EveryKeyInCodeHasText()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "src/MaxaPCStatus.App/www/i18n/bg.json")));
        var have = doc.RootElement.EnumerateObject().Select(p => p.Name).ToHashSet();
        var need = new HashSet<string>();
        foreach (var (f, src) in Sources())
            foreach (Match m in Regex.Matches(src, """\b(?:T|new Msg|Text)\(\s*['"]([\w.]+)['"]\s*[,)]""")) need.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(Root(), "src/MaxaPCStatus.App/www/index.html")), "data-t=\"([\\w.]+)\"")) need.Add(m.Groups[1].Value);
        foreach (var k in new[] { "raid", "raidSplit", "raidLost", "raidWeak", "diskUnused", "diskWorn", "diskTemp", "fan", "temp", "diskBad", "diskWarn", "diskFull" }) { need.Add($"p.{k}"); need.Add($"p.{k}.advice"); if (k != "diskUnused") need.Add($"p.{k}.badge"); }
        foreach (var k in new[] { "cpu", "mem", "gpu", "disk", "raid", "net" }) need.Add($"ring.{k}");
        foreach (var k in new[] { "p.silent", "p.other" }) { need.Add(k); need.Add(k + ".advice"); }
        foreach (var k in new[] { "phone.s1", "phone.s2", "phone.s3", "phone.s4", "load.t", "load.text", "pwa.t", "pwa.what", "pwa.android", "pwa.iphone", "pwa.remove", "phone.install", "phone.installBtn", "phone.login", "phone.loginBtn", "phone.https", "phone.httpsBtn", "phone.failed", "help.9.t", "help.9", "help.10.t", "help.10", "top.gpu", "top.disk", "gpu.quiet", "disk.quiet", "net.phone", "share.noFolder", "share.readOnly", "share.change", "share.choose", "pc.off", "pc.sleep", "theme.title", "theme.system", "theme.phone", "theme.dark", "theme.light", "theme.tip", "pc.pick", "pc.open", "pc.away", "pc.back", "pc.wait", "pc.why.off", "pc.why.closed", "pc.why.old", "pc.why.none", "hist.boot", "hist.all", "hist.older", "hist.newer", "hist.list", "hist.time", "hist.peak", "box.info", "box.show", "box.save", "box.open", "box.openTip", "box.saved", "box.notSaved", "box.badFile" }) need.Add(k);
        foreach (var k in new[] { "gpu", "temps", "cpuTemp", "diskTemps", "fans", "raid", "diskHealth" }) need.Add($"unknown.{k}");
        foreach (var k in new[] { "mem", "net" }) need.Add($"top.{k}");
        foreach (var k in new[] { "bit", "byte" }) need.Add($"unit.name.{k}");
        foreach (var k in new[] { "ask", "wait", "denied", "failed", "start", "retry", "up", "down", "other" }) need.Add($"net.{k}");
        foreach (var k in Enum.GetNames<StopAction>().Select(JsonNamingPolicy.CamelCase.ConvertName)) { need.Add($"stop.{k}"); need.Add($"stop.{k}Tip"); need.Add($"stop.done.{k}"); }
        foreach (var k in Enum.GetValues<StopResult>().Except([StopResult.Done, StopResult.NeedsAdmin])) need.Add("stop.r." + JsonNamingPolicy.CamelCase.ConvertName(k.ToString()));
        foreach (var k in TestScenarios.All) need.Add($"test.{k}");
        foreach (var k in new[] { "plain", "neon", "reactor", "eye", "cosmos", "portal", "tunnel" }) need.Add($"view.{k}");
        Assert.Empty(need.Except(have));
    }

    static Dictionary<string, string> Lang(string l) => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(Root(), $"src/MaxaPCStatus.App/www/i18n/{l}.json")))!;

    [Fact] public void EveryLanguageIsComplete()
    {
        var langs = Lang("langs");
        Assert.Equal(21, langs.Count);
        Assert.Equal("en", langs.Keys.First());
        Assert.DoesNotContain("uk", langs.Keys);
        var en = Lang("en");
        static string Marks(string s) => string.Join(' ', Regex.Matches(s, @"\{\w+\}").Select(m => m.Value).Order());
        foreach (var l in langs.Keys)
        {
            var t = Lang(l);
            Assert.True(en.Keys.ToHashSet().SetEquals(t.Keys), l + ": " + string.Join(' ', en.Keys.Except(t.Keys).Concat(t.Keys.Except(en.Keys))));
            foreach (var (k, v) in en)
            {
                Assert.True(Marks(v) == Marks(t[k]), $"{l} {k}");
                Assert.True(v.Length == 0 == (t[k].Trim().Length == 0), $"{l} {k}");
            }
        }
    }

    [Fact] public void NoVisibleTextOutsideTranslations()
    {
        foreach (var (f, src) in Sources())
        {
            var code = Regex.Replace(Regex.Replace(src, @"/\*.*?\*/", "", RegexOptions.Singleline), @"//.*", "");
            Assert.False(Regex.IsMatch(code, "[А-Яа-я]"), f);
        }
    }

    static IEnumerable<(string, string)> Sources() => new[] { "*.cs", "*.js", "*.glsl" }
        .SelectMany(p => Directory.EnumerateFiles(Path.Combine(Root(), "src"), p, SearchOption.AllDirectories))
        .Where(f => !Regex.IsMatch(f, @"[\\/](obj|bin)[\\/]")).Select(f => (f, File.ReadAllText(f)));
}

using System.IO.Pipes;
using System.Management;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Text.Json;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.PawnIo;
using MaxaPCStatus.Core;

if (args is ["--proba", var file])
{
    // Едно четене във файл, без услуга – за проверка на нов компютър.
    using var one = new HardwareReader();
    one.Read(); Thread.Sleep(4000);
    File.WriteAllText(file, JsonSerializer.Serialize(one.Read(), HardwareReading.Json));
    return;
}
if (args is ["--proba-gpu", var gpuFile])
{
    using var t = new GpuTrace();
    var all = new List<List<GpuTraceCard>>();
    for (int i = 0; i < 6; i++) { Thread.Sleep(1000); all.Add(t.Take()); }
    File.WriteAllText(gpuFile, JsonSerializer.Serialize(all, HardwareReading.Json));
    return;
}
ServiceBase.Run(new SensorService());

/// <summary>Само чете датчици и ги дава на програмата. Не приема команди: връзката е еднопосочна и само от този компютър.</summary>
sealed class SensorService : ServiceBase
{
    readonly CancellationTokenSource _stop = new();
    readonly Lazy<HardwareReader> _reader = new(() => new HardwareReader());
    Task _loop = Task.CompletedTask;

    public SensorService() { ServiceName = "MaxaPCStatus"; CanShutdown = true; }

    protected override void OnStart(string[] args) => _loop = Task.WhenAll(Task.Run(() => ListenAsync(HardwareReading.PipeName, ServeAsync)), Task.Run(() => ListenAsync(HardwareReading.GpuPipeName, ServeGpuAsync)));

    protected override void OnStop()
    {
        _stop.Cancel();
        _loop.Wait(3000);
        if (_reader.IsValueCreated) _reader.Value.Dispose();
    }

    protected override void OnShutdown() => OnStop();

    static NamedPipeServerStream Create(string name)
    {
        SecurityIdentifier Sid(WellKnownSidType t) => new(t, null);
        var s = new PipeSecurity();
        s.AddAccessRule(new(Sid(WellKnownSidType.NetworkSid), PipeAccessRights.FullControl, AccessControlType.Deny));
        s.AddAccessRule(new(Sid(WellKnownSidType.LocalSystemSid), PipeAccessRights.FullControl, AccessControlType.Allow));
        s.AddAccessRule(new(Sid(WellKnownSidType.BuiltinAdministratorsSid), PipeAccessRights.Read | PipeAccessRights.Synchronize, AccessControlType.Allow));
        s.AddAccessRule(new(Sid(WellKnownSidType.InteractiveSid), PipeAccessRights.Read | PipeAccessRights.Synchronize, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(name, PipeDirection.Out, 8, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 4096, s);
    }

    async Task ListenAsync(string name, Func<NamedPipeServerStream, Task> serve)
    {
        while (!_stop.IsCancellationRequested)
        {
            NamedPipeServerStream? p = null;
            try
            {
                p = Create(name);
                await p.WaitForConnectionAsync(_stop.Token);
                _ = serve(p);
            }
            catch (OperationCanceledException) { p?.Dispose(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                p?.Dispose();
                Report(e);
                try { await Task.Delay(5000, _stop.Token); } catch (OperationCanceledException) { }
            }
        }
    }

    async Task ServeAsync(NamedPipeServerStream pipe)
    {
        await using (pipe)
            try
            {
                while (true)
                {
                    var line = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(_reader.Value.Read(), HardwareReading.Json) + "\n");
                    using var late = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                    late.CancelAfter(10_000);
                    await pipe.WriteAsync(line, late.Token);
                    await Task.Delay(3000, _stop.Token);
                }
            }
            catch (Exception e) when (e is IOException or OperationCanceledException) { } // програмата е затворена
            catch (Exception e) { Report(e); }
    }

    readonly GpuShare _gpu = new();

    /// <summary>Натоварването на видеокартите, веднъж в секунда, само докато програмата е свързана тук.</summary>
    async Task ServeGpuAsync(NamedPipeServerStream pipe)
    {
        await using (pipe)
        {
            bool joined = false;
            try
            {
                _gpu.Join();
                joined = true;
                while (true)
                {
                    await Task.Delay(1000, _stop.Token);
                    var line = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(_gpu.Read(), HardwareReading.Json) + "\n");
                    using var late = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                    late.CancelAfter(10_000);
                    await pipe.WriteAsync(line, late.Token);
                }
            }
            catch (Exception e) when (e is IOException or OperationCanceledException) { }
            catch (Exception e) { Report(e); }
            finally { if (joined) _gpu.Leave(); }
        }
    }

    long _reported = -3_600_000;

    /// <summary>В дневника на Windows най-много веднъж на час.</summary>
    void Report(Exception e)
    {
        if (Environment.TickCount64 - _reported < 3_600_000) return;
        _reported = Environment.TickCount64;
        try { EventLog.WriteEntry(e.ToString(), System.Diagnostics.EventLogEntryType.Warning); }
        catch (Exception x) when (x is InvalidOperationException or System.Security.SecurityException or System.ComponentModel.Win32Exception) { }
    }
}

/// <summary>Прозорецът и телефонът ползват едно и също измерване; след последния то спира.</summary>
sealed class GpuShare
{
    readonly Lock _lock = new();
    GpuTrace? _trace;
    List<GpuTraceCard> _last = [];
    int _users;
    long _at;

    public void Join() { lock (_lock) { _trace ??= new(); _users++; } }

    public void Leave() { lock (_lock) if (--_users == 0) { _trace?.Dispose(); _trace = null; _last = []; } }

    public List<GpuTraceCard> Read()
    {
        lock (_lock)
        {
            if (_trace is null || Environment.TickCount64 - _at < 900) return _last;
            _at = Environment.TickCount64;
            return _last = _trace.Take();
        }
    }
}

sealed class HardwareReader : IDisposable
{
    readonly object _lock = new();
    readonly Computer _pc = new() { IsCpuEnabled = true, IsGpuEnabled = true, IsMotherboardEnabled = true };
    HardwareReading? _last;
    long _at, _disksAt = -1;
    int _disksBusy;
    volatile IReadOnlyList<PlainDiskTemp> _disks = [];
    volatile IReadOnlyList<DiskLife> _lives = [];
    long _livesAt = -1;

    public HardwareReader() => _pc.Open();

    public HardwareReading Read()
    {
        RefreshDisks();
        lock (_lock)
        {
            long now = Environment.TickCount64;
            if (_last is not null && now - _at < 2000) return _last with { Disks = _disks, Lives = _lives };
            var cpu = new List<(string, float?)>();
            var gpu = new List<GpuTemp>();
            var fans = new List<FanReading>();
            foreach (var h in _pc.Hardware) Walk(h);
            _at = now;
            return _last = new(HardwareReading.CurrentService, PawnIo.IsInstalled, HardwareReading.PickCpu(cpu), gpu.Count > 0 ? gpu.Max(g => g.Celsius) : null, fans, _disks, _lives, gpu);

            void Walk(IHardware h)
            {
                // Спяща видеокарта не се пита: въпросът би я събудил.
                if (h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd && Asleep(h.Name)) return;
                h.Update();
                foreach (var s in h.Sensors)
                {
                    if (s.SensorType == SensorType.Fan && s.Value is > 0 and < 30_000) fans.Add(new(s.Name, (int)s.Value));
                    if (s.SensorType != SensorType.Temperature) continue;
                    if (h.HardwareType == HardwareType.Cpu) cpu.Add((s.Name, s.Value));
                    else if (h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel && s.Name == "GPU Core" && s.Value is > 0 and < 150) gpu.Add(new(h.Name, s.Value.Value));
                }
                foreach (var x in h.SubHardware) Walk(x);
            }
        }
    }

    readonly GpuList _cards = new();

    bool Asleep(string name)
    {
        var all = _cards.Latest;
        return all.Count > 1 && all.Where(a => name.Contains(a.Name, StringComparison.OrdinalIgnoreCase) || a.Name.Contains(name, StringComparison.OrdinalIgnoreCase)).ToList() is { Count: > 0 } mine && mine.All(a => GpuList.Asleep(a.Pnp));
    }

    /// <summary>Обикновените дискове се питат през Windows, най-често веднъж в минута. NVMe дисковете програмата ги чете сама.</summary>
    void RefreshDisks()
    {
        long now = Environment.TickCount64;
        if (_disksAt >= 0 && now - _disksAt < 60_000 || Interlocked.Exchange(ref _disksBusy, 1) == 1) return;
        _disksAt = now;
        Task.Run(() =>
        {
            try
            {
                var list = new List<PlainDiskTemp>();
                using var q = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT * FROM MSFT_PhysicalDisk WHERE BusType = 3 OR BusType = 8 OR BusType = 10 OR BusType = 11");
                using var all = q.Get();
                foreach (ManagementObject d in all)
                    using (d)
                    using (var rel = d.GetRelated("MSFT_StorageReliabilityCounter"))
                        foreach (ManagementBaseObject c in rel)
                            using (c)
                                if (int.TryParse(d["DeviceId"] as string, out int n) && Convert.ToInt32(c["Temperature"] ?? 0) is > 0 and < 150 and var t) list.Add(new(n, t));
                _disks = list;
                if (_livesAt < 0 || now - _livesAt >= 3_600_000) { _livesAt = now; _lives = ReadLives(); }
            }
            catch (Exception e) when (e is ManagementException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { _disks = []; }
            finally { Volatile.Write(ref _disksBusy, 0); }
        });
    }

    /// <summary>Собственият SMART отчет на обикновените дискове, най-често веднъж на час – ресурсът се мени бавно.</summary>
    static List<DiskLife> ReadLives()
    {
        var list = new List<DiskLife>();
        try
        {
            var disks = new Dictionary<string, (int Number, string Model)>(StringComparer.OrdinalIgnoreCase);
            using (var q = new ManagementObjectSearcher("SELECT Index, PNPDeviceID, Model FROM Win32_DiskDrive"))
            using (var all = q.Get())
                foreach (ManagementBaseObject d in all)
                    using (d) if (d["PNPDeviceID"] is string id) disks[id] = (Convert.ToInt32(d["Index"]), d["Model"] as string ?? "");
            var ssd = new HashSet<int>();
            using (var q = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT DeviceId FROM MSFT_PhysicalDisk WHERE MediaType = 4"))
            using (var all = q.Get())
                foreach (ManagementBaseObject d in all)
                    using (d) if (int.TryParse(d["DeviceId"] as string, out int n)) ssd.Add(n);
            using var s = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, VendorSpecific FROM MSStorageDriver_ATAPISmartData");
            using var smart = s.Get();
            foreach (ManagementBaseObject o in smart)
                using (o)
                {
                    // Името завършва с „_0“ след името на устройството.
                    var name = o["InstanceName"] as string ?? "";
                    int cut = name.LastIndexOf('_');
                    if (cut > 0 && disks.TryGetValue(name[..cut], out var d) && o["VendorSpecific"] is byte[] b && DiskLife.FromSmart(b, d.Number, d.Model, ssd.Contains(d.Number)) is { } l) list.Add(l);
                }
        }
        catch (Exception e) when (e is ManagementException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { }
        return list;
    }

    public void Dispose() { lock (_lock) _pc.Close(); _cards.Dispose(); }
}

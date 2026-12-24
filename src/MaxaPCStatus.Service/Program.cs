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
ServiceBase.Run(new SensorService());

/// <summary>Само чете датчици и ги дава на програмата. Не приема команди: връзката е еднопосочна и само от този компютър.</summary>
sealed class SensorService : ServiceBase
{
    readonly CancellationTokenSource _stop = new();
    readonly Lazy<HardwareReader> _reader = new(() => new HardwareReader());
    Task _loop = Task.CompletedTask;

    public SensorService() { ServiceName = "MaxaPCStatus"; CanShutdown = true; }

    protected override void OnStart(string[] args) => _loop = Task.Run(ListenAsync);

    protected override void OnStop()
    {
        _stop.Cancel();
        _loop.Wait(3000);
        if (_reader.IsValueCreated) _reader.Value.Dispose();
    }

    protected override void OnShutdown() => OnStop();

    static NamedPipeServerStream Create()
    {
        SecurityIdentifier Sid(WellKnownSidType t) => new(t, null);
        var s = new PipeSecurity();
        s.AddAccessRule(new(Sid(WellKnownSidType.NetworkSid), PipeAccessRights.FullControl, AccessControlType.Deny));
        s.AddAccessRule(new(Sid(WellKnownSidType.LocalSystemSid), PipeAccessRights.FullControl, AccessControlType.Allow));
        s.AddAccessRule(new(Sid(WellKnownSidType.BuiltinAdministratorsSid), PipeAccessRights.Read | PipeAccessRights.Synchronize, AccessControlType.Allow));
        s.AddAccessRule(new(Sid(WellKnownSidType.InteractiveSid), PipeAccessRights.Read | PipeAccessRights.Synchronize, AccessControlType.Allow));
        return NamedPipeServerStreamAcl.Create(HardwareReading.PipeName, PipeDirection.Out, 8, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 4096, s);
    }

    async Task ListenAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            NamedPipeServerStream? p = null;
            try
            {
                p = Create();
                await p.WaitForConnectionAsync(_stop.Token);
                _ = ServeAsync(p);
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

sealed class HardwareReader : IDisposable
{
    readonly object _lock = new();
    readonly Computer _pc = new() { IsCpuEnabled = true, IsGpuEnabled = true, IsMotherboardEnabled = true };
    HardwareReading? _last;
    long _at, _disksAt = -1;
    int _disksBusy;
    volatile IReadOnlyList<PlainDiskTemp> _disks = [];

    public HardwareReader() => _pc.Open();

    public HardwareReading Read()
    {
        RefreshDisks();
        lock (_lock)
        {
            long now = Environment.TickCount64;
            if (_last is not null && now - _at < 2000) return _last with { Disks = _disks };
            var cpu = new List<(string, float?)>();
            var gpu = new List<double>();
            var fans = new List<FanReading>();
            foreach (var h in _pc.Hardware) Walk(h);
            _at = now;
            return _last = new(HardwareReading.CurrentService, PawnIo.IsInstalled, HardwareReading.PickCpu(cpu), gpu.Count > 0 ? gpu.Max() : null, fans, _disks);

            void Walk(IHardware h)
            {
                h.Update();
                foreach (var s in h.Sensors)
                {
                    if (s.SensorType == SensorType.Fan && s.Value is > 0 and < 30_000) fans.Add(new(s.Name, (int)s.Value));
                    if (s.SensorType != SensorType.Temperature) continue;
                    if (h.HardwareType == HardwareType.Cpu) cpu.Add((s.Name, s.Value));
                    else if (h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel && s.Name == "GPU Core" && s.Value is > 0 and < 150) gpu.Add(s.Value.Value);
                }
                foreach (var x in h.SubHardware) Walk(x);
            }
        }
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
            }
            catch (Exception e) when (e is ManagementException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { _disks = []; }
            finally { Volatile.Write(ref _disksBusy, 0); }
        });
    }

    public void Dispose() { lock (_lock) _pc.Close(); }
}

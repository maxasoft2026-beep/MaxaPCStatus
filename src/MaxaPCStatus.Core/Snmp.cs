using System.Net.Sockets;
using System.Text;

namespace MaxaPCStatus.Core;

/// <summary>Малък клиент за SNMP v2c. Само пита (GetBulk), никога не променя нищо в устройството.</summary>
public static class Snmp
{
    /// <summary>Всички стойности под oid: остатъкът от номера → число (long) или текст. null – устройството не отговаря.</summary>
    public static async Task<Dictionary<string, object>?> WalkAsync(string host, string community, string oid, CancellationToken stop, int port = 161)
    {
        using var udp = new UdpClient();
        udp.Connect(host, port); // приема отговори само от това устройство
        var found = new Dictionary<string, object>();
        string at = oid;
        for (int page = 0; page < 40; page++)
        {
            int id = Random.Shared.Next(1, int.MaxValue);
            var ask = Request(id, community, at);
            List<(string Oid, object? Value)>? rows = null;
            for (int attempt = 0; attempt < 2 && rows is null; attempt++)
            {
                await udp.SendAsync(ask, stop);
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(stop);
                wait.CancelAfter(8000); // стар NAS смята таблицата си по 4 секунди
                try { while (rows is null) rows = Response((await udp.ReceiveAsync(wait.Token)).Buffer, id); }
                catch (OperationCanceledException) when (!stop.IsCancellationRequested) { }
                catch (SocketException) { return null; } // портът е затворен
            }
            if (rows is null) return page == 0 ? null : found;
            if (rows.Count == 0) return found;
            foreach (var (o, v) in rows)
            {
                if (!o.StartsWith(oid + ".", StringComparison.Ordinal) || v is null || !found.TryAdd(o[(oid.Length + 1)..], v)) return found;
                at = o;
            }
        }
        return found;
    }

    public static byte[] Request(int id, string community, string oid) =>
        Tlv(0x30, [.. Int(1), .. Tlv(4, Encoding.UTF8.GetBytes(community)), .. Tlv(0xA5, [.. Int(id), .. Int(0), .. Int(20), .. Tlv(0x30, Tlv(0x30, [.. Oid(oid), 5, 0]))])]);

    /// <summary>null, ако не е отговор на този въпрос или е повреден: идва от мрежата и не му се вярва.</summary>
    public static List<(string Oid, object? Value)>? Response(byte[] data, int id)
    {
        try
        {
            var all = Read(data, 0);
            if (all.Tag != 0x30) return null;
            var version = Read(data, all.At);
            var name = Read(data, version.End);
            var pdu = Read(data, name.End);
            if (pdu.Tag != 0xA2) return null;
            var rid = Read(data, pdu.At);
            var error = Read(data, rid.End);
            if (Number(data, rid) != id) return null;
            if (Number(data, error) != 0) return [];
            var list = Read(data, Read(data, error.End).End);
            var r = new List<(string, object?)>();
            for (int i = list.At; i < list.End;)
            {
                var row = Read(data, i);
                var o = Read(data, row.At);
                var v = Read(data, o.End);
                r.Add((OidText(data, o), v.Tag switch
                {
                    2 or 0x41 or 0x42 or 0x43 or 0x46 or 0x47 => Number(data, v),
                    4 => Encoding.UTF8.GetString(data, v.At, v.End - v.At).TrimEnd('\0').Trim(),
                    0x80 or 0x81 or 0x82 => null,
                    _ => "",
                }));
                i = row.End;
            }
            return r;
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or InvalidDataException) { return null; }
    }

    static (int Tag, int At, int End) Read(byte[] d, int i)
    {
        int tag = d[i++], len = d[i++];
        if (len > 127)
        {
            int n = len & 127;
            if (n is 0 or > 3) throw new InvalidDataException();
            for (len = 0; n > 0; n--) len = len << 8 | d[i++];
        }
        if (len > d.Length - i) throw new InvalidDataException();
        return (tag, i, i + len);
    }

    static long Number(byte[] d, (int Tag, int At, int End) t)
    {
        long v = t.End > t.At && t.Tag == 2 && d[t.At] > 127 ? -1 : 0;
        for (int i = t.At; i < t.End; i++) v = v << 8 | d[i];
        return v;
    }

    static string OidText(byte[] d, (int Tag, int At, int End) t)
    {
        var s = new StringBuilder().Append(d[t.At] / 40).Append('.').Append(d[t.At] % 40);
        long v = 0;
        for (int i = t.At + 1; i < t.End; i++)
        {
            v = v << 7 | (long)(d[i] & 127);
            if (d[i] < 128) { s.Append('.').Append(v); v = 0; }
        }
        return s.ToString();
    }

    static byte[] Oid(string text)
    {
        var p = text.Split('.').Select(long.Parse).ToArray();
        var b = new List<byte> { (byte)(p[0] * 40 + p[1]) };
        foreach (long v in p.Skip(2))
        {
            int at = b.Count;
            b.Add((byte)(v & 127));
            for (long x = v >> 7; x > 0; x >>= 7) b.Insert(at, (byte)(128 | x & 127));
        }
        return Tlv(6, [.. b]);
    }

    static byte[] Int(int v)
    {
        var b = BitConverter.GetBytes(v);
        Array.Reverse(b);
        return Tlv(2, [.. b.SkipWhile((x, i) => x == 0 && i < 3 && b[i + 1] < 128)]);
    }

    static byte[] Tlv(int tag, byte[] body) => body.Length < 128 ? [(byte)tag, (byte)body.Length, .. body] : [(byte)tag, 0x82, (byte)(body.Length >> 8), (byte)body.Length, .. body];
}

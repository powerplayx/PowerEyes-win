using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PowerEyes
{
    internal class NetBiosInfo
    {
        public string Name = "";
        public string Workgroup = "";
        public bool Found;
    }

    /// <summary>Small NetBIOS node-status (NBSTAT) client used to read workstation and workgroup names.</summary>
    internal static class NetBiosResolver
    {
        private static readonly Random Rng = new Random();
        private static readonly object RngLock = new object();

        public static Task<NetBiosInfo> ResolveAsync(string ip, CancellationToken ct)
        {
            return Task.Run(() => Resolve(ip, ct), ct);
        }

        private static int NextTransactionId()
        {
            lock (RngLock) return Rng.Next(1, 65535);
        }

        private static NetBiosInfo Resolve(string ip, CancellationToken ct)
        {
            NetBiosInfo info = new NetBiosInfo();
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (ct.IsCancellationRequested) break;
                try
                {
                    using (UdpClient udp = new UdpClient(AddressFamily.InterNetwork))
                    {
                        udp.Client.ReceiveTimeout = attempt == 0 ? 650 : 450;
                        udp.Client.SendTimeout = 600;
                        int tid = NextTransactionId();
                        byte[] query = BuildQuery(tid);
                        udp.Send(query, query.Length, new IPEndPoint(IPAddress.Parse(ip), 137));
                        IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                        byte[] response = udp.Receive(ref remote);
                        if (Parse(response, info) && info.Found) return info;
                    }
                }
                catch (SocketException)
                {
                    // Retry once, then give up quietly.
                }
                catch
                {
                    break;
                }
            }
            return info;
        }

        private static byte[] BuildQuery(int transactionId)
        {
            byte[] p = new byte[12 + 34 + 4];
            p[0] = (byte)(transactionId >> 8);
            p[1] = (byte)(transactionId & 0xFF);
            p[5] = 0x01; // QDCOUNT = 1
            p[12] = 0x20;
            // Wildcard name "*" padded to 16 bytes.
            byte[] name = new byte[16];
            name[0] = (byte)'*';
            int pos = 13;
            for (int i = 0; i < 16; i++)
            {
                p[pos++] = (byte)('A' + ((name[i] >> 4) & 0x0F));
                p[pos++] = (byte)('A' + (name[i] & 0x0F));
            }
            p[pos++] = 0x00;
            p[pos++] = 0x00; p[pos++] = 0x21; // NBSTAT
            p[pos++] = 0x00; p[pos++] = 0x01; // IN
            return p;
        }

        private static bool Parse(byte[] data, NetBiosInfo info)
        {
            if (data == null || data.Length < 12) return false;
            int qd = (data[4] << 8) | data[5];
            int an = (data[6] << 8) | data[7];
            if ((data[2] & 0x80) == 0 || an < 1) return false;
            int off = 12;
            // Skip questions.
            for (int q = 0; q < qd && off < data.Length; q++)
            {
                if (!SkipName(data, ref off)) return false;
                off += 4;
            }
            if (off >= data.Length) return false;
            if (!SkipName(data, ref off)) return false;
            if (off + 10 > data.Length) return false;
            int type = (data[off] << 8) | data[off + 1];
            int rdLength = (data[off + 8] << 8) | data[off + 9];
            off += 10;
            if (type != 0x0021 || off + 1 > data.Length) return false;
            int count = data[off++];
            if (count <= 0) return false;
            string host = "";
            string fallbackHost = "";
            string workgroup = "";
            for (int i = 0; i < count && off + 18 <= data.Length; i++, off += 18)
            {
                StringBuilder sb = new StringBuilder();
                for (int j = 0; j < 15; j++)
                {
                    byte c = data[off + j];
                    sb.Append(c >= 32 && c < 127 ? (char)c : ' ');
                }
                string rawName = sb.ToString().Trim();
                int suffix = data[off + 15];
                bool group = (data[off + 16] & 0x80) != 0;
                if (rawName.Length == 0) continue;
                if (rawName.StartsWith("\u0001\u0002__MSBROWSE__", StringComparison.Ordinal)) continue;
                if (rawName.StartsWith("IS~", StringComparison.OrdinalIgnoreCase) || rawName.StartsWith("__", StringComparison.Ordinal)) continue;
                if (group)
                {
                    if (suffix == 0x00 && workgroup.Length == 0) workgroup = rawName;
                }
                else
                {
                    if (suffix == 0x00 && host.Length == 0) host = rawName;
                    else if (suffix == 0x20 && fallbackHost.Length == 0) fallbackHost = rawName;
                }
            }
            if (host.Length == 0) host = fallbackHost;
            info.Name = host;
            info.Workgroup = workgroup;
            info.Found = host.Length > 0 || workgroup.Length > 0;
            return info.Found;
        }

        private static bool SkipName(byte[] data, ref int off)
        {
            int guard = 0;
            while (off < data.Length && guard++ < 128)
            {
                byte len = data[off];
                if (len == 0) { off++; return true; }
                if ((len & 0xC0) == 0xC0) { off += 2; return off <= data.Length; }
                off += 1 + len;
            }
            return false;
        }
    }
}

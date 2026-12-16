using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace PowerEyes
{
    /// <summary>Offline MAC vendor lookup backed by the embedded IEEE registry extract.</summary>
    internal static class VendorDatabase
    {
        private static readonly object Sync = new object();
        private static Dictionary<string, string> _vendors;
        private static int _count;

        public const string ResourceName = "PowerEyes.Resources.vendor.tsv.gz";

        public static int Count
        {
            get { EnsureLoaded(); return _count; }
        }

        private static void EnsureLoaded()
        {
            if (_vendors != null) return;
            lock (Sync)
            {
                if (_vendors != null) return;
                Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    Assembly asm = Assembly.GetExecutingAssembly();
                    using (Stream raw = asm.GetManifestResourceStream(ResourceName))
                    {
                        if (raw != null)
                        {
                            using (GZipStream gz = new GZipStream(raw, CompressionMode.Decompress))
                            using (StreamReader reader = new StreamReader(gz, Encoding.UTF8))
                            {
                                string line;
                                while ((line = reader.ReadLine()) != null)
                                {
                                    int tab = line.IndexOf('\t');
                                    if (tab <= 0) continue;
                                    string prefix = line.Substring(0, tab).Trim().ToUpperInvariant();
                                    string org = line.Substring(tab + 1).Trim();
                                    if (prefix.Length > 0 && org.Length > 0) map[prefix] = org;
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // A missing vendor table only costs us the friendly manufacturer name.
                }
                _count = map.Count;
                _vendors = map;
            }
        }

        public static string Lookup(string mac)
        {
            if (string.IsNullOrEmpty(mac)) return "";
            EnsureLoaded();
            string hex = mac.Replace(":", "").Replace("-", "").Replace(" ", "").Trim().ToUpperInvariant();
            if (hex.Length < 6) return "";
            string org;
            // Longest prefix wins: MA-S (36 bit), then MA-M (28 bit), then MA-L (24 bit).
            if (hex.Length >= 9 && _vendors.TryGetValue(hex.Substring(0, 9), out org)) return org;
            if (hex.Length >= 7 && _vendors.TryGetValue(hex.Substring(0, 7), out org)) return org;
            if (_vendors.TryGetValue(hex.Substring(0, 6), out org)) return org;
            return "";
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

namespace TJAPlayer3.Common
{
    // CowTaiko: encrypted official-chart pack (.cowpack).
    //
    // Purpose: official charts are distributed as one encrypted pack so
    // the .tja / audio files are not sitting in a folder that can be
    // copied out casually. The pack is decrypted in memory only;
    // plaintext chart/audio files are never written to disk.
    //
    // Format v1:
    //   magic "COWP0001" (8 bytes)
    //   salt (16) | iv (16) | hmac-sha256 (32) | ciphertext
    //   plaintext = ZIP archive containing the chart files plus
    //   "cowpack-manifest.json" ({version, createdUtc, songs:[{id,tja}]})
    //   cipher = AES-256-CBC/PKCS7, encrypt-then-MAC (HMAC over
    //   magic|salt|iv|ciphertext). Keys are PBKDF2-derived from an
    //   embedded passphrase + per-pack salt.
    //
    // SECURITY NOTE: the passphrase is embedded in the exe, so anyone
    // who analyses the binary can extract it and decrypt packs. This
    // is obfuscation / casual-copy prevention, NOT real DRM. Do not
    // rely on it to protect valuable content; that would need a
    // server issuing per-user keys (see docs/donkatsu-feature-plan.md).
    //
    // Virtual paths: charts inside a pack are addressed as
    //   cowpack:<absolute pack path>|<entry name with />
    // e.g. cowpack:C:\...\CowTaikoOfficial\official.cowpack|songs/x/x.tja
    // CDTX / song enumeration / presound understand this scheme.
    public sealed class CCowPack
    {
        public const string Extension = ".cowpack";
        public const string Scheme = "cowpack:";
        private const string ManifestEntry = "cowpack-manifest.json";
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("COWP0001");

        // Embedded passphrase, lightly obfuscated (XOR) so it does not
        // show up as a plain string. See SECURITY NOTE above.
        private static readonly byte[] PassphraseObfuscated =
        {
            0x2a, 0x7f, 0x13, 0x5c, 0x91, 0x04, 0xd8, 0x66, 0x3b, 0xa2,
            0x1e, 0x80, 0x4d, 0xf1, 0x27, 0x59, 0x8c, 0x0b, 0xe4, 0x73,
            0x38, 0xaa, 0x16, 0xc5, 0x6f, 0x22, 0x9d, 0x47, 0xb0, 0x5e,
            0x81, 0x34
        };
        private const byte PassphraseXor = 0x5A;

        public sealed class Song
        {
            [JsonProperty("id")] public string Id { get; set; }
            [JsonProperty("tja")] public string Tja { get; set; }
        }

        private sealed class Manifest
        {
            [JsonProperty("version")] public int Version { get; set; }
            [JsonProperty("createdUtc")] public string CreatedUtc { get; set; }
            [JsonProperty("songs")] public List<Song> Songs { get; set; }
        }

        public string PackPath { get; private set; }
        public List<Song> Songs { get; private set; }
        private readonly Dictionary<string, byte[]> entries =
            new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        private CCowPack() { Songs = new List<Song>(); }

        // ---- virtual paths -------------------------------------------

        public static bool IsVirtualPath(string path)
        {
            return !string.IsNullOrEmpty(path)
                && path.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase);
        }

        public static string MakeVirtualPath(string packPath, string entry)
        {
            return Scheme + Path.GetFullPath(packPath) + "|" + NormalizeEntry(entry);
        }

        // Virtual folder of a virtual chart path (keeps trailing /).
        public static string VirtualFolderOf(string virtualPath)
        {
            string pack, entry;
            if (!TryParseVirtualPath(virtualPath, out pack, out entry)) return null;
            int slash = entry.LastIndexOf('/');
            string dir = slash >= 0 ? entry.Substring(0, slash + 1) : "";
            return Scheme + pack + "|" + dir;
        }

        public static bool TryParseVirtualPath(string path, out string packPath, out string entry)
        {
            packPath = null; entry = null;
            if (!IsVirtualPath(path)) return false;
            string rest = path.Substring(Scheme.Length);
            int bar = rest.IndexOf('|');
            if (bar < 0) return false;
            packPath = rest.Substring(0, bar);
            entry = NormalizeEntry(rest.Substring(bar + 1));
            return packPath.Length > 0;
        }

        // Resolve a file name referenced from inside a pack (e.g. the
        // WAVE: header) against a virtual folder. Returns entry name.
        public static string ResolveEntry(string virtualFolder, string fileName)
        {
            string pack, dir;
            if (!TryParseVirtualPath(virtualFolder, out pack, out dir)) return null;
            if (string.IsNullOrEmpty(fileName)) return null;
            string name = fileName.Replace('\\', '/');
            if (name.StartsWith("/")) name = name.Substring(1);
            return NormalizeEntry(dir + name);
        }

        private static string NormalizeEntry(string entry)
        {
            if (entry == null) return "";
            string e = entry.Replace('\\', '/');
            while (e.StartsWith("./")) e = e.Substring(2);
            return e;
        }

        // ---- loading --------------------------------------------------

        private static readonly Dictionary<string, CCowPack> cache =
            new Dictionary<string, CCowPack>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, DateTime> cacheStamp =
            new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public static CCowPack LoadCached(string packPath)
        {
            string full = Path.GetFullPath(packPath);
            DateTime stamp = File.GetLastWriteTimeUtc(full);
            lock (cache)
            {
                CCowPack hit;
                DateTime hitStamp;
                if (cache.TryGetValue(full, out hit)
                    && cacheStamp.TryGetValue(full, out hitStamp)
                    && hitStamp == stamp)
                    return hit;
                var pack = Load(full);
                cache[full] = pack;
                cacheStamp[full] = stamp;
                return pack;
            }
        }

        public static CCowPack Load(string packPath)
        {
            byte[] plain = Decrypt(File.ReadAllBytes(packPath));
            var pack = new CCowPack { PackPath = Path.GetFullPath(packPath) };
            using (var ms = new MemoryStream(plain))
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Read))
            {
                foreach (var e in zip.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue; // folder
                    using (var s = e.Open())
                    using (var outMs = new MemoryStream())
                    {
                        s.CopyTo(outMs);
                        pack.entries[NormalizeEntry(e.FullName)] = outMs.ToArray();
                    }
                }
            }
            byte[] manifestBytes;
            if (pack.entries.TryGetValue(ManifestEntry, out manifestBytes))
            {
                try
                {
                    var m = JsonConvert.DeserializeObject<Manifest>(
                        Encoding.UTF8.GetString(manifestBytes));
                    if (m != null && m.Songs != null) pack.Songs = m.Songs;
                }
                catch (Exception ex)
                {
                    Trace.TraceWarning("cowpack manifest parse failed: " + ex.Message);
                }
            }
            if (pack.Songs.Count == 0)
            {
                // No usable manifest: every .tja entry is a song.
                foreach (var name in pack.entries.Keys)
                {
                    if (name.EndsWith(".tja", StringComparison.OrdinalIgnoreCase))
                        pack.Songs.Add(new Song { Id = name, Tja = name });
                }
                pack.Songs.Sort((a, b) => string.Compare(a.Tja, b.Tja,
                    StringComparison.OrdinalIgnoreCase));
            }
            return pack;
        }

        public byte[] GetEntryBytes(string entry)
        {
            byte[] data;
            return entries.TryGetValue(NormalizeEntry(entry), out data) ? data : null;
        }

        public bool HasEntry(string entry)
        {
            return entries.ContainsKey(NormalizeEntry(entry));
        }

        // Chart text: UTF-8 (BOM or not) or Shift_JIS, like loose .tja.
        public string GetEntryText(string entry)
        {
            byte[] data = GetEntryBytes(entry);
            if (data == null) return null;
            if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
                return Encoding.UTF8.GetString(data, 3, data.Length - 3);
            try
            {
                return new UTF8Encoding(false, true).GetString(data);
            }
            catch (DecoderFallbackException)
            {
                return Encoding.GetEncoding("Shift_JIS").GetString(data);
            }
        }

        // ---- creation (pack tool) -------------------------------------

        // Pack every file under folder (recursive) into outputPath.
        // Returns the number of songs (.tja entries) packed.
        public static int CreateFromFolder(string folder, string outputPath)
        {
            string root = Path.GetFullPath(folder);
            if (!Directory.Exists(root))
                throw new DirectoryNotFoundException(root);
            var manifest = new Manifest
            {
                Version = 1,
                CreatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                Songs = new List<Song>()
            };
            byte[] zipBytes;
            using (var ms = new MemoryStream())
            {
                using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
                {
                    foreach (string file in Directory.GetFiles(
                        root, "*", SearchOption.AllDirectories))
                    {
                        string name = Path.GetFileName(file);
                        if (name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (string.Equals(name, "player-data.json",
                            StringComparison.OrdinalIgnoreCase))
                            continue;
                        string rel = file.Substring(root.Length)
                            .TrimStart('\\', '/').Replace('\\', '/');
                        if (string.Equals(rel, ManifestEntry,
                            StringComparison.OrdinalIgnoreCase))
                            continue;
                        var entry = zip.CreateEntry(rel, CompressionLevel.Optimal);
                        using (var es = entry.Open())
                        using (var fs = File.OpenRead(file))
                            fs.CopyTo(es);
                        if (rel.EndsWith(".tja", StringComparison.OrdinalIgnoreCase))
                        {
                            manifest.Songs.Add(new Song
                            {
                                Id = rel.Substring(0, rel.Length - 4),
                                Tja = rel
                            });
                        }
                    }
                    manifest.Songs.Sort((a, b) => string.Compare(a.Tja, b.Tja,
                        StringComparison.OrdinalIgnoreCase));
                    var mEntry = zip.CreateEntry(ManifestEntry, CompressionLevel.Optimal);
                    using (var es = mEntry.Open())
                    {
                        byte[] mb = Encoding.UTF8.GetBytes(
                            JsonConvert.SerializeObject(manifest, Formatting.Indented));
                        es.Write(mb, 0, mb.Length);
                    }
                }
                zipBytes = ms.ToArray();
            }
            string outDir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
            File.WriteAllBytes(outputPath, Encrypt(zipBytes));
            return manifest.Songs.Count;
        }

        // ---- crypto ---------------------------------------------------

        private static string Passphrase()
        {
            var bytes = new byte[PassphraseObfuscated.Length];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = (byte)(PassphraseObfuscated[i] ^ PassphraseXor);
            return Encoding.UTF8.GetString(bytes);
        }

        private static void DeriveKeys(byte[] salt, out byte[] encKey, out byte[] macKey)
        {
            using (var pbkdf2 = new Rfc2898DeriveBytes(Passphrase(), salt, 100000))
            {
                encKey = pbkdf2.GetBytes(32);
                macKey = pbkdf2.GetBytes(32);
            }
        }

        private static byte[] Encrypt(byte[] plain)
        {
            var salt = new byte[16];
            var iv = new byte[16];
            using (var rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(salt);
                rng.GetBytes(iv);
            }
            byte[] encKey, macKey;
            DeriveKeys(salt, out encKey, out macKey);
            byte[] cipher;
            using (var aes = new AesCryptoServiceProvider())
            {
                aes.Key = encKey;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using (var enc = aes.CreateEncryptor())
                    cipher = enc.TransformFinalBlock(plain, 0, plain.Length);
            }
            using (var ms = new MemoryStream())
            {
                ms.Write(Magic, 0, Magic.Length);
                ms.Write(salt, 0, salt.Length);
                ms.Write(iv, 0, iv.Length);
                byte[] mac;
                using (var hmac = new HMACSHA256(macKey))
                {
                    var macInput = new byte[Magic.Length + salt.Length + iv.Length + cipher.Length];
                    Buffer.BlockCopy(Magic, 0, macInput, 0, Magic.Length);
                    Buffer.BlockCopy(salt, 0, macInput, Magic.Length, salt.Length);
                    Buffer.BlockCopy(iv, 0, macInput, Magic.Length + salt.Length, iv.Length);
                    Buffer.BlockCopy(cipher, 0, macInput,
                        Magic.Length + salt.Length + iv.Length, cipher.Length);
                    mac = hmac.ComputeHash(macInput);
                }
                ms.Write(mac, 0, mac.Length);
                ms.Write(cipher, 0, cipher.Length);
                return ms.ToArray();
            }
        }

        private static byte[] Decrypt(byte[] data)
        {
            const int headerLen = 8 + 16 + 16 + 32;
            if (data == null || data.Length <= headerLen)
                throw new InvalidDataException("cowpack: file too small");
            for (int i = 0; i < Magic.Length; i++)
                if (data[i] != Magic[i])
                    throw new InvalidDataException("cowpack: bad magic");
            var salt = new byte[16];
            var iv = new byte[16];
            var mac = new byte[32];
            Array.Copy(data, 8, salt, 0, 16);
            Array.Copy(data, 24, iv, 0, 16);
            Array.Copy(data, 40, mac, 0, 32);
            int cipherLen = data.Length - headerLen;
            var cipher = new byte[cipherLen];
            Array.Copy(data, headerLen, cipher, 0, cipherLen);
            byte[] encKey, macKey;
            DeriveKeys(salt, out encKey, out macKey);
            using (var hmac = new HMACSHA256(macKey))
            {
                var macInput = new byte[40 + cipher.Length];
                Buffer.BlockCopy(data, 0, macInput, 0, 40);
                Buffer.BlockCopy(cipher, 0, macInput, 40, cipher.Length);
                byte[] expected = hmac.ComputeHash(macInput);
                int diff = 0;
                for (int i = 0; i < mac.Length; i++) diff |= mac[i] ^ expected[i];
                if (diff != 0)
                    throw new InvalidDataException(
                        "cowpack: MAC mismatch (corrupt pack or wrong key)");
            }
            using (var aes = new AesCryptoServiceProvider())
            {
                aes.Key = encKey;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using (var dec = aes.CreateDecryptor())
                    return dec.TransformFinalBlock(cipher, 0, cipher.Length);
            }
        }
    }
}

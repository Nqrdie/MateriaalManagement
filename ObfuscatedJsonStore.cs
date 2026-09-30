using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace MeteriaalManagement
{
    internal static class ObfuscatedJsonStore
    {
        private const string Header = "MMJSONOBF1:";
        private static readonly byte[] Key = Encoding.UTF8.GetBytes("MateriaalManagement::LocalJsonStore::2026");

        public static void WriteJson(string path, string json)
        {
            File.WriteAllText(path, Obfuscate(json), Encoding.UTF8);
        }

        public static string ReadJson(string path)
        {
            var text = File.ReadAllText(path, Encoding.UTF8);
            return DecodeIfNeeded(text);
        }

        public static string DecodeIfNeeded(string text)
        {
            if (!text.TrimStart().StartsWith(Header, StringComparison.Ordinal))
                return text;

            var trimmed = text.Trim();
            var payload = trimmed[Header.Length..];
            var bytes = Convert.FromBase64String(payload);
            XorInPlace(bytes);

            using var input = new MemoryStream(bytes);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            return Encoding.UTF8.GetString(output.ToArray());
        }

        private static string Obfuscate(string json)
        {
            var jsonBytes = Encoding.UTF8.GetBytes(json);
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
                gzip.Write(jsonBytes, 0, jsonBytes.Length);

            var bytes = output.ToArray();
            XorInPlace(bytes);
            return Header + Convert.ToBase64String(bytes);
        }

        private static void XorInPlace(byte[] bytes)
        {
            for (var index = 0; index < bytes.Length; index++)
                bytes[index] ^= Key[(index * 31 + bytes.Length) % Key.Length];
        }
    }
}

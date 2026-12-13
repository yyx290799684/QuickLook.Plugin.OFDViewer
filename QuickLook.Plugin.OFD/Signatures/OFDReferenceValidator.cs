
using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Digests;

namespace QuickLook.Plugin.OFD.Signatures
{
    public static class OFDReferenceValidator
    {
        public static OFDReferenceDetail Validate(
            ZipArchive archive,
            string fileRef,
            string checkMethod,
            string expectedBase64)
        {
            var result = new OFDReferenceDetail
            {
                FileRef = fileRef,
                CheckMethod = checkMethod,
                Exists = false,
                Valid = false
            };

            try
            {
                string entryName = NormalizePath(fileRef);

                var entry = archive.GetEntry(entryName);

                if (entry == null)
                {
                    result.ErrorMessage =
                        "Referenced file does not exist: " + entryName;

                    return result;
                }

                result.Exists = true;

                byte[] content;

                using (var stream = entry.Open())
                using (var memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    content = memory.ToArray();
                }

                byte[] actual = ComputeHash(
                    content,
                    checkMethod);

                byte[] expected =
                    Convert.FromBase64String(expectedBase64.Trim());

                result.Valid = FixedTimeEquals(
                    actual,
                    expected);

                if (!result.Valid)
                {
                    result.ErrorMessage =
                        "Document digest does not match.";
                }
            }
            catch (Exception ex)
            {
                result.ErrorMessage = ex.Message;
            }

            return result;
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new InvalidDataException("Empty FileRef.");

            path = path.Replace('\\', '/');

            if (path.StartsWith("/"))
                path = path.Substring(1);

            var parts = path.Split('/');

            foreach (string part in parts)
            {
                if (part == "..")
                    throw new InvalidDataException(
                        "Parent path is not allowed.");

                if (part == ".")
                    throw new InvalidDataException(
                        "Current path segment is not allowed.");
            }

            return string.Join("/", parts);
        }

        private static byte[] ComputeHash(
            byte[] data,
            string method)
        {
            string name = (method ?? "").Trim().ToUpperInvariant();

            switch (name)
            {
                case "SM3":
                case "1.2.156.10197.1.401":
                    {
                        var digest = new SM3Digest();

                        digest.BlockUpdate(data, 0, data.Length);

                        byte[] output = new byte[digest.GetDigestSize()];

                        digest.DoFinal(output, 0);

                        return output;
                    }

                case "SHA1":
                case "SHA-1":
                    using (var sha = SHA1.Create())
                        return sha.ComputeHash(data);

                case "SHA256":
                case "SHA-256":
                    using (var sha = SHA256.Create())
                        return sha.ComputeHash(data);

                case "MD5":
                    using (var md5 = MD5.Create())
                        return md5.ComputeHash(data);

                default:
                    throw new NotSupportedException(
                        "Unsupported digest algorithm: " + method);
            }
        }

        private static bool FixedTimeEquals(
            byte[] a,
            byte[] b)
        {
            if (a == null || b == null)
                return false;

            if (a.Length != b.Length)
                return false;

            int diff = 0;

            for (int i = 0; i < a.Length; i++)
                diff |= a[i] ^ b[i];

            return diff == 0;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Digests;

namespace QuickLook.Plugin.OFD.Signatures
{
    public enum OFDVerifyStatus
    {
        Unknown,
        Valid,
        Invalid,
        PartialValid,
        MissingSignature,
        Unsupported
    }

    public sealed class OFDSignatureCheckItem
    {
        public string SignatureId { get; set; }
        public string SignatureType { get; set; }
        public string SignerSubject { get; set; }
        public string SignerIssuer { get; set; }

        public bool ReferenceDigestsValid { get; set; }
        public bool CmsStructureValid { get; set; }
        public bool CmsSignatureValid { get; set; }
        public bool? CertificateTimeValid { get; set; }

        public DateTime? CertificateNotBefore { get; set; }
        public DateTime? CertificateNotAfter { get; set; }

        public OFDVerifyStatus Status { get; set; }

        public string Message { get; set; }
        public string CertificateSerialNumber { get; set; }
        public string CertificateSignatureAlgorithm { get; set; }
        public string CertificatePublicKeyAlgorithm { get; set; }
        public string CertificateVersion { get; set; }
        public string CertificateSubject { get; set; }
        public string CertificateIssuer { get; set; }
        public string CertificateNotBeforeText { get; set; }
        public string CertificateNotAfterText { get; set; }
        public string CertificateStatusText { get; set; }
        public string SignatureAlgorithm { get; set; }
        public string DigestAlgorithm { get; set; }
        public string VerificationDetails { get; set; }

        public List<string> ReferenceErrors { get; private set; }

        public OFDSignatureCheckItem()
        {
            ReferenceErrors = new List<string>();
            Status = OFDVerifyStatus.Unknown;
        }
    }

    public sealed class OFDVerificationSummary
    {
        public string FilePath { get; set; }
        public OFDVerifyStatus Status { get; set; }
        public int SignatureCount { get; set; }
        public int ValidSignatureCount { get; set; }
        public List<OFDSignatureCheckItem> Signatures { get; private set; }
        public List<string> ScanDiagnostics { get; set; }

        public OFDVerificationSummary()
        {
            Signatures = new List<OFDSignatureCheckItem>();
            Status = OFDVerifyStatus.Unknown;
            ScanDiagnostics = new List<string>();
        }
    }

    public sealed class OFDSignatureService
    {
        public OFDVerificationSummary VerifyFile(string ofdFilePath)
        {
            if (string.IsNullOrWhiteSpace(ofdFilePath))
                throw new ArgumentException(
                    "OFD 文件路径不能为空。", "ofdFilePath");

            if (!File.Exists(ofdFilePath))
                throw new FileNotFoundException(
                    "找不到 OFD 文件。", ofdFilePath);

            var summary = new OFDVerificationSummary
            {
                FilePath = ofdFilePath
            };

            using (FileStream fileStream = File.OpenRead(ofdFilePath))
            using (var archive = new ZipArchive(
                fileStream, ZipArchiveMode.Read, false))
            {
                List<string> scanDiagnostics;

                List<OFDSignatureScanItem> scanned =
                    OFDSignatureScanner.Scan(archive, out scanDiagnostics);

                summary.ScanDiagnostics = scanDiagnostics;
                summary.SignatureCount = scanned.Count;

                if (scanned.Count == 0)
                {
                    summary.Status = OFDVerifyStatus.MissingSignature;
                    return summary;
                }

                foreach (OFDSignatureScanItem signature in scanned)
                {
                    OFDSignatureCheckItem item =
                        VerifyOneSignature(archive, signature);

                    summary.Signatures.Add(item);

                    if (item.Status == OFDVerifyStatus.Valid)
                        summary.ValidSignatureCount++;
                }
            }

            // 统计三种签名状态
            int validCount = 0;
            int partialValidCount = 0;
            int invalidCount = 0;

            foreach (OFDSignatureCheckItem item in summary.Signatures)
            {
                switch (item.Status)
                {
                    case OFDVerifyStatus.Valid:
                        validCount++;
                        break;

                    case OFDVerifyStatus.PartialValid:
                        partialValidCount++;
                        break;

                    case OFDVerifyStatus.Invalid:
                        invalidCount++;
                        break;
                }
            }

            // ValidSignatureCount 仍然只统计完整验证通过的签名
            summary.ValidSignatureCount = validCount;

            // 根据所有签名的实际状态确定总体状态
            if (invalidCount > 0)
            {
                summary.Status = OFDVerifyStatus.Invalid;
            }
            else if (partialValidCount > 0)
            {
                summary.Status = OFDVerifyStatus.PartialValid;
            }
            else if (validCount == summary.SignatureCount &&
                     summary.SignatureCount > 0)
            {
                summary.Status = OFDVerifyStatus.Valid;
            }
            else
            {
                summary.Status = OFDVerifyStatus.Unknown;
            }

            return summary;
        }

        private OFDSignatureCheckItem VerifyOneSignature(
            ZipArchive archive,
            OFDSignatureScanItem signature)
        {
            var result = new OFDSignatureCheckItem
            {
                SignatureId = signature.SignatureId,
                SignatureType = signature.SignatureType
            };

            if (signature.SignedValueBytes == null ||
                signature.SignedValueBytes.Length == 0)
            {
                result.Status = OFDVerifyStatus.Invalid;
                result.Message = "找不到 SignedValue.dat 或签名值内容为空。";
                return result;
            }

            if (signature.References == null ||
                signature.References.Count == 0)
            {
                result.Status = OFDVerifyStatus.Invalid;
                result.Message = "签名中没有 References。";
                return result;
            }

            result.ReferenceDigestsValid =
                VerifyReferences(archive, signature, result.ReferenceErrors);

            OFDCmsVerifyResult cms = OFDCmsVerifier.Verify(
                signature.SignedValueBytes,
                signature.SignatureXmlBytes);

            result.CmsStructureValid = cms.StructureValid;
            result.CmsSignatureValid = cms.SignatureValid;
            result.SignerSubject = cms.SignerSubject;
            result.SignerIssuer = cms.SignerIssuer;
            result.CertificateTimeValid = cms.CertificateTimeValid;
            result.CertificateNotBefore = cms.CertificateNotBefore;
            result.CertificateNotAfter = cms.CertificateNotAfter;
            result.CertificateSerialNumber =
    cms.CertificateSerialNumber;

            result.CertificateSignatureAlgorithm =
                cms.CertificateSignatureAlgorithm;

            result.CertificatePublicKeyAlgorithm =
                cms.CertificatePublicKeyAlgorithm;

            result.CertificateVersion =
                cms.CertificateVersion;

            result.CertificateSubject =
                cms.CertificateSubject;

            result.CertificateIssuer =
                cms.CertificateIssuer;

            result.SignatureAlgorithm =
                cms.SignatureAlgorithm;

            result.DigestAlgorithm =
                cms.DigestAlgorithm;

            result.CertificateNotBeforeText =
                cms.CertificateNotBefore.HasValue
                    ? cms.CertificateNotBefore.Value.ToString("yyyy-MM-dd HH:mm:ss")
                    : "";

            result.CertificateNotAfterText =
                cms.CertificateNotAfter.HasValue
                    ? cms.CertificateNotAfter.Value.ToString("yyyy-MM-dd HH:mm:ss")
                    : "";

            result.CertificateStatusText =
                cms.CertificateTimeValid == true
                    ? "证书在有效期内"
                    : cms.CertificateTimeValid == false
                        ? "证书已过期或尚未生效"
                        : "无法判断证书有效期";

            if (!result.ReferenceDigestsValid ||
                !result.CmsStructureValid ||
                !result.CmsSignatureValid)
            {
                result.Status = OFDVerifyStatus.Invalid;

                var messages = new List<string>();

                if (!result.ReferenceDigestsValid)
                    messages.Add("一个或多个文件摘要不匹配。");

                if (!result.CmsStructureValid ||
                    !result.CmsSignatureValid)
                {
                    messages.Add(cms.ErrorMessage ??
                        "CMS 签名验证失败。");
                }

                result.Message = string.Join(" ", messages);
                return result;
            }

            // 当前代码没有验证证书链、吊销状态及时间戳。
            // 所以不能把“密码学签名通过”直接标为完整可信。
            if (result.CertificateTimeValid == false)
            {
                result.Status = OFDVerifyStatus.Invalid;
                result.Message =
                    "文件摘要和 CMS 签名通过，但签名证书当前已过期或尚未生效。";
                return result;
            }

            result.Status = OFDVerifyStatus.PartialValid;
            result.Message =
                "文件摘要和 CMS 签名值验证通过；证书信任链、吊销状态和时间戳尚未验证。";

            return result;
        }

        private bool VerifyReferences(
            ZipArchive archive,
            OFDSignatureScanItem signature,
            List<string> errors)
        {
            bool allValid = true;

            foreach (OFDSignatureReference reference in signature.References)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(reference.FileRef) ||
                        string.IsNullOrWhiteSpace(reference.CheckValue))
                    {
                        errors.Add("Reference 缺少 FileRef 或 CheckValue。");
                        allValid = false;
                        continue;
                    }

                    string path = ResolveReferencePath(
                        signature.SignatureXmlPath,
                        reference.FileRef);

                    ZipArchiveEntry entry = archive.Entries.FirstOrDefault(e =>
                        string.Equals(
                            NormalizePath(e.FullName),
                            path,
                            StringComparison.OrdinalIgnoreCase));

                    if (entry == null)
                    {
                        errors.Add("找不到被签名文件：" + reference.FileRef);
                        allValid = false;
                        continue;
                    }

                    byte[] fileBytes = ReadEntry(entry);
                    byte[] actualHash = ComputeDigest(
                        signature.CheckMethod, fileBytes);

                    byte[] expectedHash;
                    try
                    {
                        expectedHash =
                            Convert.FromBase64String(reference.CheckValue.Trim());
                    }
                    catch
                    {
                        errors.Add("CheckValue 不是有效的 Base64：" +
                            reference.FileRef);
                        allValid = false;
                        continue;
                    }

                    if (!FixedTimeEquals(actualHash, expectedHash))
                    {
                        errors.Add("摘要不匹配：" + reference.FileRef);
                        allValid = false;
                    }
                }
                catch (Exception ex)
                {
                    errors.Add(reference.FileRef + "：" + ex.Message);
                    allValid = false;
                }
            }

            return allValid;
        }

        private static byte[] ComputeDigest(string method, byte[] data)
        {
            string name = (method ?? string.Empty).Trim().ToUpperInvariant();

            if (name == "SM3" ||
                name == "1.2.156.10197.1.401")
            {
                var digest = new SM3Digest();
                digest.BlockUpdate(data, 0, data.Length);

                byte[] output = new byte[digest.GetDigestSize()];
                digest.DoFinal(output, 0);
                return output;
            }

            if (name == "SHA256" ||
                name == "SHA-256" ||
                name == "2.16.840.1.101.3.4.2.1")
            {
                using (SHA256 sha = SHA256.Create())
                    return sha.ComputeHash(data);
            }

            if (name == "SHA1" ||
                name == "SHA-1" ||
                name == "1.3.14.3.2.26")
            {
                using (SHA1 sha = SHA1.Create())
                    return sha.ComputeHash(data);
            }

            if (name == "MD5" ||
                name == "1.2.840.113549.2.5")
            {
                using (MD5 md5 = MD5.Create())
                    return md5.ComputeHash(data);
            }

            throw new NotSupportedException(
                "暂不支持摘要算法：" + method);
        }

        private static byte[] ReadEntry(ZipArchiveEntry entry)
        {
            const long MaxEntrySize = 128 * 1024 * 1024;

            if (entry.Length > MaxEntrySize)
                throw new InvalidDataException(
                    "被签名文件过大：" + entry.FullName);

            using (Stream input = entry.Open())
            using (var output = new MemoryStream())
            {
                input.CopyTo(output);
                return output.ToArray();
            }
        }

        private static string ResolveReferencePath(
            string signatureXmlPath, string fileRef)
        {
            string path = fileRef.Trim().Replace('\\', '/');

            if (path.StartsWith("/", StringComparison.Ordinal))
                return NormalizePath(path);

            int slash = signatureXmlPath.LastIndexOf('/');
            string directory = slash >= 0
                ? signatureXmlPath.Substring(0, slash + 1)
                : string.Empty;

            return NormalizePath(directory + path);
        }

        private static string NormalizePath(string path)
        {
            var parts = new List<string>();

            foreach (string part in (path ?? string.Empty)
                .Replace('\\', '/').Split('/'))
            {
                if (part.Length == 0 || part == ".")
                    continue;

                if (part == "..")
                {
                    if (parts.Count == 0)
                        throw new InvalidDataException("ZIP 路径越界。");

                    parts.RemoveAt(parts.Count - 1);
                }
                else
                {
                    parts.Add(part);
                }
            }

            return string.Join("/", parts);
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
                return false;

            int diff = 0;

            for (int i = 0; i < a.Length; i++)
                diff |= a[i] ^ b[i];

            return diff == 0;
        }
    }
}
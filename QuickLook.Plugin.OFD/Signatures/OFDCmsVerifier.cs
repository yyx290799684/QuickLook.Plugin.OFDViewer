
using System;
using System.Collections.Generic;

using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Cms;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Cms;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Utilities;
using Org.BouncyCastle.X509;

namespace QuickLook.Plugin.OFD.Signatures
{
    internal sealed class OFDCmsVerifyResult
    {
        public bool StructureValid { get; set; }
        public bool SignatureValid { get; set; }

        public string ErrorMessage { get; set; }

        public string SignerSubject { get; set; }
        public string SignerIssuer { get; set; }

        public DateTime? CertificateNotBefore { get; set; }
        public DateTime? CertificateNotAfter { get; set; }
        public bool? CertificateTimeValid { get; set; }

        public string CertificateSerialNumber { get; set; }
        public string CertificateSignatureAlgorithm { get; set; }
        public string CertificatePublicKeyAlgorithm { get; set; }
        public string CertificateVersion { get; set; }
        public string CertificateSubject { get; set; }
        public string CertificateIssuer { get; set; }

        public string SignatureAlgorithm { get; set; }
        public string DigestAlgorithm { get; set; }

        // HTML 诊断字段
        public string CmsDigestAlgorithmOid { get; set; }
        public string CmsEncryptionAlgorithmOid { get; set; }
        public string CertificatePublicKeyOid { get; set; }

        public List<string> Diagnostics { get; set; }
            = new List<string>();
    }

    internal static class OFDCmsVerifier
    {
        private const string OfdSm2CmsOid =
            "1.2.156.10197.6.1.4.2.2";

        private const string Sm3Oid =
            "1.2.156.10197.1.401";

        private const string Sm2SignatureOid =
            "1.2.156.10197.1.501";

        private const string Sm2PublicKeySignatureOid =
            "1.2.156.10197.1.301.1";

        public static OFDCmsVerifyResult Verify(
            byte[] signedValue,
            byte[] detachedContent)
        {
            var result = new OFDCmsVerifyResult();

            if (signedValue == null || signedValue.Length == 0)
            {
                result.ErrorMessage = "SignedValue.dat 为空。";
                return result;
            }

            if (detachedContent == null || detachedContent.Length == 0)
            {
                result.ErrorMessage = "待验证的签名 XML 内容为空。";
                return result;
            }

            try
            {
                result.Diagnostics.Add("开始解析 SignedValue.dat。");

                Asn1Object root =
                    Asn1Object.FromByteArray(signedValue);

                Asn1Sequence outer =
                    Asn1Sequence.GetInstance(root);

                if (outer.Count < 2)
                {
                    throw new InvalidOperationException(
                        "SignedValue ASN.1 外层结构不完整。");
                }

                DerObjectIdentifier outerOid =
                    DerObjectIdentifier.GetInstance(outer[0]);

                result.Diagnostics.Add(
                    "SignedValue 外层 OID：" + outerOid.Id);

                if (!string.Equals(
                    outerOid.Id,
                    OfdSm2CmsOid,
                    StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "不支持的 SignedValue 外层 OID：" +
                        outerOid.Id);
                }

                Asn1TaggedObject tagged =
                    Asn1TaggedObject.GetInstance(outer[1]);

                Asn1Sequence signedDataSequence =
                    Asn1Sequence.GetInstance(tagged, true);

                SignedData signedData =
                    SignedData.GetInstance(signedDataSequence);

                var contentInfo = new ContentInfo(
                    CmsObjectIdentifiers.SignedData,
                    signedData);

                var cms = new CmsSignedData(
                    new CmsProcessableByteArray(detachedContent),
                    contentInfo);

                result.StructureValid = true;

                result.Diagnostics.Add(
                    "CMS SignedData 结构解析成功。");

                SignerInformationStore signerStore =
                    cms.GetSignerInfos();

                ICollection<SignerInformation> signers =
                    signerStore.GetSigners();

                if (signers == null || signers.Count == 0)
                {
                    result.ErrorMessage =
                        "CMS 中没有签名者信息。";

                    return result;
                }

                result.Diagnostics.Add(
                    "CMS 签名者数量：" + signers.Count);

                var certificates = cms.GetCertificates();

                bool allSignaturesValid = true;

                foreach (SignerInformation signer in signers)
                {
                    result.CmsDigestAlgorithmOid =
                        signer.DigestAlgOid;

                    result.CmsEncryptionAlgorithmOid =
                        signer.EncryptionAlgOid;

                    result.SignatureAlgorithm =
                        signer.EncryptionAlgOid;

                    result.DigestAlgorithm =
                        signer.DigestAlgOid;

                    result.Diagnostics.Add(
                        "CMS DigestAlgOid：" +
                        signer.DigestAlgOid);

                    result.Diagnostics.Add(
                        "CMS EncryptionAlgOid：" +
                        signer.EncryptionAlgOid);

                    IEnumerable<X509Certificate> matches =
                        certificates.EnumerateMatches(
                            signer.SignerID);

                    X509Certificate cert = null;

                    foreach (X509Certificate candidate in matches)
                    {
                        cert = candidate;
                        break;
                    }

                    if (cert == null)
                    {
                        result.ErrorMessage =
                            "CMS 中找不到与签名者匹配的证书。";

                        return result;
                    }

                    result.SignerSubject =
                        cert.SubjectDN.ToString();

                    result.SignerIssuer =
                        cert.IssuerDN.ToString();

                    result.CertificateSubject =
                        cert.SubjectDN.ToString();

                    result.CertificateIssuer =
                        cert.IssuerDN.ToString();

                    result.CertificateNotBefore =
                        cert.NotBefore;

                    result.CertificateNotAfter =
                        cert.NotAfter;

                    DateTime now = DateTime.UtcNow;

                    result.CertificateTimeValid =
                        now >= cert.NotBefore.ToUniversalTime() &&
                        now <= cert.NotAfter.ToUniversalTime();

                    result.CertificateSerialNumber =
                        cert.SerialNumber.ToString(16);

                    result.CertificateSignatureAlgorithm =
                        cert.SigAlgName;

                    result.CertificateVersion =
                        cert.Version.ToString();

                    result.CertificatePublicKeyAlgorithm =
                        cert.GetPublicKey().GetType().Name;

                    result.CertificatePublicKeyOid =
                        cert.CertificateStructure
                            .SubjectPublicKeyInfo
                            .Algorithm
                            .Algorithm
                            .Id;

                    result.Diagnostics.Add(
                        "证书公钥算法 OID：" +
                        result.CertificatePublicKeyOid);

                    // 不再直接调用 signer.Verify(cert.GetPublicKey())。
                    // 对铁路 OFD 中出现的 SM2 算法标识进行显式兼容。
                    bool signatureValid =
                        VerifySignerManually(
                            signer,
                            cert,
                            detachedContent,
                            result);

                    if (!signatureValid)
                    {
                        allSignaturesValid = false;

                        result.SignatureValid = false;

                        if (string.IsNullOrEmpty(result.ErrorMessage))
                        {
                            result.ErrorMessage =
                                "SM2 签名值验证失败。";
                        }

                        return result;
                    }

                    result.Diagnostics.Add(
                        "当前 CMS 签名者的密码学验签通过。");
                }

                result.SignatureValid = allSignaturesValid;

                if (result.SignatureValid)
                {
                    result.Diagnostics.Add(
                        "所有 CMS 签名者均验证通过。");
                }

                return result;
            }
            catch (Exception ex)
            {
                result.SignatureValid = false;
                result.ErrorMessage = ex.Message;

                result.Diagnostics.Add(
                    "CMS 验签异常：" + ex.GetType().FullName);

                result.Diagnostics.Add(
                    "异常信息：" + ex.Message);

                return result;
            }
        }


        private static bool VerifySignerManually(
            SignerInformation signer,
            X509Certificate cert,
            byte[] detachedContent,
            OFDCmsVerifyResult result)
        {
            string digestOid = signer.DigestAlgOid;
            string encryptionOid = signer.EncryptionAlgOid;

            result.Diagnostics.Add(
                "开始执行手工 SM2/SM3 算法兼容验证。");

            const string Sm3Oid = "1.2.156.10197.1.401";
            const string Sm2SignatureOid = "1.2.156.10197.1.501";
            const string Sm2PublicKeySignatureOid = "1.2.156.10197.1.301.1";

            bool supportedSm2 =
                string.Equals(digestOid, Sm3Oid, StringComparison.Ordinal) &&
                (
                    string.Equals(
                        encryptionOid,
                        Sm2PublicKeySignatureOid,
                        StringComparison.Ordinal) ||
                    string.Equals(
                        encryptionOid,
                        Sm2SignatureOid,
                        StringComparison.Ordinal)
                );

            if (!supportedSm2)
            {
                result.ErrorMessage =
                    "不支持的 CMS 算法组合。Digest OID=" +
                    digestOid +
                    "，Encryption OID=" +
                    encryptionOid;

                return false;
            }

            result.Diagnostics.Add(
                "算法映射：SM3 + " + encryptionOid +
                " -> SM3WITHSM2");

            byte[] contentDigest =
                DigestUtilities.CalculateDigest("SM3", detachedContent);

            // BouncyCastle 2.4.0 使用 SignedAttributes 属性。
            AttributeTable signedAttributes =
                signer.SignedAttributes;

            byte[] signatureInput;

            if (signedAttributes != null)
            {
                result.Diagnostics.Add(
                    "CMS 存在 signed attributes。");

                // AttributeTable 使用 GetAll，而不是 Get。
                // 同时明确使用 CMS Attribute 类型，避免与 System.Attribute 冲突。
                Org.BouncyCastle.Asn1.Asn1EncodableVector messageDigestAttributes =
     signedAttributes.GetAll(CmsAttributes.MessageDigest);

                if (messageDigestAttributes == null || messageDigestAttributes.Count == 0)
                {
                    throw new InvalidOperationException(
                        "CMS signed attributes 中缺少 messageDigest。");
                }

                Org.BouncyCastle.Asn1.Cms.Attribute messageDigestAttribute =
                    Org.BouncyCastle.Asn1.Cms.Attribute.GetInstance(
                        messageDigestAttributes[0]);

                Asn1Set digestValues =
                    messageDigestAttribute.AttrValues;

                if (digestValues == null || digestValues.Count != 1)
                {
                    result.ErrorMessage =
                        "CMS messageDigest 属性格式不正确。";

                    return false;
                }

                byte[] cmsMessageDigest =
                    Asn1OctetString.GetInstance(
                        digestValues[0]).GetOctets();

                if (!Arrays.ConstantTimeAreEqual(
                    contentDigest,
                    cmsMessageDigest))
                {
                    result.ErrorMessage =
                        "CMS messageDigest 与 Signature.xml 的 SM3 摘要不匹配。";

                    result.Diagnostics.Add(
                        "messageDigest 比对失败。");

                    return false;
                }

                result.Diagnostics.Add(
                    "CMS messageDigest 与原始 Signature.xml 摘要匹配。");

                // 使用 CMS 签名属性的 DER 编码作为签名输入。
                signatureInput =
                    signer.GetEncodedSignedAttributes();

                if (signatureInput == null || signatureInput.Length == 0)
                {
                    result.ErrorMessage =
                        "无法获取 CMS signed attributes 的 DER 编码。";

                    return false;
                }
            }
            else
            {
                result.Diagnostics.Add(
                    "CMS 不存在 signed attributes，直接验证原始内容。");

                signatureInput = detachedContent;
            }

            byte[] signatureBytes = signer.GetSignature();

            if (signatureBytes == null || signatureBytes.Length == 0)
            {
                result.ErrorMessage = "CMS 签名值为空。";
                return false;
            }

            result.Diagnostics.Add(
                "签名值长度：" + signatureBytes.Length + " 字节。");

            try
            {
                ISigner sm2Signer =
                    SignerUtilities.GetSigner("SM3WITHSM2");

                sm2Signer.Init(false, cert.GetPublicKey());

                sm2Signer.BlockUpdate(
                    signatureInput,
                    0,
                    signatureInput.Length);

                bool valid =
                    sm2Signer.VerifySignature(signatureBytes);

                result.Diagnostics.Add(
                    "SM3WITHSM2 验签结果：" +
                    (valid ? "通过" : "失败"));

                if (!valid)
                {
                    result.ErrorMessage =
                        "SM3WITHSM2 密码学签名值验证失败。";
                }

                return valid;
            }
            catch (Exception ex)
            {
                result.Diagnostics.Add(
                    "SM2 验签异常：" + ex.Message);

                result.ErrorMessage =
                    "SM2 验签异常：" + ex.Message;

                return false;
            }
        }

    }
}

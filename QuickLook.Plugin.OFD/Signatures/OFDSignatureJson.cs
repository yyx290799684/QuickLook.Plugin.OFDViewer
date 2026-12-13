using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace QuickLook.Plugin.OFD.Signatures
{
    internal static class OFDSignatureJson
    {
        public static string Serialize(OFDVerificationSummary summary)
        {
            var data = new
            {
                filePath = summary.FilePath,
                status = summary.Status.ToString(),
                signatureCount = summary.SignatureCount,
                validSignatureCount = summary.ValidSignatureCount,
                scanDiagnostics = summary.ScanDiagnostics,
                signatures = summary.Signatures.Select(s => new
                {
                    signatureId = s.SignatureId,
                    signatureType = s.SignatureType,
                    status = s.Status.ToString(),
                    message = s.Message,

                    referenceDigestsValid = s.ReferenceDigestsValid,
                    cmsStructureValid = s.CmsStructureValid,
                    cmsSignatureValid = s.CmsSignatureValid,

                    signerSubject = s.SignerSubject,
                    signerIssuer = s.SignerIssuer,

                    certificate = new
                    {
                        subject = s.CertificateSubject,
                        issuer = s.CertificateIssuer,
                        serialNumber = s.CertificateSerialNumber,
                        version = s.CertificateVersion,
                        signatureAlgorithm = s.CertificateSignatureAlgorithm,
                        publicKeyAlgorithm = s.CertificatePublicKeyAlgorithm,
                        notBefore = s.CertificateNotBeforeText,
                        notAfter = s.CertificateNotAfterText,
                        status = s.CertificateStatusText,
                        timeValid = s.CertificateTimeValid
                    },

                    signatureAlgorithm = s.SignatureAlgorithm,
                    digestAlgorithm = s.DigestAlgorithm,

                    referenceErrors = s.ReferenceErrors
                }).ToArray()
            };

            var serializer = new JavaScriptSerializer
            {
                MaxJsonLength = int.MaxValue
            };

            return serializer.Serialize(data);
        }
    }
}
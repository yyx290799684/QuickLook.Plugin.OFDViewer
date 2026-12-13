
using System;
using System.Collections.Generic;

namespace QuickLook.Plugin.OFD.Signatures
{
    public enum OFDSignatureStatus
    {
        NoSignature,
        Valid,
        Invalid,
        Untrusted,
        Expired,
        Indeterminate
    }

    public class OFDVerificationResult
    {
        public bool HasSignature { get; set; }

        public OFDSignatureStatus OverallStatus { get; set; }

        public string Message { get; set; }

        public DateTime VerificationTime { get; set; }

        public List<OFDSignatureDetail> Signatures { get; set; }
            = new List<OFDSignatureDetail>();
    }

    public class OFDSignatureDetail
    {
        public string Id { get; set; }

        public string Type { get; set; }

        public string SignerName { get; set; }

        public string SignatureMethod { get; set; }

        public string DigestMethod { get; set; }

        public string SignedValuePath { get; set; }

        public bool DigestValid { get; set; }

        public bool SignatureValueValid { get; set; }

        public bool? CertificateValid { get; set; }

        public bool? CertificateTrusted { get; set; }

        public bool? SealValid { get; set; }

        public bool? TimestampValid { get; set; }

        public OFDSignatureStatus Status { get; set; }

        public string ErrorMessage { get; set; }

        public List<OFDReferenceDetail> References { get; set; }
            = new List<OFDReferenceDetail>();
    }

    public class OFDReferenceDetail
    {
        public string FileRef { get; set; }

        public string CheckMethod { get; set; }

        public bool Exists { get; set; }

        public bool Valid { get; set; }

        public string ErrorMessage { get; set; }
    }
}

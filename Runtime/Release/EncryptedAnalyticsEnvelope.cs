using System;

namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Network-visible encrypted envelope.
    ///
    /// The actual postural analytics are inside ciphertextB64.
    /// </summary>
    [Serializable]
    public class EncryptedAnalyticsEnvelope
    {
        public string protocolVersion;

        public string algorithm;

        public string keyId;

        public string aad;

        public string nonceB64;

        public string ciphertextB64;

        public string tagB64;
    }
}
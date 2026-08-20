using System;

namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Network-visible envelope for public-key protected
    /// postural analytics.
    ///
    /// No postural analytics are visible until the recipient
    /// successfully unwraps the fresh payload key and decrypts
    /// the payload.
    /// </summary>
    [Serializable]
    public class EnvelopeEncryptedMessage
    {
        public string protocolVersion;

        public string scheme;

        public string tier;

        public string recipientId;

        public string recipientKeyId;


        // Ephemeral X25519 sender public key
        public string ephemeralPublicKeyB64;


        // HKDF
        public string hkdfSaltB64;


        // Wrapped fresh AES payload key
        public string wrapAad;

        public string wrapNonceB64;

        public string wrappedKeyCiphertextB64;

        public string wrappedKeyTagB64;


        // Actual encrypted analytics payload
        public string payloadAad;

        public string payloadNonceB64;

        public string payloadCiphertextB64;

        public string payloadTagB64;
    }
}
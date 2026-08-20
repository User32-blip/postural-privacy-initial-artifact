using System;
using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    public enum RecipientTier
    {
        Analytics,
        ClinicalRaw
    }


    /// <summary>
    /// Public encryption identity for an authorized recipient.
    ///
    /// IMPORTANT:
    /// This object contains PUBLIC key material only.
    /// Recipient private keys must never be placed in Unity.
    /// </summary>
    [CreateAssetMenu(
        fileName = "RecipientPublicKey",
        menuName =
            "Postural Privacy/Recipient Public Key"
    )]
    public class RecipientPublicKeyProfile
        : ScriptableObject
    {
        // ==================================================
        // RECIPIENT
        // ==================================================

        [Header("Recipient")]

        [SerializeField]
        private string recipientId =
            "recipient";


        [SerializeField]
        private RecipientTier tier =
            RecipientTier.Analytics;


        // ==================================================
        // KEY
        // ==================================================

        [Header("Public Key")]

        [SerializeField]
        private string keyId =
            "x25519-key-v1";


        [Tooltip(
            "Base64-encoded 32-byte X25519 PUBLIC key. " +
            "Never place a recipient private key here."
        )]
        [SerializeField]
        private string x25519PublicKeyB64 =
            "";


        // ==================================================
        // PUBLIC API
        // ==================================================

        public string RecipientId =>
            recipientId;


        public RecipientTier Tier =>
            tier;


        public string KeyId =>
            keyId;


        public string Algorithm =>
            "X25519";


        public string PublicKeyBase64 =>
            x25519PublicKeyB64;


        /// <summary>
        /// Decode and validate the recipient public key.
        /// </summary>
        public byte[] GetPublicKeyBytes()
        {
            if (
                string.IsNullOrWhiteSpace(
                    x25519PublicKeyB64
                )
            )
            {
                throw new InvalidOperationException(
                    $"Recipient '{recipientId}' has no " +
                    "X25519 public key."
                );
            }


            byte[] keyBytes;


            try
            {
                keyBytes =
                    Convert.FromBase64String(
                        x25519PublicKeyB64.Trim()
                    );
            }
            catch (Exception e)
            {
                throw new InvalidOperationException(
                    $"Recipient '{recipientId}' public key " +
                    "is not valid Base64.",
                    e
                );
            }


            if (keyBytes.Length != 32)
            {
                throw new InvalidOperationException(
                    $"Recipient '{recipientId}' X25519 public " +
                    $"key must be 32 bytes; received " +
                    $"{keyBytes.Length}."
                );
            }


            return keyBytes;
        }
    }
}
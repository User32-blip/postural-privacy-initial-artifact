using System;
using System.Net.Sockets;
using System.Text;

using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Sends raw CoP telemetry only to the authorized
    /// clinical recipient using public-key envelope encryption.
    ///
    /// Scheme:
    /// X25519 + HKDF-SHA256 + AES-256-GCM
    ///
    /// This is an HPKE-style construction, not an
    /// RFC 9180 HPKE implementation.
    /// </summary>
    public class EnvelopeEncryptedClinicalCopSender
        : MonoBehaviour
    {
        // ==================================================
        // INPUT
        // ==================================================

        [Header("CoP Source")]

        [SerializeField]
        private CopTelemetrySource source;


        // ==================================================
        // RECIPIENT
        // ==================================================

        [Header("Clinical Recipient")]

        [SerializeField]
        private RecipientPublicKeyProfile recipient;


        // ==================================================
        // NETWORK
        // ==================================================

        [Header("UDP")]

        [SerializeField]
        private string host =
            "127.0.0.1";


        [SerializeField]
        private int port =
            5056;


        // ==================================================
        // INTERNAL
        // ==================================================

        private UdpClient udpClient;

        private SecureRandom random;


        // ==================================================
        // START
        // ==================================================

        private void Start()
        {
            if (source == null)
            {
                source =
                    GetComponent<CopTelemetrySource>();
            }


            if (source == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Clinical CoP sender: " +
                    "No CoP telemetry source found."
                );

                enabled =
                    false;

                return;
            }


            if (recipient == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Clinical CoP sender: " +
                    "No recipient profile assigned."
                );

                enabled =
                    false;

                return;
            }


            if (
                recipient.Tier !=
                RecipientTier.ClinicalRaw
            )
            {
                Debug.LogError(
                    "[PosturalPrivacy] Clinical CoP sender: " +
                    "Recipient must have ClinicalRaw tier."
                );

                enabled =
                    false;

                return;
            }


            random =
                new SecureRandom();


            udpClient =
                new UdpClient();


            source.SampleAvailable +=
                OnSample;


            Debug.Log(
                "[PosturalPrivacy] CLINICAL RAW CoP ENVELOPE ACTIVE | " +
                $"Recipient={recipient.RecipientId} | " +
                $"Key={recipient.KeyId} | " +
                $"Target={host}:{port}"
            );
        }


        // ==================================================
        // RAW CoP SAMPLE
        // ==================================================

        private void OnSample(
            CopTelemetrySample sample)
        {
            long protectedRawStart =
    RuntimeLatencyRecorder.StartTimer();
            byte[] plaintext =
                null;


            byte[] payloadKey =
                null;


            byte[] payloadNonce =
                null;


            byte[] payloadCiphertext =
                null;


            byte[] payloadTag =
                null;


            byte[] ephemeralPrivateBytes =
                null;


            byte[] ephemeralPublicBytes =
                null;


            byte[] recipientPublicBytes =
                null;


            byte[] sharedSecret =
                null;


            byte[] hkdfSalt =
                null;


            byte[] wrappingKey =
                null;


            byte[] wrapNonce =
                null;


            byte[] wrappedKeyCiphertext =
                null;


            byte[] wrappedKeyTag =
                null;


            try
            {
                // ==========================================
                // SERIALIZE RAW CoP
                // ==========================================

                string json =
                    RawCopTelemetrySerializer.ToJson(
                        sample
                    );


                plaintext =
                    Encoding.UTF8.GetBytes(
                        json
                    );


                // ==========================================
                // FRESH PAYLOAD KEY
                // ==========================================

                payloadKey =
                    EnvelopeCrypto.GenerateRandomBytes(
                        random,
                        EnvelopeCrypto.AES_KEY_BYTES
                    );


                payloadNonce =
                    EnvelopeCrypto.GenerateRandomBytes(
                        random,
                        EnvelopeCrypto.NONCE_BYTES
                    );


                string payloadAad =
                    "postural-privacy|v2|" +
                    "clinical-raw-cop|payload|" +
                    recipient.RecipientId +
                    "|" +
                    recipient.KeyId;


                EnvelopeCrypto.EncryptAesGcm(
                    payloadKey,
                    payloadNonce,
                    plaintext,
                    payloadAad,
                    out payloadCiphertext,
                    out payloadTag
                );


                // ==========================================
                // EPHEMERAL X25519
                // ==========================================

                X25519PrivateKeyParameters
                    ephemeralPrivate =
                        new X25519PrivateKeyParameters(
                            random
                        );


                X25519PublicKeyParameters
                    ephemeralPublic =
                        ephemeralPrivate
                            .GeneratePublicKey();


                ephemeralPrivateBytes =
                    ephemeralPrivate
                        .GetEncoded();


                ephemeralPublicBytes =
                    ephemeralPublic
                        .GetEncoded();


                // ==========================================
                // RECIPIENT PUBLIC KEY
                // ==========================================

                recipientPublicBytes =
                    recipient.GetPublicKeyBytes();


                X25519PublicKeyParameters
                    recipientPublic =
                        new X25519PublicKeyParameters(
                            recipientPublicBytes,
                            0
                        );


                // ==========================================
                // X25519 AGREEMENT
                // ==========================================

                sharedSecret =
                    EnvelopeCrypto
                        .CalculateX25519SharedSecret(
                            ephemeralPrivate,
                            recipientPublic
                        );


                // ==========================================
                // HKDF
                // ==========================================

                hkdfSalt =
                    EnvelopeCrypto.GenerateRandomBytes(
                        random,
                        EnvelopeCrypto.HKDF_SALT_BYTES
                    );


                string hkdfInfo =
                    "postural-privacy-envelope|v2|" +
                    "clinical-raw-cop|" +
                    recipient.RecipientId +
                    "|" +
                    recipient.KeyId;


                wrappingKey =
                    EnvelopeCrypto
                        .DeriveKeyWithHkdfSha256(
                            sharedSecret,
                            hkdfSalt,
                            hkdfInfo
                        );


                // ==========================================
                // WRAP FRESH PAYLOAD KEY
                // ==========================================

                wrapNonce =
                    EnvelopeCrypto.GenerateRandomBytes(
                        random,
                        EnvelopeCrypto.NONCE_BYTES
                    );


                string wrapAad =
                    "postural-privacy|v2|" +
                    "clinical-raw-cop|key-wrap|" +
                    recipient.RecipientId +
                    "|" +
                    recipient.KeyId;


                EnvelopeCrypto.EncryptAesGcm(
                    wrappingKey,
                    wrapNonce,
                    payloadKey,
                    wrapAad,
                    out wrappedKeyCiphertext,
                    out wrappedKeyTag
                );


                // ==========================================
                // BUILD ENVELOPE
                // ==========================================

                EnvelopeEncryptedMessage
                    envelope =
                        new EnvelopeEncryptedMessage
                        {
                            protocolVersion =
                                "2",

                            scheme =
                                "X25519+HKDF-SHA256+AES-256-GCM",

                            tier =
                                "clinical-raw-cop",

                            recipientId =
                                recipient.RecipientId,

                            recipientKeyId =
                                recipient.KeyId,

                            ephemeralPublicKeyB64 =
                                Convert.ToBase64String(
                                    ephemeralPublicBytes
                                ),

                            hkdfSaltB64 =
                                Convert.ToBase64String(
                                    hkdfSalt
                                ),

                            wrapAad =
                                wrapAad,

                            wrapNonceB64 =
                                Convert.ToBase64String(
                                    wrapNonce
                                ),

                            wrappedKeyCiphertextB64 =
                                Convert.ToBase64String(
                                    wrappedKeyCiphertext
                                ),

                            wrappedKeyTagB64 =
                                Convert.ToBase64String(
                                    wrappedKeyTag
                                ),

                            payloadAad =
                                payloadAad,

                            payloadNonceB64 =
                                Convert.ToBase64String(
                                    payloadNonce
                                ),

                            payloadCiphertextB64 =
                                Convert.ToBase64String(
                                    payloadCiphertext
                                ),

                            payloadTagB64 =
                                Convert.ToBase64String(
                                    payloadTag
                                )
                        };


                string envelopeJson =
                    JsonUtility.ToJson(
                        envelope
                    );


                byte[] networkBytes =
                    Encoding.UTF8.GetBytes(
                        envelopeJson
                    );


                udpClient.Send(
                    networkBytes,
                    networkBytes.Length,
                    host,
                    port
                );
                double protectedRawLatencyMs =
    RuntimeLatencyRecorder
        .StopTimerMilliseconds(
            protectedRawStart
        );


                RuntimeLatencyRecorder.Record(
                    "CoP",
                    "ProtectedClinicalRawSend",
                    "",
                    1,
                    protectedRawLatencyMs
                );
            }
            catch (Exception ex)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Clinical CoP envelope failed: " +
                    ex.Message
                );
            }
            finally
            {
                EnvelopeCrypto.Clear(
                    plaintext
                );

                EnvelopeCrypto.Clear(
                    payloadKey
                );

                EnvelopeCrypto.Clear(
                    payloadNonce
                );

                EnvelopeCrypto.Clear(
                    payloadCiphertext
                );

                EnvelopeCrypto.Clear(
                    payloadTag
                );

                EnvelopeCrypto.Clear(
                    ephemeralPrivateBytes
                );

                EnvelopeCrypto.Clear(
                    ephemeralPublicBytes
                );

                EnvelopeCrypto.Clear(
                    recipientPublicBytes
                );

                EnvelopeCrypto.Clear(
                    sharedSecret
                );

                EnvelopeCrypto.Clear(
                    hkdfSalt
                );

                EnvelopeCrypto.Clear(
                    wrappingKey
                );

                EnvelopeCrypto.Clear(
                    wrapNonce
                );

                EnvelopeCrypto.Clear(
                    wrappedKeyCiphertext
                );

                EnvelopeCrypto.Clear(
                    wrappedKeyTag
                );
            }
        }


        // ==================================================
        // CLEANUP
        // ==================================================

        private void OnDestroy()
        {
            if (source != null)
            {
                source.SampleAvailable -=
                    OnSample;
            }


            if (udpClient != null)
            {
                udpClient.Close();

                udpClient =
                    null;
            }
        }
    }
}
using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Sends task-minimal analytics using per-message
    /// envelope encryption.
    ///
    /// Unity stores only the recipient's X25519 PUBLIC key.
    ///
    /// For every message:
    ///
    /// 1. Generate fresh AES-256 payload key.
    /// 2. Encrypt task-minimal payload.
    /// 3. Generate fresh ephemeral X25519 sender key.
    /// 4. Derive shared secret against recipient public key.
    /// 5. HKDF-SHA256 -> temporary wrapping key.
    /// 6. Encrypt/wrap the fresh payload key.
    /// 7. Send encrypted envelope.
    /// </summary>
    public class EnvelopeEncryptedAnalyticsSender
        : MonoBehaviour
    {
        // ==================================================
        // RELEASE SOURCE
        // ==================================================

        [Header("Release Source")]

        [SerializeField]
        private TaskMinimalReleaseManager
            releaseManager;


        // ==================================================
        // RECIPIENT PUBLIC IDENTITY
        // ==================================================

        [Header("Recipient")]

        [SerializeField]
        private RecipientPublicKeyProfile
            recipient;


        // ==================================================
        // NETWORK
        // ==================================================

        [Header("Network")]

        [SerializeField]
        private string host =
            "127.0.0.1";


        [SerializeField]
        private int port =
            5055;


        // ==================================================
        // DEBUG
        // ==================================================

        [Header("Debug")]

        [SerializeField]
        private bool logEnvelope =
            true;


        // ==================================================
        // INTERNAL
        // ==================================================

        private SecureRandom
            secureRandom;


        private UdpClient
            udpClient;


        private IPEndPoint
            endpoint;


        private X25519PublicKeyParameters
            recipientPublicKey;


        // ==================================================
        // START
        // ==================================================

        private void Start()
        {
            // ----------------------------------------------
            // Release manager
            // ----------------------------------------------

            if (releaseManager == null)
            {
                releaseManager =
                    GetComponent<
                        TaskMinimalReleaseManager
                    >();
            }


            if (releaseManager == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Envelope sender: " +
                    "No TaskMinimalReleaseManager assigned."
                );

                enabled = false;

                return;
            }


            // ----------------------------------------------
            // Recipient public profile
            // ----------------------------------------------

            if (recipient == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Envelope sender: " +
                    "No RecipientPublicKeyProfile assigned."
                );

                enabled = false;

                return;
            }


            if (
                recipient.Tier !=
                RecipientTier.Analytics
            )
            {
                Debug.LogError(
                    "[PosturalPrivacy] Envelope sender: " +
                    $"Recipient '{recipient.RecipientId}' is not " +
                    "authorized for the Analytics tier."
                );

                enabled = false;

                return;
            }


            // ----------------------------------------------
            // Decode recipient public key
            // ----------------------------------------------

            try
            {
                byte[] publicBytes =
                    recipient.GetPublicKeyBytes();


                recipientPublicKey =
                    new X25519PublicKeyParameters(
                        publicBytes
                    );


                EnvelopeCrypto.Clear(
                    publicBytes
                );
            }
            catch (Exception e)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Invalid recipient public key: " +
                    e.Message
                );

                enabled = false;

                return;
            }


            // ----------------------------------------------
            // Random generator
            // ----------------------------------------------

            secureRandom =
                new SecureRandom();


            // ----------------------------------------------
            // UDP
            // ----------------------------------------------

            try
            {
                endpoint =
                    new IPEndPoint(
                        IPAddress.Parse(host),
                        port
                    );


                udpClient =
                    new UdpClient();


                releaseManager.PayloadReady +=
                    OnPayloadReady;
            }
            catch (Exception e)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Envelope sender UDP setup failed: " +
                    e.Message
                );

                enabled = false;

                return;
            }


            Debug.Log(
                "[PosturalPrivacy] ENVELOPE ANALYTICS SENDER ACTIVE | " +
                "Scheme=X25519+HKDF-SHA256+AES-256-GCM | " +
                $"Recipient={recipient.RecipientId} | " +
                $"RecipientKey={recipient.KeyId} | " +
                $"{host}:{port}"
            );
        }


        // ==================================================
        // RELEASE
        // ==================================================

        private void OnPayloadReady(
            ReleasedPosturalAnalytics payload)
        {
            long protectedSendStart =
    RuntimeLatencyRecorder.StartTimer();
            byte[] payloadKey = null;

            byte[] payloadNonce = null;

            byte[] payloadCiphertext = null;

            byte[] payloadTag = null;

            byte[] sharedSecret = null;

            byte[] hkdfSalt = null;

            byte[] wrappingKey = null;

            byte[] wrapNonce = null;

            byte[] wrappedKeyCiphertext = null;

            byte[] wrappedKeyTag = null;


            try
            {
                // ==================================================
                // 1. Serialize ONLY task-authorized analytics
                // ==================================================

                string plaintextJson =
                    MinimalAnalyticsSerializer.ToJson(
                        payload
                    );


                byte[] plaintext =
                    Encoding.UTF8.GetBytes(
                        plaintextJson
                    );


                // ==================================================
                // 2. Fresh per-message AES payload key
                // ==================================================

                payloadKey =
                    EnvelopeCrypto.GenerateRandomBytes(
                        secureRandom,
                        EnvelopeCrypto.AES_KEY_BYTES
                    );


                payloadNonce =
                    EnvelopeCrypto.GenerateRandomBytes(
                        secureRandom,
                        EnvelopeCrypto.NONCE_BYTES
                    );


                string payloadAad =
                    BuildPayloadAad();


                EnvelopeCrypto.EncryptAesGcm(
                    payloadKey,
                    payloadNonce,
                    plaintext,
                    payloadAad,
                    out payloadCiphertext,
                    out payloadTag
                );


                // Plaintext bytes no longer required.
                EnvelopeCrypto.Clear(
                    plaintext
                );


                // ==================================================
                // 3. Fresh ephemeral X25519 key pair
                // ==================================================

                X25519PrivateKeyParameters ephemeralPrivate =
                    new X25519PrivateKeyParameters(
                        secureRandom
                    );


                X25519PublicKeyParameters ephemeralPublic =
                    ephemeralPrivate.GeneratePublicKey();


                byte[] ephemeralPublicBytes =
                    ephemeralPublic.GetEncoded();


                // ==================================================
                // 4. Ephemeral-static X25519 agreement
                // ==================================================

                sharedSecret =
                    EnvelopeCrypto.CalculateX25519SharedSecret(
                        ephemeralPrivate,
                        recipientPublicKey
                    );


                // ==================================================
                // 5. HKDF-SHA256
                // ==================================================

                hkdfSalt =
                    EnvelopeCrypto.GenerateRandomBytes(
                        secureRandom,
                        EnvelopeCrypto.HKDF_SALT_BYTES
                    );


                string hkdfInfo =
                    BuildHkdfInfo();


                wrappingKey =
                    EnvelopeCrypto.DeriveKeyWithHkdfSha256(
                        sharedSecret,
                        hkdfSalt,
                        hkdfInfo
                    );


                // ==================================================
                // 6. Wrap the fresh payload key
                // ==================================================

                wrapNonce =
                    EnvelopeCrypto.GenerateRandomBytes(
                        secureRandom,
                        EnvelopeCrypto.NONCE_BYTES
                    );


                string wrapAad =
                    BuildWrapAad();


                EnvelopeCrypto.EncryptAesGcm(
                    wrappingKey,
                    wrapNonce,
                    payloadKey,
                    wrapAad,
                    out wrappedKeyCiphertext,
                    out wrappedKeyTag
                );


                // ==================================================
                // 7. Build transport envelope
                // ==================================================

                EnvelopeEncryptedMessage envelope =
                    new EnvelopeEncryptedMessage
                    {
                        protocolVersion =
                            "2",

                        scheme =
                            "X25519+HKDF-SHA256+AES-256-GCM",

                        tier =
                            "analytics",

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
                    endpoint
                );

                double protectedSendLatencyMs =
    RuntimeLatencyRecorder
        .StopTimerMilliseconds(
            protectedSendStart
        );


                string modalityLabel =
                    releaseManager.InputType ==
                    PosturalAnalyticsInput.CenterOfPressure
                        ? "CoP"
                        : "HMD";


                RuntimeLatencyRecorder.Record(
                    modalityLabel,
                    "ProtectedAnalyticsSend",
                    payload.profileId,
                    payload.localSamplesProcessed,
                    protectedSendLatencyMs
                );
                if (logEnvelope)
                {
                    Debug.Log(
                        "[PosturalPrivacy] ENVELOPE NETWORK RELEASE | " +
                        $"Recipient={recipient.RecipientId} | " +
                        $"Plaintext={plaintextJson.Length} chars | " +
                        $"Network={networkBytes.Length} bytes | " +
                        "FreshPayloadKey=yes | " +
                        "FreshEphemeralX25519=yes"
                    );


                    Debug.Log(
                        "[PosturalPrivacy] NETWORK-VISIBLE ENVELOPE:\n" +
                        envelopeJson
                    );
                }


                EnvelopeCrypto.Clear(
                    ephemeralPublicBytes
                );
            }
            catch (Exception e)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Envelope encryption failed: " +
                    e.Message
                );
            }
            finally
            {
                // --------------------------------------------------
                // Best-effort cleanup of transient secret material
                // --------------------------------------------------

                EnvelopeCrypto.Clear(
                    payloadKey
                );

                EnvelopeCrypto.Clear(
                    sharedSecret
                );

                EnvelopeCrypto.Clear(
                    wrappingKey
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
                    hkdfSalt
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
        // CONTEXT BINDING
        // ==================================================

        private string BuildHkdfInfo()
        {
            return
                "postural-privacy-envelope|v2|" +
                "analytics|" +
                recipient.RecipientId +
                "|" +
                recipient.KeyId;
        }


        private string BuildWrapAad()
        {
            return
                "postural-privacy|v2|" +
                "analytics|key-wrap|" +
                recipient.RecipientId +
                "|" +
                recipient.KeyId;
        }


        private string BuildPayloadAad()
        {
            return
                "postural-privacy|v2|" +
                "analytics|payload|" +
                recipient.RecipientId +
                "|" +
                recipient.KeyId;
        }


        // ==================================================
        // CLEANUP
        // ==================================================

        private void OnDestroy()
        {
            if (releaseManager != null)
            {
                releaseManager.PayloadReady -=
                    OnPayloadReady;
            }


            udpClient?.Close();

            udpClient = null;
        }
    }
}
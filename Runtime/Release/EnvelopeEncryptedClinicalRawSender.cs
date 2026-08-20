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
    /// Public-key envelope encryption for the privileged
    /// clinical/raw telemetry tier.
    ///
    /// Unity stores only the clinical recipient's X25519
    /// PUBLIC key.
    ///
    /// Each raw telemetry message receives:
    /// - a fresh AES-256 payload key
    /// - a fresh X25519 ephemeral key pair
    /// - a fresh HKDF salt
    /// - fresh AES-GCM nonces
    /// </summary>
    public class EnvelopeEncryptedClinicalRawSender
        : MonoBehaviour
    {
        // ==================================================
        // RAW TELEMETRY SOURCE
        // ==================================================

        [Header("Raw Telemetry Source")]

        [SerializeField]
        private PosturalTelemetrySource
            telemetrySource;


        // ==================================================
        // RECIPIENT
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
            5056;


        // ==================================================
        // DEBUG
        // ==================================================

        [Header("Debug")]

        [Tooltip(
            "Print a status line every N encrypted samples."
        )]
        [SerializeField]
        private int logEverySamples =
            50;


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


        private int sentSamples;


        // ==================================================
        // START
        // ==================================================

        private void Start()
        {
            // ----------------------------------------------
            // Raw telemetry source
            // ----------------------------------------------

            if (telemetrySource == null)
            {
                telemetrySource =
                    GetComponent<
                        PosturalTelemetrySource
                    >();
            }


            if (telemetrySource == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Clinical envelope sender: " +
                    "No PosturalTelemetrySource assigned."
                );

                enabled = false;

                return;
            }


            // ----------------------------------------------
            // Recipient public identity
            // ----------------------------------------------

            if (recipient == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Clinical envelope sender: " +
                    "No RecipientPublicKeyProfile assigned."
                );

                enabled = false;

                return;
            }


            if (
                recipient.Tier !=
                RecipientTier.ClinicalRaw
            )
            {
                Debug.LogError(
                    "[PosturalPrivacy] Clinical envelope sender: " +
                    $"Recipient '{recipient.RecipientId}' is not " +
                    "authorized for ClinicalRaw tier."
                );

                enabled = false;

                return;
            }


            // ----------------------------------------------
            // Decode clinical recipient PUBLIC key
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
                    "[PosturalPrivacy] Invalid clinical recipient key: " +
                    e.Message
                );

                enabled = false;

                return;
            }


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


                telemetrySource.SampleAvailable +=
                    OnRawSample;
            }
            catch (Exception e)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Clinical envelope UDP setup failed: " +
                    e.Message
                );

                enabled = false;

                return;
            }


            Debug.Log(
                "[PosturalPrivacy] ENVELOPE CLINICAL RAW SENDER ACTIVE | " +
                "Scheme=X25519+HKDF-SHA256+AES-256-GCM | " +
                $"Recipient={recipient.RecipientId} | " +
                $"RecipientKey={recipient.KeyId} | " +
                $"{host}:{port}"
            );
        }


        // ==================================================
        // RAW SAMPLE RELEASE
        // ==================================================

        private void OnRawSample(
            PosturalTelemetrySample sample)
        {
            long protectedRawStart =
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

            byte[] ephemeralPublicBytes = null;


            try
            {
                // ==================================================
                // 1. Serialize privileged RAW telemetry
                // ==================================================

                string plaintextJson =
                    RawTelemetrySerializer.ToJson(
                        sample
                    );


                byte[] plaintext =
                    Encoding.UTF8.GetBytes(
                        plaintextJson
                    );


                // ==================================================
                // 2. Fresh AES-256 payload key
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


                ephemeralPublicBytes =
                    ephemeralPublic.GetEncoded();


                // ==================================================
                // 4. X25519 shared secret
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


                wrappingKey =
                    EnvelopeCrypto.DeriveKeyWithHkdfSha256(
                        sharedSecret,
                        hkdfSalt,
                        BuildHkdfInfo()
                    );


                // ==================================================
                // 6. Wrap fresh payload key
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
                // 7. Build envelope
                // ==================================================

                EnvelopeEncryptedMessage envelope =
                    new EnvelopeEncryptedMessage
                    {
                        protocolVersion =
                            "2",

                        scheme =
                            "X25519+HKDF-SHA256+AES-256-GCM",

                        tier =
                            "clinical-raw",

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

                double protectedRawLatencyMs =
    RuntimeLatencyRecorder
        .StopTimerMilliseconds(
            protectedRawStart
        );


                RuntimeLatencyRecorder.Record(
                    "HMD",
                    "ProtectedClinicalRawSend",
                    "",
                    1,
                    protectedRawLatencyMs
                );
                sentSamples++;


                if (
                    logEverySamples > 0 &&
                    sentSamples %
                    logEverySamples == 0
                )
                {
                    Debug.Log(
                        "[PosturalPrivacy] ENVELOPE CLINICAL RAW RELEASE | " +
                        $"Samples={sentSamples} | " +
                        $"Recipient={recipient.RecipientId} | " +
                        $"Network={networkBytes.Length} bytes | " +
                        "FreshPayloadKey=yes | " +
                        "FreshEphemeralX25519=yes"
                    );
                }
            }
            catch (Exception e)
            {
                Debug.LogError(
                    "[PosturalPrivacy] Clinical envelope encryption failed: " +
                    e.Message
                );
            }
            finally
            {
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

                EnvelopeCrypto.Clear(
                    ephemeralPublicBytes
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
                "clinical-raw|" +
                recipient.RecipientId +
                "|" +
                recipient.KeyId;
        }


        private string BuildWrapAad()
        {
            return
                "postural-privacy|v2|" +
                "clinical-raw|key-wrap|" +
                recipient.RecipientId +
                "|" +
                recipient.KeyId;
        }


        private string BuildPayloadAad()
        {
            return
                "postural-privacy|v2|" +
                "clinical-raw|payload|" +
                recipient.RecipientId +
                "|" +
                recipient.KeyId;
        }


        // ==================================================
        // CLEANUP
        // ==================================================

        private void OnDestroy()
        {
            if (telemetrySource != null)
            {
                telemetrySource.SampleAvailable -=
                    OnRawSample;
            }


            udpClient?.Close();

            udpClient = null;
        }
    }
}
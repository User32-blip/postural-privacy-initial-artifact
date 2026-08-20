using System;
using System.Text;

using NUnit.Framework;

using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;


namespace XRIL.PosturalPrivacy.Tests
{
    public class CryptoBoundaryTests
    {
        private SecureRandom random;


        private const string HKDF_INFO =
            "postural-privacy-envelope|test|" +
            "analytics|recipient-test|key-v1";


        private const string WRAP_AAD =
            "postural-privacy|test|" +
            "analytics|key-wrap|" +
            "recipient-test|key-v1";


        private const string PAYLOAD_AAD =
            "postural-privacy|test|" +
            "analytics|payload|" +
            "recipient-test|key-v1";


        // ==================================================
        // TEST FIXTURE
        // ==================================================

        private class TestEnvelope
        {
            public X25519PrivateKeyParameters
                recipientPrivate;


            public X25519PublicKeyParameters
                recipientPublic;


            public X25519PrivateKeyParameters
                wrongRecipientPrivate;


            public X25519PublicKeyParameters
                ephemeralPublic;


            public byte[]
                salt;


            public byte[]
                wrapNonce;


            public byte[]
                wrappedKeyCiphertext;


            public byte[]
                wrappedKeyTag;


            public byte[]
                payloadNonce;


            public byte[]
                payloadCiphertext;


            public byte[]
                payloadTag;


            public byte[]
                originalPayloadKey;


            public string
                originalPlaintext;
        }


        [SetUp]
        public void SetUp()
        {
            random =
                new SecureRandom();
        }


        // ==================================================
        // HELPER — BUILD ONE COMPLETE ENVELOPE
        // ==================================================

        private TestEnvelope BuildEnvelope()
        {
            TestEnvelope test =
                new TestEnvelope();


            // --------------------------------------------------
            // Correct recipient identity
            // --------------------------------------------------

            test.recipientPrivate =
                new X25519PrivateKeyParameters(
                    random
                );


            test.recipientPublic =
                test.recipientPrivate
                    .GeneratePublicKey();


            // --------------------------------------------------
            // Wrong-role recipient identity
            // --------------------------------------------------

            test.wrongRecipientPrivate =
                new X25519PrivateKeyParameters(
                    random
                );


            // --------------------------------------------------
            // Task-minimal payload
            // --------------------------------------------------

            test.originalPlaintext =
                "{"
                +
                "\"profile_id\":\"test-profile\","
                +
                "\"mean_absolute_velocity_mps\":0.007"
                +
                "}";


            byte[] plaintext =
                Encoding.UTF8.GetBytes(
                    test.originalPlaintext
                );


            // --------------------------------------------------
            // Fresh AES payload key
            // --------------------------------------------------

            test.originalPayloadKey =
                EnvelopeCrypto.GenerateRandomBytes(
                    random,
                    EnvelopeCrypto.AES_KEY_BYTES
                );


            test.payloadNonce =
                EnvelopeCrypto.GenerateRandomBytes(
                    random,
                    EnvelopeCrypto.NONCE_BYTES
                );


            EnvelopeCrypto.EncryptAesGcm(
                test.originalPayloadKey,
                test.payloadNonce,
                plaintext,
                PAYLOAD_AAD,
                out test.payloadCiphertext,
                out test.payloadTag
            );


            // --------------------------------------------------
            // Ephemeral X25519 sender identity
            // --------------------------------------------------

            X25519PrivateKeyParameters
                ephemeralPrivate =
                    new X25519PrivateKeyParameters(
                        random
                    );


            test.ephemeralPublic =
                ephemeralPrivate
                    .GeneratePublicKey();


            // --------------------------------------------------
            // Sender-side X25519 shared secret
            // --------------------------------------------------

            byte[] senderSharedSecret =
                EnvelopeCrypto
                    .CalculateX25519SharedSecret(
                        ephemeralPrivate,
                        test.recipientPublic
                    );


            // --------------------------------------------------
            // HKDF
            // --------------------------------------------------

            test.salt =
                EnvelopeCrypto.GenerateRandomBytes(
                    random,
                    EnvelopeCrypto.HKDF_SALT_BYTES
                );


            byte[] wrappingKey =
                EnvelopeCrypto
                    .DeriveKeyWithHkdfSha256(
                        senderSharedSecret,
                        test.salt,
                        HKDF_INFO
                    );


            // --------------------------------------------------
            // Wrap fresh payload key
            // --------------------------------------------------

            test.wrapNonce =
                EnvelopeCrypto.GenerateRandomBytes(
                    random,
                    EnvelopeCrypto.NONCE_BYTES
                );


            EnvelopeCrypto.EncryptAesGcm(
                wrappingKey,
                test.wrapNonce,
                test.originalPayloadKey,
                WRAP_AAD,
                out test.wrappedKeyCiphertext,
                out test.wrappedKeyTag
            );


            EnvelopeCrypto.Clear(
                plaintext
            );


            EnvelopeCrypto.Clear(
                senderSharedSecret
            );


            EnvelopeCrypto.Clear(
                wrappingKey
            );


            return test;
        }


        // ==================================================
        // TEST 1
        //
        // Correct recipient must be able to unwrap the
        // fresh payload key and decrypt the payload.
        // ==================================================

        [Test]
        public void CorrectRecipient_CanDecryptEnvelope()
        {
            TestEnvelope test =
                BuildEnvelope();


            // --------------------------------------------------
            // Recipient derives same X25519 shared secret
            // --------------------------------------------------

            byte[] recipientSharedSecret =
                EnvelopeCrypto
                    .CalculateX25519SharedSecret(
                        test.recipientPrivate,
                        test.ephemeralPublic
                    );


            byte[] wrappingKey =
                EnvelopeCrypto
                    .DeriveKeyWithHkdfSha256(
                        recipientSharedSecret,
                        test.salt,
                        HKDF_INFO
                    );


            // --------------------------------------------------
            // Unwrap payload key
            // --------------------------------------------------

            byte[] recoveredPayloadKey =
                EnvelopeCrypto.DecryptAesGcm(
                    wrappingKey,
                    test.wrapNonce,
                    test.wrappedKeyCiphertext,
                    test.wrappedKeyTag,
                    WRAP_AAD
                );


            CollectionAssert.AreEqual(
                test.originalPayloadKey,
                recoveredPayloadKey,
                "Correct recipient recovered the wrong payload key."
            );


            // --------------------------------------------------
            // Decrypt actual payload
            // --------------------------------------------------

            byte[] plaintext =
                EnvelopeCrypto.DecryptAesGcm(
                    recoveredPayloadKey,
                    test.payloadNonce,
                    test.payloadCiphertext,
                    test.payloadTag,
                    PAYLOAD_AAD
                );


            string recovered =
                Encoding.UTF8.GetString(
                    plaintext
                );


            Assert.AreEqual(
                test.originalPlaintext,
                recovered
            );


            EnvelopeCrypto.Clear(
                recipientSharedSecret
            );


            EnvelopeCrypto.Clear(
                wrappingKey
            );


            EnvelopeCrypto.Clear(
                recoveredPayloadKey
            );


            EnvelopeCrypto.Clear(
                plaintext
            );
        }


        // ==================================================
        // TEST 2
        //
        // Wrong-role recipient private key must NOT be able
        // to unwrap the fresh payload key.
        // ==================================================

        [Test]
        public void WrongRecipient_CannotUnwrapPayloadKey()
        {
            TestEnvelope test =
                BuildEnvelope();


            // Wrong recipient combines its private key with the
            // legitimate sender ephemeral public key.

            byte[] wrongSharedSecret =
                EnvelopeCrypto
                    .CalculateX25519SharedSecret(
                        test.wrongRecipientPrivate,
                        test.ephemeralPublic
                    );


            // Give attacker the correct public salt and info.
            // Only the private key is wrong.

            byte[] wrongWrappingKey =
                EnvelopeCrypto
                    .DeriveKeyWithHkdfSha256(
                        wrongSharedSecret,
                        test.salt,
                        HKDF_INFO
                    );


            Assert.Throws<
                InvalidCipherTextException
            >(
                () =>
                {
                    EnvelopeCrypto.DecryptAesGcm(
                        wrongWrappingKey,
                        test.wrapNonce,
                        test.wrappedKeyCiphertext,
                        test.wrappedKeyTag,
                        WRAP_AAD
                    );
                }
            );


            EnvelopeCrypto.Clear(
                wrongSharedSecret
            );


            EnvelopeCrypto.Clear(
                wrongWrappingKey
            );
        }


        // ==================================================
        // TEST 3
        //
        // A one-bit change to payload ciphertext must cause
        // authentication failure.
        // ==================================================

        [Test]
        public void TamperedPayloadCiphertext_IsRejected()
        {
            TestEnvelope test =
                BuildEnvelope();


            byte[] recipientSharedSecret =
                EnvelopeCrypto
                    .CalculateX25519SharedSecret(
                        test.recipientPrivate,
                        test.ephemeralPublic
                    );


            byte[] wrappingKey =
                EnvelopeCrypto
                    .DeriveKeyWithHkdfSha256(
                        recipientSharedSecret,
                        test.salt,
                        HKDF_INFO
                    );


            byte[] recoveredPayloadKey =
                EnvelopeCrypto.DecryptAesGcm(
                    wrappingKey,
                    test.wrapNonce,
                    test.wrappedKeyCiphertext,
                    test.wrappedKeyTag,
                    WRAP_AAD
                );


            byte[] tamperedCiphertext =
                (byte[])
                test.payloadCiphertext.Clone();


            // Flip one bit.

            tamperedCiphertext[0] ^=
                0x01;


            Assert.Throws<
                InvalidCipherTextException
            >(
                () =>
                {
                    EnvelopeCrypto.DecryptAesGcm(
                        recoveredPayloadKey,
                        test.payloadNonce,
                        tamperedCiphertext,
                        test.payloadTag,
                        PAYLOAD_AAD
                    );
                }
            );


            EnvelopeCrypto.Clear(
                recipientSharedSecret
            );


            EnvelopeCrypto.Clear(
                wrappingKey
            );


            EnvelopeCrypto.Clear(
                recoveredPayloadKey
            );


            EnvelopeCrypto.Clear(
                tamperedCiphertext
            );
        }


        // ==================================================
        // TEST 4
        //
        // Using modified AAD must also fail authentication.
        // ==================================================

        [Test]
        public void TamperedPayloadAad_IsRejected()
        {
            TestEnvelope test =
                BuildEnvelope();


            byte[] recipientSharedSecret =
                EnvelopeCrypto
                    .CalculateX25519SharedSecret(
                        test.recipientPrivate,
                        test.ephemeralPublic
                    );


            byte[] wrappingKey =
                EnvelopeCrypto
                    .DeriveKeyWithHkdfSha256(
                        recipientSharedSecret,
                        test.salt,
                        HKDF_INFO
                    );


            byte[] recoveredPayloadKey =
                EnvelopeCrypto.DecryptAesGcm(
                    wrappingKey,
                    test.wrapNonce,
                    test.wrappedKeyCiphertext,
                    test.wrappedKeyTag,
                    WRAP_AAD
                );


            string tamperedAad =
                PAYLOAD_AAD +
                "|tampered";


            Assert.Throws<
                InvalidCipherTextException
            >(
                () =>
                {
                    EnvelopeCrypto.DecryptAesGcm(
                        recoveredPayloadKey,
                        test.payloadNonce,
                        test.payloadCiphertext,
                        test.payloadTag,
                        tamperedAad
                    );
                }
            );


            EnvelopeCrypto.Clear(
                recipientSharedSecret
            );


            EnvelopeCrypto.Clear(
                wrappingKey
            );


            EnvelopeCrypto.Clear(
                recoveredPayloadKey
            );
        }
    }
}
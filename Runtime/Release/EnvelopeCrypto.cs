using System;
using System.Text;

using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;


namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Helper methods for the prototype envelope-encryption scheme.
    ///
    /// Construction:
    ///
    /// X25519
    ///   -> HKDF-SHA256
    ///   -> AES-256-GCM wrapping key
    ///
    /// A fresh AES-256 payload key encrypts each payload.
    ///
    /// This is HPKE-style envelope encryption, NOT a complete
    /// implementation of RFC 9180 HPKE.
    /// </summary>
    public static class EnvelopeCrypto
    {
        public const int AES_KEY_BYTES = 32;

        public const int NONCE_BYTES = 12;

        public const int TAG_BYTES = 16;

        public const int TAG_BITS = 128;

        public const int HKDF_SALT_BYTES = 32;


        public static byte[] GenerateRandomBytes(
            SecureRandom random,
            int length)
        {
            byte[] result =
                new byte[length];

            random.NextBytes(
                result
            );

            return result;
        }


        // ==================================================
        // X25519
        // ==================================================

        public static byte[] CalculateX25519SharedSecret(
            X25519PrivateKeyParameters privateKey,
            X25519PublicKeyParameters publicKey)
        {
            X25519Agreement agreement =
                new X25519Agreement();


            agreement.Init(
                privateKey
            );


            byte[] sharedSecret =
                new byte[
                    agreement.AgreementSize
                ];


            agreement.CalculateAgreement(
                publicKey,
                sharedSecret,
                0
            );


            return sharedSecret;
        }


        // ==================================================
        // HKDF-SHA256
        // ==================================================

        public static byte[] DeriveKeyWithHkdfSha256(
            byte[] sharedSecret,
            byte[] salt,
            string info)
        {
            byte[] infoBytes =
                Encoding.UTF8.GetBytes(
                    info
                );


            HkdfBytesGenerator hkdf =
                new HkdfBytesGenerator(
                    new Sha256Digest()
                );


            hkdf.Init(
                new HkdfParameters(
                    sharedSecret,
                    salt,
                    infoBytes
                )
            );


            byte[] outputKey =
                new byte[
                    AES_KEY_BYTES
                ];


            hkdf.GenerateBytes(
                outputKey,
                0,
                outputKey.Length
            );


            return outputKey;
        }


        // ==================================================
        // AES-256-GCM
        // ==================================================

        public static void EncryptAesGcm(
            byte[] key,
            byte[] nonce,
            byte[] plaintext,
            string aadString,
            out byte[] ciphertext,
            out byte[] tag)
        {
            if (
                key == null ||
                key.Length != AES_KEY_BYTES
            )
            {
                throw new ArgumentException(
                    "AES-256 key must be exactly 32 bytes."
                );
            }


            if (
                nonce == null ||
                nonce.Length != NONCE_BYTES
            )
            {
                throw new ArgumentException(
                    "AES-GCM nonce must be exactly 12 bytes."
                );
            }


            byte[] aad =
                Encoding.UTF8.GetBytes(
                    aadString
                );


            GcmBlockCipher cipher =
                new GcmBlockCipher(
                    new AesEngine()
                );


            AeadParameters parameters =
                new AeadParameters(
                    new KeyParameter(
                        key
                    ),
                    TAG_BITS,
                    nonce,
                    aad
                );


            cipher.Init(
                true,
                parameters
            );


            byte[] combined =
                new byte[
                    cipher.GetOutputSize(
                        plaintext.Length
                    )
                ];


            int outputLength =
                cipher.ProcessBytes(
                    plaintext,
                    0,
                    plaintext.Length,
                    combined,
                    0
                );


            outputLength +=
                cipher.DoFinal(
                    combined,
                    outputLength
                );


            int ciphertextLength =
                outputLength -
                TAG_BYTES;


            if (ciphertextLength < 0)
            {
                throw new InvalidOperationException(
                    "AES-GCM output shorter than authentication tag."
                );
            }


            ciphertext =
                new byte[
                    ciphertextLength
                ];


            tag =
                new byte[
                    TAG_BYTES
                ];


            Buffer.BlockCopy(
                combined,
                0,
                ciphertext,
                0,
                ciphertextLength
            );


            Buffer.BlockCopy(
                combined,
                ciphertextLength,
                tag,
                0,
                TAG_BYTES
            );


            Array.Clear(
                combined,
                0,
                combined.Length
            );
        }

        public static byte[] DecryptAesGcm(
    byte[] key,
    byte[] nonce,
    byte[] ciphertext,
    byte[] tag,
    string aadString)
        {
            if (
                key == null ||
                key.Length != AES_KEY_BYTES
            )
            {
                throw new ArgumentException(
                    "AES-256 key must be exactly 32 bytes."
                );
            }


            if (
                nonce == null ||
                nonce.Length != NONCE_BYTES
            )
            {
                throw new ArgumentException(
                    "AES-GCM nonce must be exactly 12 bytes."
                );
            }


            if (
                tag == null ||
                tag.Length != TAG_BYTES
            )
            {
                throw new ArgumentException(
                    "AES-GCM authentication tag must be 16 bytes."
                );
            }


            byte[] aad =
                Encoding.UTF8.GetBytes(
                    aadString
                );


            // Bouncy Castle decryption expects:
            //
            // ciphertext || authentication tag

            byte[] combined =
                new byte[
                    ciphertext.Length +
                    tag.Length
                ];


            Buffer.BlockCopy(
                ciphertext,
                0,
                combined,
                0,
                ciphertext.Length
            );


            Buffer.BlockCopy(
                tag,
                0,
                combined,
                ciphertext.Length,
                tag.Length
            );


            GcmBlockCipher cipher =
                new GcmBlockCipher(
                    new AesEngine()
                );


            AeadParameters parameters =
                new AeadParameters(
                    new KeyParameter(
                        key
                    ),
                    TAG_BITS,
                    nonce,
                    aad
                );


            cipher.Init(
                false,
                parameters
            );


            byte[] output =
                new byte[
                    cipher.GetOutputSize(
                        combined.Length
                    )
                ];


            try
            {
                int outputLength =
                    cipher.ProcessBytes(
                        combined,
                        0,
                        combined.Length,
                        output,
                        0
                    );


                outputLength +=
                    cipher.DoFinal(
                        output,
                        outputLength
                    );


                byte[] plaintext =
                    new byte[
                        outputLength
                    ];


                Buffer.BlockCopy(
                    output,
                    0,
                    plaintext,
                    0,
                    outputLength
                );


                return plaintext;
            }
            finally
            {
                Array.Clear(
                    combined,
                    0,
                    combined.Length
                );


                Array.Clear(
                    output,
                    0,
                    output.Length
                );
            }
        }
        // ==================================================
        // BEST-EFFORT ZEROIZATION
        // ==================================================

        public static void Clear(
            byte[] value)
        {
            if (value == null)
                return;


            Array.Clear(
                value,
                0,
                value.Length
            );
        }
    }
}
import argparse
import base64
import json
import socket
from pathlib import Path

from cryptography.exceptions import InvalidTag
from cryptography.hazmat.primitives import hashes
from cryptography.hazmat.primitives.asymmetric import x25519
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
from cryptography.hazmat.primitives.kdf.hkdf import HKDF


EXPECTED_SCHEME = "X25519+HKDF-SHA256+AES-256-GCM"
EXPECTED_TIER = "clinical-raw-cop"

EXPECTED_RAW_FIELDS = {
    "source",
    "timestamp",
    "cop_x_m",
    "cop_y_m",
}

FORBIDDEN_HMD_FIELDS = {
    "position_x",
    "position_y",
    "position_z",
    "rotation_x",
    "rotation_y",
    "rotation_z",
    "rotation_w",
}

FORBIDDEN_HARDWARE_FIELDS = {
    "FR",
    "BR",
    "BL",
    "FL",
    "weight_lbs",
    "weight",
    "force",
}


def parse_args():
    parser = argparse.ArgumentParser(
        description=(
            "Decrypt clinical raw CoP envelopes produced by the "
            "Postural Privacy Unity package."
        )
    )

    parser.add_argument(
        "--key",
        required=True,
        type=Path,
        help=(
            "Path to the clinical recipient private-key JSON file. "
            "Keep this file outside the Unity project and source control."
        ),
    )

    parser.add_argument(
        "--host",
        default="127.0.0.1",
        help="UDP interface to bind to (default: 127.0.0.1).",
    )

    parser.add_argument(
        "--port",
        type=int,
        default=5056,
        help="UDP port to listen on (default: 5056).",
    )

    parser.add_argument(
        "--print-every",
        type=int,
        default=50,
        help=(
            "Print one representative decrypted sample every N messages "
            "(default: 50)."
        ),
    )

    return parser.parse_args()


def load_private_identity(key_file: Path):
    if not key_file.is_file():
        raise RuntimeError(f"Private-key file not found: {key_file}")

    with key_file.open("r", encoding="utf-8") as f:
        private_record = json.load(f)

    required_fields = {
        "recipient_id",
        "key_id",
        "private_key_b64",
    }

    missing = required_fields - set(private_record.keys())
    if missing:
        raise RuntimeError(
            "Private-key JSON is missing required field(s): "
            + ", ".join(sorted(missing))
        )

    recipient_id = str(private_record["recipient_id"]).strip()
    key_id = str(private_record["key_id"]).strip()

    if not recipient_id:
        raise RuntimeError("recipient_id must not be empty.")

    if not key_id:
        raise RuntimeError("key_id must not be empty.")

    try:
        private_key_bytes = base64.b64decode(
            private_record["private_key_b64"],
            validate=True,
        )
    except Exception as error:
        raise RuntimeError(
            "private_key_b64 is not valid Base64."
        ) from error

    if len(private_key_bytes) != 32:
        raise RuntimeError(
            "X25519 private key must decode to exactly 32 bytes."
        )

    private_key = x25519.X25519PrivateKey.from_private_bytes(
        private_key_bytes
    )

    return recipient_id, key_id, private_key


def build_context_strings(recipient_id: str, key_id: str):
    hkdf_info = (
        "postural-privacy-envelope|v2|"
        f"{EXPECTED_TIER}|"
        f"{recipient_id}|"
        f"{key_id}"
    )

    wrap_aad = (
        "postural-privacy|v2|"
        f"{EXPECTED_TIER}|key-wrap|"
        f"{recipient_id}|"
        f"{key_id}"
    )

    payload_aad = (
        "postural-privacy|v2|"
        f"{EXPECTED_TIER}|payload|"
        f"{recipient_id}|"
        f"{key_id}"
    )

    return hkdf_info, wrap_aad, payload_aad


def decode_b64_field(envelope, field_name):
    if field_name not in envelope:
        raise RuntimeError(
            f"Envelope is missing required field: {field_name}"
        )

    try:
        return base64.b64decode(
            envelope[field_name],
            validate=True,
        )
    except Exception as error:
        raise RuntimeError(
            f"Envelope field {field_name} is not valid Base64."
        ) from error


def main():
    args = parse_args()

    if args.print_every <= 0:
        raise RuntimeError("--print-every must be greater than zero.")

    recipient_id, key_id, recipient_private_key = (
        load_private_identity(args.key)
    )

    hkdf_info, wrap_aad, payload_aad = build_context_strings(
        recipient_id,
        key_id,
    )

    sock = socket.socket(
        socket.AF_INET,
        socket.SOCK_DGRAM,
    )

    sock.bind(
        (args.host, args.port)
    )

    print("=" * 74)
    print("POSTURAL PRIVACY — PUBLIC-KEY CLINICAL RAW CoP RECIPIENT")
    print("=" * 74)
    print(f"Listening on udp://{args.host}:{args.port}")
    print(f"Recipient: {recipient_id}")
    print(f"Private-key ID: {key_id}")
    print(f"Private-key file: {args.key}")
    print("Expected tier: clinical-raw-cop")
    print("Expected payload: CoP X/Y only")
    print("No shared long-lived AES key is configured.")
    print()

    message_count = 0

    try:
        while True:
            data, address = sock.recvfrom(65535)
            message_count += 1

            try:
                envelope = json.loads(
                    data.decode("utf-8")
                )

                
                # Envelope identity/context checks
                # ------------------------------------------------------------
                if envelope.get("protocolVersion") != "2":
                    raise RuntimeError(
                        "Unexpected protocol version."
                    )

                if envelope.get("scheme") != EXPECTED_SCHEME:
                    raise RuntimeError(
                        "Unexpected crypto scheme."
                    )

                if envelope.get("tier") != EXPECTED_TIER:
                    raise RuntimeError(
                        "Unexpected tier."
                    )

                if envelope.get("recipientId") != recipient_id:
                    raise RuntimeError(
                        "Envelope addressed to another recipient."
                    )

                if envelope.get("recipientKeyId") != key_id:
                    raise RuntimeError(
                        "Unexpected recipient key ID."
                    )

                if envelope.get("wrapAad") != wrap_aad:
                    raise RuntimeError(
                        "Unexpected key-wrap AAD."
                    )

                if envelope.get("payloadAad") != payload_aad:
                    raise RuntimeError(
                        "Unexpected payload AAD."
                    )

                
                # Ephemeral X25519 public key
                # ------------------------------------------------------------
                ephemeral_public_bytes = decode_b64_field(
                    envelope,
                    "ephemeralPublicKeyB64",
                )

                if len(ephemeral_public_bytes) != 32:
                    raise RuntimeError(
                        "Invalid ephemeral X25519 key length."
                    )

                ephemeral_public_key = (
                    x25519.X25519PublicKey.from_public_bytes(
                        ephemeral_public_bytes
                    )
                )

                
                # X25519 + HKDF-SHA-256
                # ------------------------------------------------------------
                shared_secret = recipient_private_key.exchange(
                    ephemeral_public_key
                )

                hkdf_salt = decode_b64_field(
                    envelope,
                    "hkdfSaltB64",
                )

                wrapping_key = HKDF(
                    algorithm=hashes.SHA256(),
                    length=32,
                    salt=hkdf_salt,
                    info=hkdf_info.encode("utf-8"),
                ).derive(shared_secret)

                
                # Unwrap fresh AES-256 payload key
                # ------------------------------------------------------------
                wrap_nonce = decode_b64_field(
                    envelope,
                    "wrapNonceB64",
                )

                wrapped_ciphertext = decode_b64_field(
                    envelope,
                    "wrappedKeyCiphertextB64",
                )

                wrapped_tag = decode_b64_field(
                    envelope,
                    "wrappedKeyTagB64",
                )

                payload_key = AESGCM(wrapping_key).decrypt(
                    wrap_nonce,
                    wrapped_ciphertext + wrapped_tag,
                    wrap_aad.encode("utf-8"),
                )

                if len(payload_key) != 32:
                    raise RuntimeError(
                        "Unwrapped payload key is not AES-256."
                    )

                
                # Decrypt authenticated raw CoP payload
                # ------------------------------------------------------------
                payload_nonce = decode_b64_field(
                    envelope,
                    "payloadNonceB64",
                )

                payload_ciphertext = decode_b64_field(
                    envelope,
                    "payloadCiphertextB64",
                )

                payload_tag = decode_b64_field(
                    envelope,
                    "payloadTagB64",
                )

                plaintext = AESGCM(payload_key).decrypt(
                    payload_nonce,
                    payload_ciphertext + payload_tag,
                    payload_aad.encode("utf-8"),
                )

                payload = json.loads(
                    plaintext.decode("utf-8")
                )

                
                # CoP raw-payload schema check
                # ------------------------------------------------------------
                missing = sorted(
                    EXPECTED_RAW_FIELDS - set(payload.keys())
                )

                if missing:
                    print(
                        "\n RAW CoP PAYLOAD FIELD CHECK FAILED"
                    )
                    print(missing)
                    continue

                unexpected_hmd_fields = sorted(
                    field
                    for field in FORBIDDEN_HMD_FIELDS
                    if field in payload
                )

                if unexpected_hmd_fields:
                    print(
                        "\n UNEXPECTED HMD FIELD(S) IN CoP RAW TIER"
                    )
                    print(unexpected_hmd_fields)
                    continue

                unexpected_hardware_fields = sorted(
                    field
                    for field in FORBIDDEN_HARDWARE_FIELDS
                    if field in payload
                )

                if unexpected_hardware_fields:
                    print(
                        "\n UNEXPECTED HARDWARE FIELD(S) IN CoP RAW TIER"
                    )
                    print(unexpected_hardware_fields)
                    continue

                if message_count % args.print_every == 0:
                    print("-" * 74)
                    print(
                        " X25519 + HKDF KEY UNWRAP PASSED"
                    )
                    print(
                        " RAW PAYLOAD AES-256-GCM AUTHENTICATION PASSED"
                    )
                    print(
                        " CLINICAL RAW CoP TIER PASSED"
                    )
                    print(
                        f"\nSamples received: {message_count}"
                    )
                    print(
                        f"Last sender: {address[0]}:{address[1]}"
                    )
                    print(
                        "\nDecrypted representative CoP sample:"
                    )
                    print(
                        json.dumps(
                            payload,
                            indent=2,
                        )
                    )

            except InvalidTag:
                print(
                    "\n CRYPTOGRAPHIC AUTHENTICATION FAILED"
                )
                print(
                    "Wrong recipient private key or modified "
                    "clinical-raw-cop envelope."
                )

            except Exception as error:
                print(
                    "\n CLINICAL CoP ENVELOPE PROCESSING FAILED"
                )
                print(error)

    except KeyboardInterrupt:
        print("\nStopping clinical raw CoP recipient.")

    finally:
        sock.close()


if __name__ == "__main__":
    main()

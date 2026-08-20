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
EXPECTED_TIER = "analytics"

DEFAULT_EXPECTED_ANALYTICS = {
    "mean_absolute_velocity_mps",
}

ALL_ANALYTICS = {
    "rms_m",
    "range_m",
    "mean_absolute_velocity_mps",
    "spectral_centroid_hz",
}

ALWAYS_FORBIDDEN = {
    "position",
    "rotation",
    "position_x",
    "position_y",
    "position_z",
    "rotation_x",
    "rotation_y",
    "rotation_z",
    "rotation_w",
    "raw_telemetry",
    "raw_samples",
    "samples",
    "trajectory",
}


def parse_args():
    parser = argparse.ArgumentParser(
        description=(
            "Decrypt task-minimal analytics envelopes produced by the "
            "Postural Privacy Unity package."
        )
    )
    parser.add_argument(
        "--key",
        required=True,
        type=Path,
        help=(
            "Path to the recipient private-key JSON file. "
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
        default=5055,
        help="UDP port to listen on (default: 5055).",
    )
    parser.add_argument(
        "--expected-analytics",
        default="mean_absolute_velocity_mps",
        help=(
            "Comma-separated analytics expected in the released payload. "
            "Default: mean_absolute_velocity_mps"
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

    expected_analytics = {
        value.strip()
        for value in args.expected_analytics.split(",")
        if value.strip()
    }
    if not expected_analytics:
        expected_analytics = set(DEFAULT_EXPECTED_ANALYTICS)

    unknown_expected = expected_analytics - ALL_ANALYTICS
    if unknown_expected:
        raise RuntimeError(
            "Unknown expected analytic field(s): "
            + ", ".join(sorted(unknown_expected))
        )

    recipient_id, key_id, recipient_private_key = (
        load_private_identity(args.key)
    )
    hkdf_info, wrap_aad, payload_aad = build_context_strings(
        recipient_id,
        key_id,
    )

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.bind((args.host, args.port))

    print("=" * 74)
    print("POSTURAL PRIVACY — PUBLIC-KEY ANALYTICS RECIPIENT")
    print("=" * 74)
    print(f"Listening on udp://{args.host}:{args.port}")
    print(f"Recipient: {recipient_id}")
    print(f"Private-key ID: {key_id}")
    print(f"Private-key file: {args.key}")
    print(
        "Expected analytics: "
        + ", ".join(sorted(expected_analytics))
    )
    print("No shared long-lived AES key is configured.")
    print()

    try:
        while True:
            data, address = sock.recvfrom(65535)
            print("-" * 74)
            print(f"Datagram from {address[0]}:{address[1]}")
            print("Network bytes:", len(data))

            try:
                network_message = data.decode("utf-8")
                envelope = json.loads(network_message)

                if envelope.get("protocolVersion") != "2":
                    raise RuntimeError("Unexpected protocol version.")
                if envelope.get("scheme") != EXPECTED_SCHEME:
                    raise RuntimeError("Unexpected crypto scheme.")
                if envelope.get("tier") != EXPECTED_TIER:
                    raise RuntimeError("Unexpected tier.")
                if envelope.get("recipientId") != recipient_id:
                    raise RuntimeError(
                        "Envelope addressed to another recipient."
                    )
                if envelope.get("recipientKeyId") != key_id:
                    raise RuntimeError("Unexpected recipient key ID.")
                if envelope.get("wrapAad") != wrap_aad:
                    raise RuntimeError("Unexpected key-wrap AAD.")
                if envelope.get("payloadAad") != payload_aad:
                    raise RuntimeError("Unexpected payload AAD.")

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

                wrap_nonce = decode_b64_field(
                    envelope,
                    "wrapNonceB64",
                )
                wrapped_key_ciphertext = decode_b64_field(
                    envelope,
                    "wrappedKeyCiphertextB64",
                )
                wrapped_key_tag = decode_b64_field(
                    envelope,
                    "wrappedKeyTagB64",
                )

                payload_key = AESGCM(wrapping_key).decrypt(
                    wrap_nonce,
                    wrapped_key_ciphertext + wrapped_key_tag,
                    wrap_aad.encode("utf-8"),
                )
                if len(payload_key) != 32:
                    raise RuntimeError(
                        "Unwrapped payload key is not AES-256."
                    )

                print(" X25519 + HKDF KEY UNWRAP PASSED")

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

                print(
                    " PAYLOAD AES-256-GCM AUTHENTICATION PASSED"
                )

                payload = json.loads(
                    plaintext.decode("utf-8")
                )

                print("\n Decrypted task-minimal payload:")
                print(json.dumps(payload, indent=2))

                forbidden_analytics = (
                    ALL_ANALYTICS - expected_analytics
                )

                violations = sorted(
                    field
                    for field in (
                        ALWAYS_FORBIDDEN | forbidden_analytics
                    )
                    if field in payload
                )

                missing_expected = sorted(
                    field
                    for field in expected_analytics
                    if field not in payload
                )

                if violations:
                    print("\n POLICY VIOLATION")
                    print(violations)
                elif missing_expected:
                    print("\n EXPECTED ANALYTIC MISSING")
                    print(missing_expected)
                else:
                    print("\n TASK-MINIMAL RELEASE PASSED")
                    print(
                        "Only authorized analytics are present."
                    )

                exposed_analytics = sorted(
                    field
                    for field in ALL_ANALYTICS
                    if field in network_message
                )

                if exposed_analytics:
                    print(
                        "\n ANALYTICS VISIBLE IN NETWORK ENVELOPE"
                    )
                    print(exposed_analytics)
                else:
                    print("\n NETWORK CONFIDENTIALITY PASSED")
                    print(
                        "Analytics remain inside encrypted payload."
                    )

            except InvalidTag:
                print(
                    "\n CRYPTOGRAPHIC AUTHENTICATION FAILED"
                )
                print(
                    "Wrong recipient private key or modified envelope."
                )
            except Exception as error:
                print("\n ENVELOPE PROCESSING FAILED")
                print(error)

            print()

    except KeyboardInterrupt:
        print("\nStopping analytics recipient.")
    finally:
        sock.close()


if __name__ == "__main__":
    main()

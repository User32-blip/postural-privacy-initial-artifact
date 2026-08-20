import argparse
import base64
import json
from pathlib import Path

from cryptography.hazmat.primitives import serialization
from cryptography.hazmat.primitives.asymmetric import x25519


def parse_args():
    parser = argparse.ArgumentParser(
        description="Generate an X25519 recipient key pair for Postural Privacy."
    )

    parser.add_argument(
        "--recipient-id",
        required=True,
        help="Recipient identifier, e.g. analytics-recipient.",
    )

    parser.add_argument(
        "--key-id",
        required=True,
        help="Key identifier, e.g. analytics-x25519-v1.",
    )

    parser.add_argument(
        "--out",
        type=Path,
        default=Path("recipient_keys"),
        help="Output directory. Default: recipient_keys/",
    )

    return parser.parse_args()


def main():
    args = parse_args()

    recipient_id = args.recipient_id.strip()
    key_id = args.key_id.strip()

    if not recipient_id:
        raise RuntimeError("recipient-id must not be empty.")

    if not key_id:
        raise RuntimeError("key-id must not be empty.")

    args.out.mkdir(parents=True, exist_ok=True)

    private_key = x25519.X25519PrivateKey.generate()
    public_key = private_key.public_key()

    private_bytes = private_key.private_bytes(
        encoding=serialization.Encoding.Raw,
        format=serialization.PrivateFormat.Raw,
        encryption_algorithm=serialization.NoEncryption(),
    )

    public_bytes = public_key.public_bytes(
        encoding=serialization.Encoding.Raw,
        format=serialization.PublicFormat.Raw,
    )

    private_record = {
        "recipient_id": recipient_id,
        "key_id": key_id,
        "private_key_b64": base64.b64encode(
            private_bytes
        ).decode("ascii"),
    }

    public_record = {
        "recipient_id": recipient_id,
        "key_id": key_id,
        "public_key_b64": base64.b64encode(
            public_bytes
        ).decode("ascii"),
    }

    private_path = (
        args.out / f"{recipient_id}_private.json"
    )

    public_path = (
        args.out / f"{recipient_id}_public.json"
    )

    private_path.write_text(
        json.dumps(private_record, indent=2) + "\n",
        encoding="utf-8",
    )

    public_path.write_text(
        json.dumps(public_record, indent=2) + "\n",
        encoding="utf-8",
    )

    print("Generated X25519 recipient identity.")
    print()
    print(f"Recipient ID : {recipient_id}")
    print(f"Key ID       : {key_id}")
    print()
    print(f"PRIVATE: {private_path}")
    print(f"PUBLIC : {public_path}")
    print()
    print(
        "Keep the private JSON outside the Unity project "
        "and outside source control."
    )
    print(
        "Copy only public_key_b64 into the corresponding "
        "Unity RecipientPublicKeyProfile."
    )


if __name__ == "__main__":
    main()

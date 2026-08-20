# Postural Privacy

Postural Privacy is a Unity package for task-minimal release of postural
telemetry and analytics in XR applications.

The package is designed for applications that need postural information for a
declared task, while limiting what telemetry leaves the trusted application
boundary.

It supports two demonstrated telemetry paths:

- tracked HMD pose
- center-of-pressure (CoP) telemetry from a balance board

The package combines:

1. local postural metric computation,
2. TaskProfile-based release control, and
3. recipient-specific encrypted transmission.

---

## Architecture

```text
Postural telemetry
        |
        v
Local metric computation
        |
        v
TaskProfile
        |
        +---- authorized metric(s) ----> Analytics recipient
        |
        +---- blocked metric(s)
        |
        +---- raw telemetry ------------> separately authorized
                                          clinical recipient
```

The TaskProfile determines what analytics may leave the trusted application
boundary.

The analytics and clinical/raw tiers use different recipient identities and
keys.

---

## Supported Telemetry

### HMD

The HMD path uses tracked Unity `Transform` pose telemetry:

- position
- rotation

The package computes postural analytics locally from tracked HMD position.

The term "raw HMD pose" refers to unaggregated tracked pose telemetry, not raw
IMU measurements.

### Center of Pressure

The CoP path accepts:

- mediolateral CoP
- anterior-posterior CoP

The included BTrackS adapter sends CoP telemetry to Unity through UDP.

The Unity privacy middleware ingests only CoP X/Y. Individual balance-board
load-cell channels and body-weight values are not included in the runtime CoP
telemetry representation.

---

## Locally Computed Metrics

The current analytics layer supports:

- RMS displacement
- range
- mean absolute velocity (MAV)
- spectral centroid

Metrics are computed locally over configurable rolling windows.

The supplied demonstration TaskProfiles authorize only MAV.

---

## TaskProfile

`TaskProfile` is a Unity ScriptableObject that records the release policy for a
declared application task.

A profile can include:

- profile identifier and version
- declared task/purpose
- permitted postural metrics
- validation dataset/protocol
- utility measure and engineering budget
- privacy evaluation provenance
- notes/status

At runtime, `TaskMinimalReleaseManager` checks each locally computed metric
against the active TaskProfile before constructing an outbound analytics
payload.

A TaskProfile is an engineering release policy based on prior validation. It
does not provide a formal privacy guarantee.

---

## Encrypted Recipient Separation

Protected transmission uses an envelope construction based on:

- X25519 key agreement
- HKDF-SHA-256
- AES-256-GCM
- a fresh AES payload key for every message
- a fresh ephemeral X25519 key pair for every message

The runtime stores recipient public keys only.

Recipient private keys remain outside the Unity project.

This implementation is an HPKE-style envelope construction and is **not an
implementation of RFC 9180 HPKE**.

---

## Recipient Tiers

### Analytics Tier

Receives only analytics authorized by the active TaskProfile.

Example:

```text
mean_absolute_velocity_mps
```

Raw pose or CoP telemetry is not included in the analytics payload.

### Clinical Raw HMD Tier

A separately authorized recipient can receive unaggregated tracked HMD pose:

- timestamp
- position
- rotation

### Clinical Raw CoP Tier

A separately authorized recipient can receive:

- timestamp
- CoP X
- CoP Y

The raw CoP tier does not contain:

- individual load-cell channels
- body weight
- force channels

---

## Package Structure

```text
com.xril.posturalprivacy/
|
├── Runtime/
│   ├── Analytics/
│   ├── Diagnostics/
│   ├── Policy/
│   ├── Prefabs/
│   ├── Release/
│   └── Telemetry/
│
├── Tests/
│
├── Samples~/
│   ├── HMDExample/
│   └── CoPExample/
│
├── Tools~/
│   ├── BTrackS/
│   │   └── btracks_live_udp.py
│   │
│   └── Recipients/
│       ├── generate_recipient_keypair.py
│       ├── analytics_recipient.py
│       ├── clinical_hmd_recipient.py
│       └── clinical_cop_recipient.py
│
├── package.json
└── README.md
```

---

## Installation

The package can be installed as an embedded Unity package by placing:

```text
com.xril.posturalprivacy
```

under the Unity project's:

```text
Packages/
```

directory.

The package currently targets Unity 2021.3 or later.

For HMD tracking, configure the XR provider appropriate for the application,
such as Unity OpenXR.

---

## HMD Quick Start

1. Add `HMDPosturalPrivacy.prefab` to the scene.

2. Assign the tracked HMD camera Transform to:

```text
TransformHeadTelemetrySource -> Target Transform
```

3. Set the release manager to:

```text
Input Type = Hmd Head Motion
```

4. Assign a TaskProfile.

5. Run the application.

The included sample profile demonstrates MAV-only analytics release.

See:

```text
Samples~/HMDExample/README.md
```

for detailed instructions.

---

## CoP Quick Start

1. Connect the supported balance-board hardware.

2. Start:

```text
Tools~/BTrackS/btracks_live_udp.py
```

before starting Unity.

3. Add `CoPPosturalPrivacy.prefab` to the Unity scene.

4. Configure:

```text
BTrackSCopUdpSource
Listen Port = 5057
```

5. Set the release manager to:

```text
Input Type = Center Of Pressure
```

6. Assign the included CoP TaskProfile.

The demonstrated BTrackS configuration uses a 16 ms acquisition interval,
corresponding to a nominal 62.5 Hz stream.

See:

```text
Samples~/CoPExample/README.md
```

for detailed instructions.

---

## Recipient Key Setup

Python recipient tools require the `cryptography` package.

Install it with:

```bash
pip install cryptography
```

Generate an analytics recipient identity:

```bash
python generate_recipient_keypair.py \
  --recipient-id analytics-recipient \
  --key-id analytics-x25519-v1 \
  --out recipient_keys
```

Generate a separate clinical recipient identity:

```bash
python generate_recipient_keypair.py \
  --recipient-id clinical-recipient \
  --key-id clinical-x25519-v1 \
  --out recipient_keys
```

The generator creates:

```text
<recipient>_private.json
<recipient>_public.json
```

Keep the private JSON outside the Unity project and outside source control.

Copy only `public_key_b64` from the public JSON into the corresponding
`RecipientPublicKeyProfile` asset in Unity.

Analytics and clinical roles should use different key pairs.

---

## Running the Analytics Recipient

```bash
python analytics_recipient.py \
  --key "path/to/analytics-recipient_private.json"
```

Default UDP port:

```text
5055
```

The example recipient verifies:

- envelope identity/context
- authenticated decryption
- expected analytics
- absence of blocked analytics/raw telemetry
- absence of plaintext analytics in the network envelope

---

## Running the Clinical HMD Recipient

```bash
python clinical_hmd_recipient.py \
  --key "path/to/clinical-recipient_private.json"
```

Default UDP port:

```text
5056
```

This receiver expects tracked HMD pose fields.

---

## Running the Clinical CoP Recipient

```bash
python clinical_cop_recipient.py \
  --key "path/to/clinical-recipient_private.json"
```

Default UDP port:

```text
5056
```

This receiver expects only CoP X/Y raw telemetry.

Do not run the HMD and CoP clinical receivers on port 5056 simultaneously
unless different ports are configured.

---

## Runtime Performance

The prototype was evaluated using three live runs for each demonstrated
modality.

Once a 10-second analytics window was available:

- HMD protected analytics processing required a median of approximately
  2.78 ms.
- CoP protected analytics processing required a median of approximately
  3.04 ms.

Task-profile enforcement plus encrypted analytics transmission required
approximately:

- 0.27 ms median for HMD
- 0.24 ms median for CoP

Encrypted clinical/raw transmission required approximately:

- 0.28 ms median per HMD sample
- 0.18 ms median per CoP sample

These measurements represent local runtime processing and UDP send overhead.
They are not network round-trip latency measurements.

The 10-second rolling observation window is not counted as privacy-defense
latency.

---

## Tests

The package includes EditMode tests covering:

- task-minimal analytics release
- blocked raw HMD fields
- blocked raw CoP fields
- policy/profile identity
- correct-recipient decryption
- wrong-recipient rejection
- ciphertext tampering
- AAD tampering

The current prototype test suite contains 11 tests.

Run them from:

```text
Window
-> General
-> Test Runner
-> EditMode
-> Run All
```

---

## Security Notes

- Do not store recipient private keys in Unity assets.
- Do not commit private-key JSON files.
- Do not reuse the analytics key for clinical/raw access.
- Raw HMD and raw CoP access are separate from task-minimal analytics release.
- The package does not protect against a compromised trusted client that can
  directly access local raw telemetry.
- The privacy properties of a TaskProfile depend on the offline validation
  used to construct that profile.

---

## Research Status

This package is a research prototype intended to demonstrate task-minimal
release and cryptographic least-privilege separation for postural telemetry.

It should not be interpreted as providing a formal privacy guarantee or as a
production security certification.

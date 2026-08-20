\# HMD Postural Privacy Example



This sample demonstrates task-minimal release of postural analytics derived

from tracked HMD pose telemetry.



The package processes HMD pose locally, computes postural metrics over a

rolling window, applies a TaskProfile that determines which metrics may leave

the trusted application boundary, and optionally encrypts the released data

for a designated recipient.



\## Requirements



\- Unity 2021.3 or later

\- An XR setup providing a tracked HMD camera Transform

\- Postural Privacy package installed

\- OpenXR or another Unity-compatible XR provider if using a physical headset



\## Setup



1\. Add the `HMDPosturalPrivacy` prefab to your scene.



2\. Locate the application's tracked HMD camera, for example:



&#x20;  `XR Origin -> Camera Offset -> Main Camera`



3\. In `Transform Head Telemetry Source`, assign the tracked camera Transform

&#x20;  to `Target Transform`.



4\. Use:



&#x20;  - Coordinate Space: `Local`

&#x20;  - Requested Sample Rate: `50 Hz`



&#x20;  Actual sampling rate is limited by the application's frame/update rate.



5\. In `Task Minimal Release Manager`:



&#x20;  - Input Type: `Hmd Head Motion`

&#x20;  - Active Profile: assign the included `BalanceVelocityDemo` TaskProfile.



The supplied demo profile authorizes only Mean Absolute Velocity (MAV).



Other locally computed metrics remain blocked from release.



\## What the Runtime Computes



The HMD analytics extractor can compute:



\- RMS displacement

\- Range

\- Mean Absolute Velocity (MAV)

\- Spectral centroid



These are calculated locally from tracked HMD position telemetry.



The supplied example profile releases only MAV.



\## Expected Behavior



With the example profile active, the Unity Console should indicate that MAV

is released while the following remain blocked:



\- RMS

\- Range

\- Spectral centroid

\- Raw tracked HMD pose telemetry



The runtime release object should contain only fields authorized by the

TaskProfile.



\## Encrypted Transmission



Encrypted network transmission is disabled by default in the reusable prefab.



To enable it:



1\. Create or assign an analytics recipient public-key profile.

2\. Assign it to `Envelope Encrypted Analytics Sender`.

3\. Enable the component.

4\. Configure the intended UDP destination.



The protected analytics channel uses:



\- X25519 key agreement

\- HKDF-SHA-256

\- AES-256-GCM

\- a fresh payload key

\- a fresh ephemeral X25519 key per message



The implementation is an HPKE-style envelope construction and should not be

described as RFC 9180 HPKE.



\## Clinical Raw Tier



`Envelope Encrypted Clinical Raw Sender` provides a separately authorized

clinical tier containing unaggregated tracked HMD pose:



\- timestamp

\- position

\- rotation



This refers to tracked HMD pose telemetry, not raw IMU measurements.



The clinical recipient must use a different recipient key/profile from the

analytics recipient.



\## TaskProfile



The included `BalanceVelocityDemo` profile is a prototype configuration for

demonstration purposes.



It records:



\- declared task

\- permitted metrics

\- utility budget

\- validation provenance

\- privacy evaluation provenance



The demo profile is not a formal privacy guarantee.


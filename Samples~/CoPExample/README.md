\# Balance Board CoP Postural Privacy Example



This sample demonstrates task-minimal release of postural analytics derived

from center-of-pressure (CoP) telemetry.



The example was developed with a BTrackS balance board connected through a

PhidgetBridge. A companion Python adapter reads the hardware and sends CoP

telemetry to Unity over UDP.



\## Architecture



BTrackS / PhidgetBridge

&#x20;       |

&#x20;       v

Python hardware adapter

&#x20;       |

&#x20;       | UDP :5057

&#x20;       v

BTrackSCopUdpSource

&#x20;       |

&#x20;       v

RollingCopMetricExtractor

&#x20;       |

&#x20;       v

TaskMinimalReleaseManager

&#x20;       |

&#x20;       +---- authorized analytics

&#x20;       |

&#x20;       +---- blocked metrics/raw telemetry



The Python process owns the balance-board hardware. Unity receives only the

derived CoP X/Y stream over UDP.



\## Requirements



\- Unity 2021.3 or later

\- Postural Privacy package installed

\- Python 3

\- Phidget22 Python library

\- BTrackS/PhidgetBridge hardware for live acquisition



The Unity portion may also be integrated with another CoP source that follows

the expected input convention.



\## BTrackS Adapter



The companion adapter is located in:



`Tools\~/BTrackS/btracks\_live\_udp.py`



Start the Python process before Unity when using the BTrackS hardware.



The adapter sends packets to:



`127.0.0.1:5057`



using:



`FULL,cop\_x\_cm,cop\_y\_cm,FR,BR,BL,FL,weight\_lbs`



Unity deliberately ingests only:



\- CoP X

\- CoP Y



The individual load-cell channels and body-weight value are not passed into

the privacy middleware.



\## Coordinate Convention



Inside Unity:



\- X = mediolateral (ML)

\- Y = anterior-posterior (AP)

\- units = meters



The BTrackS Python adapter transmits CoP in centimeters and the Unity source

converts it to meters.



\## Sampling



The tested Phidget configuration used a 16 ms acquisition interval,

corresponding to a nominal 62.5 Hz rate.



No artificial 50 Hz resampling is performed in the live Unity path.



\## Unity Setup



1\. Add the `CoPPosturalPrivacy` prefab to the scene.



2\. In `BTrackS Cop Udp Source`, use:



&#x20;  - Listen Port: `5057`

&#x20;  - Invert X: disabled

&#x20;  - Invert Y: disabled



3\. In `Rolling Cop Metric Extractor`, use:



&#x20;  - Window Length: `10 s`

&#x20;  - Compute Interval: `1 s`

&#x20;  - Analysis Axis: `Anterior-Posterior Y`



4\. In `Task Minimal Release Manager`:



&#x20;  - Input Type: `Center Of Pressure`

&#x20;  - Active Profile: assign `BalanceVelocityCoPDemo`.



The supplied profile authorizes only Mean Absolute Velocity (MAV).



\## Expected Behavior



With the included profile active:



Released:



\- AP CoP Mean Absolute Velocity



Blocked:



\- RMS

\- Range

\- Spectral centroid

\- raw CoP coordinates



Raw telemetry remains available locally for authorized application processing;

the TaskProfile controls what is released through the analytics boundary.



\## Encrypted Analytics



`Envelope Encrypted Analytics Sender` is disabled by default.



To enable it:



1\. Assign an analytics recipient public-key profile.

2\. Configure the UDP destination.

3\. Enable the component.



The encrypted envelope uses:



\- X25519

\- HKDF-SHA-256

\- AES-256-GCM

\- a fresh payload key

\- a fresh ephemeral X25519 key per message



This is an HPKE-style envelope construction, not an RFC 9180 HPKE

implementation.



\## Clinical Raw CoP Tier



`Envelope Encrypted Clinical Cop Sender` provides a separately authorized

clinical tier.



The raw clinical CoP payload contains only:



\- timestamp

\- CoP X

\- CoP Y



It does not include:



\- FR

\- BR

\- BL

\- FL

\- body weight



Use a clinical recipient public-key profile distinct from the analytics

recipient profile.



\## TaskProfile



The included `BalanceVelocityCoPDemo` profile is a prototype demonstration

configuration.



TaskProfile enforcement is an engineering release policy based on prior

offline validation. It does not constitute a formal privacy guarantee.

### Recipient Keys

The included recipient assets are templates and intentionally contain no
public key material.

Generate a separate X25519 key pair for each recipient role and configure only
the public key in Unity. Keep the corresponding private key outside the Unity
project and outside source control.

Analytics and clinical recipients should use different key pairs.


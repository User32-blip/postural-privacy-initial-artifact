using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    public enum TelemetryCoordinateSpace
    {
        Local,
        World
    }


    /// <summary>
    /// Samples position and rotation from a real Unity Transform.
    ///
    /// Typical XR usage:
    /// assign the tracked HMD/Main Camera Transform.
    ///
    /// This component is intentionally independent of OpenXR
    /// and headset-specific SDKs.
    /// </summary>
    public class TransformHeadTelemetrySource
        : PosturalTelemetrySource
    {
        // ==================================================
        // TRACKED OBJECT
        // ==================================================

        [Header("Tracked Head")]

        [Tooltip(
            "Transform representing the tracked HMD/head."
        )]
        [SerializeField]
        private Transform targetTransform;


        // ==================================================
        // SAMPLING
        // ==================================================

        [Header("Sampling")]

        [Tooltip(
            "Maximum telemetry sampling rate. " +
            "Actual rate cannot exceed Unity frame rate."
        )]
        [SerializeField]
        private float sampleRateHz =
            50f;


        // ==================================================
        // COORDINATE SPACE
        // ==================================================

        [Header("Coordinates")]

        [Tooltip(
            "Local is recommended when the HMD is a child " +
            "of an XR Origin because it measures tracked " +
            "head motion relative to that origin."
        )]
        [SerializeField]
        private TelemetryCoordinateSpace coordinateSpace =
            TelemetryCoordinateSpace.Local;


        // ==================================================
        // INTERNAL STATE
        // ==================================================

        private double startTime;

        private double nextSampleTime;


        public override string SourceName =>
            "TransformHead";


        public Transform TargetTransform =>
            targetTransform;


        public TelemetryCoordinateSpace CoordinateSpace =>
            coordinateSpace;


        // ==================================================
        // START
        // ==================================================

        private void Start()
        {
            if (targetTransform == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] TransformHeadTelemetrySource: " +
                    "No tracked head Transform assigned."
                );

                enabled = false;

                return;
            }


            if (sampleRateHz <= 0f)
            {
                Debug.LogError(
                    "[PosturalPrivacy] TransformHeadTelemetrySource: " +
                    "Sample rate must be greater than zero."
                );

                enabled = false;

                return;
            }


            startTime =
                Time.realtimeSinceStartupAsDouble;


            nextSampleTime =
                startTime;


            Debug.Log(
                "[PosturalPrivacy] REAL TRANSFORM TELEMETRY ACTIVE | " +
                $"Target={targetTransform.name} | " +
                $"Space={coordinateSpace} | " +
                $"RequestedRate={sampleRateHz:F1} Hz"
            );
        }


        // ==================================================
        // SAMPLE
        // ==================================================

        private void Update()
        {
            if (targetTransform == null)
                return;


            double now =
                Time.realtimeSinceStartupAsDouble;


            if (now < nextSampleTime)
                return;


            double timestamp =
                now -
                startTime;


            Vector3 position;

            Quaternion rotation;


            if (
                coordinateSpace ==
                TelemetryCoordinateSpace.Local
            )
            {
                position =
                    targetTransform.localPosition;


                rotation =
                    targetTransform.localRotation;
            }
            else
            {
                position =
                    targetTransform.position;


                rotation =
                    targetTransform.rotation;
            }


            PosturalTelemetrySample sample =
                new PosturalTelemetrySample(
                    timestamp,
                    position,
                    rotation,
                    SourceName
                );


            PublishSample(
                sample
            );


            // Do not fabricate historical samples when Unity
            // misses the desired sampling interval.
            nextSampleTime =
                now +
                (
                    1.0 /
                    sampleRateHz
                );
        }
    }
}
using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Development-only CoP source.
    ///
    /// Produces small synthetic AP/ML sway so the CoP
    /// pipeline can be tested without the balance board.
    /// </summary>
    public class SimulatedCopTelemetrySource
        : CopTelemetrySource
    {
        [SerializeField]
        private float sampleRateHz =
            25f;


        private double startTime;

        private double nextSampleTime;


        public override string SourceName =>
            "SimulatedCoP";


        private void Start()
        {
            startTime =
                Time.realtimeSinceStartupAsDouble;


            nextSampleTime =
                startTime;


            Debug.Log(
                "[PosturalPrivacy] SIMULATED CoP TELEMETRY ACTIVE | " +
                $"Rate={sampleRateHz:F1} Hz"
            );
        }


        private void Update()
        {
            if (sampleRateHz <= 0f)
                return;


            double now =
                Time.realtimeSinceStartupAsDouble;


            if (now < nextSampleTime)
                return;


            double timestamp =
                now -
                startTime;


            float t =
                (float)timestamp;


            // Internal units are meters.

            float copX =
                0.004f *
                Mathf.Sin(
                    2f *
                    Mathf.PI *
                    0.30f *
                    t
                );


            float copY =
                0.008f *
                Mathf.Sin(
                    2f *
                    Mathf.PI *
                    0.20f *
                    t
                );


            CopTelemetrySample sample =
                new CopTelemetrySample(
                    timestamp,
                    copX,
                    copY,
                    SourceName
                );


            PublishSample(
                sample
            );


            nextSampleTime =
                now +
                (
                    1.0 /
                    sampleRateHz
                );
        }
    }
}
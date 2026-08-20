using UnityEngine;

namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Generates simple HMD-like postural motion for development
    /// without requiring an XR headset.
    /// </summary>
    public class SimulatedHeadTelemetrySource : PosturalTelemetrySource
    {
        [Header("Sampling")]
        [SerializeField]
        private float sampleRateHz = 50f;

        [Header("Simulated Standing Height")]
        [SerializeField]
        private float baseHeightMeters = 1.65f;

        [Header("Sway Amplitudes")]
        [SerializeField]
        private float medioLateralAmplitudeMeters = 0.004f;

        [SerializeField]
        private float anteriorPosteriorAmplitudeMeters = 0.008f;

        [SerializeField]
        private float verticalAmplitudeMeters = 0.002f;

        [Header("Sway Frequencies")]
        [SerializeField]
        private float medioLateralFrequencyHz = 0.31f;

        [SerializeField]
        private float anteriorPosteriorFrequencyHz = 0.22f;

        [SerializeField]
        private float verticalFrequencyHz = 0.18f;

        private double startTime;
        private double nextSampleTime;

        public override string SourceName => "SimulatedHead";

        private void OnEnable()
        {
            startTime = Time.realtimeSinceStartupAsDouble;
            nextSampleTime = startTime;
        }

        private void Update()
        {
            if (sampleRateHz <= 0f)
                return;

            double now = Time.realtimeSinceStartupAsDouble;
            double interval = 1.0 / sampleRateHz;

            // Catch up if one rendered frame takes longer than
            // the requested telemetry interval.
            int emittedThisFrame = 0;
            const int maxCatchUpSamples = 8;

            while (
                now >= nextSampleTime &&
                emittedThisFrame < maxCatchUpSamples)
            {
                double t = nextSampleTime - startTime;

                PosturalTelemetrySample sample =
                    GenerateSample(t);

                PublishSample(sample);

                nextSampleTime += interval;
                emittedThisFrame++;
            }
        }

        private PosturalTelemetrySample GenerateSample(double t)
        {
            float time = (float)t;

            // X: medio-lateral sway
            float x =
                medioLateralAmplitudeMeters *
                Mathf.Sin(
                    2f *
                    Mathf.PI *
                    medioLateralFrequencyHz *
                    time
                );

            // Z: anterior-posterior sway
            float z =
                anteriorPosteriorAmplitudeMeters *
                Mathf.Sin(
                    2f *
                    Mathf.PI *
                    anteriorPosteriorFrequencyHz *
                    time
                    + 0.7f
                );

            // Very small vertical motion
            float y =
                baseHeightMeters +
                verticalAmplitudeMeters *
                Mathf.Sin(
                    2f *
                    Mathf.PI *
                    verticalFrequencyHz *
                    time
                    + 1.2f
                );

            Vector3 position =
                new Vector3(x, y, z);

            // Small simulated head orientation movement
            float yaw =
                1.5f *
                Mathf.Sin(
                    2f *
                    Mathf.PI *
                    0.15f *
                    time
                );

            float pitch =
                0.8f *
                Mathf.Sin(
                    2f *
                    Mathf.PI *
                    0.20f *
                    time
                );

            Quaternion rotation =
                Quaternion.Euler(
                    pitch,
                    yaw,
                    0f
                );

            return new PosturalTelemetrySample(
                timestamp: t,
                position: position,
                rotation: rotation,
                source: SourceName
            );
        }
    }
}

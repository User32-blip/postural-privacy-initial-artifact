using UnityEngine;

namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Development-only component that verifies that telemetry
    /// samples are being produced.
    /// </summary>
    public class TelemetryDebugProbe : MonoBehaviour
    {
        [SerializeField]
        private float logIntervalSeconds = 1f;

        [SerializeField]
        private PosturalTelemetrySource source;

        private int totalSamples;
        private int samplesSinceLastLog;

        private double lastLogTime;

        private PosturalTelemetrySample latestSample;

        private void Start()
        {
            source =
                GetComponent<PosturalTelemetrySource>();

            if (source == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] No telemetry source " +
                    "found on this GameObject."
                );

                enabled = false;
                return;
            }

            source.SampleAvailable += OnSample;

            lastLogTime =
                Time.realtimeSinceStartupAsDouble;

            Debug.Log(
                $"[PosturalPrivacy] Listening to telemetry source: " +
                $"{source.SourceName}"
            );
        }

        private void Update()
        {
            double now =
                Time.realtimeSinceStartupAsDouble;

            if (
                now - lastLogTime >=
                logIntervalSeconds)
            {
                Debug.Log(
                    $"[PosturalPrivacy] " +
                    $"source={source.SourceName} | " +
                    $"samples={samplesSinceLastLog} | " +
                    $"total={totalSamples} | " +
                    $"t={latestSample.timestamp:F2}s | " +
                    $"position=" +
                    $"({latestSample.position.x:F4}, " +
                    $"{latestSample.position.y:F4}, " +
                    $"{latestSample.position.z:F4})"
                );

                samplesSinceLastLog = 0;
                lastLogTime = now;
            }
        }

        private void OnSample(
            PosturalTelemetrySample sample)
        {
            latestSample = sample;

            totalSamples++;
            samplesSinceLastLog++;
        }

        private void OnDestroy()
        {
            if (source != null)
            {
                source.SampleAvailable -= OnSample;
            }
        }
    }
}

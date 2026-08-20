using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    public class CopTelemetryDebugProbe
        : MonoBehaviour
    {
        [SerializeField]
        private CopTelemetrySource source;


        private int samplesSinceLog;

        private int totalSamples;

        private float nextLogTime;


        private void Start()
        {
            if (source == null)
            {
                source =
                    GetComponent<CopTelemetrySource>();
            }


            if (source == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] No CoP telemetry source found."
                );

                enabled = false;

                return;
            }


            source.SampleAvailable +=
                OnSample;


            nextLogTime =
                Time.time +
                1f;
        }


        private void OnDestroy()
        {
            if (source != null)
            {
                source.SampleAvailable -=
                    OnSample;
            }
        }


        private void OnSample(
            CopTelemetrySample sample)
        {
            samplesSinceLog++;

            totalSamples++;


            if (Time.time < nextLogTime)
                return;


            Debug.Log(
                "[PosturalPrivacy] CoP | " +
                $"source={sample.source} | " +
                $"samples={samplesSinceLog} | " +
                $"total={totalSamples} | " +
                $"ML={sample.copXmeters:F4} m | " +
                $"AP={sample.copYmeters:F4} m"
            );


            samplesSinceLog =
                0;


            nextLogTime =
                Time.time +
                1f;
        }
    }
}
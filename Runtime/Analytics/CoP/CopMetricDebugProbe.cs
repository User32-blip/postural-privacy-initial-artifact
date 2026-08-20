using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    public class CopMetricDebugProbe
        : MonoBehaviour
    {
        [SerializeField]
        private RollingCopMetricExtractor extractor;


        private void Start()
        {
            if (extractor == null)
            {
                extractor =
                    GetComponent<RollingCopMetricExtractor>();
            }


            if (extractor == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] CopMetricDebugProbe: " +
                    "No RollingCopMetricExtractor found."
                );

                enabled =
                    false;

                return;
            }


            extractor.MetricsAvailable +=
                OnMetrics;
        }


        private void OnDestroy()
        {
            if (extractor != null)
            {
                extractor.MetricsAvailable -=
                    OnMetrics;
            }
        }


        private void OnMetrics(
            CopMetricVector metrics)
        {
            Debug.Log(
                "[PosturalPrivacy] LOCAL CoP ANALYTICS | " +
                $"Axis={metrics.axis} | " +
                $"Samples={metrics.sampleCount} | " +
                $"RMS={metrics.rmsMeters:F6} m | " +
                $"Range={metrics.rangeMeters:F6} m | " +
                $"MAV={metrics.meanAbsoluteVelocityMetersPerSecond:F6} m/s | " +
                $"Centroid={metrics.spectralCentroidHz:F3} Hz"
            );
        }
    }
}
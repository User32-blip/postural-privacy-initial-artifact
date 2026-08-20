using System;

namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Semantically defined postural analytics computed locally
    /// from a window of raw telemetry.
    ///
    /// Raw telemetry is NOT stored in this object.
    /// </summary>
    [Serializable]
    public struct PosturalMetricVector
    {
        public double windowEndTime;

        public int sampleCount;

        public float rmsMeters;

        public float rangeMeters;

        public float meanAbsoluteVelocityMetersPerSecond;

        public float spectralCentroidHz;

        public PosturalMetricVector(
            double windowEndTime,
            int sampleCount,
            float rmsMeters,
            float rangeMeters,
            float meanAbsoluteVelocityMetersPerSecond,
            float spectralCentroidHz)
        {
            this.windowEndTime =
                windowEndTime;

            this.sampleCount =
                sampleCount;

            this.rmsMeters =
                rmsMeters;

            this.rangeMeters =
                rangeMeters;

            this.meanAbsoluteVelocityMetersPerSecond =
                meanAbsoluteVelocityMetersPerSecond;

            this.spectralCentroidHz =
                spectralCentroidHz;
        }
    }
}
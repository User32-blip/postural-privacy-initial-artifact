using System;

namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Purpose-limited analytics payload.
    ///
    /// Raw positional samples and rotations are intentionally
    /// absent from this structure.
    /// </summary>
    [Serializable]
    public struct ReleasedPosturalAnalytics
    {
        // Policy identity

        public string profileId;

        public string policyVersion;

        public string declaredTask;


        // Window metadata

        public double windowEndTime;

        public int localSamplesProcessed;


        // RMS

        public bool hasRms;

        public float rmsMeters;


        // Range

        public bool hasRange;

        public float rangeMeters;


        // Mean absolute velocity

        public bool hasMeanAbsoluteVelocity;

        public float meanAbsoluteVelocityMetersPerSecond;


        // Spectral centroid

        public bool hasSpectralCentroid;

        public float spectralCentroidHz;
    }
}
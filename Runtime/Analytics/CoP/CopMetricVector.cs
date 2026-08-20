namespace XRIL.PosturalPrivacy
{
    public enum CopAnalysisAxis
    {
        MedioLateralX,
        AnteriorPosteriorY
    }


    /// <summary>
    /// Derived postural-sway analytics computed locally from CoP.
    /// No raw CoP trajectory is stored in this structure.
    /// </summary>
    public struct CopMetricVector
    {
        public double windowEndTime;

        public int sampleCount;

        public CopAnalysisAxis axis;

        public float rmsMeters;

        public float rangeMeters;

        public float meanAbsoluteVelocityMetersPerSecond;

        public float spectralCentroidHz;


        public CopMetricVector(
            double windowEndTime,
            int sampleCount,
            CopAnalysisAxis axis,
            float rmsMeters,
            float rangeMeters,
            float meanAbsoluteVelocityMetersPerSecond,
            float spectralCentroidHz)
        {
            this.windowEndTime =
                windowEndTime;

            this.sampleCount =
                sampleCount;

            this.axis =
                axis;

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
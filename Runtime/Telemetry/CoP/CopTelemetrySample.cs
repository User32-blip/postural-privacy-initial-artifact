namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// One center-of-pressure sample from a balance board
    /// or force plate.
    ///
    /// Internal package convention:
    /// X = medio-lateral (ML)
    /// Y = anterior-posterior (AP)
    /// Units = meters
    /// </summary>
    public struct CopTelemetrySample
    {
        public double timestamp;

        public float copXmeters;

        public float copYmeters;

        public string source;


        public CopTelemetrySample(
            double timestamp,
            float copXmeters,
            float copYmeters,
            string source)
        {
            this.timestamp =
                timestamp;

            this.copXmeters =
                copXmeters;

            this.copYmeters =
                copYmeters;

            this.source =
                source;
        }
    }
}
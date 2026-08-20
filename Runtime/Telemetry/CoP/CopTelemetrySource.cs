using System;

using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Base class for center-of-pressure telemetry sources.
    ///
    /// Possible implementations:
    /// - BTrackS UDP
    /// - force plate
    /// - recorded replay
    /// - simulated CoP
    /// </summary>
    public abstract class CopTelemetrySource
        : MonoBehaviour
    {
        public event Action<CopTelemetrySample>
            SampleAvailable;


        public abstract string SourceName
        {
            get;
        }


        protected void PublishSample(
            CopTelemetrySample sample)
        {
            SampleAvailable?.Invoke(
                sample
            );
        }
    }
}
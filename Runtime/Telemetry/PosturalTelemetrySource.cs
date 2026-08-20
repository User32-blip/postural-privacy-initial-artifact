using System;
using UnityEngine;

namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Base class for any source of postural telemetry.
    /// </summary>
    public abstract class PosturalTelemetrySource : MonoBehaviour
    {
        /// <summary>
        /// Fired whenever a new telemetry sample is available.
        /// </summary>
        public event Action<PosturalTelemetrySample> SampleAvailable;

        public abstract string SourceName { get; }

        protected void PublishSample(PosturalTelemetrySample sample)
        {
            SampleAvailable?.Invoke(sample);
        }
    }
}
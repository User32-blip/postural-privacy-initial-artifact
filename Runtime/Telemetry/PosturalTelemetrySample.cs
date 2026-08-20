using System;
using UnityEngine;

namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// One timestamped postural telemetry sample.
    ///
    /// Unity coordinate convention used in this prototype:
    /// X = medio-lateral
    /// Y = vertical
    /// Z = anterior-posterior
    /// </summary>
    [Serializable]
    public struct PosturalTelemetrySample
    {
        public double timestamp;
        public Vector3 position;
        public Quaternion rotation;
        public string source;

        public PosturalTelemetrySample(
            double timestamp,
            Vector3 position,
            Quaternion rotation,
            string source)
        {
            this.timestamp = timestamp;
            this.position = position;
            this.rotation = rotation;
            this.source = source;
        }
    }
}
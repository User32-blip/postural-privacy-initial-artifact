using System;

namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Semantically defined postural metrics that may be
    /// authorized for external release.
    ///
    /// Raw telemetry is intentionally NOT represented here.
    /// </summary>
    [Flags]
    public enum PosturalMetricKind
    {
        None = 0,

        RMS = 1 << 0,

        Range = 1 << 1,

        MeanAbsoluteVelocity = 1 << 2,

        SpectralCentroid = 1 << 3
    }
}

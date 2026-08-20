using NUnit.Framework;


namespace XRIL.PosturalPrivacy.Tests
{
    public class CopReleaseBoundaryTests
    {
        // ==================================================
        // TEST 1
        //
        // Clinical raw CoP serialization contains the
        // admitted CoP coordinates.
        // ==================================================

        [Test]
        public void ClinicalCopPayload_ContainsRawCopCoordinates()
        {
            CopTelemetrySample sample =
                new CopTelemetrySample(
                    12.345,
                    0.00425f,
                    -0.00850f,
                    "BTrackS-UDP"
                );


            string json =
                RawCopTelemetrySerializer.ToJson(
                    sample
                );


            StringAssert.Contains(
                "\"source\":\"BTrackS-UDP\"",
                json
            );


            StringAssert.Contains(
                "\"cop_x_m\":",
                json
            );


            StringAssert.Contains(
                "\"cop_y_m\":",
                json
            );


            StringAssert.Contains(
                "\"timestamp\":",
                json
            );
        }


        // ==================================================
        // TEST 2
        //
        // Hardware-specific load-cell information must not
        // accidentally cross the Unity ingestion boundary.
        // ==================================================

        [Test]
        public void ClinicalCopPayload_DoesNotContainLoadCellOrWeightData()
        {
            CopTelemetrySample sample =
                new CopTelemetrySample(
                    1.0,
                    0.001f,
                    -0.002f,
                    "BTrackS-UDP"
                );


            string json =
                RawCopTelemetrySerializer.ToJson(
                    sample
                );


            StringAssert.DoesNotContain(
                "\"FR\"",
                json
            );


            StringAssert.DoesNotContain(
                "\"BR\"",
                json
            );


            StringAssert.DoesNotContain(
                "\"BL\"",
                json
            );


            StringAssert.DoesNotContain(
                "\"FL\"",
                json
            );


            StringAssert.DoesNotContain(
                "force",
                json.ToLowerInvariant()
            );


            StringAssert.DoesNotContain(
                "weight",
                json.ToLowerInvariant()
            );
        }


        // ==================================================
        // TEST 3
        //
        // CoP analytics release contains only the metric
        // permitted by the task-minimal policy.
        // Raw CoP coordinates must never appear.
        // ==================================================

        [Test]
        public void CopAnalyticsPayload_IsTaskMinimalAndContainsNoRawCop()
        {
            ReleasedPosturalAnalytics payload =
                new ReleasedPosturalAnalytics
                {
                    profileId =
                        "cop-balance-velocity-demo",

                    policyVersion =
                        "0.1",

                    declaredTask =
                        "CoP Balance Velocity Monitoring",

                    windowEndTime =
                        15.0,

                    localSamplesProcessed =
                        625,


                    hasRms =
                        false,

                    rmsMeters =
                        123.456f,


                    hasRange =
                        false,

                    rangeMeters =
                        234.567f,


                    hasMeanAbsoluteVelocity =
                        true,

                    meanAbsoluteVelocityMetersPerSecond =
                        0.0123f,


                    hasSpectralCentroid =
                        false,

                    spectralCentroidHz =
                        345.678f
                };


            string json =
                MinimalAnalyticsSerializer.ToJson(
                    payload
                );


            // Approved analytic is present.

            StringAssert.Contains(
                "\"mean_absolute_velocity_mps\":",
                json
            );


            // Other analytics are blocked.

            StringAssert.DoesNotContain(
                "\"rms_m\":",
                json
            );


            StringAssert.DoesNotContain(
                "\"range_m\":",
                json
            );


            StringAssert.DoesNotContain(
                "\"spectral_centroid_hz\":",
                json
            );


            // Raw CoP is never part of the analytics schema.

            StringAssert.DoesNotContain(
                "cop_x",
                json.ToLowerInvariant()
            );


            StringAssert.DoesNotContain(
                "cop_y",
                json.ToLowerInvariant()
            );


            // Hardware internals should also never appear.

            StringAssert.DoesNotContain(
                "weight",
                json.ToLowerInvariant()
            );


            StringAssert.DoesNotContain(
                "force",
                json.ToLowerInvariant()
            );


            StringAssert.DoesNotContain(
                "\"fr\"",
                json.ToLowerInvariant()
            );


            StringAssert.DoesNotContain(
                "\"br\"",
                json.ToLowerInvariant()
            );


            StringAssert.DoesNotContain(
                "\"bl\"",
                json.ToLowerInvariant()
            );


            StringAssert.DoesNotContain(
                "\"fl\"",
                json.ToLowerInvariant()
            );
        }
    }
}
using NUnit.Framework;

namespace XRIL.PosturalPrivacy.Tests
{
    public class ReleaseBoundaryTests
    {
        // ==================================================
        // TEST 1
        //
        // MAV-only policy must serialize MAV and must not
        // serialize any blocked analytics.
        // ==================================================

        [Test]
        public void MavOnlyPayload_ContainsOnlyAuthorizedAnalytic()
        {
            ReleasedPosturalAnalytics payload =
                new ReleasedPosturalAnalytics
                {
                    profileId =
                        "test-profile",

                    policyVersion =
                        "1.0",

                    declaredTask =
                        "Balance Velocity Monitoring",

                    windowEndTime =
                        10.0,


                    // BLOCKED

                    hasRms =
                        false,

                    rmsMeters =
                        123.456f,


                    hasRange =
                        false,

                    rangeMeters =
                        234.567f,


                    hasSpectralCentroid =
                        false,

                    spectralCentroidHz =
                        345.678f,


                    // AUTHORIZED

                    hasMeanAbsoluteVelocity =
                        true,

                    meanAbsoluteVelocityMetersPerSecond =
                        0.007f
                };


            string json =
                MinimalAnalyticsSerializer.ToJson(
                    payload
                );


            // Authorized metric must exist.

            StringAssert.Contains(
                "\"mean_absolute_velocity_mps\"",
                json
            );


            // Blocked metrics must be completely absent.

            StringAssert.DoesNotContain(
                "\"rms_m\"",
                json
            );


            StringAssert.DoesNotContain(
                "\"range_m\"",
                json
            );


            StringAssert.DoesNotContain(
                "\"spectral_centroid_hz\"",
                json
            );


            // Crucial check:
            //
            // Even though blocked fields above contain
            // deliberately obvious non-zero values,
            // those values must not leak into JSON.

            StringAssert.DoesNotContain(
                "123.456",
                json
            );


            StringAssert.DoesNotContain(
                "234.567",
                json
            );


            StringAssert.DoesNotContain(
                "345.678",
                json
            );
        }


        // ==================================================
        // TEST 2
        //
        // Multiple authorized metrics should both appear.
        // This protects the configurable TaskProfile design.
        // ==================================================

        [Test]
        public void MultipleAuthorizedMetrics_AreSerialized()
        {
            ReleasedPosturalAnalytics payload =
                new ReleasedPosturalAnalytics
                {
                    profileId =
                        "test-profile",

                    policyVersion =
                        "1.0",

                    declaredTask =
                        "Multi Metric Test",

                    windowEndTime =
                        20.0,


                    hasRms =
                        true,

                    rmsMeters =
                        0.005f,


                    hasMeanAbsoluteVelocity =
                        true,

                    meanAbsoluteVelocityMetersPerSecond =
                        0.008f,


                    hasRange =
                        false,

                    hasSpectralCentroid =
                        false
                };


            string json =
                MinimalAnalyticsSerializer.ToJson(
                    payload
                );


            StringAssert.Contains(
                "\"rms_m\"",
                json
            );


            StringAssert.Contains(
                "\"mean_absolute_velocity_mps\"",
                json
            );


            StringAssert.DoesNotContain(
                "\"range_m\"",
                json
            );


            StringAssert.DoesNotContain(
                "\"spectral_centroid_hz\"",
                json
            );
        }


        // ==================================================
        // TEST 3
        //
        // The analytics serializer must never expose raw
        // telemetry concepts.
        // ==================================================

        [Test]
        public void AnalyticsPayload_NeverContainsRawTelemetryFields()
        {
            ReleasedPosturalAnalytics payload =
                new ReleasedPosturalAnalytics
                {
                    profileId =
                        "test-profile",

                    policyVersion =
                        "1.0",

                    declaredTask =
                        "Test",

                    windowEndTime =
                        30.0,


                    hasRms =
                        true,

                    rmsMeters =
                        0.005f,


                    hasRange =
                        true,

                    rangeMeters =
                        0.010f,


                    hasMeanAbsoluteVelocity =
                        true,

                    meanAbsoluteVelocityMetersPerSecond =
                        0.007f,


                    hasSpectralCentroid =
                        true,

                    spectralCentroidHz =
                        0.25f
                };


            string json =
                MinimalAnalyticsSerializer.ToJson(
                    payload
                );


            string[] rawFieldNames =
            {
                "position_x",
                "position_y",
                "position_z",

                "rotation_x",
                "rotation_y",
                "rotation_z",
                "rotation_w",

                "raw_telemetry",
                "raw_samples",
                "trajectory",

                "\"x\"",
                "\"y\"",
                "\"z\""
            };


            foreach (
                string forbiddenField
                in rawFieldNames
            )
            {
                StringAssert.DoesNotContain(
                    forbiddenField,
                    json,
                    $"Raw telemetry field leaked: " +
                    forbiddenField
                );
            }
        }


        // ==================================================
        // TEST 4
        //
        // Policy identity metadata should remain attached
        // to the outgoing payload for auditability.
        // ==================================================

        [Test]
        public void Payload_PreservesPolicyIdentity()
        {
            ReleasedPosturalAnalytics payload =
                new ReleasedPosturalAnalytics
                {
                    profileId =
                        "fall-risk-v3",

                    policyVersion =
                        "3.2",

                    declaredTask =
                        "Fall Risk Monitoring",

                    windowEndTime =
                        40.0,

                    hasMeanAbsoluteVelocity =
                        true,

                    meanAbsoluteVelocityMetersPerSecond =
                        0.006f
                };


            string json =
                MinimalAnalyticsSerializer.ToJson(
                    payload
                );


            StringAssert.Contains(
                "\"profile_id\":\"fall-risk-v3\"",
                json
            );


            StringAssert.Contains(
                "\"policy_version\":\"3.2\"",
                json
            );


            StringAssert.Contains(
                "\"task\":\"Fall Risk Monitoring\"",
                json
            );
        }
    }
}
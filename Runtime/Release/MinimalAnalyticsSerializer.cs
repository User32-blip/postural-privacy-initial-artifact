using System.Globalization;
using System.Text;

namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Serializes only fields that were explicitly authorized
    /// by the active TaskProfile.
    ///
    /// Blocked metrics are completely absent from the output.
    /// </summary>
    public static class MinimalAnalyticsSerializer
    {
        public static string ToJson(
            ReleasedPosturalAnalytics payload)
        {
            StringBuilder json =
                new StringBuilder();

            json.Append("{");

            bool first = true;


            // --------------------------------------------------
            // Required policy metadata
            // --------------------------------------------------

            AddString(
                json,
                ref first,
                "profile_id",
                payload.profileId
            );

            AddString(
                json,
                ref first,
                "policy_version",
                payload.policyVersion
            );

            AddString(
                json,
                ref first,
                "task",
                payload.declaredTask
            );

            AddDouble(
                json,
                ref first,
                "window_end_time",
                payload.windowEndTime
            );


            // --------------------------------------------------
            // Only authorized analytics are serialized
            // --------------------------------------------------

            if (payload.hasRms)
            {
                AddFloat(
                    json,
                    ref first,
                    "rms_m",
                    payload.rmsMeters
                );
            }


            if (payload.hasRange)
            {
                AddFloat(
                    json,
                    ref first,
                    "range_m",
                    payload.rangeMeters
                );
            }


            if (payload.hasMeanAbsoluteVelocity)
            {
                AddFloat(
                    json,
                    ref first,
                    "mean_absolute_velocity_mps",
                    payload.meanAbsoluteVelocityMetersPerSecond
                );
            }


            if (payload.hasSpectralCentroid)
            {
                AddFloat(
                    json,
                    ref first,
                    "spectral_centroid_hz",
                    payload.spectralCentroidHz
                );
            }


            json.Append("}");

            return json.ToString();
        }


        private static void AddString(
            StringBuilder json,
            ref bool first,
            string key,
            string value)
        {
            AddCommaIfNeeded(
                json,
                ref first
            );

            json.Append("\"");
            json.Append(Escape(key));
            json.Append("\":\"");

            json.Append(
                Escape(
                    value ?? ""
                )
            );

            json.Append("\"");
        }


        private static void AddFloat(
            StringBuilder json,
            ref bool first,
            string key,
            float value)
        {
            AddCommaIfNeeded(
                json,
                ref first
            );

            json.Append("\"");
            json.Append(Escape(key));
            json.Append("\":");

            json.Append(
                value.ToString(
                    "R",
                    CultureInfo.InvariantCulture
                )
            );
        }


        private static void AddDouble(
            StringBuilder json,
            ref bool first,
            string key,
            double value)
        {
            AddCommaIfNeeded(
                json,
                ref first
            );

            json.Append("\"");
            json.Append(Escape(key));
            json.Append("\":");

            json.Append(
                value.ToString(
                    "R",
                    CultureInfo.InvariantCulture
                )
            );
        }


        private static void AddCommaIfNeeded(
            StringBuilder json,
            ref bool first)
        {
            if (!first)
            {
                json.Append(",");
            }

            first = false;
        }


        private static string Escape(
            string value)
        {
            if (string.IsNullOrEmpty(value))
                return value ?? "";


            StringBuilder escaped =
                new StringBuilder();


            foreach (char c in value)
            {
                switch (c)
                {
                    case '\\':
                        escaped.Append("\\\\");
                        break;

                    case '"':
                        escaped.Append("\\\"");
                        break;

                    case '\n':
                        escaped.Append("\\n");
                        break;

                    case '\r':
                        escaped.Append("\\r");
                        break;

                    case '\t':
                        escaped.Append("\\t");
                        break;

                    default:
                        escaped.Append(c);
                        break;
                }
            }


            return escaped.ToString();
        }
    }
}
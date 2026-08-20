using System.Globalization;
using System.Text;

namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Serializes one raw postural telemetry sample for the
    /// privileged clinical/raw tier.
    ///
    /// This serializer must NEVER be used by the analytics tier.
    /// </summary>
    public static class RawTelemetrySerializer
    {
        public static string ToJson(
            PosturalTelemetrySample sample)
        {
            StringBuilder json =
                new StringBuilder();


            json.Append("{");


            AddString(
                json,
                "source",
                sample.source
            );


            json.Append(",");


            AddDouble(
                json,
                "timestamp",
                sample.timestamp
            );


            // ----------------------------------------------
            // Raw position
            // ----------------------------------------------

            json.Append(",");

            AddFloat(
                json,
                "position_x",
                sample.position.x
            );


            json.Append(",");

            AddFloat(
                json,
                "position_y",
                sample.position.y
            );


            json.Append(",");

            AddFloat(
                json,
                "position_z",
                sample.position.z
            );


            // ----------------------------------------------
            // Raw rotation
            // ----------------------------------------------

            json.Append(",");

            AddFloat(
                json,
                "rotation_x",
                sample.rotation.x
            );


            json.Append(",");

            AddFloat(
                json,
                "rotation_y",
                sample.rotation.y
            );


            json.Append(",");

            AddFloat(
                json,
                "rotation_z",
                sample.rotation.z
            );


            json.Append(",");

            AddFloat(
                json,
                "rotation_w",
                sample.rotation.w
            );


            json.Append("}");


            return json.ToString();
        }


        private static void AddString(
            StringBuilder json,
            string key,
            string value)
        {
            json.Append("\"");
            json.Append(key);
            json.Append("\":\"");
            json.Append(
                Escape(value ?? "")
            );
            json.Append("\"");
        }


        private static void AddFloat(
            StringBuilder json,
            string key,
            float value)
        {
            json.Append("\"");
            json.Append(key);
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
            string key,
            double value)
        {
            json.Append("\"");
            json.Append(key);
            json.Append("\":");

            json.Append(
                value.ToString(
                    "R",
                    CultureInfo.InvariantCulture
                )
            );
        }


        private static string Escape(
            string value)
        {
            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\n", "\\n")
                .Replace("\r", "\\r");
        }
    }
}
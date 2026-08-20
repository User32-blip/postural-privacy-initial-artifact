using System.Globalization;
using System.Text;


namespace XRIL.PosturalPrivacy
{
    public static class RawCopTelemetrySerializer
    {
        public static string ToJson(
            CopTelemetrySample sample)
        {
            StringBuilder json =
                new StringBuilder();


            json.Append("{");


            json.Append(
                "\"source\":\""
            );

            json.Append(
                Escape(
                    sample.source
                )
            );

            json.Append("\",");


            json.Append(
                "\"timestamp\":"
            );

            json.Append(
                sample.timestamp.ToString(
                    "F6",
                    CultureInfo.InvariantCulture
                )
            );

            json.Append(",");


            json.Append(
                "\"cop_x_m\":"
            );

            json.Append(
                sample.copXmeters.ToString(
                    "F8",
                    CultureInfo.InvariantCulture
                )
            );

            json.Append(",");


            json.Append(
                "\"cop_y_m\":"
            );

            json.Append(
                sample.copYmeters.ToString(
                    "F8",
                    CultureInfo.InvariantCulture
                )
            );


            json.Append("}");


            return json.ToString();
        }


        private static string Escape(
            string value)
        {
            if (
                string.IsNullOrEmpty(
                    value
                )
            )
            {
                return "";
            }


            return value
                .Replace(
                    "\\",
                    "\\\\"
                )
                .Replace(
                    "\"",
                    "\\\""
                );
        }
    }
}
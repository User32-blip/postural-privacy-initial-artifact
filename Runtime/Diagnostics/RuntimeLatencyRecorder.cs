using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Lightweight runtime latency recorder for the
    /// Postural Privacy package.
    ///
    /// Measurements are kept in memory during execution
    /// and written to CSV when the object is destroyed or
    /// the application exits.
    ///
    /// This avoids adding disk I/O to each timed operation.
    /// </summary>
    public class RuntimeLatencyRecorder : MonoBehaviour
    {
        private struct LatencyRecord
        {
            public int index;

            public string modality;

            public string stage;

            public string profileId;

            public int sampleCount;

            public double latencyMs;
        }


        private static RuntimeLatencyRecorder instance;


        private readonly List<LatencyRecord>
            records =
                new List<LatencyRecord>();


        private int nextIndex = 1;

        private string outputPath;

        private bool saved;


        // ==================================================
        // TIMER HELPERS
        // ==================================================

        public static long StartTimer()
        {
            return Stopwatch.GetTimestamp();
        }


        public static double StopTimerMilliseconds(
            long startTimestamp)
        {
            long elapsedTicks =
                Stopwatch.GetTimestamp() -
                startTimestamp;


            return
                elapsedTicks *
                1000.0 /
                Stopwatch.Frequency;
        }


        // ==================================================
        // UNITY START
        // ==================================================

        private void Awake()
        {
            if (
                instance != null &&
                instance != this
            )
            {
                UnityEngine.Debug.LogError(
                    "[PosturalPrivacy] More than one " +
                    "RuntimeLatencyRecorder exists."
                );

                enabled = false;

                return;
            }


            instance = this;


            string directory =
                Path.Combine(
                    Application.persistentDataPath,
                    "PosturalPrivacyLatency"
                );


            Directory.CreateDirectory(
                directory
            );


            string timestamp =
                DateTime.Now.ToString(
                    "yyyyMMdd_HHmmss",
                    CultureInfo.InvariantCulture
                );


            outputPath =
                Path.Combine(
                    directory,
                    $"runtime_latency_{timestamp}.csv"
                );


            UnityEngine.Debug.Log(
                "[PosturalPrivacy] LATENCY RECORDER ACTIVE | " +
                $"StopwatchHighResolution={Stopwatch.IsHighResolution} | " +
                $"Output={outputPath}"
            );
        }


        // ==================================================
        // RECORD
        // ==================================================

        public static void Record(
            string modality,
            string stage,
            string profileId,
            int sampleCount,
            double latencyMs)
        {
            if (instance == null)
            {
                return;
            }


            instance.records.Add(
                new LatencyRecord
                {
                    index =
                        instance.nextIndex++,

                    modality =
                        modality,

                    stage =
                        stage,

                    profileId =
                        profileId,

                    sampleCount =
                        sampleCount,

                    latencyMs =
                        latencyMs
                }
            );
        }


        // ==================================================
        // SAVE
        // ==================================================

        public void SaveNow()
        {
            if (
                saved ||
                string.IsNullOrEmpty(outputPath)
            )
            {
                return;
            }


            try
            {
                StringBuilder csv =
                    new StringBuilder();


                csv.AppendLine(
                    "index,modality,stage,profile_id," +
                    "sample_count,latency_ms"
                );


                foreach (
                    LatencyRecord record
                    in records
                )
                {
                    csv.Append(
                        record.index
                    );

                    csv.Append(",");

                    csv.Append(
                        EscapeCsv(
                            record.modality
                        )
                    );

                    csv.Append(",");

                    csv.Append(
                        EscapeCsv(
                            record.stage
                        )
                    );

                    csv.Append(",");

                    csv.Append(
                        EscapeCsv(
                            record.profileId
                        )
                    );

                    csv.Append(",");

                    csv.Append(
                        record.sampleCount
                    );

                    csv.Append(",");

                    csv.Append(
                        record.latencyMs.ToString(
                            "F6",
                            CultureInfo.InvariantCulture
                        )
                    );

                    csv.AppendLine();
                }


                File.WriteAllText(
                    outputPath,
                    csv.ToString(),
                    Encoding.UTF8
                );


                saved = true;


                UnityEngine.Debug.Log(
                    "[PosturalPrivacy] LATENCY CSV SAVED | " +
                    $"Records={records.Count} | " +
                    $"Path={outputPath}"
                );
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError(
                    "[PosturalPrivacy] Could not save latency CSV: " +
                    ex.Message
                );
            }
        }


        private static string EscapeCsv(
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


            if (
                value.Contains(",") ||
                value.Contains("\"") ||
                value.Contains("\n")
            )
            {
                return
                    "\"" +
                    value.Replace(
                        "\"",
                        "\"\""
                    ) +
                    "\"";
            }


            return value;
        }


        // ==================================================
        // CLEANUP
        // ==================================================

        private void OnApplicationQuit()
        {
            SaveNow();
        }


        private void OnDestroy()
        {
            SaveNow();


            if (instance == this)
            {
                instance = null;
            }
        }
    }
}
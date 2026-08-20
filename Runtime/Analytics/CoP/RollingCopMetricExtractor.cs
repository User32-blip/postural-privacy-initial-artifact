using System;
using System.Collections.Generic;

using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    /// <summary>
    /// Computes rolling postural-sway analytics from CoP.
    ///
    /// Raw CoP remains local.
    ///
    /// Metrics:
    /// - positional RMS
    /// - range
    /// - mean absolute velocity
    /// - spectral centroid
    ///
    /// Uses actual sample timestamps rather than assuming
    /// a fixed sampling frequency.
    /// </summary>
    public class RollingCopMetricExtractor
        : MonoBehaviour
    {
        [Header("Source")]

        [SerializeField]
        private CopTelemetrySource source;


        [Header("Window")]

        [SerializeField]
        private float windowSeconds =
            10f;


        [SerializeField]
        private float computeIntervalSeconds =
            1f;


        [Header("Axis")]

        [SerializeField]
        private CopAnalysisAxis axis =
            CopAnalysisAxis.AnteriorPosteriorY;


        private readonly List<CopTelemetrySample>
            buffer =
                new List<CopTelemetrySample>();


        private double nextComputeTimestamp =
            double.NaN;


        public event Action<CopMetricVector>
            MetricsAvailable;


        private void Start()
        {
            if (source == null)
            {
                source =
                    GetComponent<CopTelemetrySource>();
            }


            if (source == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] RollingCopMetricExtractor: " +
                    "No CoP telemetry source found."
                );

                enabled =
                    false;

                return;
            }


            source.SampleAvailable +=
                OnSample;


            Debug.Log(
                "[PosturalPrivacy] CoP ANALYTICS ACTIVE | " +
                $"Axis={axis} | " +
                $"Window={windowSeconds:F1}s | " +
                $"ComputeEvery={computeIntervalSeconds:F1}s"
            );
        }


        private void OnDestroy()
        {
            if (source != null)
            {
                source.SampleAvailable -=
                    OnSample;
            }
        }


        private void OnSample(
            CopTelemetrySample sample)
        {
            buffer.Add(
                sample
            );


            // ------------------------------------------------
            // Remove samples outside rolling window
            // ------------------------------------------------

            double oldestAllowed =
                sample.timestamp -
                windowSeconds;


            int removeCount =
                0;


            while (
                removeCount <
                buffer.Count
                &&
                buffer[removeCount].timestamp <
                oldestAllowed
            )
            {
                removeCount++;
            }


            if (removeCount > 0)
            {
                buffer.RemoveRange(
                    0,
                    removeCount
                );
            }


            // ------------------------------------------------
            // Initialize compute schedule
            // ------------------------------------------------

            if (
                double.IsNaN(
                    nextComputeTimestamp
                )
            )
            {
                nextComputeTimestamp =
                    sample.timestamp +
                    computeIntervalSeconds;

                return;
            }


            if (
                sample.timestamp <
                nextComputeTimestamp
            )
            {
                return;
            }


            nextComputeTimestamp =
                sample.timestamp +
                computeIntervalSeconds;


            ComputeMetrics();
        }


        private void ComputeMetrics()
        {
            if (buffer.Count < 2)
                return;


            double duration =
                buffer[buffer.Count - 1].timestamp -
                buffer[0].timestamp;


            // Wait until almost an entire rolling window
            // has accumulated.

            if (
                duration <
                windowSeconds *
                0.95
            )
            {
                return;
            }

            long metricStart =
    RuntimeLatencyRecorder.StartTimer();
            int count =
                buffer.Count;


            double[] values =
                new double[count];


            // ------------------------------------------------
            // Extract selected axis
            // ------------------------------------------------

            for (
                int i = 0;
                i < count;
                i++
            )
            {
                values[i] =
                    axis ==
                    CopAnalysisAxis.MedioLateralX
                        ? buffer[i].copXmeters
                        : buffer[i].copYmeters;
            }


            // ------------------------------------------------
            // Mean
            // ------------------------------------------------

            double mean =
                0.0;


            for (
                int i = 0;
                i < count;
                i++
            )
            {
                mean +=
                    values[i];
            }


            mean /=
                count;


            // ------------------------------------------------
            // RMS + range
            // ------------------------------------------------

            double squaredSum =
                0.0;


            double minimum =
                values[0];


            double maximum =
                values[0];


            for (
                int i = 0;
                i < count;
                i++
            )
            {
                double centered =
                    values[i] -
                    mean;


                squaredSum +=
                    centered *
                    centered;


                if (
                    values[i] <
                    minimum
                )
                {
                    minimum =
                        values[i];
                }


                if (
                    values[i] >
                    maximum
                )
                {
                    maximum =
                        values[i];
                }
            }


            float rms =
                (float)Math.Sqrt(
                    squaredSum /
                    count
                );


            float range =
                (float)(
                    maximum -
                    minimum
                );


            // ------------------------------------------------
            // Mean absolute velocity
            //
            // Uses actual timestamps.
            // ------------------------------------------------

            double velocitySum =
                0.0;


            int validVelocitySamples =
                0;


            for (
                int i = 1;
                i < count;
                i++
            )
            {
                double dt =
                    buffer[i].timestamp -
                    buffer[i - 1].timestamp;


                if (dt <= 0.0)
                    continue;


                double velocity =
                    Math.Abs(
                        values[i] -
                        values[i - 1]
                    )
                    /
                    dt;


                velocitySum +=
                    velocity;


                validVelocitySamples++;
            }


            float meanAbsoluteVelocity =
                validVelocitySamples > 0
                    ? (float)(
                        velocitySum /
                        validVelocitySamples
                    )
                    : 0f;


            // ------------------------------------------------
            // Effective sampling frequency
            // ------------------------------------------------

            double effectiveSampleRate =
                duration > 0.0
                    ? (count - 1) /
                      duration
                    : 0.0;


            // ------------------------------------------------
            // Spectral centroid
            // ------------------------------------------------

            float spectralCentroid =
                ComputeSpectralCentroid(
                    values,
                    mean,
                    effectiveSampleRate
                );


            // ------------------------------------------------
            // Publish derived analytics
            // ------------------------------------------------

            CopMetricVector metrics =
    new CopMetricVector(
        buffer[count - 1].timestamp,
        count,
        axis,
        rms,
        range,
        meanAbsoluteVelocity,
        spectralCentroid
    );


            double metricLatencyMs =
                RuntimeLatencyRecorder
                    .StopTimerMilliseconds(
                        metricStart
                    );


            RuntimeLatencyRecorder.Record(
                "CoP",
                "MetricComputation",
                "",
                metrics.sampleCount,
                metricLatencyMs
            );


            MetricsAvailable?.Invoke(
                metrics
            );
        }


        private float ComputeSpectralCentroid(
            double[] values,
            double mean,
            double sampleRateHz)
        {
            int n =
                values.Length;


            if (
                n < 4 ||
                sampleRateHz <= 0.0
            )
            {
                return 0f;
            }


            int maximumBin =
                n /
                2;


            double weightedFrequencySum =
                0.0;


            double magnitudeSum =
                0.0;


            // Start at k=1 so DC is excluded.

            for (
                int k = 1;
                k <= maximumBin;
                k++
            )
            {
                double real =
                    0.0;


                double imaginary =
                    0.0;


                for (
                    int sampleIndex = 0;
                    sampleIndex < n;
                    sampleIndex++
                )
                {
                    double centered =
                        values[sampleIndex] -
                        mean;


                    double angle =
                        -2.0 *
                        Math.PI *
                        k *
                        sampleIndex /
                        n;


                    real +=
                        centered *
                        Math.Cos(
                            angle
                        );


                    imaginary +=
                        centered *
                        Math.Sin(
                            angle
                        );
                }


                double magnitude =
                    Math.Sqrt(
                        real * real +
                        imaginary * imaginary
                    );


                double frequency =
                    k *
                    sampleRateHz /
                    n;


                magnitudeSum +=
                    magnitude;


                weightedFrequencySum +=
                    frequency *
                    magnitude;
            }


            if (
                magnitudeSum <=
                1e-12
            )
            {
                return 0f;
            }


            return (float)(
                weightedFrequencySum /
                magnitudeSum
            );
        }
    }
}
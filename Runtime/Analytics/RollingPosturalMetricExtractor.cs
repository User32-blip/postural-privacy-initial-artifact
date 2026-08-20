using System;
using System.Collections.Generic;
using UnityEngine;

namespace XRIL.PosturalPrivacy
{
    public enum PosturalAxis
    {
        MedioLateralX,
        AnteriorPosteriorZ,
        VerticalY
    }

    /// <summary>
    /// Maintains a LOCAL rolling telemetry window and computes
    /// semantically meaningful postural analytics.
    ///
    /// Raw samples never leave this component.
    /// </summary>
    public class RollingPosturalMetricExtractor : MonoBehaviour
    {
        [Header("Source")]
        [SerializeField]
        private PosturalTelemetrySource telemetrySource;

        [Header("Window")]
        [Tooltip("Duration of local raw telemetry window.")]
        [SerializeField]
        private float windowSeconds = 10f;

        [Tooltip("How often analytics are recomputed.")]
        [SerializeField]
        private float computeIntervalSeconds = 1f;

        [Header("Signal")]
        [SerializeField]
        private PosturalAxis axis =
            PosturalAxis.AnteriorPosteriorZ;

        [Header("Debug")]
        [SerializeField]
        private bool logMetrics = true;


        public event Action<PosturalMetricVector>
            MetricsAvailable;


        private readonly List<PosturalTelemetrySample>
            buffer =
                new List<PosturalTelemetrySample>();


        private double lastComputeTime =
            double.NegativeInfinity;


        public int LocalRawSampleCount =>
            buffer.Count;


        private void Start()
        {
            if (telemetrySource == null)
            {
                telemetrySource =
                    GetComponent<PosturalTelemetrySource>();
            }


            if (telemetrySource == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] MetricExtractor: " +
                    "No PosturalTelemetrySource assigned."
                );

                enabled = false;

                return;
            }


            telemetrySource.SampleAvailable +=
                OnSample;


            Debug.Log(
                "[PosturalPrivacy] Local metric extractor active. " +
                $"Window={windowSeconds:F1}s | " +
                $"Axis={axis}. " +
                "Raw telemetry remains local."
            );
        }


        private void OnSample(
            PosturalTelemetrySample sample)
        {
            buffer.Add(sample);

            TrimBuffer(sample.timestamp);


            if (
                sample.timestamp -
                lastComputeTime
                >= computeIntervalSeconds)
            {
                TryComputeMetrics(sample.timestamp);

                lastComputeTime =
                    sample.timestamp;
            }
        }


        private void TrimBuffer(
            double currentTimestamp)
        {
            double minimumTime =
                currentTimestamp -
                windowSeconds;


            int removeCount = 0;


            while (
                removeCount < buffer.Count &&
                buffer[removeCount].timestamp <
                minimumTime)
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
        }


        private void TryComputeMetrics(
            double currentTimestamp)
        {
            if (buffer.Count < 3)
                return;


            double coveredDuration =
                buffer[
                    buffer.Count - 1
                ].timestamp -
                buffer[0].timestamp;


            // Do not publish analytics until almost the
            // entire requested window has been collected.
            if (
                coveredDuration <
                windowSeconds * 0.95f)
            {
                return;
            }

            long metricStart =
    RuntimeLatencyRecorder.StartTimer();
            PosturalMetricVector metrics =
                ComputeMetrics();

            double metricLatencyMs =
    RuntimeLatencyRecorder
        .StopTimerMilliseconds(
            metricStart
        );


            RuntimeLatencyRecorder.Record(
                "HMD",
                "MetricComputation",
                "",
                metrics.sampleCount,
                metricLatencyMs
            );
            MetricsAvailable?.Invoke(metrics);


            if (logMetrics)
            {
                Debug.Log(
                    "[PosturalPrivacy] LOCAL ANALYTICS | " +

                    $"N={metrics.sampleCount} | " +

                    $"RMS={metrics.rmsMeters:F6} m | " +

                    $"Range={metrics.rangeMeters:F6} m | " +

                    $"MAV={metrics.meanAbsoluteVelocityMetersPerSecond:F6} m/s | " +

                    $"Centroid={metrics.spectralCentroidHz:F3} Hz"
                );
            }
        }


        private PosturalMetricVector ComputeMetrics()
        {
            int n =
                buffer.Count;


            float[] values =
                new float[n];


            // --------------------------------------------------
            // Extract selected positional axis
            // --------------------------------------------------

            for (int i = 0; i < n; i++)
            {
                values[i] =
                    GetAxisValue(
                        buffer[i].position
                    );
            }


            // --------------------------------------------------
            // Mean
            // --------------------------------------------------

            double mean = 0.0;


            for (int i = 0; i < n; i++)
            {
                mean += values[i];
            }


            mean /= n;


            // --------------------------------------------------
            // Center the positional signal.
            //
            // This removes absolute headset position / standing
            // height from the sway analytics.
            // --------------------------------------------------

            float[] centered =
                new float[n];


            for (int i = 0; i < n; i++)
            {
                centered[i] =
                    values[i] -
                    (float)mean;
            }


            // --------------------------------------------------
            // RMS
            // --------------------------------------------------

            double squaredSum =
                0.0;


            for (int i = 0; i < n; i++)
            {
                squaredSum +=
                    centered[i] *
                    centered[i];
            }


            float rms =
                Mathf.Sqrt(
                    (float)(
                        squaredSum /
                        n
                    )
                );


            // --------------------------------------------------
            // Range
            // --------------------------------------------------

            float minimum =
                centered[0];

            float maximum =
                centered[0];


            for (int i = 1; i < n; i++)
            {
                if (centered[i] < minimum)
                    minimum = centered[i];

                if (centered[i] > maximum)
                    maximum = centered[i];
            }


            float range =
                maximum -
                minimum;


            // --------------------------------------------------
            // Mean absolute velocity
            // --------------------------------------------------

            double velocitySum =
                0.0;

            int validVelocitySamples =
                0;


            for (int i = 1; i < n; i++)
            {
                double dt =
                    buffer[i].timestamp -
                    buffer[i - 1].timestamp;


                if (dt <= 0.0)
                    continue;


                double velocity =
                    (
                        centered[i] -
                        centered[i - 1]
                    )
                    /
                    dt;


                velocitySum +=
                    Math.Abs(velocity);


                validVelocitySamples++;
            }


            float meanAbsoluteVelocity =
                validVelocitySamples > 0
                ?
                (float)(
                    velocitySum /
                    validVelocitySamples
                )
                :
                0f;


            // --------------------------------------------------
            // Estimate effective sample rate
            // --------------------------------------------------

            double duration =
                buffer[n - 1].timestamp -
                buffer[0].timestamp;


            float sampleRateHz =
                duration > 0.0
                ?
                (float)(
                    (n - 1) /
                    duration
                )
                :
                0f;


            // --------------------------------------------------
            // Spectral centroid
            // --------------------------------------------------

            float spectralCentroid =
                ComputeSpectralCentroid(
                    centered,
                    sampleRateHz
                );


            return new PosturalMetricVector(
                windowEndTime:
                    buffer[n - 1].timestamp,

                sampleCount:
                    n,

                rmsMeters:
                    rms,

                rangeMeters:
                    range,

                meanAbsoluteVelocityMetersPerSecond:
                    meanAbsoluteVelocity,

                spectralCentroidHz:
                    spectralCentroid
            );
        }


        private float GetAxisValue(
            Vector3 position)
        {
            switch (axis)
            {
                case PosturalAxis.MedioLateralX:

                    return position.x;


                case PosturalAxis.VerticalY:

                    return position.y;


                case PosturalAxis.AnteriorPosteriorZ:

                default:

                    return position.z;
            }
        }


        /// <summary>
        /// Simple DFT-based spectral centroid.
        ///
        /// This deliberately avoids introducing an external
        /// signal-processing dependency into the prototype.
        /// </summary>
        private float ComputeSpectralCentroid(
            float[] signal,
            float sampleRateHz)
        {
            int n =
                signal.Length;


            if (
                n < 4 ||
                sampleRateHz <= 0f)
            {
                return 0f;
            }


            int positiveFrequencyBins =
                n / 2;


            double weightedFrequencySum =
                0.0;

            double magnitudeSum =
                0.0;


            // Skip k=0 because the signal is centered
            // and DC is not useful for sway centroid.
            for (
                int k = 1;
                k <= positiveFrequencyBins;
                k++)
            {
                double real =
                    0.0;

                double imaginary =
                    0.0;


                for (
                    int t = 0;
                    t < n;
                    t++)
                {
                    double angle =
                        -2.0 *
                        Math.PI *
                        k *
                        t /
                        n;


                    real +=
                        signal[t] *
                        Math.Cos(angle);


                    imaginary +=
                        signal[t] *
                        Math.Sin(angle);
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


                weightedFrequencySum +=
                    frequency *
                    magnitude;


                magnitudeSum +=
                    magnitude;
            }


            if (magnitudeSum <= 0.0)
                return 0f;


            return (float)(
                weightedFrequencySum /
                magnitudeSum
            );
        }


        private void OnDestroy()
        {
            if (telemetrySource != null)
            {
                telemetrySource.SampleAvailable -=
                    OnSample;
            }
        }
    }
}
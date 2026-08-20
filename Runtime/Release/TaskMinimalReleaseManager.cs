using System;

using UnityEngine;


namespace XRIL.PosturalPrivacy
{
    public enum PosturalAnalyticsInput
    {
        HmdHeadMotion,
        CenterOfPressure
    }


    /// <summary>
    /// Applies a TaskProfile to locally computed postural analytics.
    ///
    /// Supports:
    /// - HMD/head-motion analytics
    /// - balance-board/CoP analytics
    ///
    /// Raw trajectories are never included in ReleasedPosturalAnalytics.
    /// </summary>
    public class TaskMinimalReleaseManager
        : MonoBehaviour
    {
        // ==================================================
        // INPUT
        // ==================================================

        [Header("Analytics Input")]

        [SerializeField]
        private PosturalAnalyticsInput inputType =
            PosturalAnalyticsInput.HmdHeadMotion;


        [Tooltip(
            "Used when Input Type = HmdHeadMotion."
        )]
        [SerializeField]
        private RollingPosturalMetricExtractor
            hmdMetricExtractor;


        [Tooltip(
            "Used when Input Type = CenterOfPressure."
        )]
        [SerializeField]
        private RollingCopMetricExtractor
            copMetricExtractor;


        // ==================================================
        // POLICY
        // ==================================================

        [Header("Release Policy")]

        [SerializeField]
        private TaskProfile activeProfile;


        public event Action<ReleasedPosturalAnalytics>
            PayloadReady;

        public PosturalAnalyticsInput InputType =>
    inputType;
        // ==================================================
        // START
        // ==================================================

        private void Start()
        {
            if (activeProfile == null)
            {
                Debug.LogError(
                    "[PosturalPrivacy] TaskMinimalReleaseManager: " +
                    "No TaskProfile assigned."
                );

                enabled = false;

                return;
            }


            if (
                inputType ==
                PosturalAnalyticsInput.HmdHeadMotion
            )
            {
                if (hmdMetricExtractor == null)
                {
                    hmdMetricExtractor =
                        GetComponent<
                            RollingPosturalMetricExtractor
                        >();
                }


                if (hmdMetricExtractor == null)
                {
                    Debug.LogError(
                        "[PosturalPrivacy] No HMD metric extractor found."
                    );

                    enabled = false;

                    return;
                }


                hmdMetricExtractor.MetricsAvailable +=
                    OnHmdMetrics;
            }
            else
            {
                if (copMetricExtractor == null)
                {
                    copMetricExtractor =
                        GetComponent<
                            RollingCopMetricExtractor
                        >();
                }


                if (copMetricExtractor == null)
                {
                    Debug.LogError(
                        "[PosturalPrivacy] No CoP metric extractor found."
                    );

                    enabled = false;

                    return;
                }


                copMetricExtractor.MetricsAvailable +=
                    OnCopMetrics;
            }


            Debug.Log(
                "[PosturalPrivacy] TASK-MINIMAL RELEASE ACTIVE | " +
                $"Input={inputType} | " +
                $"Profile={activeProfile.ProfileId} | " +
                $"Allowed=[{string.Join(", ", activeProfile.AllowedMetrics)}]"
            );
        }


        // ==================================================
        // CLEANUP
        // ==================================================

        private void OnDestroy()
        {
            if (hmdMetricExtractor != null)
            {
                hmdMetricExtractor.MetricsAvailable -=
                    OnHmdMetrics;
            }


            if (copMetricExtractor != null)
            {
                copMetricExtractor.MetricsAvailable -=
                    OnCopMetrics;
            }
        }


        // ==================================================
        // HMD INPUT
        // ==================================================

        private void OnHmdMetrics(
            PosturalMetricVector metrics)
        {
            BuildAndRelease(
                metrics.windowEndTime,
                metrics.sampleCount,
                metrics.rmsMeters,
                metrics.rangeMeters,
                metrics.meanAbsoluteVelocityMetersPerSecond,
                metrics.spectralCentroidHz
            );
        }


        // ==================================================
        // CoP INPUT
        // ==================================================

        private void OnCopMetrics(
            CopMetricVector metrics)
        {
            BuildAndRelease(
                metrics.windowEndTime,
                metrics.sampleCount,
                metrics.rmsMeters,
                metrics.rangeMeters,
                metrics.meanAbsoluteVelocityMetersPerSecond,
                metrics.spectralCentroidHz
            );
        }


        // ==================================================
        // SHARED RELEASE LOGIC
        // ==================================================

        private void BuildAndRelease(
            double windowEndTime,
            int sampleCount,
            float rms,
            float range,
            float meanAbsoluteVelocity,
            float spectralCentroid)
        {
            long policyStart =
    RuntimeLatencyRecorder.StartTimer();
            bool allowRms =
                activeProfile.Allows(
                    PosturalMetricKind.RMS
                );


            bool allowRange =
                activeProfile.Allows(
                    PosturalMetricKind.Range
                );


            bool allowMav =
                activeProfile.Allows(
                    PosturalMetricKind.MeanAbsoluteVelocity
                );


            bool allowCentroid =
                activeProfile.Allows(
                    PosturalMetricKind.SpectralCentroid
                );


            ReleasedPosturalAnalytics payload =
                new ReleasedPosturalAnalytics
                {
                    profileId =
                        activeProfile.ProfileId,

                    policyVersion =
                        activeProfile.PolicyVersion,

                    declaredTask =
                        activeProfile.DeclaredTask,

                    windowEndTime =
                        windowEndTime,

                    localSamplesProcessed =
                        sampleCount,


                    hasRms =
                        allowRms,

                    rmsMeters =
                        allowRms
                            ? rms
                            : 0f,


                    hasRange =
                        allowRange,

                    rangeMeters =
                        allowRange
                            ? range
                            : 0f,


                    hasMeanAbsoluteVelocity =
                        allowMav,

                    meanAbsoluteVelocityMetersPerSecond =
                        allowMav
                            ? meanAbsoluteVelocity
                            : 0f,


                    hasSpectralCentroid =
                        allowCentroid,

                    spectralCentroidHz =
                        allowCentroid
                            ? spectralCentroid
                            : 0f
                };
            double policyLatencyMs =
    RuntimeLatencyRecorder
        .StopTimerMilliseconds(
            policyStart
        );


            string modalityLabel =
                inputType ==
                PosturalAnalyticsInput.CenterOfPressure
                    ? "CoP"
                    : "HMD";


            RuntimeLatencyRecorder.Record(
                modalityLabel,
                "TaskMinimalPolicy",
                activeProfile.ProfileId,
                sampleCount,
                policyLatencyMs
            );

            string released =
                BuildReleasedLabel(
                    allowRms,
                    allowRange,
                    allowMav,
                    allowCentroid
                );


            string blocked =
                BuildBlockedLabel(
                    allowRms,
                    allowRange,
                    allowMav,
                    allowCentroid
                );


            Debug.Log(
                "[PosturalPrivacy] TASK-MINIMAL RELEASE | " +
                $"Input={inputType} | " +
                $"RELEASED=[{released}] | " +
                $"BLOCKED=[{blocked}, RawTelemetry]"
            );


            PayloadReady?.Invoke(
                payload
            );
        }


        private string BuildReleasedLabel(
            bool rms,
            bool range,
            bool mav,
            bool centroid)
        {
            string result =
                "";


            if (rms)
                result += "RMS, ";


            if (range)
                result += "Range, ";


            if (mav)
                result += "MeanAbsoluteVelocity, ";


            if (centroid)
                result += "SpectralCentroid, ";


            return result.TrimEnd(
                ' ',
                ','
            );
        }


        private string BuildBlockedLabel(
            bool rms,
            bool range,
            bool mav,
            bool centroid)
        {
            string result =
                "";


            if (!rms)
                result += "RMS, ";


            if (!range)
                result += "Range, ";


            if (!mav)
                result += "MeanAbsoluteVelocity, ";


            if (!centroid)
                result += "SpectralCentroid, ";


            return result.TrimEnd(
                ' ',
                ','
            );
        }
    }
}
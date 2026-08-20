using System.Collections.Generic;
using UnityEngine;

namespace XRIL.PosturalPrivacy
{
    public enum PolicyValidationStatus
    {
        Prototype,
        Validated
    }


    public enum UtilityScoreDirection
    {
        LowerIsBetter,
        HigherIsBetter
    }


    /// <summary>
    /// A purpose-specific postural analytics release policy.
    ///
    /// Privacy/utility evaluation happens OFFLINE.
    /// This asset stores the resulting policy and its validation
    /// metadata so Unity can enforce and audit it at runtime.
    /// </summary>
    [CreateAssetMenu(
        fileName = "PosturalTaskProfile",
        menuName = "Postural Privacy/Task Profile"
    )]
    public class TaskProfile : ScriptableObject
    {
        // ==================================================
        // POLICY IDENTITY
        // ==================================================

        [Header("Policy Identity")]

        [SerializeField]
        private string profileId =
            "prototype-profile";


        [SerializeField]
        private string policyVersion =
            "0.1";


        [SerializeField]
        private PolicyValidationStatus validationStatus =
            PolicyValidationStatus.Prototype;


        // ==================================================
        // DECLARED PURPOSE
        // ==================================================

        [Header("Declared Purpose")]

        [SerializeField]
        private string declaredTask =
            "Balance-related analytics";


        [TextArea(2, 5)]
        [SerializeField]
        private string taskDescription =
            "Purpose-limited postural analytics profile.";


        // ==================================================
        // APPROVED RUNTIME RELEASE
        // ==================================================

        [Header("Approved Release")]

        [SerializeField]
        private List<PosturalMetricKind> allowedMetrics =
    new List<PosturalMetricKind>();

        // ==================================================
        // DATASET / PROVENANCE
        // ==================================================

        [Header("Offline Validation Dataset")]

        [SerializeField]
        private string datasetName =
            "Not specified";


        [SerializeField]
        private string datasetVersion =
            "Not specified";


        [TextArea(2, 5)]
        [SerializeField]
        private string validationProtocol =
            "Not specified";


        // ==================================================
        // UTILITY VALIDATION
        // ==================================================

        [Header("Utility Validation")]

        [SerializeField]
        private string utilityMetric =
            "Not specified";


        [SerializeField]
        private UtilityScoreDirection utilityDirection =
            UtilityScoreDirection.LowerIsBetter;


        [Tooltip(
            "Utility score using the richer/full representation."
        )]
        [SerializeField]
        private float fullUtilityScore =
            -1f;


        [Tooltip(
            "Utility score using the approved released representation."
        )]
        [SerializeField]
        private float releasedUtilityScore =
            -1f;


        [Tooltip(
            "Engineering utility-loss budget used during policy " +
            "selection. This is not a formal guarantee."
        )]
        [SerializeField]
        private float utilityBudgetPercent =
            5f;


        [Tooltip(
            "Observed utility degradation during offline evaluation."
        )]
        [SerializeField]
        private float observedUtilityDegradationPercent =
            -1f;


        // ==================================================
        // PRIVACY VALIDATION
        // ==================================================

        [Header("Privacy Validation")]

        [SerializeField]
        private string privacyMetric =
            "Top-1 re-identification rate";


        [Tooltip(
            "Attacker models used during offline validation. " +
            "Example: Random Forest; nearest-template."
        )]
        [SerializeField]
        private string attackerFamilies =
            "Not specified";


        [Tooltip(
            "Privacy/adversary score for the richer/full representation."
        )]
        [SerializeField]
        private float fullPrivacyScorePercent =
            -1f;


        [Tooltip(
            "Privacy/adversary score after applying this release policy."
        )]
        [SerializeField]
        private float releasedPrivacyScorePercent =
            -1f;


        [Tooltip(
            "Relative reduction in the privacy/adversary score."
        )]
        [SerializeField]
        private float relativePrivacyReductionPercent =
            -1f;


        // ==================================================
        // PROVENANCE / NOTES
        // ==================================================

        [Header("Provenance")]

        [SerializeField]
        private string validationDate =
            "Not validated";


        [TextArea(2, 6)]
        [SerializeField]
        private string validationNotes =
            "Prototype profile. No empirical validation attached.";


        // ==================================================
        // READ-ONLY PUBLIC API
        // ==================================================

        public string ProfileId =>
            profileId;


        public string PolicyVersion =>
            policyVersion;


        public PolicyValidationStatus ValidationStatus =>
            validationStatus;


        public string DeclaredTask =>
            declaredTask;


        public string TaskDescription =>
            taskDescription;


        public IReadOnlyList<PosturalMetricKind> AllowedMetrics =>
    allowedMetrics;


        public string DatasetName =>
            datasetName;


        public string DatasetVersion =>
            datasetVersion;


        public string ValidationProtocol =>
            validationProtocol;


        public string UtilityMetric =>
            utilityMetric;


        public UtilityScoreDirection UtilityDirection =>
            utilityDirection;


        public float FullUtilityScore =>
            fullUtilityScore;


        public float ReleasedUtilityScore =>
            releasedUtilityScore;


        public float UtilityBudgetPercent =>
            utilityBudgetPercent;


        public float ObservedUtilityDegradationPercent =>
            observedUtilityDegradationPercent;


        public string PrivacyMetric =>
            privacyMetric;


        public string AttackerFamilies =>
            attackerFamilies;


        public float FullPrivacyScorePercent =>
            fullPrivacyScorePercent;


        public float ReleasedPrivacyScorePercent =>
            releasedPrivacyScorePercent;


        public float RelativePrivacyReductionPercent =>
            relativePrivacyReductionPercent;


        public string ValidationDate =>
            validationDate;


        public string ValidationNotes =>
            validationNotes;


        // ==================================================
        // POLICY CHECK
        // ==================================================

        public bool Allows(
    PosturalMetricKind metric)
        {
            return allowedMetrics.Contains(metric);
        }
    }
}
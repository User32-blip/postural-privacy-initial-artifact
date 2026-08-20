using UnityEngine;

namespace XRIL.PosturalPrivacy
{
    public static class PosturalPrivacy
    {
        public const string Version = "0.1.0";

        public static void Initialize()
        {
            Debug.Log(
                $"[PosturalPrivacy] Package loaded successfully. Version {Version}"
            );
        }
    }
}
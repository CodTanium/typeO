using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Set on character prefabs by the rig builder (2026-12-03, owner's packs). Textured models (Quaternius outfits, Asset
    /// Store monsters) keep their own colours: the region/role tint is only mixed in by TintStrength (0 = none, 1 = full,
    /// like the grey mannequins). YawFix turns models that were authored facing another way. Source = pack, for the tests.
    /// </summary>
    public sealed class ModelInfo : MonoBehaviour
    {
        public float TintStrength = 1f;
        public float YawFix;
        public string Source = "";
    }
}

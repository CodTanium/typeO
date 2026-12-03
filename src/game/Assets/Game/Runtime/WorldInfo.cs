using TypeO.Core;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Sits in an open-world scene: remembers the seed the world was generated from, so quests (which name real camps and
    /// places) are rebuilt identically at runtime even after the owner edits the terrain by hand.
    /// </summary>
    public sealed class WorldInfo : MonoBehaviour
    {
        public int Seed = 7;
        public static WorldLayout Layout { get; private set; }
        void Awake()
        {
            if (Layout == null || Layout.Seed != Seed) Layout = WorldLayout.Generate(Seed);
            QuestBook.EnsureFor(Layout);
            if (GetComponent<Minimap>() == null) gameObject.AddComponent<Minimap>();
            if (GetComponent<Weather>() == null) gameObject.AddComponent<Weather>();
            if (GetComponent<GroundCover>() == null) gameObject.AddComponent<GroundCover>();
            if (GetComponent<Occluders>() == null) gameObject.AddComponent<Occluders>();   // L1: trees/roofs between camera and hero step aside
            if (RenderSettings.skybox != null) DynamicGI.UpdateEnvironment();   // sky ambient light without a baked lighting asset
        }
    }
}

using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// The hero in the inventory's paper doll (owner 2026-12-03: "make the inventory like this", Diablo-style screenshot).
    /// A small camera in front of the hero renders him, lit by its own soft light, into a RenderTexture that the
    /// inventory draws between the equipment slots. Only renders while the inventory is open (no cost otherwise);
    /// the far clip (4 m) keeps the world behind him out, the dark clear colour matches the panel.
    /// </summary>
    public sealed class HeroPortrait : MonoBehaviour
    {
        static HeroPortrait _inst;
        Camera _cam; Light _light, _fill; RenderTexture _rt;
        public static int Frames;   // for the game test

        /// <summary>Render one frame of the hero (call from LateUpdate while the inventory is open, never from OnGUI).</summary>
        public static void Tick(Transform hero)
        {
            if (hero == null) return;
            if (_inst == null) _inst = new GameObject("HeroPortrait").AddComponent<HeroPortrait>();
            _inst.Render(hero);
        }
        /// <summary>The last rendered picture (null before the first Tick).</summary>
        public static Texture Picture => _inst != null ? _inst._rt : null;

        Texture Render(Transform hero)
        {
            if (_rt == null) { _rt = new RenderTexture(384, 512, 24) { name = "HeroPortrait", antiAliasing = 2 }; _rt.Create(); }
            if (_cam == null)
            {
                _cam = gameObject.AddComponent<Camera>(); _cam.enabled = false;
                _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.05f, 0.035f, 0.03f, 1f);
                _cam.fieldOfView = 30f; _cam.nearClipPlane = 0.3f; _cam.farClipPlane = 4f; _cam.targetTexture = _rt;
                _light = new GameObject("PortraitLight").AddComponent<Light>(); _light.transform.SetParent(transform, false);
                _light.type = LightType.Point; _light.range = 8f; _light.intensity = 5f; _light.color = new Color(1f, 0.85f, 0.7f); _light.shadows = LightShadows.None;
                _light.transform.localPosition = new Vector3(0.9f, 0.9f, 0.6f);
                _fill = new GameObject("PortraitFill").AddComponent<Light>(); _fill.transform.SetParent(transform, false);   // cool rim from behind-left
                _fill.type = LightType.Point; _fill.range = 7f; _fill.intensity = 3f; _fill.color = new Color(0.6f, 0.7f, 1f); _fill.shadows = LightShadows.None; _fill.transform.localPosition = new Vector3(-1.4f, 1.2f, 4.6f);
            }
            // in front of the hero, slightly above, looking at the chest
            var fwd = hero.forward; fwd.y = 0f; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
            var target = hero.position + Vector3.up * 1.0f;
            transform.position = target + fwd * 3.3f + Vector3.up * 0.25f;
            transform.rotation = Quaternion.LookRotation(target - transform.position);
            _light.enabled = true; _fill.enabled = true; _cam.Render(); _light.enabled = false; _fill.enabled = false;   // its light only shines for this one render
            Frames++;
            return _rt;
        }

        void OnDestroy() { if (_rt != null) _rt.Release(); }
    }
}

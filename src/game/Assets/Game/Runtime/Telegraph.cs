using System.Collections.Generic;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Enemy attack warning on the ground: outline at full size, inner fill grows until the hit lands.
    /// Readability rule (guide Part 8/29): every heavy enemy attack is telegraphed.
    /// </summary>
    public sealed class Telegraph : MonoBehaviour
    {
        Transform _fill; float _time, _t;
        public static Telegraph Show(Vector3 pos, Vector3 fwd, float radius, float arc, float time)
        {
            var outline = Fx.Shape(pos, fwd, radius, arc, Fx.TeleMat, new Color(1f, 0.15f, 0.05f, 0.25f), time + 0.05f);
            var fill = Fx.Shape(pos, fwd, radius, arc, Fx.TeleMat, new Color(1f, 0.25f, 0.05f, 0.55f), time + 0.05f);
            fill.GetComponent<FxFade>().Grow = 0f; outline.GetComponent<FxFade>().Grow = 0f;
            var t = outline.AddComponent<Telegraph>(); t._fill = fill.transform; t._time = time;
            fill.transform.localScale = Vector3.one * 0.01f;
            return t;
        }
        void Update()
        {
            _t += Time.deltaTime;
            if (_fill == null) return;
            float k = Mathf.Clamp01(_t / Mathf.Max(0.01f, _time));
            _fill.localScale = new Vector3(transform.localScale.x * k, 1f, transform.localScale.z * k);
        }
        public void Cancel() { if (_fill != null) Destroy(_fill.gameObject); Destroy(gameObject); }
    }
}

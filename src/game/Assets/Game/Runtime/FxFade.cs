using System.Collections.Generic;
using UnityEngine;

namespace TypeO
{
    /// <summary>Fades and slightly grows an effect, then destroys it (unscaled so hit-stop does not freeze effects oddly).</summary>
    public sealed class FxFade : MonoBehaviour
    {
        public float Life = 0.2f; public Color Color = Color.white; public float Grow = 0.15f;
        float _t; MaterialPropertyBlock _mpb; MeshRenderer _mr; Vector3 _scale;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        void Awake() { _mpb = new MaterialPropertyBlock(); _mr = GetComponent<MeshRenderer>(); }
        void Start() { _scale = transform.localScale; }
        void Update()
        {
            _t += Time.deltaTime;
            float k = Mathf.Clamp01(_t / Life);
            var c = Color; c.a *= 1f - k;
            _mpb.SetColor(BaseColorId, c); _mr.SetPropertyBlock(_mpb);
            transform.localScale = _scale * (1f + Grow * k);
            if (_t >= Life) Destroy(gameObject);
        }
    }
}

using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Animated model on an actor (guide Part 18). Built from Resources/Characters/&lt;id&gt;.prefab (made by
    /// Tools > typeO > Build Character Rigs). Gameplay code moves the actor; this only drives the Animator:
    /// Speed (m/s), triggers Attack (+AttackIndex 0..2 combo), Heavy, Leap, Shout, Dodge, Hit, Potion, bool Dead.
    /// Root motion is off: code owns movement, animation only shows it. If no prefab exists the capsule body stays.
    /// </summary>
    public sealed class CharacterVisual : MonoBehaviour
    {
        public Animator Animator { get; private set; }
        int _combo;
        static readonly int SpeedId = Animator.StringToHash("Speed"), AttackId = Animator.StringToHash("Attack"), IndexId = Animator.StringToHash("AttackIndex"),
            HeavyId = Animator.StringToHash("Heavy"), LeapId = Animator.StringToHash("Leap"), ShoutId = Animator.StringToHash("Shout"),
            DodgeId = Animator.StringToHash("Dodge"), HitId = Animator.StringToHash("Hit"), PotionId = Animator.StringToHash("Potion"), DeadId = Animator.StringToHash("Dead");

        /// <summary>Replace the placeholder body with the prefab. Returns null (and changes nothing) if there is no prefab.</summary>
        public static CharacterVisual Attach(Transform body, string id, float scale, Color tint, bool armed = true)
        {
            var prefab = Resources.Load<GameObject>("Characters/" + id);
            if (prefab == null || body == null) return null;
            for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);   // drop the capsule parts
            var go = Instantiate(prefab, body, false);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            // measured size: models come in any unit (the Quaternius skeleton is ~3x the mannequin), so scale by real height
            float target = scale * 1.8f, hgt = Height(go);
            go.transform.localScale = Vector3.one * (hgt > 0.2f && hgt < 50f ? target / hgt : scale);
            var v = go.AddComponent<CharacterVisual>();
            v.Animator = go.GetComponentInChildren<Animator>();
            if (v.Animator != null) { v.Animator.applyRootMotion = false; v.Animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms; }
            if (v.Animator != null && v.Animator.isHuman && ModelForwardDot(v.Animator, body) < 0f) { go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); Flipped++; Debug.Log("[game] model " + id + " faced backwards: turned 180"); }   // model faced backwards
            var info = go.GetComponent<ModelInfo>();
            if (info != null)
            {
                if (info.YawFix != 0f) go.transform.localRotation *= Quaternion.Euler(0f, info.YawFix, 0f);
                if (tint.a > 0f) tint = Color.Lerp(Color.white, tint, info.TintStrength);   // textured: keep the pack's colours
                if (info.TintStrength < 1f) Textured++;
            }
            if (tint.a > 0f)
            {
                var mpb = new MaterialPropertyBlock();
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.GetPropertyBlock(mpb); mpb.SetColor("_BaseColor", tint); r.SetPropertyBlock(mpb); }
            }
            var weapon = Resources.Load<GameObject>("Characters/" + id + "_Weapon");
            if (armed && weapon != null && v.Animator != null && v.Animator.isHuman)
            {
                var hand = v.Animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (hand != null) v.Trail = Grip(v.Animator, hand, Instantiate(weapon), 1.1f);
                Armour(v.Animator, id);
            }
            return v;
        }

        /// <summary>
        /// Put a weapon really in the fist, worked out from the hand's bones (bind pose) instead of a guessed rotation:
        /// blade axis = across the fingers towards the thumb; flat of the blade faces the fingers; handle end in the palm.
        /// The model's own longest axis is the blade; the end farther from the pivot is the tip. Scaled to 'length' metres.
        /// </summary>
        public static TrailRenderer Grip(Animator a, Transform hand, GameObject w, float length)
        {
            var mid = a.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var thumb = a.GetBoneTransform(HumanBodyBones.RightThumbProximal);
            var mfs = w.GetComponentsInChildren<MeshFilter>();
            if (mfs.Length == 0) { w.transform.SetParent(hand, false); return null; }
            // weapon bounds in its own root space
            var lb = new Bounds(); bool first = true;
            foreach (var mf in mfs)
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    var p = w.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (first) { lb = new Bounds(p, Vector3.zero); first = false; } else lb.Encapsulate(p);
                }
            }
            int ax = lb.size.x >= lb.size.y && lb.size.x >= lb.size.z ? 0 : lb.size.y >= lb.size.z ? 1 : 2;
            var axis = ax == 0 ? Vector3.right : ax == 1 ? Vector3.up : Vector3.forward;
            float lo = lb.min[ax], hi = lb.max[ax];
            if (Mathf.Abs(lo) > Mathf.Abs(hi)) { axis = -axis; float t = lo; lo = -hi; hi = -t; }   // tip = the far end from the pivot
            float scale = length / Mathf.Max(0.01f, hi - lo);
            // hand frame (world, bind pose)
            var fingers = mid != null ? (mid.position - hand.position).normalized : hand.right;
            var toThumb = thumb != null ? (thumb.position - hand.position) : hand.forward;
            var blade = (toThumb - Vector3.Dot(toThumb, fingers) * fingers).normalized;
            if (blade.sqrMagnitude < 0.5f) blade = Vector3.Cross(fingers, hand.up).normalized;
            // rotate the weapon so its blade axis -> blade, and its next axis -> fingers (flat faces the palm)
            var side = ax == 0 ? Vector3.up : Vector3.right;
            var rot = Quaternion.LookRotation(blade, fingers) * Quaternion.Inverse(Quaternion.LookRotation(axis, side));
            w.transform.SetPositionAndRotation(hand.position, rot);
            w.transform.localScale = Vector3.one * scale;
            // slide so the handle (lo end + 12% of the length) sits in the palm centre
            var palm = hand.position + fingers * (mid != null ? Vector3.Distance(mid.position, hand.position) * 0.55f : 0.05f);
            var grip = w.transform.TransformPoint(axis * (lo + (hi - lo) * 0.12f));
            w.transform.position += palm - grip;
            w.transform.SetParent(hand, true);
            GripApplied = true;
            // swing trail: a short ribbon from the blade's middle to its tip, only drawn while a swing runs
            var tip = new GameObject("Trail").transform; tip.SetParent(w.transform, false);
            tip.localPosition = axis * (lo + (hi - lo) * 0.92f);
            var tr = tip.gameObject.AddComponent<TrailRenderer>();
            tr.time = 0.13f; tr.minVertexDistance = 0.02f; tr.emitting = false; tr.sharedMaterial = Fx.AddMat;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, length * 0.5f), new Keyframe(1f, 0f));
            var grad = new Gradient(); grad.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.9f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.2f), 1f) }, new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = grad; tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return tr;
        }
        public TrailRenderer Trail;

        /// <summary>World height of everything a model draws (bind pose), 0 if nothing.</summary>
        public static float Height(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return 0f;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b.size.y;
        }
        public static int Flipped, Textured;

        /// <summary>
        /// Which way the model really faces, measured from its bones: the right hip is on the character's right, so
        /// forward = right x up. Returns the dot with 'root.forward' (+1 = same way, -1 = model faces backwards).
        /// </summary>
        public static float ModelForwardDot(Animator a, Transform root)
        {
            var l = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg); var r = a.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (l == null || r == null || root == null) return 1f;
            var right = r.position - l.position; right.y = 0f;
            if (right.sqrMagnitude < 1e-6f) return 1f;
            var fwd = Vector3.Cross(right.normalized, Vector3.up);
            var rf = root.forward; rf.y = 0f;
            return Vector3.Dot(fwd, rf.normalized);
        }
        public static int ArmourPieces;

        /// <summary>
        /// Armour on bones (bind pose): the piece is scaled so its width matches the body part, centred on the bone plus an
        /// upward offset, and keeps the character's facing (models face +Z). Pieces: Characters/&lt;id&gt;_Helmet, _Shoulders.
        /// </summary>
        public static void Armour(Animator a, string id)
        {
            if (a == null || !a.isHuman) return;
            Mount(a, Resources.Load<GameObject>("Characters/" + id + "_Helmet"), HumanBodyBones.Head, 0.34f, 0.09f);
            Mount(a, Resources.Load<GameObject>("Characters/" + id + "_Shoulders"), a.GetBoneTransform(HumanBodyBones.UpperChest) != null ? HumanBodyBones.UpperChest : HumanBodyBones.Chest, 0.58f, 0.12f);
        }

        static void Mount(Animator a, GameObject prefab, HumanBodyBones bone, float width, float up)
        {
            var b = a.GetBoneTransform(bone); if (prefab == null || b == null) return;
            var root = a.transform;
            var piece = Instantiate(prefab);
            piece.transform.rotation = root.rotation;
            var rs = piece.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) { Destroy(piece); return; }
            var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
            float w = Mathf.Max(bb.size.x, bb.size.z);
            piece.transform.localScale *= width / Mathf.Max(0.01f, w);
            bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
            var target = b.position + root.up * up;
            piece.transform.position += target - bb.center;
            piece.transform.SetParent(b, true);
            var mpb = new MaterialPropertyBlock();   // worn dark steel, not the pack's pale toy colour
            foreach (var r in rs) { r.GetPropertyBlock(mpb); mpb.SetColor("_BaseColor", new Color(0.38f, 0.36f, 0.35f)); r.SetPropertyBlock(mpb); }
            ArmourPieces++;
        }
        public void SetTrail(bool on) { if (Trail != null && Trail.emitting != on) Trail.emitting = on; }
        public static bool GripApplied;

        System.Collections.Generic.HashSet<int> _params;   // cached once: Animator.parameters allocates on every call
        bool Has(int id)
        {
            if (_params == null)
            {
                _params = new System.Collections.Generic.HashSet<int>();
                if (Animator != null && Animator.runtimeAnimatorController != null) foreach (var p in Animator.parameters) _params.Add(p.nameHash);
            }
            return _params.Contains(id);
        }
        void Trig(int id) { if (Has(id)) Animator.SetTrigger(id); }

        public void Speed(float metersPerSecond) { if (Has(SpeedId)) Animator.SetFloat(SpeedId, metersPerSecond, 0.08f, Time.deltaTime); }
        /// <summary>Light attack: cycles the 3-hit combo (A, B, C) when swings follow each other closely.</summary>
        public void Attack(float sinceLast, float windup = 0.3f) { Rate(windup); _combo = sinceLast < 0.9f ? (_combo + 1) % 3 : 0; if (Has(IndexId)) Animator.SetInteger(IndexId, _combo); Trig(AttackId); }
        public void Heavy(float windup = 0.45f) { Rate(windup); Trig(HeavyId); }
        public void Leap(float windup = 0.5f) { Rate(windup); Trig(LeapId); }
        public void Shout(float windup = 0.3f) { Rate(windup); Trig(ShoutId); }
        /// <summary>Attack states play at (impact time / windup): the clip's impact frame lands exactly on the gameplay hit frame.</summary>
        void Rate(float windup) { if (Has(RateId)) Animator.SetFloat(RateId, 1f / Mathf.Max(0.05f, windup)); }
        static readonly int RateId = Animator.StringToHash("AttackRate");
        public void Dodge(float duration = 0.3f) { Rate(duration); Trig(DodgeId); }
        public void Hit() => Trig(HitId);
        public void Potion() => Trig(PotionId);
        public void Dead(bool d) { if (Has(DeadId)) Animator.SetBool(DeadId, d); }
        /// <summary>Animation speed follows hit-stop automatically (Animator uses scaled time); attack speed scales swings.</summary>
        public void AttackSpeed(float s) { if (Animator != null) Animator.speed = Mathf.Clamp(s, 0.5f, 2f); }
    }
}

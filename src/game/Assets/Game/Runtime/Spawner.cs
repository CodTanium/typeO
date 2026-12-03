using TypeO.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TypeO
{
    /// <summary>Builds actors at runtime from data (placeholder bodies until real models are imported).</summary>
    public static class Spawner
    {
        static Material _actorMat;
        static Material ActorMat
        {
            get
            {
                if (_actorMat != null) return _actorMat;
                _actorMat = Resources.Load<Material>("Materials/Actor");
                if (_actorMat == null) { _actorMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")); _actorMat.EnableKeyword("_EMISSION"); }
                return _actorMat;
            }
        }

        static GameObject Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(t);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            if (!keepCollider) Object.Destroy(go.GetComponent<Collider>());
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = ActorMat;
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", c); mr.SetPropertyBlock(mpb);
            return go;
        }

        static Transform Body(Transform root, float height, float width, Color c, Color accent)
        {
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            body.localPosition = Vector3.zero;
            // pivot at the feet so leaning rotates around the feet (reads like weight shift)
            Part(PrimitiveType.Capsule, body, new Vector3(0, height * 0.5f, 0), new Vector3(width, height * 0.5f, width), c);
            Part(PrimitiveType.Sphere, body, new Vector3(0, height * 0.92f, 0.12f * width), Vector3.one * width * 0.55f, accent);   // head: shows facing
            return body;
        }

        public static PlayerController SpawnPlayer(Vector3 pos)
        {
            var go = new GameObject("Player") { tag = "Player" };
            go.transform.position = pos;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.9f; cc.radius = 0.42f; cc.center = new Vector3(0, 0.95f, 0); cc.stepOffset = 0.45f; cc.slopeLimit = 45f; cc.skinWidth = 0.04f;
            go.AddComponent<Actor>();
            var body = Body(go.transform, 1.9f, 0.85f, new Color(0.35f, 0.33f, 0.3f), new Color(0.75f, 0.65f, 0.5f));
            var weapon = Part(PrimitiveType.Cube, body, new Vector3(0.55f, 1.1f, 0.5f), new Vector3(0.12f, 0.12f, 1.4f), new Color(0.7f, 0.7f, 0.75f));
            weapon.name = "Weapon";
            var pc = go.AddComponent<PlayerController>();
            pc.Body = body;
            pc.Visual = CharacterVisual.Attach(body, "Warden", 1f, new Color(0.42f, 0.4f, 0.38f));   // dark steel instead of the bright training dummy   // animated model if built, else the capsule stays
            // carried torch: warm light around the hero keeps them readable in dark places (guide 5.3)
            var torch = new GameObject("Torch").AddComponent<Light>();
            torch.transform.SetParent(go.transform, false); torch.transform.localPosition = new Vector3(0f, 3f, 0f);
            torch.type = LightType.Point; torch.range = 7f; torch.intensity = 0.9f; torch.color = new Color(1f, 0.8f, 0.62f);   // L1: was 2.2 / 11 m: an orange disc on the ground followed the hero
            torch.shadows = LightShadows.None;
            return pc;
        }

        public static EnemyBrain SpawnEnemy(string id, Vector3 pos, EliteAffix[] affixes, Vector3[] patrol = null, int tier = 1)
        {
            GameData.Load();
            if (!EnemyDef.Defaults.TryGetValue(id, out var def)) def = EnemyDef.Defaults["husk"];
            if (NavMesh.SamplePosition(pos, out var hit, 4f, NavMesh.AllAreas)) pos = hit.position;
            var go = new GameObject(def.Name);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            float h = 1.8f, w = 0.8f; Color c = new Color(0.4f, 0.38f, 0.32f), acc = new Color(0.55f, 0.1f, 0.08f);
            switch (def.Role)
            {
                case EnemyRole.Swarm: h = 1.2f; w = 0.6f; c = new Color(0.75f, 0.72f, 0.62f); acc = c * 0.8f; break;
                case EnemyRole.Ranged: h = 1.75f; w = 0.65f; c = new Color(0.2f, 0.3f, 0.2f); acc = new Color(0.4f, 0.6f, 0.3f); break;
                case EnemyRole.Brute: h = 2.8f; w = 1.5f; c = new Color(0.3f, 0.25f, 0.2f); acc = new Color(0.4f, 0.3f, 0.1f); break;
                case EnemyRole.Boss: h = 4.6f; w = 2.6f; c = new Color(0.18f, 0.12f, 0.1f); acc = new Color(1f, 0.35f, 0.05f); break;
            }
            if (def.TintR + def.TintG + def.TintB > 0f) { c = new Color(def.TintR, def.TintG, def.TintB) * 0.6f; acc = c * 1.3f; }
            if (def.Height > 0f) { w *= def.Height / h; h = def.Height; }
            var col = go.AddComponent<CapsuleCollider>(); col.height = h; col.radius = w * 0.45f; col.center = new Vector3(0, h * 0.5f, 0);
            var agent = go.AddComponent<NavMeshAgent>();
            agent.height = h; agent.baseOffset = 0f;
            var actor = go.AddComponent<Actor>();
            var brain = go.AddComponent<EnemyBrain>();
            brain.EnemyId = def.Id; brain.Affixes = affixes ?? new EliteAffix[0];
            brain.PatrolPoints = patrol ?? new Vector3[0];
            brain.Tier = Mathf.Clamp(tier, 1, 4);
            brain.Body = Body(go.transform, h, w, c, acc);
            if (def.Role == EnemyRole.Brute || def.Role == EnemyRole.Boss)
                Part(PrimitiveType.Cube, brain.Body, new Vector3(w * 0.6f, h * 0.55f, w * 0.5f), new Vector3(w * 0.3f, w * 0.3f, h * 0.55f), acc * 0.6f);
            // animated model (Resources/Characters/<id>): scale it to the role's height (models are ~1.8 m)
            var tint = def.Role == EnemyRole.Swarm && def.TintR + def.TintG + def.TintB <= 0f ? Color.clear : c * 1.6f;
            brain.Visual = CharacterVisual.Attach(brain.Body, def.ModelId, h / 1.8f, tint);
            if (brain.Visual == null && !string.IsNullOrEmpty(def.Fallback)) brain.Visual = CharacterVisual.Attach(brain.Body, def.Fallback, h / 1.8f, tint);   // pack missing: borrow a body
            return brain;
        }
    }
}

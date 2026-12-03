using TypeO.Core;
using UnityEngine;
using UnityEngine.AI;

namespace TypeO
{
    /// <summary>Loot on the ground: coloured beam by rarity; walk over it to pick up (inventory comes in phase 6).</summary>
    public sealed class LootDrop : MonoBehaviour
    {
        public Item Item;
        public static int PickedUp;
        static readonly Color[] RarityColor = { new Color(0.8f, 0.8f, 0.8f), new Color(0.3f, 0.5f, 1f), new Color(1f, 0.9f, 0.2f), new Color(1f, 0.5f, 0f), new Color(0.85f, 0.7f, 0.4f), new Color(1f, 0.1f, 0.1f) };

        public static void Spawn(Vector3 pos, bool boss, bool elite)
        {
            int n = boss ? 4 : elite ? 2 : Random.value < 0.35f ? 1 : 0;
            var rng = new Rng((uint)Random.Range(1, int.MaxValue));
            for (int i = 0; i < n; i++)
            {
                var item = Loot.Roll(rng, 5, boss);
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(go.GetComponent<Collider>());
                go.name = "Loot " + item.Name;
                go.transform.position = pos + new Vector3(Random.Range(-1.2f, 1.2f), 0.25f, Random.Range(-1.2f, 1.2f));
                go.transform.localScale = new Vector3(0.25f, 0.5f, 0.25f);
                go.GetComponent<MeshRenderer>().sharedMaterial = Fx.AddMat;
                var mpb = new MaterialPropertyBlock(); mpb.SetColor("_BaseColor", RarityColor[(int)item.Rarity]); go.GetComponent<MeshRenderer>().SetPropertyBlock(mpb);
                go.AddComponent<LootDrop>().Item = item;
            }
        }
        void Update()
        {
            transform.Rotate(0f, 90f * Time.deltaTime, 0f);
            var pc = PlayerController.Instance;
            if (pc == null) return;
            var d = pc.transform.position - transform.position; d.y = 0f;
            if (d.magnitude >= 1f) return;
            if (!pc.Inventory.Add(Item)) { if (Time.frameCount % 120 == 0) Hud.Toast("Bag is full (I: inventory, salvage something)"); return; }
            PickedUp++; Sfx.Play("loot", transform.position, 0.7f); Hud.Toast($"Picked up {Item.Name}{(pc.Inventory.Compare(Item) > 0 ? "  (upgrade!)" : "")}");
            Destroy(gameObject);
        }
    }
}

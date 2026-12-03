using TypeO.Core;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// A villager (map-editor marker: place it, set Id/Name/Role). Walk up and press E (or click it) to talk:
    /// turn in a finished quest, take a new one, or hear a line. Role services: healer refills potions, smith buys junk.
    /// The body is spawned at runtime from the same character prefabs as enemies (no weapon), facing the player when near.
    /// </summary>
    public sealed class Npc : MonoBehaviour
    {
        public string Id = "elder", DisplayName = "Elder Maren", Role = "elder";
        [TextArea] public string Idle = "These are dark days, traveller.";
        public static Npc Talking { get; private set; }
        public static readonly System.Collections.Generic.List<Npc> All = new System.Collections.Generic.List<Npc>();
        void OnEnable() => All.Add(this);
        void OnDisable() { All.Remove(this); if (Talking == this) Talking = null; }
        public static int Talks;
        Transform _body;
        CharacterVisual _visual;

        void Start()
        {
            _body = new GameObject("Body").transform; _body.SetParent(transform, false);
            _visual = CharacterVisual.Attach(_body, Role == "healer" ? "villager_f" : "villager_m", 1f, Role == "healer" ? new Color(0.5f, 0.7f, 0.5f) : Role == "smith" ? new Color(0.6f, 0.45f, 0.35f) : new Color(0.7f, 0.65f, 0.55f), false);   // villagers: no weapon
            if (_visual == null) { var c = GameObject.CreatePrimitive(PrimitiveType.Capsule); c.transform.SetParent(_body, false); c.transform.localPosition = Vector3.up; }
            var col = gameObject.AddComponent<CapsuleCollider>(); col.center = Vector3.up; col.height = 2f; col.radius = 0.4f;
        }

        void Update()
        {
            var pc = PlayerController.Instance; if (pc == null) return;
            var d = pc.transform.position - transform.position; d.y = 0f;
            if (d.magnitude < 6f && d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), Time.deltaTime * 4f);
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (d.magnitude < 3f && kb != null && kb.eKey.wasPressedThisFrame) Talk();
            if (Talking == this && d.magnitude > 5f) Talking = null;
        }

        void OnMouseDown() { var pc = PlayerController.Instance; if (pc != null && Vector3.Distance(pc.transform.position, transform.position) < 4f) Talk(); }

        public void Talk() { Talking = this; Talks++; QuestBook.Event(ObjectiveKind.Talk, Id); Sfx.Play("ui", transform.position); }
        public static void Close() => Talking = null;

        /// <summary>Dialog panel (IMGUI, drawn by Hud).</summary>
        public void DrawDialog(float W, float H)
        {
            var log = QuestBook.Log; var pc = PlayerController.Instance;
            float w = 520, h = 230, x = (W - w) / 2, y = H - h - 130;
            GUI.Box(new Rect(x, y, w, h), DisplayName);
            var style = new GUIStyle(GUI.skin.label) { wordWrap = true };
            var turnIn = log?.TurnInAt(Id); var offer = log?.OfferFrom(Id);
            string text = turnIn != null ? turnIn.Outro : offer != null ? offer.Intro : Idle;
            UiText.Label(new Rect(x + 14, y + 26, w - 28, 110), text, style);
            float by = y + h - 40;
            if (turnIn != null && GUI.Button(new Rect(x + 14, by, 160, 28), "Complete quest")) QuestBook.TurnIn(turnIn.Id);
            else if (turnIn == null && offer != null)
            {
                UiText.Label(new Rect(x + 14, by - 30, w - 28, 26), "Quest: " + offer.Title + "  -  " + string.Join("; ", offer.Objectives.ConvertAll(o => o.Text)));
                if (GUI.Button(new Rect(x + 14, by, 160, 28), "Accept")) log.Start(offer.Id);
            }
            if (Role == "healer" && pc != null && GUI.Button(new Rect(x + 190, by, 150, 28), "Refill potions")) { pc.Potions.Refill(pc.Potions.Max); pc.Actor.Health.Heal(9999f); Hud.Toast("Potions refilled."); }
            if (Role == "smith" && pc != null && GUI.Button(new Rect(x + 190, by, 150, 28), "Sell common items"))
            {
                int n = pc.Inventory.Bag.RemoveAll(i => i.Rarity == Rarity.Common); pc.Inventory.Gold += n * 5; Hud.Toast($"Sold {n} items for {n * 5} gold.");
            }
            if (GUI.Button(new Rect(x + w - 104, by, 90, 28), "Leave")) Close();
        }
    }
}

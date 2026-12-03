using TypeO.Core;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Minimap (guide 20.2) + world map on M (20.4): an orthographic top-down camera renders into a small texture
    /// that follows the hero; markers on top: camps (red, grey when cleared), NPCs (yellow), dungeon (purple),
    /// current quest target (pulsing white). Only in scenes with a WorldInfo (the open world).
    /// </summary>
    public sealed class Minimap : MonoBehaviour
    {
        Camera _cam; RenderTexture _rt; bool _big;
        Camp[] _camps = new Camp[0]; PortalSpot[] _portals = new PortalSpot[0]; PlaceZone[] _zones = new PlaceZone[0]; float _refresh;
        const float SmallSize = 45f;
        public static bool Active { get; private set; }

        void Start()
        {
            _rt = new RenderTexture(256, 256, 16) { name = "Minimap" };
            var go = new GameObject("MinimapCamera");
            _cam = go.AddComponent<Camera>();
            _cam.orthographic = true; _cam.orthographicSize = SmallSize; _cam.targetTexture = _rt;
            _cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = Color.black;
            _cam.nearClipPlane = 1f; _cam.farClipPlane = 250f; _cam.depth = -10;
            Active = true;
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += NoFogBegin;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += NoFogEnd;
        }

        // the world fog would grey out a camera 150 m up: switch fog off only while the minimap camera renders
        bool _fogWas;
        void NoFogBegin(UnityEngine.Rendering.ScriptableRenderContext c, Camera cam) { if (cam == _cam) { _fogWas = RenderSettings.fog; RenderSettings.fog = false; } }
        void NoFogEnd(UnityEngine.Rendering.ScriptableRenderContext c, Camera cam) { if (cam == _cam) RenderSettings.fog = _fogWas; }

        void OnDestroy()
        {
            Active = false; if (_rt != null) _rt.Release();
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= NoFogBegin;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= NoFogEnd;
        }

        void LateUpdate()
        {
            var pc = PlayerController.Instance; if (pc == null || _cam == null) return;
            if (Time.unscaledTime > _refresh)   // markers: refreshed every 2 s, not searched per frame
            {
                _refresh = Time.unscaledTime + 2f;
                _camps = FindObjectsByType<Camp>(FindObjectsSortMode.None); _portals = FindObjectsByType<PortalSpot>(FindObjectsSortMode.None); _zones = FindObjectsByType<PlaceZone>(FindObjectsSortMode.None);
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame) _big = !_big;
            float size = _big ? (WorldInfo.Layout != null ? WorldInfo.Layout.Size * 0.5f : 200f) : SmallSize;
            _cam.orthographicSize = size;
            var p = _big && WorldInfo.Layout != null ? new Vector3(WorldInfo.Layout.Size * 0.5f, 0f, WorldInfo.Layout.Size * 0.5f) : pc.transform.position;
            _cam.transform.position = new Vector3(p.x, 150f, p.z);
        }

        Vector2 ToMap(Vector3 world, Rect r)
        {
            var c = _cam.transform.position; float s = _cam.orthographicSize;
            return new Vector2(r.x + r.width * (0.5f + (world.x - c.x) / (2f * s)), r.y + r.height * (0.5f - (world.z - c.z) / (2f * s)));
        }

        void Dot(Rect r, Vector3 world, Color c, float size)
        {
            var m = ToMap(world, r);
            if (!r.Contains(m)) return;
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(m.x - size / 2, m.y - size / 2, size, size), Texture2D.whiteTexture); GUI.color = old;
        }

        void OnGUI()
        {
            var pc = PlayerController.Instance; if (pc == null || _rt == null) return;
            float W = Screen.width, H = Screen.height;
            var r = _big ? new Rect((W - H * 0.8f) / 2, H * 0.1f, H * 0.8f, H * 0.8f) : new Rect(W - 230, H - 410, 210, 210);
            GUI.Box(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), "");
            GUI.DrawTexture(r, _rt);
            foreach (var camp in _camps) Dot(r, camp.transform.position, camp.Cleared ? Color.gray : new Color(0.9f, 0.15f, 0.1f), _big ? 10 : 7);
            foreach (var n in Npc.All) Dot(r, n.transform.position, new Color(1f, 0.85f, 0.2f), _big ? 9 : 6);
            foreach (var s in _portals) Dot(r, s.transform.position, new Color(0.7f, 0.3f, 1f), _big ? 12 : 8);
            var target = QuestTarget();
            if (target.HasValue) Dot(r, target.Value, Color.Lerp(Color.white, new Color(1f, 1f, 1f, 0.2f), Mathf.PingPong(Time.unscaledTime * 2f, 1f)), _big ? 14 : 10);
            Dot(r, pc.transform.position, new Color(0.3f, 1f, 0.4f), _big ? 10 : 7);
            if (_big) GUI.Label(new Rect(r.x, r.yMax + 4, r.width, 22), "World map (M closes)   red camp  grey cleared  yellow NPC  purple dungeon  white quest");
        }

        /// <summary>Where the first unfinished objective of the first active quest points (camp / place / NPC).</summary>
        Vector3? QuestTarget()
        {
            var log = QuestBook.Log; if (log == null) return null;
            foreach (var q in log.Active)
            {
                if (log.Get(q.Id) == QuestState.ReadyToTurnIn) { var giver = Npc.All.Find(n => n.Id == (q.TurnIn == "" ? q.Giver : q.TurnIn)); if (giver != null) return giver.transform.position; continue; }
                foreach (var o in q.Objectives)
                {
                    if (o.Complete) continue;
                    if (o.Kind == ObjectiveKind.ClearCamp && int.TryParse(o.Target, out int id))
                        foreach (var c in _camps) if (c.CampId == id) return c.transform.position;
                    if (o.Kind == ObjectiveKind.Reach && int.TryParse(o.Target, out int pid))
                        foreach (var z in _zones) if (z.PlaceId == pid) return z.transform.position;
                    if (o.Kind == ObjectiveKind.Talk) { var n = Npc.All.Find(x => x.Id == o.Target); if (n != null) return n.transform.position; }
                }
            }
            return null;
        }
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

namespace TypeO
{
    /// <summary>
    /// All controls built in code (no .inputactions asset to break). Keyboard+mouse and gamepad.
    /// LMB = move / attack under cursor (hold to keep moving), RMB = Sunder, 1..4 = skills, Space = dodge, WASD = direct move.
    /// Tests drive the game through the Simulated* fields instead of devices.
    /// </summary>
    public sealed class GameInput
    {
        public readonly InputAction Move, Point, Primary, Secondary, Skill1, Skill2, Skill3, Skill4, Dodge, Aim, Potion;
        readonly InputActionMap _map;

        // test hooks: when set, they replace device input for one frame
        public Vector2? SimMove; public Vector3? SimMoveTarget; public bool SimPrimary, SimSecondary, SimDodge; public int SimSkill;

        public GameInput()
        {
            _map = new InputActionMap("Gameplay");
            Move = _map.AddAction("Move", InputActionType.Value);
            Move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddBinding("<Gamepad>/leftStick");
            Aim = _map.AddAction("Aim", InputActionType.Value, "<Gamepad>/rightStick");
            Point = _map.AddAction("Point", InputActionType.Value, "<Pointer>/position");
            Primary = _map.AddAction("Primary", InputActionType.Button, "<Mouse>/leftButton"); Primary.AddBinding("<Gamepad>/buttonWest");
            Secondary = _map.AddAction("Secondary", InputActionType.Button, "<Mouse>/rightButton"); Secondary.AddBinding("<Gamepad>/buttonNorth");
            Skill1 = _map.AddAction("Skill1", InputActionType.Button, "<Keyboard>/1"); Skill1.AddBinding("<Gamepad>/leftShoulder");
            Skill2 = _map.AddAction("Skill2", InputActionType.Button, "<Keyboard>/2"); Skill2.AddBinding("<Gamepad>/rightShoulder");
            Skill3 = _map.AddAction("Skill3", InputActionType.Button, "<Keyboard>/3"); Skill3.AddBinding("<Gamepad>/leftTrigger");
            Skill4 = _map.AddAction("Skill4", InputActionType.Button, "<Keyboard>/4"); Skill4.AddBinding("<Gamepad>/rightTrigger");
            Dodge = _map.AddAction("Dodge", InputActionType.Button, "<Keyboard>/space"); Dodge.AddBinding("<Gamepad>/buttonSouth");
            Potion = _map.AddAction("Potion", InputActionType.Button, "<Keyboard>/q"); Potion.AddBinding("<Gamepad>/dpad/up");
            _map.Enable();
        }

        public void Dispose() { _map.Disable(); _map.Dispose(); }

        public Vector2 MoveVector => SimMove ?? Vector2.ClampMagnitude(Move.ReadValue<Vector2>(), 1f);
        public bool PrimaryHeld => SimPrimary || Primary.IsPressed();
        public bool PrimaryDown => SimPrimary || Primary.WasPressedThisFrame();
        public bool SecondaryDown => SimSecondary || Secondary.WasPressedThisFrame();
        public bool DodgeDown => SimDodge || Dodge.WasPressedThisFrame();
        public int SkillDown => SimSkill != 0 ? SimSkill : Skill1.WasPressedThisFrame() ? 1 : Skill2.WasPressedThisFrame() ? 2 : Skill3.WasPressedThisFrame() ? 3 : Skill4.WasPressedThisFrame() ? 4 : 0;

        public void ClearSim() { SimMove = null; SimPrimary = SimSecondary = SimDodge = false; SimSkill = 0; }

        /// <summary>Cursor -> ground point (raycast on Ground layer, else the y=height plane).</summary>
        public bool CursorGround(Camera cam, float height, out Vector3 point, int mask = ~0)
        {
            point = default;
            if (cam == null || Pointer.current == null) return false;
            var ray = cam.ScreenPointToRay(Point.ReadValue<Vector2>());
            if (Physics.Raycast(ray, out var hit, 500f, mask, QueryTriggerInteraction.Ignore)) { point = hit.point; return true; }
            var plane = new Plane(Vector3.up, new Vector3(0, height, 0));
            if (plane.Raycast(ray, out float d)) { point = ray.GetPoint(d); return true; }
            return false;
        }
    }
}

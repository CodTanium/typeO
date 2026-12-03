using System.IO;
using TypeO.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TypeO
{
    /// <summary>
    /// Save / load (F6 / F9) and carrying the character between scenes (arena -> dungeon -> back).
    /// File: persistentDataPath/save.txt (+ .bak). Format, checksum and backup fallback live in Core (SaveData).
    /// </summary>
    public static class Session
    {
        /// <summary>Character snapshot waiting for the next scene's player (null = fresh character).</summary>
        public static SaveData Carry;
        public static int DungeonSeed = 1;
        public static string ReturnScene = "World";
        public static string SavePath => Path.Combine(Application.persistentDataPath, "save.txt");

        public static bool Save()
        {
            var pc = PlayerController.Instance; if (pc == null) return false;
            try { SaveData.WriteFile(SavePath, pc.ToSave(SceneManager.GetActiveScene().name)); Hud.Toast("Game saved."); return true; }
            catch (System.Exception e) { Debug.LogWarning("[game] save failed: " + e.Message); Hud.Toast("Save failed!"); return false; }
        }

        public static bool Load()
        {
            var pc = PlayerController.Instance; if (pc == null) return false;
            var d = SaveData.ReadFile(SavePath, out var src, out var err);
            if (d == null) { Hud.Toast("No valid save" + (err != "" ? $" ({err})" : "")); return false; }
            pc.ApplySave(d);
            Hud.Toast(src == "backup" ? "Save was damaged: loaded the backup." : "Game loaded.");
            return true;
        }

        /// <summary>Change scene and keep the character.</summary>
        public static void Travel(string scene)
        {
            var pc = PlayerController.Instance;
            if (pc != null) Carry = pc.ToSave(scene);
            if (scene == "Dungeon") ReturnScene = SceneManager.GetActiveScene().name;   // the exit portal brings you back here
            SceneManager.LoadScene(scene);
        }
    }
}

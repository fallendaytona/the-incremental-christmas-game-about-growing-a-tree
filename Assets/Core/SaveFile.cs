using System;
using System.IO;
using UnityEngine;

namespace ChristmasTree.Core
{
    public enum LoadResult { None, Loaded, FromBackup, Damaged }

    /// <summary>One save slot on disk with one backup.</summary>
    public class SaveFile
    {
        readonly string path;
        string Backup { get { return path + ".bak"; } }
        string Temp { get { return path + ".tmp"; } }

        public SaveFile(string path) { this.path = path; }

        public bool Exists { get { return File.Exists(path) || File.Exists(Backup); } }

        public void Write(GameState state, DateTime utcNow)
        {
            state.SavedAtUtcTicks = utcNow.Ticks;
            File.WriteAllText(Temp, JsonUtility.ToJson(state));
            if (File.Exists(path)) File.Replace(Temp, path, Backup);
            else File.Move(Temp, path);
        }

        public void Delete()
        {
            foreach (string file in new[] { path, Backup, Temp }) File.Delete(file);
        }

        /// <summary>Loads the save, or the backup when the save is unreadable. Damaged files are renamed, never deleted.
        /// Throws when another program holds a file: such a save may be perfectly good.</summary>
        public LoadResult Load(out GameState state)
        {
            bool any = Exists;
            state = Read(path);
            if (state != null) return LoadResult.Loaded;
            state = Read(Backup);
            SetAside(path);
            if (state != null)
            {
                // Otherwise the same loss would be reported at every start until the next save.
                File.Copy(Backup, path);
                return LoadResult.FromBackup;
            }
            SetAside(Backup);
            return any ? LoadResult.Damaged : LoadResult.None;
        }

        static GameState Read(string file)
        {
            if (!File.Exists(file)) return null;
            try
            {
                var state = JsonUtility.FromJson<GameState>(File.ReadAllText(file));
                return state != null && state.Sanitise() ? state : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        static void SetAside(string file)
        {
            if (File.Exists(file)) File.Move(file, file + ".damaged-" + DateTime.UtcNow.Ticks);
        }

        public static double SecondsAway(GameState state, DateTime utcNow)
        {
            if (state.SavedAtUtcTicks <= 0) return 0;
            return Math.Max(0, (utcNow.Ticks - state.SavedAtUtcTicks) / (double)TimeSpan.TicksPerSecond);
        }
    }
}

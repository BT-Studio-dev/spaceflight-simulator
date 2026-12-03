using System;
using System.IO;

namespace MultiplayerSFS.Common
{
    // Before a host session's first multiplayer autosave, make a restorable
    // copy of every file this server currently overwrites. If any copy fails,
    // throw so that no save files are changed. Do not delete older backups.
    internal sealed class WorldSaveBackup
    {
        private bool completed;
        internal void Ensure(string worldPath)
        {
            if (completed) return;
            if (string.IsNullOrWhiteSpace(worldPath)) throw new ArgumentException("World path is required.");
            string[] paths = { "WorldSettings.txt", Path.Combine("Persistent", "WorldState.txt"), Path.Combine("Persistent", "Rockets.txt") };
            foreach (string relative in paths)
                if (!File.Exists(Path.Combine(worldPath, relative)))
                    throw new FileNotFoundException("Cannot back up required world file; autosave aborted.", relative);
            string name = "MultiplayerBackup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N");
            string destination = Path.Combine(worldPath, name);
            // A partial directory can remain if IO fails; it will never be
            // considered completed and will not be used to overwrite originals.
            Directory.CreateDirectory(Path.Combine(destination, "Persistent"));
            foreach (string relative in paths)
                File.Copy(Path.Combine(worldPath, relative), Path.Combine(destination, relative), false);
            completed = true;
        }
    }
}

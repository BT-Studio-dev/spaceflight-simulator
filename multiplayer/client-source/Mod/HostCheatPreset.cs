using System;
using System.IO;
using MultiplayerSFS.Common;

namespace MultiplayerSFS.Mod
{
    // Separate from WorldSettings.txt: never replace or rewrite the user's game settings.
    internal static class HostCheatPreset
    {
        internal const string FileName = "MultiplayerCheatsPreset.txt";

        internal static void Write(string worldPath, bool enabled)
        {
            File.WriteAllText(Path.Combine(worldPath, FileName), enabled ? "on\n" : "off\n");
        }

        internal static bool TryRead(string worldPath, out bool enabled)
        {
            enabled = false;
            if (string.IsNullOrEmpty(worldPath)) return false;
            try
            {
                string path = Path.Combine(worldPath, FileName);
                if (!File.Exists(path)) return false;
                string value = File.ReadAllText(path).Trim();
                if (string.Equals(value, "on", StringComparison.OrdinalIgnoreCase)) { enabled = true; return true; }
                return string.Equals(value, "off", StringComparison.OrdinalIgnoreCase);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal static void Apply(WorldState world, bool enabled)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            world.infiniteFuel = enabled;
            world.noAtmosphericDrag = enabled;
            world.unbreakableParts = enabled;
            world.noGravity = enabled;
            world.noHeatDamage = enabled;
            world.noBurnMarks = enabled;
            world.infiniteBuildArea = enabled;
            world.partClipping = enabled;
        }
    }
}

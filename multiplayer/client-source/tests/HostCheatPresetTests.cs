using System;
using System.IO;
using MultiplayerSFS.Mod;

namespace MultiplayerSFS.Common
{
    public class WorldState
    {
        public bool infiniteFuel, noAtmosphericDrag, unbreakableParts, noGravity;
        public bool noHeatDamage, noBurnMarks, infiniteBuildArea, partClipping;
    }
}

internal static class HostCheatPresetTests
{
    static void Check(bool v, string message) { if (!v) throw new Exception(message); }
    static bool All(MultiplayerSFS.Common.WorldState w, bool v)
    {
        return w.infiniteFuel == v && w.noAtmosphericDrag == v && w.unbreakableParts == v &&
            w.noGravity == v && w.noHeatDamage == v && w.noBurnMarks == v &&
            w.infiniteBuildArea == v && w.partClipping == v;
    }
    static void Main()
    {
        string path = Path.Combine(Path.GetTempPath(), "sfs-cheat-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try
        {
            bool v;
            Check(!HostCheatPreset.TryRead(path, out v), "missing preset must leave existing worlds unchanged");
            HostCheatPreset.Write(path, true);
            Check(HostCheatPreset.TryRead(path, out v) && v, "ON roundtrip");
            var world = new MultiplayerSFS.Common.WorldState();
            HostCheatPreset.Apply(world, v); Check(All(world, true), "all ON");
            HostCheatPreset.Write(path, false);
            Check(HostCheatPreset.TryRead(path, out v) && !v, "OFF roundtrip");
            HostCheatPreset.Apply(world, v); Check(All(world, false), "all OFF");
            File.WriteAllText(Path.Combine(path, HostCheatPreset.FileName), "bad");
            Check(!HostCheatPreset.TryRead(path, out v), "invalid presets must not change world settings");
            Check(!HostCheatPreset.TryRead(null, out v), "null path");
            Console.WriteLine("Host cheat preset tests passed.");
        }
        finally { Directory.Delete(path, true); }
    }
}

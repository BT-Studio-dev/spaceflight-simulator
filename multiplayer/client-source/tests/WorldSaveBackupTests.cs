using System;
using System.IO;
using MultiplayerSFS.Common;
internal static class WorldSaveBackupTests
{
    static void Check(bool b) { if (!b) throw new Exception("World backup test failed"); }
    static void Main()
    {
        string root = Path.Combine(Path.GetTempPath(), "sfs-backup-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "Persistent"));
            File.WriteAllText(Path.Combine(root, "WorldSettings.txt"), "original settings");
            File.WriteAllText(Path.Combine(root, "Persistent", "WorldState.txt"), "original state");
            var backup = new WorldSaveBackup();
            bool failed = false;
            try { backup.Ensure(root); } catch (FileNotFoundException) { failed = true; }
            Check(failed && Directory.GetDirectories(root, "MultiplayerBackup-*").Length == 0);
            File.WriteAllText(Path.Combine(root, "Persistent", "Rockets.txt"), "original rockets");
            backup.Ensure(root);
            var copies = Directory.GetDirectories(root, "MultiplayerBackup-*");
            Check(copies.Length == 1);
            Check(File.ReadAllText(Path.Combine(copies[0], "WorldSettings.txt")) == "original settings");
            Check(File.ReadAllText(Path.Combine(copies[0], "Persistent", "WorldState.txt")) == "original state");
            Check(File.ReadAllText(Path.Combine(copies[0], "Persistent", "Rockets.txt")) == "original rockets");
            File.WriteAllText(Path.Combine(root, "Persistent", "Rockets.txt"), "changed");
            backup.Ensure(root);
            Check(Directory.GetDirectories(root, "MultiplayerBackup-*").Length == 1);
            Check(File.ReadAllText(Path.Combine(copies[0], "Persistent", "Rockets.txt")) == "original rockets");
            Console.WriteLine("World backup tests passed.");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}

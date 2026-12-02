using System;
using System.Reflection;
using ModLoader.Helpers;
using SFS.Audio;
using SFS.World;
using UnityEngine;

namespace FlightBuildMusic
{
    public sealed class Main : ModLoader.Mod
    {
        public override string ModNameID { get { return "flightbuildmusic"; } }
        public override string DisplayName { get { return "Build Music on Earth and Moon"; } }
        public override string Author { get { return "Arena"; } }
        public override string MinimumGameVersionNecessary { get { return "1.6.00.16"; } }
        public override string ModVersion { get { return "1.0.0"; } }
        public override string Description { get { return "Plays the game's build playlist during Earth and Moon flights."; } }
        public override void Load()
        {
            SceneHelper.OnWorldSceneLoaded += OnWorldLoaded;
        }
        private static void OnWorldLoaded()
        {
            GameObject holder = new GameObject("Flight Build Music");
            holder.AddComponent<FlightMusicDriver>();
        }
    }

    public static class PlanetSelection
    {
        public static bool IsEarthOrMoon(string name)
        {
            return string.Equals(name, "Earth", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "Moon", StringComparison.OrdinalIgnoreCase);
        }
    }

    public sealed class FlightMusicDriver : MonoBehaviour
    {
        private const string PlaylistPath = "audio.music/buildplaylist";
        private MusicPlaylistPlayer player;
        private MusicPlaylist original;
        private MusicPlaylist build;
        private bool applied;
        private bool disabled;
        private float nextCheck;
        private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo CurrentTrack = typeof(MusicPlaylistPlayer).GetField("currentTrack", Flags);
        private static readonly MethodInfo Start = typeof(MusicPlaylistPlayer).GetMethod("StartPlaying", Flags, null, new Type[] { typeof(float) }, null);

        private void Update()
        {
            if (disabled || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            try
            {
                if (player == null)
                {
                    foreach (MusicPlaylistPlayer candidate in FindObjectsOfType<MusicPlaylistPlayer>())
                        if (candidate != null && candidate.gameObject.scene.name == "World_PC") { player = candidate; break; }
                    if (player == null || player.playlist == null || player.source == null) { player = null; return; }
                    build = UnityEngine.Resources.Load<MusicPlaylist>(PlaylistPath);
                    if (build == null || CurrentTrack == null || Start == null)
                    {
                        Debug.LogWarning("[FlightBuildMusic] Build playlist or music controls unavailable; keeping normal music.");
                        disabled = true;
                        return;
                    }
                }
                bool nearEarthMoon = false;
                if (PlayerController.main != null && PlayerController.main.player.Value is Rocket)
                {
                    Rocket rocket = (Rocket)PlayerController.main.player.Value;
                    if (rocket != null && rocket.location.Value != null && rocket.location.Value.planet != null)
                        nearEarthMoon = PlanetSelection.IsEarthOrMoon(rocket.location.Value.planet.codeName);
                }
                // If another mod takes over the playlist, do not overwrite it on restore.
                if (applied && player.playlist != build) { original = null; applied = false; }
                if (nearEarthMoon && !applied && player.playlist != build)
                {
                    original = player.playlist;
                    applied = true;
                    SwitchPlaylist(build);
                }
                else if (!nearEarthMoon && applied)
                {
                    Restore(true);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[FlightBuildMusic] Disabled after music error: " + ex.Message);
                try { Restore(false); }
                catch (Exception restoreError) { Debug.LogWarning("[FlightBuildMusic] Restore failed: " + restoreError.Message); }
                disabled = true;
            }
        }

        private void SwitchPlaylist(MusicPlaylist playlist)
        {
            player.source.Stop();
            player.playlist = playlist;
            CurrentTrack.SetValue(player, -1);
            Start.Invoke(player, new object[] { 0.5f });
        }

        private void Restore(bool restart)
        {
            if (applied && player != null && original != null && player.playlist == build)
            {
                if (restart) SwitchPlaylist(original);
                else { player.source.Stop(); player.playlist = original; }
            }
            applied = false;
            original = null;
        }
        private void OnDestroy()
        {
            try { Restore(false); }
            catch (Exception ex) { Debug.LogWarning("[FlightBuildMusic] Restore failed: " + ex.Message); }
        }
    }
}

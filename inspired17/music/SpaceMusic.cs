using System;
using System.Collections.Generic;
using UnityEngine;

// A small, original procedural instrumental loop. No external music files required.
namespace InspiredSpaceMusic
{
    public sealed class Main : ModLoader.Mod
    {
        public override string ModNameID { get { return "inspiredspacemusic"; } }
        public override string DisplayName { get { return "Inspired Space Music"; } }
        public override string Author { get { return "Arena"; } }
        public override string MinimumGameVersionNecessary { get { return "1.5.10.2"; } }
        public override string ModVersion { get { return "1.0.0"; } }
        public override string Description { get { return "Optional original ambient loop. F8 toggles; F9 changes volume."; } }

        public override void Load()
        {
            GameObject obj = new GameObject("InspiredSpaceMusic");
            UnityEngine.Object.DontDestroyOnLoad(obj);
            obj.AddComponent<MusicPlayer>();
        }
    }

    public sealed class MusicPlayer : MonoBehaviour
    {
        private AudioSource source;
        private AudioClip clip;
        private int volumeIndex = 1;
        private readonly float[] levels = { 0.15f, 0.30f, 0.50f };

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                if (source != null && source.isPlaying) { source.Stop(); return; }
                try
                {
                    if (clip == null)
                    {
                        float[] samples = SpaceMelody.Generate();
                        clip = AudioClip.Create("Original Space Loop", samples.Length, 1, SpaceMelody.SampleRate, false);
                        if (clip == null || !clip.SetData(samples, 0)) throw new InvalidOperationException("Could not create music clip");
                    }
                    if (source == null) source = gameObject.AddComponent<AudioSource>();
                    source.clip = clip;
                    source.loop = true;
                    source.playOnAwake = false;
                    source.spatialBlend = 0f;
                    source.volume = levels[volumeIndex];
                    source.Play();
                }
                catch (Exception e) { Debug.LogError("[InspiredSpaceMusic] " + e); }
            }
            if (Input.GetKeyDown(KeyCode.F9))
            {
                volumeIndex = (volumeIndex + 1) % levels.Length;
                if (source != null) source.volume = levels[volumeIndex];
            }
        }

        private void OnDestroy()
        {
            if (source != null) source.Stop();
            if (clip != null) UnityEngine.Object.Destroy(clip);
        }
    }
}

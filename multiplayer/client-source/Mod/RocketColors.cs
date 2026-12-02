using System;
using System.Collections.Generic;
using System.Linq;
using SFS.Parts;
using UnityEngine;

namespace MultiplayerSFS.Mod
{
    // Client-only appearance: the protocol tracks controllers, not permanent owners.
    internal static class RocketColors
    {
        public static bool Enabled;
        private sealed class RenderState { public Color Original, Applied, Tint; }
        private sealed class MeshState { public Mesh Mesh; public Color[] Original, Applied; public Color Tint; }
        private static readonly Dictionary<SpriteRenderer, RenderState> tracked = new Dictionary<SpriteRenderer, RenderState>();
        private static readonly Dictionary<MeshFilter, MeshState> meshes = new Dictionary<MeshFilter, MeshState>();
        private static readonly HashSet<MeshFilter> failedMeshes = new HashSet<MeshFilter>();
        private static float nextScan;

        public static void Update()
        {
            if (!Enabled || !ClientManager.multiplayerEnabled || LocalManager.players == null || LocalManager.syncedRockets == null)
            {
                RestoreAll();
                return;
            }
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.5f;
                Scan();
            }
            foreach (var entry in tracked)
            {
                SpriteRenderer sprite = entry.Key;
                if (sprite == null) continue;
                RenderState state = entry.Value;
                if (sprite.color != state.Applied) state.Original = sprite.color;
                state.Applied = Tint(state.Original, state.Tint);
                sprite.color = state.Applied;
            }
        }

        // Preserve shading brightness and transparency while using the selected hue.
        private static Color Tint(Color original, Color chosen)
        {
            float brightness = Math.Max(original.r, Math.Max(original.g, original.b));
            return new Color(brightness * chosen.r, brightness * chosen.g, brightness * chosen.b, original.a);
        }

        private static void Scan()
        {
            var sprites = new Dictionary<SpriteRenderer, Color>();
            var filters = new Dictionary<MeshFilter, Color>();
            foreach (var pair in LocalManager.players.OrderBy(p => p.Key))
            {
                LocalPlayer player = pair.Value;
                if (player == null || player.controlledRocket.Value < 0 ||
                    !LocalManager.syncedRockets.TryGetValue(player.controlledRocket.Value, out LocalRocket local) ||
                    local == null || local.rocket == null || local.parts == null) continue;
                foreach (Part part in local.parts.Values)
                {
                    if (part == null) continue;
                    foreach (SpriteRenderer sprite in part.GetComponentsInChildren<SpriteRenderer>(true))
                        if (sprite != null && !sprites.ContainsKey(sprite)) sprites.Add(sprite, player.iconColor);
                    // SFS 1.6 rocket bodies use generated meshes, not just sprites.
                    foreach (MeshFilter filter in part.GetComponentsInChildren<MeshFilter>(true))
                        if (filter != null && filter.GetComponent<MeshRenderer>() != null && !filters.ContainsKey(filter))
                            filters.Add(filter, player.iconColor);
                }
            }
            foreach (SpriteRenderer sprite in tracked.Keys.ToArray())
            {
                if (sprite == null || !sprites.ContainsKey(sprite))
                {
                    Restore(sprite, tracked[sprite]);
                    tracked.Remove(sprite);
                }
            }
            foreach (var item in sprites)
            {
                if (!tracked.TryGetValue(item.Key, out RenderState state))
                {
                    state = new RenderState { Original = item.Key.color, Applied = item.Key.color };
                    tracked.Add(item.Key, state);
                }
                state.Tint = item.Value;
            }
            foreach (MeshFilter filter in meshes.Keys.ToArray())
            {
                MeshState state = meshes[filter];
                if (filter == null || !filters.ContainsKey(filter) || filter.sharedMesh != state.Mesh)
                {
                    RestoreMesh(state);
                    meshes.Remove(filter);
                }
            }
            failedMeshes.RemoveWhere(filter => filter == null || !filters.ContainsKey(filter));
            foreach (var item in filters)
            {
                if (failedMeshes.Contains(item.Key)) continue;
                try { ApplyMesh(item.Key, item.Value); }
                catch (Exception ex)
                {
                    failedMeshes.Add(item.Key);
                    Debug.LogWarning("[Multiplayer] Could not tint a rocket mesh: " + ex.Message);
                }
            }
        }

        private static void ApplyMesh(MeshFilter filter, Color tint)
        {
            if (!meshes.TryGetValue(filter, out MeshState state))
            {
                if (filter.sharedMesh == null || !filter.sharedMesh.isReadable) return;
                // Unity creates an instance for this filter, so shared prefab meshes are not changed.
                Mesh mesh = filter.mesh;
                if (mesh == null || !mesh.isReadable) return;
                state = new MeshState { Mesh = mesh, Original = mesh.colors };
                meshes.Add(filter, state);
            }
            Mesh currentMesh = state.Mesh;
            if (currentMesh == null || !currentMesh.isReadable) return;
            Color[] current = currentMesh.colors;
            if (state.Applied != null && !EqualColors(current, state.Applied)) state.Original = current;
            int vertices = currentMesh.vertexCount;
            if (vertices == 0) return;
            if (state.Applied != null && state.Applied.Length == vertices && EqualColors(current, state.Applied) && state.Tint == tint) return;
            Color[] changed = new Color[vertices];
            bool hasOriginal = state.Original != null && state.Original.Length == vertices;
            for (int i = 0; i < vertices; i++)
                changed[i] = Tint(hasOriginal ? state.Original[i] : Color.white, tint);
            currentMesh.colors = changed;
            state.Applied = changed;
            state.Tint = tint;
        }

        private static bool EqualColors(Color[] a, Color[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
        private static void Restore(SpriteRenderer sprite, RenderState state)
        {
            if (sprite != null && sprite.color == state.Applied) sprite.color = state.Original;
        }
        private static void RestoreMesh(MeshState state)
        {
            try
            {
                if (state.Mesh != null && state.Mesh.isReadable && state.Applied != null && EqualColors(state.Mesh.colors, state.Applied))
                    state.Mesh.colors = state.Original;
            }
            catch (Exception ex) { Debug.LogWarning("[Multiplayer] Could not restore a rocket mesh: " + ex.Message); }
        }
        public static void RestoreAll()
        {
            foreach (var entry in tracked) Restore(entry.Key, entry.Value);
            foreach (var entry in meshes) RestoreMesh(entry.Value);
            tracked.Clear();
            meshes.Clear();
            failedMeshes.Clear();
            nextScan = 0;
        }
    }

    internal sealed class RocketColorDriver : MonoBehaviour
    {
        private void LateUpdate() => RocketColors.Update();
        private void OnDestroy() => RocketColors.RestoreAll();
    }
}

using System.Collections.Generic;
using System.Linq;
using SFS.Parts;
using UnityEngine;

namespace MultiplayerSFS.Mod
{
    // A local visual overlay only. The server does not track ownership of abandoned rockets,
    // so only currently controlled and synchronized rockets receive a tint.
    internal static class RocketColors
    {
        public static bool Enabled;
        private sealed class RenderState
        {
            public Color Original;
            public Color Applied;
            public Color Tint;
        }
        private static readonly Dictionary<SpriteRenderer, RenderState> tracked = new Dictionary<SpriteRenderer, RenderState>();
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
                // If the game or another mod changed the sprite, treat that as the new original.
                if (sprite.color != state.Applied) state.Original = sprite.color;
                state.Applied = Tint(state.Original, state.Tint);
                sprite.color = state.Applied;
            }
        }

        private static Color Tint(Color original, Color color)
        {
            return new Color(original.r * (0.45f + 0.55f * color.r),
                             original.g * (0.45f + 0.55f * color.g),
                             original.b * (0.45f + 0.55f * color.b), original.a);
        }

        private static void Scan()
        {
            var desired = new Dictionary<SpriteRenderer, Color>();
            // Player ID order provides a stable choice if a malformed state has two controllers.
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
                        if (sprite != null && !desired.ContainsKey(sprite)) desired.Add(sprite, player.iconColor);
                }
            }
            foreach (SpriteRenderer sprite in tracked.Keys.ToArray())
            {
                if (sprite == null || !desired.ContainsKey(sprite))
                {
                    Restore(sprite, tracked[sprite]);
                    tracked.Remove(sprite);
                }
            }
            foreach (var item in desired)
            {
                if (!tracked.TryGetValue(item.Key, out RenderState state))
                {
                    state = new RenderState { Original = item.Key.color, Applied = item.Key.color };
                    tracked.Add(item.Key, state);
                }
                state.Tint = item.Value;
            }
        }

        private static void Restore(SpriteRenderer sprite, RenderState state)
        {
            // Do not undo a more recent color change made by the game or another mod.
            if (sprite != null && sprite.color == state.Applied) sprite.color = state.Original;
        }

        public static void RestoreAll()
        {
            foreach (var entry in tracked) Restore(entry.Key, entry.Value);
            tracked.Clear();
            nextScan = 0;
        }
    }

    internal sealed class RocketColorDriver : MonoBehaviour
    {
        private void LateUpdate() => RocketColors.Update();
        private void OnDestroy() => RocketColors.RestoreAll();
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using Exiled.API.Features;
using RueI.API;
using RueI.API.Elements;

namespace CSARCHsPlugins.API.UI
{
    internal sealed class RueHint
    {
        private readonly Tag tag;
        private readonly Dictionary<Player, (RueDisplay Display, string Text)> displays =
            new Dictionary<Player, (RueDisplay, string)>();

        public RueHint(string id) => tag = new Tag(id);

        // Existing YAML uses a taller coordinate range than RueI.
        public static float FromLegacyY(float y) => Math.Max(0f, Math.Min(1000f, y / 1.8f));

        public void Set(Player player, string text, float y, float x = 0f, string alignment = "center")
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                Remove(player);
                return;
            }

            if (displays.TryGetValue(player, out var existing) && existing.Text == text)
                return;

            if (player.ReferenceHub == null)
                return;

            RueDisplay display = RueDisplay.Get(player.ReferenceHub);
            string offset = x == 0f ? string.Empty :
                $"<indent={x.ToString(CultureInfo.InvariantCulture)}>";
            display.Show(tag, new BasicElement(y, $"<align={alignment}>{offset}{text}"));
            displays[player] = (display, text);
        }

        public void Remove(Player player)
        {
            if (player == null || !displays.TryGetValue(player, out var entry))
                return;

            displays.Remove(player);
            entry.Display.Remove(tag);
        }

        public void Clear()
        {
            foreach (var entry in displays.Values)
                entry.Display.Remove(tag);
            displays.Clear();
        }
    }
}

using System;
using System.Collections.Generic;
using CMZLoader;
using DNA.CastleMinerZ.Inventory;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Lets a band of light run over the icons of awakened items every few seconds, by changing the picture of the item.
    /// It finds the items by their icon, so all that they need is Art.PaintShining.</summary>
    public static class Shimmer
    {
        const double FrameSeconds = 0.07, RoundSeconds = 3.2;

        static readonly Dictionary<Texture2D, Texture2D[]> Pictures = new Dictionary<Texture2D, Texture2D[]>();
        static List<KeyValuePair<CustomItemClass, Texture2D[]>> _items;
        static int _shown;

        internal static void Add(Texture2D icon, Texture2D[] frames) { Pictures[icon] = frames; }

        /// <summary>The picture for a moment: 0 most of the time, then each of the others once.</summary>
        internal static int FrameAt(double seconds, int frames)
        {
            int frame = (int)(seconds % RoundSeconds / FrameSeconds) + 1;
            return frame < frames ? frame : 0;
        }

        /// <summary>Called every frame. It starts by itself after all mods have made their items.</summary>
        internal static void Update(GameTime time)
        {
            if (_items == null)
            {
                _items = new List<KeyValuePair<CustomItemClass, Texture2D[]>>();
                for (int id = 1000; id < 2000; id++)
                {
                    CustomItemClass item = InventoryItem.GetClass((InventoryItemIDs)id) as CustomItemClass;
                    Texture2D[] frames;
                    if (item != null && item.Icon != null && Pictures.TryGetValue(item.Icon, out frames)) _items.Add(new KeyValuePair<CustomItemClass, Texture2D[]>(item, frames));
                }
            }
            int now = FrameAt(time.TotalGameTime.TotalSeconds, IconPainter.ShimmerFrames);
            if (now == _shown) return;
            _shown = now;
            for (int i = 0; i < _items.Count; i++) _items[i].Key.Icon = _items[i].Value[now];
        }
    }
}

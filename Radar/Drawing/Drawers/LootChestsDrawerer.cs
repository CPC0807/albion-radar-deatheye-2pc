using VRise.Settings;
using VRise.Radar.Drawing;
using VRise.Radar.Drawing.OverlaySettings;
using VRise.Radar.Utility;
using System.Numerics;
using GameOverlay.Drawing;
using System;
using System.Threading.Tasks;
using System.Linq;
using VRise.Radar.GameObjects.LootChests;
using VRise.Radar.GameObjects.LocalPlayer;
using VRise.Tools;
using System.IO;

namespace VRise.Radar.Drawers
{
    public class LootChestsDrawerer : IDrawerer
    {
        private readonly ConfigHandler configHandler = ConfigHandler.Source;
        private readonly RadarOverlayBrushesDictionary brushesDictionary;
        private readonly Graphics gfx;

        private readonly LocalPlayerHandler localPlayerHandler;
        private readonly LootChestsHandler worldChestHandler;

        // Loot bag icon: the bag item icon from ITEMS\, loaded on first use; null draws a plain dot.
        private Image lootBagImage;
        private bool lootBagImageTried;

        public LootChestsDrawerer(Graphics gfx, RadarOverlayBrushesDictionary brushesDictionary, LocalPlayerHandler localPlayerHandler, LootChestsHandler worldChestHandler)
        {
            this.gfx = gfx;
            this.brushesDictionary = brushesDictionary;

            this.localPlayerHandler = localPlayerHandler;
            this.worldChestHandler = worldChestHandler;
        }

        public async Task DrawAsync()
        {
            if (Convert.ToBoolean(configHandler.config.HiddenTreasures[2]))
            {
                lock (worldChestHandler.lootChestsList)
                {
                    foreach (LootChest d in worldChestHandler.lootChestsList.Values)
                    {
                        Vector2 pos = RadarSmoothing.Relative(SmoothKind.LootChest, d.Id, d.Position - localPlayerHandler.localPlayer.Position).Rotate();

                        gfx.DrawIconDot(brushesDictionary._chargesColors[d.Charge], brushesDictionary._mobsImages["CHEST"], pos, Convert.ToSingle(configHandler.config.HiddenTreasures[1]));
                    }
                }
            }

            if (configHandler.config.ShowLootBags)
            {
                float size = Convert.ToSingle(configHandler.config.HiddenTreasures[1]);
                Image bag = GetLootBagImage();

                lock (worldChestHandler.lootBagsList)
                {
                    foreach (LootBag b in worldChestHandler.lootBagsList.Values)
                    {
                        Vector2 pos = RadarSmoothing.Relative(SmoothKind.LootChest, b.Id, b.Position - localPlayerHandler.localPlayer.Position).Rotate();

                        if (bag != null)
                            gfx.DrawIconDot(brushesDictionary._brushes["Yellow"], bag, pos, size);
                        else
                            gfx.FillEllipse(brushesDictionary._brushes["Yellow"], pos.X, pos.Y, size / 2f, size / 2f);
                    }
                }
            }
        }

        private Image GetLootBagImage()
        {
            if (lootBagImageTried)
                return lootBagImage;
            lootBagImageTried = true;

            string path = Pathfinder.mainFolder + "\\ITEMS\\T4_BAG.png";
            try
            {
                if (File.Exists(path))
                    lootBagImage = gfx.CreateImage(path);
            }
            catch (Exception e)
            {
                ParseErrorLogger.Log("LootChestsDrawerer.GetLootBagImage " + path, e);
            }
            return lootBagImage;
        }
    }
}

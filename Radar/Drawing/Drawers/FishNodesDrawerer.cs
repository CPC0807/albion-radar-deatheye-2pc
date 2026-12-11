using VRise.Settings;
using VRise.Radar.Drawing;
using VRise.Radar.Drawing.OverlaySettings;
using VRise.Radar.Utility;
using GameOverlay.Drawing;
using System;
using System.Numerics;
using System.Threading.Tasks;
using VRise.Radar.GameObjects.FishNodes;
using VRise.Radar.GameObjects.LocalPlayer;

namespace VRise.Radar.Drawers
{
    public class FishNodesDrawerer : IDrawerer
    {
        private readonly ConfigHandler configHandler = ConfigHandler.Source;
        
        private readonly RadarOverlayBrushesDictionary brushesDictionary;
        private readonly Graphics gfx;

        private readonly LocalPlayerHandler localPlayerHandler;
        private readonly FishNodesHandler fishNodesHandler;

        public FishNodesDrawerer(Graphics gfx, RadarOverlayBrushesDictionary brushesDictionary, LocalPlayerHandler localPlayerHandler, FishNodesHandler fishNodesHandler)
        {
            this.gfx = gfx;
            this.brushesDictionary = brushesDictionary;

            this.localPlayerHandler = localPlayerHandler;
            this.fishNodesHandler = fishNodesHandler;
        }

        public async Task DrawAsync()
        {
            if (Convert.ToBoolean(configHandler.config.FishNodes[0]))
            {
                lock (fishNodesHandler.fishNodesList)
                {
                    foreach (FishNode d in fishNodesHandler.fishNodesList.Values)
                    {
                        Vector2 pos = RadarSmoothing.Relative(SmoothKind.FishNode, d.Id, d.Position - localPlayerHandler.localPlayer.Position).Rotate();

                        if (d.Size >= 1 && d.Size <= 5)
                        {
                            gfx.DrawDotWithStringIcon(brushesDictionary._resourcesColors[8], brushesDictionary._resourcesHightlights[8], brushesDictionary._brushes["Black"], pos, brushesDictionary._fonts["Icon"], "M", Convert.ToSingle(configHandler.config.FishNodes[1]));
                            Additions.DrawTextCentered(gfx, brushesDictionary._fonts["Main"], brushesDictionary._resourcesColors[8], pos.X, pos.Y + Convert.ToSingle(configHandler.config.FishNodes[1]) / 2 + 1.5f, d.Size.ToString());
                        }
                    }
                }
            }
        }
    }
}

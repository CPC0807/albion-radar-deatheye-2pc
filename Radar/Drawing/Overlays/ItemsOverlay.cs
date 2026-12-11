using VRise.Radar.Utility;
using VRise.Radar.GameObjects.Players;
using VRise.Radar.GameObjects.LocalPlayer;
using System.Threading.Tasks;
using VRise.Radar.Drawers;
using VRise.Radar.OverlaySettings;

namespace VRise.Radar.Drawing.Overlays
{
    public class ItemsOverlay : Overlay
    {
        private readonly LocalPlayerHandler localPlayerHandler;
        private readonly PlayersHandler playersHandler;
        private readonly PartyHandler partyHandler;

        private readonly ItemsOverlaySettings overlaySettings;
        private readonly ItemsOverlayBrushesDictionary itemsOverlayBrushesDictionary;

        private readonly IDrawerer itemsDrawerer;

        public ItemsOverlay(LocalPlayerHandler localPlayerHandler, PlayersHandler playersHandler, PartyHandler partyHandler)
        {
            FPS = 20;
            IsTopmost = true;
            IsTransparent = true;
            IsVisible = true;
            Width = 1;
            Height = 1;
            X = 0;
            Y = 0;

            this.overlaySettings = new ItemsOverlaySettings(this);
            this.localPlayerHandler = localPlayerHandler;
            this.playersHandler = playersHandler;
            this.partyHandler = partyHandler;

            itemsOverlayBrushesDictionary = new ItemsOverlayBrushesDictionary(Graphics);
            itemsDrawerer = new ItemsDrawerer(Graphics, itemsOverlayBrushesDictionary, this.localPlayerHandler, this.playersHandler, this.partyHandler);
        }

        protected override async Task InitGraphics()
        {
            await itemsOverlayBrushesDictionary.Init();
        }

        protected override async Task DrawAsync()
        {
            if (localPlayerHandler.localPlayer.CurrentCluster.ClusterColor > ClusterColor.City)
            {
                await overlaySettings.PrepareDraw();
                await itemsDrawerer.DrawAsync();
                await overlaySettings.EndDraw();
            }
        }
    }
}

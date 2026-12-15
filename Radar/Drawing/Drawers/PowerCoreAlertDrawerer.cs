using GameOverlay.Drawing;
using System;
using System.Threading.Tasks;
using VRise.Radar.GameObjects.PowerCores;
using VRise.Radar.Utility;
using VRise.Settings;

namespace VRise.Radar.Drawers
{
    /// <summary>
    /// Power core banner at the top of the radar (the latest alert). The countdown of each core is
    /// drawn on the radar by PowerCoreMarkersDrawerer. Drawn after the radar transform ends, so it
    /// uses screen pixels and its own font instead of the zoomed radar font.
    /// </summary>
    public class PowerCoreAlertDrawerer : IDrawerer
    {
        private readonly Graphics gfx;
        private Font font;
        private SolidBrush background, text, border;

        public PowerCoreAlertDrawerer(Graphics gfx)
        {
            this.gfx = gfx;
        }

        public async Task DrawAsync()
        {
            if (!ConfigHandler.Source.config.PowerCoreAlert)
                return;

            DateTime now = DateTime.UtcNow;
            string message = PowerCoreAlerts.BannerText(now);
            if (message == null)
                return;

            if (font == null)
            {
                font = gfx.CreateFont("Segoe UI", 15, true);
                background = gfx.CreateSolidBrush(20, 20, 20, 220);
                text = gfx.CreateSolidBrush(255, 214, 64);
                border = gfx.CreateSolidBrush(255, 214, 64);
            }

            var size = gfx.MeasureString(font, message);
            float x = Math.Max(4, (gfx.Width - size.X) / 2f - 10);
            float y = 6;
            float w = size.X + 20, h = size.Y + 10;

            gfx.FillRoundedRectangle(background, x, y, x + w, y + h, 6);
            // Blink the border twice a second so the banner catches the eye.
            if (now.Millisecond < 500)
                gfx.DrawRoundedRectangle(border, x, y, x + w, y + h, 6, 2);
            gfx.DrawText(font, text, x + 10, y + 5, message);
        }
    }
}

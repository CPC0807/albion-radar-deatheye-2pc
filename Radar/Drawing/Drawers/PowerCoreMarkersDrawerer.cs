using GameOverlay.Drawing;
using System;
using System.Numerics;
using System.Threading.Tasks;
using VRise.Radar.Drawing.OverlaySettings;
using VRise.Radar.GameObjects.LocalPlayer;
using VRise.Radar.GameObjects.PowerCores;
using VRise.Radar.Utility;
using VRise.Settings;

namespace VRise.Radar.Drawers
{
    /// <summary>
    /// Power cores of the zone map on the radar, with the unlock countdown under the dot. A core past
    /// the radar edge is drawn on the edge in its direction, so a far core still shows where to go.
    /// Drawn inside the radar transform (radar units).
    /// </summary>
    public class PowerCoreMarkersDrawerer : IDrawerer
    {
        private readonly Graphics gfx;
        private readonly RadarOverlayBrushesDictionary brushesDictionary;
        private readonly LocalPlayerHandler localPlayerHandler;
        private SolidBrush fill, edge;

        public PowerCoreMarkersDrawerer(Graphics gfx, RadarOverlayBrushesDictionary brushesDictionary, LocalPlayerHandler localPlayerHandler)
        {
            this.gfx = gfx;
            this.brushesDictionary = brushesDictionary;
            this.localPlayerHandler = localPlayerHandler;
        }

        public async Task DrawAsync()
        {
            var config = ConfigHandler.Source.config;
            if (!config.PowerCoreAlert)
                return;

            DateTime now = DateTime.UtcNow;
            var cores = PowerCoreMarkers.Current(now);
            if (cores.Count == 0)
                return;

            if (fill == null)
            {
                fill = gfx.CreateSolidBrush(255, 214, 64);
                edge = gfx.CreateSolidBrush(40, 20, 0);
            }

            float zoom = Math.Max(0.1f, (float)config.Zoom);
            float edgeRadius = Math.Min(config.Width, config.Height) / 2f / zoom - 8f;

            foreach (PowerCoreMarker core in cores)
            {
                Vector2 pos = (core.Position - localPlayerHandler.localPlayer.Position).Rotate();
                bool clamped = false;
                if (edgeRadius > 0 && pos.Length() > edgeRadius)
                {
                    pos = Vector2.Normalize(pos) * edgeRadius;
                    clamped = true;
                }

                float r = clamped ? 2.5f : 3.5f;
                gfx.FillEllipse(fill, pos.X, pos.Y, r, r);
                gfx.DrawEllipse(edge, pos.X, pos.Y, r, r, 0.8f);
                gfx.DrawTextCentered(brushesDictionary._fonts["Main"], fill, pos.X, pos.Y + r + 1f, PowerCoreMarkers.Countdown(core, now));
            }
        }
    }
}

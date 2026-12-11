using GameOverlay.Drawing;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using VRise.Radar.Drawing;
using VRise.Radar.Utility;
using VRise.Radar.GameObjects.LocalPlayer;
using VRise.Settings;
using VRise.Tools;

namespace VRise.Radar.Drawers
{
    /// <summary>
    /// Draws the current zone's map image under the radar (config MapUnderRadar / MapOpacity).
    ///
    /// Images (Maps\*.webp) and per-zone placement (jsons/map_bounds.json: image name, centre, edge
    /// length) come from OpenRadar (web/images/Maps, web/ao-bin-dumps/zones.json bounds,
    /// ZonesDatabase.js getMapImageName / getMapAssetExtent / getMapAssetCenter).
    ///
    /// Placement, derived from OpenRadar's MapsDrawing.js + DrawingUtils.transformPoint: image
    /// column u maps to world X and row v (top = 0) to world Y, the image covering
    /// [c - e/2, c + e/2] on both axes. OpenRadar keeps the raw [x, y] order; this project swaps it
    /// (Additions.fromFArray: B.X = y, B.Y = x), so here column u follows B.Y and row v follows B.X.
    /// The image is then pushed through the same "relative to local player, Rotate(), zoom about the
    /// overlay centre" chain the entity drawers use, as one affine matrix.
    /// </summary>
    public class MapDrawerer : IDrawerer
    {
        private sealed class MapBounds
        {
            [JsonProperty("img")] public string Image { get; set; }
            [JsonProperty("cx")] public float CenterX { get; set; }
            [JsonProperty("cy")] public float CenterY { get; set; }
            [JsonProperty("e")] public float Extent { get; set; }
        }

        private const double Angle = -45 * Math.PI / 180; // same as Additions.Rotate

        private readonly Graphics gfx;
        private readonly LocalPlayerHandler localPlayerHandler;
        private readonly ConfigHandler configHandler = ConfigHandler.Source;
        private readonly Dictionary<string, MapBounds> bounds;

        private string loadedImageName;
        private Image loadedImage;
        private readonly HashSet<string> failedImages = new HashSet<string>();

        public MapDrawerer(Graphics gfx, LocalPlayerHandler localPlayerHandler)
        {
            this.gfx = gfx;
            this.localPlayerHandler = localPlayerHandler;
            bounds = LoadBounds();
        }

        private static Dictionary<string, MapBounds> LoadBounds()
        {
            try
            {
                string path = Path.Combine(Pathfinder.mainFolder, "jsons", "map_bounds.json");
                return JsonConvert.DeserializeObject<Dictionary<string, MapBounds>>(File.ReadAllText(path))
                       ?? new Dictionary<string, MapBounds>();
            }
            catch (Exception ex)
            {
                ParseErrorLogger.Log("MapDrawerer.LoadBounds", ex);
                return new Dictionary<string, MapBounds>();
            }
        }

        // Same lookup order as OpenRadar ZonesDatabase.getZone (exact, then the part before '-'),
        // plus B's own "0399" -> "TNL-399" rule (LocalPlayerHandler.ResolveClusterKey).
        private MapBounds Lookup(string clusterId)
        {
            if (string.IsNullOrEmpty(clusterId) || clusterId.StartsWith("@")) return null; // Mists: no image
            if (bounds.TryGetValue(clusterId, out var b)) return b;
            if (clusterId.All(char.IsDigit) && int.TryParse(clusterId, out int n) && bounds.TryGetValue("TNL-" + n, out b)) return b;
            int dash = clusterId.IndexOf('-');
            if (dash > 0 && bounds.TryGetValue(clusterId.Substring(0, dash), out b)) return b;
            return null;
        }

        public async Task DrawAsync()
        {
            if (!configHandler.config.MapUnderRadar || configHandler.config.MapOpacity <= 0)
                return;

            string clusterId;
            Vector2 local;
            lock (localPlayerHandler.localPlayer)
            {
                clusterId = localPlayerHandler.localPlayer.CurrentCluster?.Id;
                local = localPlayerHandler.localPlayer.Position;
            }

            var map = Lookup(clusterId);
            if (map == null) return;

            var image = GetImage(map.Image);
            if (image == null) return;

            float zoom = (float)configHandler.config.Zoom;
            var matrix = BuildMatrix(map, image.Width, image.Height, local, zoom,
                configHandler.config.Width / 2f, configHandler.config.Height / 2f);

            gfx.TransformStart(matrix);
            gfx.DrawImage(image, Rectangle.Create(0, 0, image.Width, image.Height),
                Math.Max(0, Math.Min(100, configHandler.config.MapOpacity)) / 100f, true);
            // Back to the radar transform set by RadarOverlaySettings.PrepareDraw.
            gfx.TransformStart(TransformationMatrix.Transformation(zoom, zoom, 0.0f,
                configHandler.config.Width / 2, configHandler.config.Height / 2));
        }

        /// <summary>Image pixel (u, v) -> overlay screen point. Public for tests.</summary>
        public static TransformationMatrix BuildMatrixForTest(float cx, float cy, float extent, float imgW, float imgH,
            Vector2 local, float zoom, float screenCx, float screenCy) =>
            BuildMatrix(new MapBounds { CenterX = cx, CenterY = cy, Extent = extent }, imgW, imgH, local, zoom, screenCx, screenCy);

        private static TransformationMatrix BuildMatrix(MapBounds map, float imgW, float imgH, Vector2 local,
            float zoom, float screenCx, float screenCy)
        {
            float e = map.Extent;
            // World (B coords) of the image's top-left pixel: row -> B.X (centre cy), column -> B.Y (centre cx).
            var origin = new Vector2(map.CenterY - e / 2, map.CenterX - e / 2);
            var rel = RadarSmoothing.Relative(SmoothKind.Map, 0, origin - local);

            Vector2 Rot(Vector2 v) => new Vector2(
                (float)(v.X * Math.Cos(Angle) - v.Y * Math.Sin(Angle)),
                (float)(v.X * Math.Sin(Angle) + v.Y * Math.Cos(Angle)));

            Vector2 du = Rot(new Vector2(0, e / imgW)) * zoom; // one pixel right
            Vector2 dv = Rot(new Vector2(e / imgH, 0)) * zoom; // one pixel down
            Vector2 o = Rot(rel) * zoom + new Vector2(screenCx, screenCy);

            // Direct2D row-vector convention: (u, v) -> (u*M11 + v*M21 + M31, u*M12 + v*M22 + M32)
            return new TransformationMatrix(du.X, du.Y, dv.X, dv.Y, o.X, o.Y);
        }

        private Image GetImage(string name)
        {
            if (name == loadedImageName) return loadedImage;
            if (failedImages.Contains(name)) return null;

            loadedImage?.Dispose();
            loadedImage = null;
            loadedImageName = null;

            string dir = Path.Combine(Pathfinder.mainFolder, "Maps");
            string path = new[] { ".png", ".webp" }.Select(ext => Path.Combine(dir, name + ext)).FirstOrDefault(File.Exists);
            if (path == null)
            {
                failedImages.Add(name);
                return null;
            }

            try
            {
                loadedImage = gfx.CreateImage(path);
                loadedImageName = name;
                return loadedImage;
            }
            catch (Exception ex)
            {
                // .webp needs the Windows WebP codec (WIC). Converting the file to .png also works.
                failedImages.Add(name);
                ParseErrorLogger.Log("MapDrawerer.GetImage " + path, ex);
                return null;
            }
        }
    }
}

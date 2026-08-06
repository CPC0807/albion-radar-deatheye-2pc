using System;
using VRise.Radar.GameObjects.GatedWisps;
using VRise.Radar.GameObjects.FishNodes;
using VRise.Radar.GameObjects.LootChests;
using VRise.Radar.GameObjects.LocalPlayer;
using VRise.Radar.GameObjects.Dungeons;
using VRise.Radar.GameObjects.Harvestables;
using VRise.Radar.GameObjects.Mobs;
using VRise.Radar.GameObjects.Players;
using VRise.Radar.Packets.Handlers;
using Albion.Network;
using System.Threading;
using VRise.Radar.Sniffer;
using VRise.Radar.Drawing.Overlays;
using System.Collections.Generic;
using Newtonsoft.Json;
using System.IO;
using VRise.Protocol.Connect.Messages.ResponseObj;
using VRise.Radar.Dependencies.Harvestable;
using VRise.Radar.Dependencies.Item;
using VRise.Radar.Dependencies.Mob;
using VRise.Radar.Utility;
using VRise.Tools;

namespace VRise.Radar
{
    public class Init
    {
        private readonly LocalPlayerHandler localPlayerHandler;
        private readonly PlayersHandler playersHandler;
        private readonly HarvestablesHandler harvestablesHandler;
        private readonly MobsHandler mobsHandler;
        private readonly DungeonsHandler dungeonsHandler;
        private readonly FishNodesHandler fishNodesHandler;
        private readonly GatedWispsHandler gatedWispsHandler;
        private readonly LootChestsHandler lootChestsHandler;

        private readonly PacketDeviceSelector packetSniffer;
        private readonly Thread globalTimer, radarOverlay, itemsOverlay, infoOverlay;

        private IPhotonReceiver photonReceiver;
        private NetworkConfig networkConfig;

        public static PacketIndexes PacketIndexes;
        public static PacketOffsets PacketOffsets;

        // 動態檢測的 Mob Offset（在初始化時自動計算）
        public static int MobTypeIdOffset { get; private set; }

        public Init()
        {
            if (!File.Exists(Path.Combine(Pathfinder.mainFolder, "ITEMS\\T1_TRASH.png")))
            {
                Diagnostics.ReportFatal("Can't find ITEMS\\T1_TRASH.png!" +
                                        "\n" +
                                        "Make sure that ITEMS folder is in the same directory as the executable and contains images of items.");
            }

            // Load network configuration
            networkConfig = NetworkConfig.Load();

            PacketIndexes = Diagnostics.DoVital(() => ReadJson<PacketIndexes>("jsons/indexes.json"),
                "Can't load json/indexes.json");
            PacketOffsets = Diagnostics.DoVital(() => ReadJson<PacketOffsets>("jsons/offsets.json"),
                "Can't load json/offsets.json");

            #region HANDLERS

            localPlayerHandler = Diagnostics.DoVital(() =>
                    new LocalPlayerHandler(ReadJson<Dictionary<string, Cluster>>("jsons/clusters.json")),
                "Can't load json/clusters.json"
            );

            playersHandler = Diagnostics.DoVital(() =>
                    new PlayersHandler(ItemData.Load("ao-bin-dumps/items.xml")),
                "Can't load ao-bin-dumps/items.xml"
            );

            harvestablesHandler = Diagnostics.DoVital(() =>
                    new HarvestablesHandler(HarvestableData.Load("ao-bin-dumps/harvestables.xml"),
                        localPlayerHandler),
                "Can't load ao-bin-dumps/harvestables.xml"
            );

            // 加載 Mob 數據並動態檢測 Offset
            List<MobInfo> mobInfos = Diagnostics.DoVital(() =>
                    MobData.Load("ao-bin-dumps/mobs.xml"),
                "Can't load ao-bin-dumps/mobs.xml"
            );

            // 執行動態 Offset 檢測，檢測失敗時直接中止，避免錯誤映射靜默污染整個 mob 流程。
            var offsetDetection = MobOffsetDetector.DetectOffset(mobInfos);
            if (!offsetDetection.Success || !offsetDetection.DetectedOffset.HasValue)
            {
                Diagnostics.ReportFatal(MobOffsetDetector.BuildFailureMessage(offsetDetection));
            }

            MobTypeIdOffset = offsetDetection.DetectedOffset.Value;

            if (!MobOffsetDetector.VerifyOffset(mobInfos, offsetDetection))
            {
                Diagnostics.ReportFatal("Mob offset verification failed after detection.\n\n" + offsetDetection.FormatSummary());
            }

            mobsHandler = new MobsHandler(mobInfos);

            dungeonsHandler = new DungeonsHandler();
            fishNodesHandler = new FishNodesHandler();
            gatedWispsHandler = new GatedWispsHandler();
            lootChestsHandler = new LootChestsHandler();

            #endregion

            #region PHOTON

            ReceiverBuilder builder = ReceiverBuilder.Create();

            // 臨時啟用調試模式來診斷今天的遊戲更新導致的封包解析問題
            builder.AddHandler(new DebugHandler());

            // 如果需要看到所有事件（會產生大量日志），取消下面註釋
            // builder.AddHandler(new DebugAllEventsHandler());
            builder.AddEventHandler(new LeaveEventHandler(playersHandler, mobsHandler, dungeonsHandler,
                fishNodesHandler, gatedWispsHandler, lootChestsHandler));
            // --- Current-cluster tracking: three sources feeding the same LocalPlayerHandler.ChangeCluster,
            // each covering a scenario the others don't (see CLUSTER_TRACKING.md for the full story):
            //   1. ChangeCluster Response (41) — real zone-server reconnects (portals/travel points).
            //      Correct new-cluster id at key 0, but doesn't fire for ordinary open-world walking.
            //   2. GetClusterMapInfo Request (197) — carries the right id when it fires, but not
            //      reliably every session; a harmless bonus, not load-bearing.
            //   3. ClientPerformanceStats Request (299) — the one that actually fires on every
            //      ordinary zone-to-zone walk. Reports the cluster the player just LEFT (not the
            //      destination), so the displayed name trails one transition behind — a known,
            //      accepted limitation, not a bug to chase further without a client-side proxy.
            builder.AddResponseHandler(new ChangeClusterEventHandler(localPlayerHandler, playersHandler,
                harvestablesHandler, mobsHandler, dungeonsHandler, fishNodesHandler, gatedWispsHandler,
                lootChestsHandler));
            builder.AddRequestHandler(new GetClusterMapInfoRequestHandler(localPlayerHandler, playersHandler,
                harvestablesHandler, mobsHandler, dungeonsHandler, fishNodesHandler, gatedWispsHandler,
                lootChestsHandler));
            builder.AddRequestHandler(new ClientPerformanceStatsRequestHandler(localPlayerHandler, playersHandler,
                harvestablesHandler, mobsHandler, dungeonsHandler, fishNodesHandler, gatedWispsHandler,
                lootChestsHandler));
            builder.AddResponseHandler(new JoinResponseOperationHandler(localPlayerHandler, playersHandler,
                harvestablesHandler, mobsHandler, dungeonsHandler, fishNodesHandler, gatedWispsHandler,
                lootChestsHandler));
            builder.AddRequestHandler(new MoveRequestOperationHandler(localPlayerHandler, harvestablesHandler));
            builder.AddEventHandler(new MistsPlayerJoinedInfoEventHandler(localPlayerHandler));
            builder.AddEventHandler(new LoadClusterObjectsEventHandler(localPlayerHandler));
            builder.AddEventHandler(new NewCharacterEventHandler(playersHandler, localPlayerHandler));
            builder.AddEventHandler(new MountedEventHandler(playersHandler));
            builder.AddEventHandler(new ChangeFlaggingFinishedEventHandler(localPlayerHandler, playersHandler));
            builder.AddEventHandler(new CharacterEquipmentChangedEventHandler(playersHandler));
            builder.AddEventHandler(new MoveEventHandler(playersHandler, mobsHandler));
            builder.AddEventHandler(new HealthUpdateEventHandler(playersHandler, mobsHandler));
            builder.AddEventHandler(new RegenerationChangedEventHandler(playersHandler)); //Разобраться с этим дерьмом
            builder.AddEventHandler(new NewHarvestableEventHandler(harvestablesHandler));
            builder.AddEventHandler(new NewHarvestablesListEventHandler(harvestablesHandler));
            builder.AddEventHandler(new HarvestableChangeStateEventHandler(harvestablesHandler));
            builder.AddEventHandler(new MobChangeStateEventHandler(mobsHandler));
            builder.AddEventHandler(new NewMobEventHandler(mobsHandler));
            builder.AddEventHandler(new NewFishingZoneEventHandler(fishNodesHandler));
            builder.AddEventHandler(new NewDungeonEventHandler(dungeonsHandler));
            builder.AddEventHandler(new NewGatedWispEventHandler(gatedWispsHandler));
            builder.AddEventHandler(new WispGateOpenedEventHandler(gatedWispsHandler));
            builder.AddEventHandler(new NewLootChestEventHandler(lootChestsHandler));
            builder.AddEventHandler(new KeySyncEventHandler(playersHandler));

            photonReceiver = builder.Build();

            Console.WriteLine("[Init] Protocol 18 enabled - using direct handler invocation");

            #endregion

       

            #region THREADS

            // Initialize packet capture with configurable game port
            Console.WriteLine($"[Init] Starting packet capture on game port {networkConfig.GamePort}");
            Console.WriteLine("[Init] No Cryptonite needed! No hosts file modification needed!");
            packetSniffer = new PacketDeviceSelector(photonReceiver, networkConfig.GamePort);

            globalTimer = new Thread(() => new GlobalTimer(localPlayerHandler, playersHandler, mobsHandler).Start());

            radarOverlay = new Thread(() =>
            {
                GameOverlay.TimerService.EnableHighPrecisionTimers();

                using (RadarOverlay overlay = new RadarOverlay(localPlayerHandler, playersHandler, harvestablesHandler,
                           mobsHandler, dungeonsHandler, fishNodesHandler, gatedWispsHandler, lootChestsHandler))
                {
                    overlay.Create();
                    overlay.Join();
                }
            });

            itemsOverlay = new Thread(() =>
            {
                GameOverlay.TimerService.EnableHighPrecisionTimers();

                using (ItemsOverlay overlay = new ItemsOverlay(localPlayerHandler, playersHandler))
                {
                    overlay.Create();
                    overlay.Join();
                }
            });

            infoOverlay = new Thread(() =>
            {
                GameOverlay.TimerService.EnableHighPrecisionTimers();

                using (InfoOverlay overlay = new InfoOverlay(localPlayerHandler))
                {
                    overlay.Create();
                    overlay.Join();
                }
            });

            #endregion
        }

        public void Start()
        {
            // Start packet capture
            packetSniffer.Start();

            // globalTimer.Start(); // 暫時停用計時器
            radarOverlay.Start();
            itemsOverlay.Start();
            infoOverlay.Start();
        }

        private T ReadJson<T>(string file)
        {
            return JsonConvert.DeserializeObject<T>(File.ReadAllText(file));
        }
    }
}

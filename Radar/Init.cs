using System;
using VRise.Radar.GameObjects.GatedWisps;
using VRise.Radar.GameObjects.FishNodes;
using VRise.Radar.GameObjects.LootChests;
using VRise.Radar.GameObjects.LocalPlayer;
using VRise.Radar.GameObjects.Dungeons;
using VRise.Radar.GameObjects.Harvestables;
using VRise.Radar.GameObjects.Mobs;
using VRise.Radar.GameObjects.Players;
using VRise.Radar.GameObjects.PowerCores;
using VRise.Radar.Packets.Handlers;
using VRise.Network;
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
        private readonly PartyHandler partyHandler;
        private readonly HarvestablesHandler harvestablesHandler;
        private readonly MobsHandler mobsHandler;
        private readonly DungeonsHandler dungeonsHandler;
        private readonly FishNodesHandler fishNodesHandler;
        private readonly GatedWispsHandler gatedWispsHandler;
        private readonly LootChestsHandler lootChestsHandler;

        private readonly PacketDeviceSelector packetSniffer;
        private readonly Thread globalTimer, radarOverlay, itemsOverlay, infoOverlay;
        private readonly StaleEntityCleaner staleEntityCleaner;

        private IPacketDispatcher photonReceiver;
        private NetworkConfig networkConfig;

        public static PacketIndexes PacketIndexes;
        public static PacketOffsets PacketOffsets;

        // Server mob typeId = index of the mob in ao-bin-dumps/mobs.xml + 16. Constant: when SBI
        // inserts mobs, the server ids and the XML indexes move together. Same rule as OpenRadar
        // (web/scripts/data/MobsDatabase.js OFFSET = 16), which cross-checked it against 6469
        // captured NewMob events with zero outliers (docs/technical/DEATHEYE_ANALYSIS.md).
        public const int MobTypeIdOffset = 16;

        public static int ResolveMobTypeId(int rawTypeId) => rawTypeId - MobTypeIdOffset;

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

            partyHandler = new PartyHandler();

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

            mobsHandler = new MobsHandler(mobInfos);

            dungeonsHandler = new DungeonsHandler();
            fishNodesHandler = new FishNodesHandler();
            gatedWispsHandler = new GatedWispsHandler();
            lootChestsHandler = new LootChestsHandler();

            #endregion

            #region PHOTON

            ReceiverBuilder builder = ReceiverBuilder.Create();

            // DebugHandler 不再常駐：它的記錄檔已被註解掉，只會對每個未處理的事件碼印出
            // 「eventLogFile is NULL」。未見過的事件碼與參數型別已由 PhotonParser.FirstSeen 寫入
            // parse_errors.log。需要時取消下面註解。
            // builder.AddHandler(new DebugHandler());

            // 如果需要看到所有事件（會產生大量日志），取消下面註釋
            // builder.AddHandler(new DebugAllEventsHandler());
            builder.AddEventHandler(new LeaveEventHandler(playersHandler, mobsHandler, dungeonsHandler,
                fishNodesHandler, gatedWispsHandler, lootChestsHandler, harvestablesHandler));
            // --- Current-cluster tracking: a hybrid of OpenRadar's design
            // (github.com/Nouuu/Albion-Online-OpenRadar's web/scripts/core/EventRouter.js) and
            // this project's own live-capture findings (see CLUSTER_TRACKING.md for the full
            // story, including why a pure Join/ChangeCluster-only version regressed the map
            // name to "Unknown" in practice).
            //   AUTHORITATIVE sources — carry the correct DESTINATION cluster id with no lag,
            //   applied immediately and start a short "grace window" (LocalPlayerHandler,
            //   NonAuthoritativeGracePeriod):
            //     1. Join Response (2) — OpenRadar's primary source (its Parameters[8]; here
            //        JoinResponseOperation.Location, same offset).
            //     2. ChangeCluster Response (41) — OpenRadar's secondary source (Parameters[0]).
            //     3. GetClusterMapInfo Request (197) — correct id when it fires, just not every
            //        session; OpenRadar doesn't use it, kept here as a bonus authoritative hit.
            //   NON-AUTHORITATIVE fallback:
            //     4. ClientPerformanceStats Request (299) — fires reliably on every ordinary
            //        zone crossing, but reports the cluster the player just LEFT, one transition
            //        behind. OpenRadar doesn't use it at all; this project keeps it as a fallback
            //        (passing isAuthoritative: false) because 1–3 alone weren't firing reliably
            //        enough here to avoid getting stuck on "Unknown". The grace window stops it
            //        from overwriting a just-confirmed correct id from 1–3.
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
            if (PacketIndexes.FishingFinished > 0)
                builder.AddEventHandler(new FishingFinishedEventHandler(fishNodesHandler));
            if (PacketIndexes.MistsUseStaticEntrance > 0)
                builder.AddRequestHandler(new MistsUseStaticEntranceRequestHandler(localPlayerHandler));
            builder.AddEventHandler(new LoadClusterObjectsEventHandler(localPlayerHandler));
            builder.AddEventHandler(new NewCharacterEventHandler(playersHandler, localPlayerHandler));
            builder.AddEventHandler(new MountedEventHandler(playersHandler));
            builder.AddEventHandler(new ChangeFlaggingFinishedEventHandler(localPlayerHandler, playersHandler));
            builder.AddEventHandler(new CharacterEquipmentChangedEventHandler(playersHandler));
            builder.AddEventHandler(new MoveEventHandler(playersHandler, mobsHandler));
            builder.AddEventHandler(new HealthUpdateEventHandler(playersHandler, mobsHandler));
            if (PacketIndexes.HealthUpdates > 0)
                builder.AddEventHandler(new HealthUpdatesEventHandler(playersHandler, mobsHandler));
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
            if (PacketIndexes.NewLoot > 0)
                builder.AddEventHandler(new NewLootEventHandler(lootChestsHandler));
            if (PacketIndexes.LootChestOpened > 0)
                builder.AddEventHandler(new LootChestOpenedEventHandler(lootChestsHandler));
            if (PacketIndexes.UpdateLootChest > 0)
                builder.AddEventHandler(new UpdateLootChestEventHandler());
            // Power cores (Roads of Avalon): 486 is shared by every carriable (Depths souls, keys, ...);
            // only HIDEOUT_OPENWORLD / HIDEOUT_TUNNEL cores alert. 487-491 are only logged for now.
            PowerCoreAlerts.LoadCarriables("ao-bin-dumps/carriables.xml");
            if (PacketIndexes.NewPowerCrystalObject > 0)
                builder.AddEventHandler(new PowerCrystalEventHandler(PacketIndexes.NewPowerCrystalObject, "NewPowerCrystalObject", true));
            if (PacketIndexes.MinimapCrystalPositionMarker > 0)
                builder.AddEventHandler(new PowerCrystalEventHandler(PacketIndexes.MinimapCrystalPositionMarker, "MinimapCrystalPositionMarker", false));
            if (PacketIndexes.CarryPowerCrystalUpdate > 0)
                builder.AddEventHandler(new PowerCrystalEventHandler(PacketIndexes.CarryPowerCrystalUpdate, "CarryPowerCrystalUpdate", false));
            if (PacketIndexes.PickupPowerCrystalStart > 0)
                builder.AddEventHandler(new PowerCrystalEventHandler(PacketIndexes.PickupPowerCrystalStart, "PickupPowerCrystalStart", false));
            if (PacketIndexes.PickupPowerCrystalCancel > 0)
                builder.AddEventHandler(new PowerCrystalEventHandler(PacketIndexes.PickupPowerCrystalCancel, "PickupPowerCrystalCancel", false));
            if (PacketIndexes.PickupPowerCrystalFinished > 0)
                builder.AddEventHandler(new PowerCrystalEventHandler(PacketIndexes.PickupPowerCrystalFinished, "PickupPowerCrystalFinished", false));
            // 284: the zone map's points, with power cores and their unlock time (far cores too).
            PowerCoreMarkers.CurrentCluster = () => localPlayerHandler.localPlayer?.CurrentCluster?.Id;
            PowerCoreMarkers.StartTimer();
            if (PacketIndexes.LocalTreasuresUpdate > 0)
                builder.AddEventHandler(new LocalTreasuresUpdateEventHandler(localPlayerHandler));
            // 285: chest spawn points of the zone; logged to see whether it tells opened chests apart.
            if (PacketIndexes.LootChestSpawnpointsUpdate > 0)
                builder.AddEventHandler(new LogOnlyEventHandler(PacketIndexes.LootChestSpawnpointsUpdate, "ChestSpawnpoints", 40));
            builder.AddEventHandler(new KeySyncEventHandler(playersHandler));
            // Party (group) tracking — used only to hide teammates' equipment list in
            // ItemsDrawerer, their radar dot still shows as normal. Event codes per
            // github.com/Nouuu/Albion-Online-OpenRadar's eventcodes package; offsets not yet
            // live-capture-verified, see PartyPlayerJoinedEvent.cs.
            builder.AddEventHandler(new PartyPlayerJoinedEventHandler(partyHandler));
            builder.AddEventHandler(new PartyPlayerLeftEventHandler(partyHandler));

            photonReceiver = builder.Build();

            Console.WriteLine("[Init] Protocol 18 enabled - using direct handler invocation");

            #endregion

       

            #region THREADS

            // Initialize packet capture with configurable game port
            Console.WriteLine($"[Init] Starting packet capture on game port {networkConfig.GamePort}");
            Console.WriteLine("[Init] No Cryptonite needed! No hosts file modification needed!");
            packetSniffer = new PacketDeviceSelector(photonReceiver, networkConfig);

            globalTimer = new Thread(() => new GlobalTimer(localPlayerHandler, playersHandler, mobsHandler).Start());

            // Independent of GlobalTimer (still disabled): only removes ghosts, never moves anything.
            staleEntityCleaner = new StaleEntityCleaner(localPlayerHandler, playersHandler, mobsHandler,
                dungeonsHandler, fishNodesHandler, gatedWispsHandler, lootChestsHandler);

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

                using (ItemsOverlay overlay = new ItemsOverlay(localPlayerHandler, playersHandler, partyHandler))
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
            staleEntityCleaner.Start();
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

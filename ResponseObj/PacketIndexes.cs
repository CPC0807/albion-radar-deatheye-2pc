namespace VRise.Protocol.Connect.Messages.ResponseObj
{
    public class PacketIndexes
    {
        public int Leave { get; set; }
        public int JoinResponse { get; set; }
        public int Move { get; set; }
        public int HealthUpdateEvent { get; set; }
        public int MoveRequest { get; set; }
        public int NewCharacter { get; set; }
        public int ChangeCluster { get; set; }
        public int GetClusterMapInfo { get; set; }
        public int ClientPerformanceStats { get; set; }
        public int NewHarvestableList { get; set; }
        public int NewHarvestableObject { get; set; }
        public int HarvestableChangeState { get; set; }
        public int MobChangeState { get; set; }
        public int CharacterEquipmentChanged { get; set; }
        public int RegenerationHealthChangedEvent { get; set; }
        public int NewMobEvent { get; set; }
        public int Mounted { get; set; }
        public int LoadClusterObjects { get; set; }
        public int NewDungeonExit { get; set; }
        public int NewFishingZoneObject { get; set; }
        public int ChangeFlaggingFinished { get; set; }
        public int NewLootChest { get; set; }
        public int MistsPlayerJoinedInfo { get; set; }
        public int NewWispGate { get; set; }
        public int WispGateOpened { get; set; }
        public int KeySync { get; set; }
        public int PartyPlayerJoined { get; set; }
        public int PartyPlayerLeft { get; set; }
        public int MistsUseStaticEntrance { get; set; }
        public int FishingFinished { get; set; }
        public int HealthUpdates { get; set; }
        public int NewLoot { get; set; }
        public int LootChestOpened { get; set; }
        public int UpdateLootChest { get; set; }
        public int LocalTreasuresUpdate { get; set; }
        public int LootChestSpawnpointsUpdate { get; set; }
        public int NewPowerCrystalObject { get; set; }
        public int MinimapCrystalPositionMarker { get; set; }
        public int CarryPowerCrystalUpdate { get; set; }
        public int PickupPowerCrystalStart { get; set; }
        public int PickupPowerCrystalCancel { get; set; }
        public int PickupPowerCrystalFinished { get; set; }
    }
}

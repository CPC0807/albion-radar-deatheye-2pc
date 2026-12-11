using System.Collections.Generic;

namespace VRise.Radar.GameObjects.Players
{
    // Tracks the local player's current in-game Party (temporary group), separately from
    // Guild/Alliance. Fed by PartyPlayerJoinedEventHandler / PartyPlayerLeftEventHandler
    // (see those files — evPartyPlayerJoined/evPartyPlayerLeft, codes 232/235, per
    // github.com/Nouuu/Albion-Online-OpenRadar's internal/photon/eventcodes package).
    //
    // Used by ItemsDrawerer to hide the equipment list for teammates while still letting
    // PlayersDrawerer show their position dot on the radar as normal.
    public class PartyHandler
    {
        private readonly HashSet<int> memberIds = new HashSet<int>();

        public void Add(int id)
        {
            lock (memberIds)
            {
                memberIds.Add(id);
            }
        }

        public void Remove(int id)
        {
            lock (memberIds)
            {
                memberIds.Remove(id);
            }
        }

        public bool IsMember(int id)
        {
            lock (memberIds)
            {
                return memberIds.Contains(id);
            }
        }

        public void Clear()
        {
            lock (memberIds)
            {
                memberIds.Clear();
            }
        }
    }
}

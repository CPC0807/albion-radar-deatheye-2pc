using Albion.Network;
using System;
using System.Collections.Generic;

namespace VRise.Radar.Packets.Handlers
{
    public class MountedEvent : BaseEvent
    {
        byte[] offsets = Init.PacketOffsets.Mounted;

        public MountedEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            Id = Convert.ToInt32(parameters[offsets[0]]);

            // Protocol 18 Mounted (event 211) shape:
            //   0:Int64 (id), 1:Int32, 4:Single, 5:Single, 6:Int64,
            //   7:Boolean, 8:Boolean, 10:Single, 252:Int16
            // The two Booleans (7/8) are always True and don't distinguish
            // mount from dismount. The real signal is parameters[10] (Single):
            // a positive value is the mount's movement speed; -1 is the
            // sentinel sent on dismount. (The Nouuu OpenRadar JS handler had
            // this inverted — mount/dismount tested empirically on Protocol 18.)
            IsMounted = ReadFloat(parameters, offsets[1], 0f) != -1f;
        }

        private static float ReadFloat(Dictionary<byte, object> p, byte key, float fallback)
        {
            if (!p.TryGetValue(key, out var v) || v == null) return fallback;
            try { return Convert.ToSingle(v); } catch { return fallback; }
        }

        public int Id { get; }

        public bool IsMounted { get; }
    }
}

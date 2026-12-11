using VRise.Network;
using VRise.Radar.Utility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Reflection;

namespace VRise.Radar.Packets.Handlers
{
    public class MoveEvent : BaseEvent
    {
        byte[] offsets = Init.PacketOffsets.Move;

        public MoveEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            Id = Convert.ToInt32(parameters[offsets[0]]);

            // Move blob layout (OpenRadar internal/photon/events.go extractMovePositions + live
            // capture: 30 bytes): [0] flags, [9..16] position, [18..21] speed if flagged,
            // then [..+8] destination if flagged.
            byte[] parameter = parameters[offsets[1]] as byte[]
                ?? throw new InvalidDataException("Move: parameter is not a byte array");
            if (parameter.Length < 17)
                throw new InvalidDataException($"Move: blob too short ({parameter.Length} bytes)");

            Flags flags = (Flags)parameter[0];

            Time = DateTime.UtcNow;

            int index = 9;
            PositionBytes = new byte[8];
            Array.Copy(parameter, index, PositionBytes, 0, 8);

            index = 18;

            if (flags.HasFlag(Flags.Speed) && parameter.Length >= index + 4)
            {
                Speed = BitConverter.ToSingle(parameter, index);
                index += 4;
            }
            else
                Speed = 0f;

            if (flags.HasFlag(Flags.NewPosition) && parameter.Length >= index + 8)
            {
                NewPositionBytes = new byte[8];
                Array.Copy(parameter, index, NewPositionBytes, 0, 8);
            }
            else
                NewPositionBytes = PositionBytes;
        }

        public int Id { get; }
        public byte[] PositionBytes { get; }
        public byte[] NewPositionBytes { get; }
        public float Speed { get; }
        public DateTime Time { get; }
    }
}

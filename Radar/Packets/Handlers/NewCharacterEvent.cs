using Albion.Network;
using VRise.Radar.GameObjects.Players;
using VRise.Radar.Utility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;

namespace VRise.Radar.Packets.Handlers
{
    [Obfuscation(Feature = "mutation", Exclude = false)]
    public class NewCharacterEvent : BaseEvent
    {
        byte[] offsets = Init.PacketOffsets.NewCharacter;

        public NewCharacterEvent(Dictionary<byte, object> parameters) : base(parameters)
        {
            // 一次性 dump 所有 key/type，用來診斷 Protocol 18 的實際結構
            if (!_dumpedOnce)
            {
                _dumpedOnce = true;
                Console.WriteLine("[NewCharacterEvent] ===== FIRST NewCharacter packet received — dumping keys =====");
                foreach (var kvp in parameters.OrderBy(p => p.Key))
                {
                    string typeName = kvp.Value?.GetType().Name ?? "null";
                    string val = kvp.Value is Array arr ? $"Array[{arr.Length}]" : kvp.Value?.ToString() ?? "null";
                    if (val.Length > 40) val = val.Substring(0, 40) + "...";
                    Console.WriteLine($"[NewCharacterEvent]   Key {kvp.Key}: {typeName} = {val}");
                }
                Console.WriteLine("[NewCharacterEvent] =============================================================");
            }

            Id = Convert.ToInt32(parameters[offsets[0]]);

            Name = parameters[offsets[1]] as string;
            Guild = parameters.ContainsKey(offsets[2]) ? parameters[offsets[2]] as string : string.Empty;
            Alliance = parameters.ContainsKey(offsets[3]) ? parameters[offsets[3]] as string : string.Empty;
            Faction = (Faction)Convert.ToByte(parameters[offsets[4]]);

            // Protocol 18: position 可能是未加密的 Single[2]，也可能是舊的加密 byte[8]
            EncryptedPosition = parameters[offsets[5]] as byte[];
            if (parameters.ContainsKey(offsets[5]) && parameters[offsets[5]] is float[] posArr && posArr.Length >= 2)
            {
                UnencryptedPosition = new Vector2(posArr[0], posArr[1]);
            }

            Speed = parameters.ContainsKey(offsets[6]) ? (float)parameters[offsets[6]] : 5.5f;

            Health = parameters.ContainsKey(offsets[7]) ?
                new Health(Convert.ToInt32(parameters[offsets[7]]), Convert.ToInt32(parameters[offsets[8]]))
                : new Health(Convert.ToInt32(parameters[offsets[8]]));

            Equipments = ConvertArray(parameters[offsets[9]]);
            Spells = ConvertArray(parameters[offsets[10]]);
        }

        private static bool _dumpedOnce;

        public int Id { get; }

        public string Name { get; }
        public string Guild { get; }
        public string Alliance { get; }
        public Faction Faction { get; }

        public Vector2 Position { get; }
        public Vector2 UnencryptedPosition { get; }
        public byte[] EncryptedPosition { get; }
        public float Speed { get; }

        public Health Health { get; }

        public int[] Equipments { get; }

        public int[] Spells { get; }

        private int[] ConvertArray(object value)
        {
            int[] numArray1;

            switch (value)
            {
                case byte[] numArray2:
                    numArray1 = new int[numArray2.Length];
                    for (int index = 0; index < numArray2.Length; ++index)
                        numArray1[index] = numArray2[index];
                    break;

                case short[] numArray3:
                    numArray1 = new int[numArray3.Length];
                    for (int index = 0; index < numArray3.Length; ++index)
                        numArray1[index] = numArray3[index];
                    break;

                default:
                    numArray1 = (int[])value;
                    break;
            }

            return numArray1;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace VRise.Radar.Packets.Photon
{
    /// <summary>
    /// Protocol 18 deserializer - port of albiondata-client's Protocol18 implementation
    /// Handles Photon Protocol 18 type codes and deserialization
    /// Reference: https://github.com/ao-data/albiondata-client/blob/master/client/photon/deserializer.go
    /// </summary>
    public static class Protocol18Deserializer
    {
        // Protocol 18 type codes
        private const byte TypeUnknown = 0;
        private const byte TypeBoolean = 2;
        private const byte TypeByte = 3;
        private const byte TypeShort = 4;
        private const byte TypeFloat = 5;
        private const byte TypeDouble = 6;
        private const byte TypeString = 7;
        private const byte TypeNull = 8;
        private const byte TypeCompressedInt = 9;
        private const byte TypeCompressedLong = 10;
        private const byte TypeInt1 = 11;       // 1-byte unsigned int
        private const byte TypeInt1Neg = 12;    // 1-byte unsigned int, negated
        private const byte TypeInt2 = 13;       // 2-byte unsigned int
        private const byte TypeInt2Neg = 14;    // 2-byte unsigned int, negated
        private const byte TypeLong1 = 15;      // 1-byte unsigned long
        private const byte TypeLong1Neg = 16;   // 1-byte unsigned long, negated
        private const byte TypeLong2 = 17;      // 2-byte unsigned long
        private const byte TypeLong2Neg = 18;   // 2-byte unsigned long, negated
        private const byte TypeCustom = 19;
        private const byte TypeDictionary = 20;
        private const byte TypeHashtable = 21;
        private const byte TypeObjectArray = 23;
        private const byte TypeOperationRequest = 24;
        private const byte TypeOperationResp = 25;
        private const byte TypeEventData = 26;
        private const byte TypeBoolFalse = 27;
        private const byte TypeBoolTrue = 28;
        private const byte TypeShortZero = 29;
        private const byte TypeIntZero = 30;
        private const byte TypeLongZero = 31;
        private const byte TypeFloatZero = 32;
        private const byte TypeDoubleZero = 33;
        private const byte TypeByteZero = 34;
        private const byte TypeArray = 0x40;
        private const byte CustomTypeSlimBase = 0x80;

        // Sanity cap on any single length field. A real Photon UDP packet is <64 KiB,
        // so no string / array / dictionary inside it can legitimately be larger.
        // This stops malformed/unexpected data from driving a 2 GiB allocation.
        private const int MaxLengthSane = 64 * 1024;

        /// <summary>
        /// Deserializes a Protocol 18 parameter table
        /// Wire format: compressed-varint count | (key | typeCode | value)*
        /// </summary>
        public static Dictionary<byte, object> DeserializeParameterTable(byte[] data)
        {
            using (var stream = new MemoryStream(data))
            {
                return ReadParameterTable(stream);
            }
        }

        // tolerant = true (top-level table): on a bad value, stop and keep what was decoded.
        // tolerant = false (table nested inside a value, e.g. type 24/25/26): rethrow, because
        // a partially read nested table leaves the stream mid-value and the enclosing table
        // would otherwise continue from a misaligned offset.
        private static Dictionary<byte, object> ReadParameterTable(Stream stream, bool tolerant = true)
        {
            int count;
            try
            {
                count = (int)ReadCount(stream);
                // Cap defensively — legitimate tables have at most ~256 keys (1 byte key).
                ValidateLength(count, "ParameterTable");
            }
            catch (EndOfStreamException) when (tolerant)
            {
                // Same tolerance as the per-field loop below: a truncated/misaligned
                // leading count used to blow up the whole message all the way out to
                // PhotonParser.DispatchMessage, which discarded it entirely. Returning
                // an empty table lets the caller's ContainsKey checks no-op instead.
                return new Dictionary<byte, object>();
            }
            catch (InvalidDataException) when (tolerant)
            {
                return new Dictionary<byte, object>();
            }

            var parameters = new Dictionary<byte, object>(Math.Min(count, 256));

            // In strict mode a table that ends early is an error, not a short table.
            for (int i = 0; i < count && (!tolerant || stream.Position < stream.Length); i++)
            {
                // Match upstream (albiondata-client) tolerance: if one value is truncated
                // (nested typed arrays with incomplete data, unknown type codes consuming
                // the rest of the buffer, etc.), keep the params we already decoded instead
                // of throwing away the whole event. The handler can decide whether the
                // partial table is usable via its ContainsKey checks.
                try
                {
                    byte key = ReadByteStrict(stream);
                    byte typeCode = ReadByteStrict(stream);
                    parameters[key] = Deserialize(stream, typeCode);
                }
                catch (EndOfStreamException) when (tolerant)
                {
                    break;
                }
                catch (InvalidDataException) when (tolerant)
                {
                    break;
                }
            }

            return parameters;
        }

        private static object Deserialize(Stream stream, byte typeCode)
        {
            // Handle slim custom types (>=0x80)
            if (typeCode >= CustomTypeSlimBase)
            {
                return DeserializeCustom(stream, typeCode);
            }

            switch (typeCode)
            {
                case TypeUnknown:
                case TypeNull:
                    return null;

                case TypeBoolean:
                    return ReadByteStrict(stream) != 0;

                case TypeByte:
                    return ReadByteStrict(stream);

                case TypeShort:
                    return ReadInt16(stream);

                case TypeFloat:
                    return ReadFloat32(stream);

                case TypeDouble:
                    return ReadFloat64(stream);

                case TypeString:
                    return ReadString(stream);

                case TypeCompressedInt:
                    return ReadCompressedInt32(stream);

                case TypeCompressedLong:
                    return ReadCompressedInt64(stream);

                case TypeInt1:
                    return (int)ReadByteStrict(stream);

                case TypeInt1Neg:
                    return -(int)ReadByteStrict(stream);

                case TypeInt2:
                    return (int)ReadUInt16(stream);

                case TypeInt2Neg:
                    return -(int)ReadUInt16(stream);

                case TypeLong1:
                    return (long)ReadByteStrict(stream);

                case TypeLong1Neg:
                    return -(long)ReadByteStrict(stream);

                case TypeLong2:
                    return (long)ReadUInt16(stream);

                case TypeLong2Neg:
                    return -(long)ReadUInt16(stream);

                case TypeCustom:
                    return DeserializeCustom(stream, 0);

                case TypeDictionary:
                    return DeserializeDictionary(stream);

                case TypeHashtable:
                    return DeserializeDictionary(stream);

                case TypeObjectArray:
                    return DeserializeObjectArray(stream);

                // Nested Photon messages. Previously unhandled: they fell through to the
                // "unknown type" branch without consuming any bytes, so every parameter
                // after them was read from the wrong offset. Layout per OpenRadar
                // (internal/photon/deserializer.go, deserializeOperation*Inner).
                case TypeOperationRequest:
                {
                    byte opCode = ReadByteStrict(stream);
                    return new Dictionary<string, object>
                    {
                        { "operationCode", opCode },
                        { "parameters", ReadParameterTable(stream, tolerant: false) }
                    };
                }

                case TypeOperationResp:
                {
                    byte opCode = ReadByteStrict(stream);
                    short returnCode = ReadInt16(stream);
                    string debugMessage = null;
                    if (stream.Position < stream.Length)
                        debugMessage = Deserialize(stream, ReadByteStrict(stream)) as string;
                    return new Dictionary<string, object>
                    {
                        { "operationCode", opCode },
                        { "returnCode", returnCode },
                        { "debugMessage", debugMessage },
                        { "parameters", ReadParameterTable(stream, tolerant: false) }
                    };
                }

                case TypeEventData:
                {
                    byte code = ReadByteStrict(stream);
                    return new Dictionary<string, object>
                    {
                        { "code", code },
                        { "parameters", ReadParameterTable(stream, tolerant: false) }
                    };
                }

                case TypeBoolFalse:
                    return false;

                case TypeBoolTrue:
                    return true;

                case TypeShortZero:
                    return (short)0;

                case TypeIntZero:
                    return 0;

                case TypeLongZero:
                    return 0L;

                case TypeFloatZero:
                    return 0f;

                case TypeDoubleZero:
                    return 0.0;

                case TypeByteZero:
                    return (byte)0;

                case TypeArray:
                    return DeserializeNestedArray(stream);

                default:
                    // Check for typed array (0x40 | elementType)
                    if ((typeCode & TypeArray) == TypeArray)
                    {
                        byte elementType = (byte)(typeCode & ~TypeArray);
                        return DeserializeTypedArray(stream, elementType);
                    }
                    // We don't know how many bytes this value occupies, so nothing after it
                    // can be trusted. Throwing makes ReadParameterTable stop here and keep
                    // the parameters already decoded, instead of returning a placeholder
                    // and reading every following key/type from a misaligned offset.
                    throw new InvalidDataException($"Protocol18: unknown type code 0x{typeCode:X2}");
            }
        }

        private static object DeserializeTypedArray(Stream stream, byte elementType)
        {
            int size = (int)ReadCount(stream);
            ValidateLength(size, "TypedArray");

            switch (elementType)
            {
                case TypeBoolean:
                    var bools = new bool[size];
                    int packedBytes = (size + 7) / 8;
                    var packed = ReadExact(stream, packedBytes);
                    for (int i = 0; i < size; i++)
                    {
                        bools[i] = (packed[i / 8] & (1 << (i % 8))) != 0;
                    }
                    return bools;

                case TypeByte:
                    return ReadExact(stream, size);

                case TypeShort:
                    var shorts = new short[size];
                    for (int i = 0; i < size; i++)
                        shorts[i] = ReadInt16(stream);
                    return shorts;

                case TypeFloat:
                    var floats = new float[size];
                    for (int i = 0; i < size; i++)
                        floats[i] = ReadFloat32(stream);
                    return floats;

                case TypeDouble:
                    var doubles = new double[size];
                    for (int i = 0; i < size; i++)
                        doubles[i] = ReadFloat64(stream);
                    return doubles;

                case TypeString:
                    var strings = new string[size];
                    for (int i = 0; i < size; i++)
                        strings[i] = ReadString(stream);
                    return strings;

                case TypeCompressedInt:
                    var ints = new int[size];
                    for (int i = 0; i < size; i++)
                        ints[i] = ReadCompressedInt32(stream);
                    return ints;

                case TypeCompressedLong:
                    var longs = new long[size];
                    for (int i = 0; i < size; i++)
                        longs[i] = ReadCompressedInt64(stream);
                    return longs;

                default:
                    var objects = new object[size];
                    for (int i = 0; i < size; i++)
                        objects[i] = Deserialize(stream, elementType);
                    return objects;
            }
        }

        private static object DeserializeNestedArray(Stream stream)
        {
            int size = (int)ReadCount(stream);
            ValidateLength(size, "NestedArray");
            byte typeCode = ReadByteStrict(stream);
            var array = new object[size];
            for (int i = 0; i < size; i++)
            {
                array[i] = Deserialize(stream, typeCode);
            }
            return array;
        }

        private static object DeserializeObjectArray(Stream stream)
        {
            int size = (int)ReadCount(stream);
            ValidateLength(size, "ObjectArray");
            var array = new object[size];
            for (int i = 0; i < size; i++)
            {
                byte typeCode = ReadByteStrict(stream);
                array[i] = Deserialize(stream, typeCode);
            }
            return array;
        }

        private static Dictionary<object, object> DeserializeDictionary(Stream stream)
        {
            byte keyType = ReadByteStrict(stream);
            byte valueType = ReadByteStrict(stream);
            int count = (int)ReadCount(stream);
            ValidateLength(count, "Dictionary");

            var dict = new Dictionary<object, object>(count);

            for (int i = 0; i < count && stream.Position < stream.Length; i++)
            {
                byte kt = keyType == 0 ? ReadByteStrict(stream) : keyType;
                byte vt = valueType == 0 ? ReadByteStrict(stream) : valueType;

                object key = Deserialize(stream, kt);
                object value = Deserialize(stream, vt);

                // Handle unhashable keys
                if (key == null || key.GetType().IsArray)
                {
                    dict[$"UNHASHABLE_{i}_{key?.GetType().Name}"] = value;
                }
                else
                {
                    dict[key] = value;
                }
            }

            return dict;
        }

        private static object DeserializeCustom(Stream stream, byte gpType)
        {
            byte customId;
            bool isSlim = gpType >= CustomTypeSlimBase;

            if (isSlim)
            {
                customId = (byte)(gpType & 0x7F);
            }
            else
            {
                customId = ReadByteStrict(stream);
            }

            int size = (int)ReadCount(stream);
            ValidateLength(size, "Custom");
            var data = ReadExact(stream, size);

            return new Dictionary<string, object>
            {
                { "type", customId },
                { "data", data }
            };
        }

        // ── Low-level readers ────────────────────────────────────────────────

        // Every read below fails loudly (EndOfStreamException) on truncated data instead
        // of silently yielding 0xFF / zero-filled values: Stream.ReadByte() returns -1 at
        // EOF and Stream.Read() may return fewer bytes than asked. ReadParameterTable
        // catches the exception and keeps the parameters decoded before the bad one.

        private static byte ReadByteStrict(Stream stream)
        {
            int read = stream.ReadByte();
            if (read < 0)
                throw new EndOfStreamException("Protocol18: unexpected end of data");
            return (byte)read;
        }

        private static byte[] ReadExact(Stream stream, int count)
        {
            if (count == 0)
                return new byte[0];

            // Check before allocating so a bogus length can't force a large buffer.
            if (count < 0 || count > stream.Length - stream.Position)
                throw new EndOfStreamException(
                    $"Protocol18: need {count} bytes, {stream.Length - stream.Position} left");

            var buffer = new byte[count];
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, total, count - total);
                if (read <= 0)
                    throw new EndOfStreamException("Protocol18: unexpected end of data");
                total += read;
            }
            return buffer;
        }

        private static short ReadInt16(Stream stream)
        {
            return (short)ReadUInt16(stream);
        }

        private static ushort ReadUInt16(Stream stream)
        {
            byte b1 = ReadByteStrict(stream);
            byte b2 = ReadByteStrict(stream);
            return (ushort)(b1 | (b2 << 8)); // Little-endian
        }

        private static float ReadFloat32(Stream stream)
        {
            var bytes = ReadExact(stream, 4);
            if (!BitConverter.IsLittleEndian)
                Array.Reverse(bytes);
            return BitConverter.ToSingle(bytes, 0);
        }

        private static double ReadFloat64(Stream stream)
        {
            var bytes = ReadExact(stream, 8);
            if (!BitConverter.IsLittleEndian)
                Array.Reverse(bytes);
            return BitConverter.ToDouble(bytes, 0);
        }

        private static string ReadString(Stream stream)
        {
            int length = (int)ReadCount(stream);
            if (length == 0)
                return string.Empty;

            ValidateLength(length, "String");
            return Encoding.UTF8.GetString(ReadExact(stream, length));
        }

        private static void ValidateLength(int length, string context)
        {
            if (length < 0 || length > MaxLengthSane)
                throw new InvalidDataException(
                    $"Protocol18 {context}: implausible length {length} (cap {MaxLengthSane}).");
        }

        private static uint ReadCount(Stream stream)
        {
            uint result = 0;
            int shift = 0;

            while (true)
            {
                int read = stream.ReadByte();
                if (read < 0)
                    throw new EndOfStreamException("Protocol18 varint truncated (ReadCount)");

                byte b = (byte)read;
                result |= (uint)(b & 0x7F) << shift;

                if ((b & 0x80) == 0)
                    break;

                shift += 7;
                // Guard against malformed data where the high bit stays set forever.
                if (shift >= 35)
                    throw new InvalidDataException("Protocol18 varint overflow (ReadCount)");
            }

            return result;
        }

        private static int ReadCompressedInt32(Stream stream)
        {
            uint value = ReadCount(stream);
            // Zig-zag decode: (n >> 1) ^ -(n & 1)
            return (int)((value >> 1) ^ (-(int)(value & 1)));
        }

        private static long ReadCompressedInt64(Stream stream)
        {
            ulong result = 0;
            int shift = 0;

            while (true)
            {
                int read = stream.ReadByte();
                if (read < 0)
                    throw new EndOfStreamException("Protocol18 varint truncated (ReadCompressedInt64)");

                byte b = (byte)read;
                result |= (ulong)(b & 0x7F) << shift;

                if ((b & 0x80) == 0)
                    break;

                shift += 7;
                if (shift >= 70)
                    throw new InvalidDataException("Protocol18 varint overflow (ReadCompressedInt64)");
            }

            // Zig-zag decode
            return (long)((result >> 1) ^ (ulong)(-(long)(result & 1)));
        }
    }
}

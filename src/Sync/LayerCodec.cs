using System;
using System.Collections.Generic;
using System.IO;

namespace PeakLayers
{
    /// <summary>
    /// Compact network format. Everything decoded here came from another player, so nothing is trusted.
    ///
    ///   byte version, byte count, then per item: ushort size, and "size" bytes holding
    ///   byte type, string name, short yaw, short pitch, short roll
    ///
    /// The size lets a reader skip whatever follows the fields it knows. New fields can be added at the end of an
    /// item, and new types can be introduced, without changing the version.
    /// </summary>
    public static class LayerCodec
    {
        private const byte Version = 2;
        private const int MaxBytes = 16 * 1024;
        private const float Step = 180f / short.MaxValue;

        public static byte[] Encode(IReadOnlyList<Layer> layers)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                writer.Write((byte)0); // Count, filled in below.
                int count = 0;
                foreach (Layer layer in layers)
                {
                    byte[] item = EncodeItem(layer);
                    if (count == byte.MaxValue || stream.Length + sizeof(ushort) + item.Length > MaxBytes) break;
                    writer.Write((ushort)item.Length);
                    writer.Write(item);
                    count++;
                }
                writer.Flush();
                byte[] data = stream.ToArray();
                data[1] = (byte)count;
                return data;
            }
        }

        /// <summary>Returns null when the data is unusable, in which case the player keeps their normal look.</summary>
        public static List<Layer> Decode(byte[] data)
        {
            if (data == null || data.Length < 2 || data.Length > MaxBytes) return null;
            try
            {
                using (var reader = new BinaryReader(new MemoryStream(data)))
                {
                    if (reader.ReadByte() != Version) return null;
                    int count = reader.ReadByte();
                    var layers = new List<Layer>(count);
                    for (int i = 0; i < count; i++)
                    {
                        int size = reader.ReadUInt16();
                        byte[] item = reader.ReadBytes(size);
                        if (item.Length != size) return null;
                        layers.Add(DecodeItem(item));
                    }
                    return Layer.Sanitize(layers);
                }
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is ArgumentException)
            {
                return null;
            }
        }

        private static byte[] EncodeItem(Layer layer)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((byte)layer.Type);
                writer.Write(layer.Item);
                writer.Write(Pack(layer.Yaw));
                writer.Write(Pack(layer.Pitch));
                writer.Write(Pack(layer.Roll));
                writer.Flush();
                return stream.ToArray();
            }
        }

        private static Layer DecodeItem(byte[] item)
        {
            using (var reader = new BinaryReader(new MemoryStream(item)))
            {
                return new Layer
                {
                    Type = (LayerType)reader.ReadByte(),
                    Item = reader.ReadString(),
                    Yaw = reader.ReadInt16() * Step,
                    Pitch = reader.ReadInt16() * Step,
                    Roll = reader.ReadInt16() * Step,
                };
            }
        }

        private static short Pack(float degrees)
        {
            return (short)Math.Round(Placement.WrapDegrees(degrees) / Step);
        }
    }
}

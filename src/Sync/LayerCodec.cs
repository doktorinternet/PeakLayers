using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PeakLayers
{
    /// <summary>
    /// Compact network format. Everything decoded here came from another player, so nothing is trusted.
    ///
    ///   byte version, byte count, then per item: ushort size, and "size" bytes holding
    ///   byte type, string name, short yaw, short pitch, short roll
    /// and after the items: byte count, and that many bytes with the types the player has edited
    ///
    /// The size lets a reader skip whatever follows the fields it knows. New fields can be added at the end of an
    /// item, and new types can be introduced, without changing the version. Data from 0.2.0 ends after the items.
    /// </summary>
    public static class LayerCodec
    {
        private const byte Version = 2;
        private const int MaxBytes = 16 * 1024;
        private const float Step = 180f / short.MaxValue;

        public static byte[] Encode(Look look)
        {
            byte[] edited = look.Edited.Select(type => (byte)type).ToArray(); // Distinct, so at most 256.
            int editedCount = Math.Min(edited.Length, byte.MaxValue);
            int maxItemBytes = MaxBytes - 1 - editedCount;
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                writer.Write((byte)0); // Count, filled in below.
                int count = 0;
                foreach (Layer layer in look.Items)
                {
                    byte[] item = EncodeItem(layer);
                    if (count == byte.MaxValue || stream.Length + sizeof(ushort) + item.Length > maxItemBytes) break;
                    writer.Write((ushort)item.Length);
                    writer.Write(item);
                    count++;
                }
                writer.Write((byte)editedCount);
                writer.Write(edited, 0, editedCount);
                writer.Flush();
                byte[] data = stream.ToArray();
                data[1] = (byte)count;
                return data;
            }
        }

        /// <summary>Returns null when the data is unusable, in which case the player keeps their normal look.</summary>
        public static Look Decode(byte[] data)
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
                    if (reader.BaseStream.Position == data.Length) return new Look(layers, Look.AccessoriesOnly);

                    int editedCount = reader.ReadByte();
                    byte[] edited = reader.ReadBytes(editedCount);
                    if (edited.Length != editedCount) return null;
                    return new Look(layers, edited.Select(type => (LayerType)type));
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

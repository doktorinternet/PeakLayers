using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PeakLayers
{
    /// <summary>Compact network format. Everything decoded here came from another player, so nothing is trusted.</summary>
    public static class LayerCodec
    {
        private const byte Version = 1;
        private const int MaxBytes = 4096;
        private const float Step = 180f / short.MaxValue;

        public static byte[] Encode(IReadOnlyList<Layer> layers)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                int count = Math.Min(layers.Count, Layer.MaxLayers);
                writer.Write(Version);
                writer.Write((byte)count);
                foreach (Layer layer in layers.Take(count))
                {
                    writer.Write(layer.Item);
                    writer.Write(Pack(layer.Yaw));
                    writer.Write(Pack(layer.Pitch));
                    writer.Write(Pack(layer.Roll));
                }
                writer.Flush();
                return stream.ToArray();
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
                    if (count > Layer.MaxLayers) return null;
                    var layers = new List<Layer>(count);
                    for (int i = 0; i < count; i++)
                    {
                        layers.Add(new Layer(reader.ReadString())
                        {
                            Yaw = reader.ReadInt16() * Step,
                            Pitch = reader.ReadInt16() * Step,
                            Roll = reader.ReadInt16() * Step,
                        });
                    }
                    return Layer.Sanitize(layers);
                }
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is ArgumentException)
            {
                return null;
            }
        }

        private static short Pack(float degrees)
        {
            return (short)Math.Round(Placement.WrapDegrees(degrees) / Step);
        }
    }
}

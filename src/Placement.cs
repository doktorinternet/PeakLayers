using System;
using UnityEngine;

namespace PeakLayers
{
    /// <summary>
    /// Face cards are curved patches whose pivot is the centre of PEAK's spherical head, so placing one is
    /// purely a rotation about that pivot. Space used here is the "Face" transform: +Z forward, +Y up.
    /// Only managed maths is used so this can be tested outside Unity.
    /// </summary>
    public static class Placement
    {
        /// <summary>Radius of the vanilla face cards in Face units (the head itself is about 1.16).</summary>
        public const float CardRadius = 1.2f;

        private const float Rad = (float)(Math.PI / 180.0);

        public static Quaternion Rotation(Layer layer)
        {
            return Axis(0, 1, 0, layer.Yaw) * Axis(1, 0, 0, layer.Pitch) * Axis(0, 0, 1, layer.Roll);
        }

        /// <summary>
        /// Moves the layer so that <paramref name="grab"/> (a direction in the layer's own space) lands on
        /// <paramref name="target"/> (a direction in Face space), keeping its roll. Items stay upright as they
        /// slide around the head, like a sticker on a globe.
        /// </summary>
        public static void MoveTo(Layer layer, Vector3 grab, Vector3 target)
        {
            Vector3 v = Axis(0, 0, 1, layer.Roll) * grab;
            double reach = Math.Sqrt(v.y * v.y + v.z * v.z);
            if (reach < 1e-4) return; // Grabbed exactly on the pitch axis: height cannot be changed from here.

            double sin = Math.Max(-1.0, Math.Min(1.0, target.y / reach));
            double from = Math.Atan2(v.y, v.z);
            double asin = Math.Asin(sin);

            // Two pitches reach the same height, one tipping over the top. Take the one nearest the current pose.
            float a = WrapDegrees((float)((from - asin) / Rad));
            float b = WrapDegrees((float)((from - (Math.PI - asin)) / Rad));
            layer.Pitch = Math.Abs(WrapDegrees(a - layer.Pitch)) <= Math.Abs(WrapDegrees(b - layer.Pitch)) ? a : b;

            Vector3 w = Axis(1, 0, 0, layer.Pitch) * v;
            // Directly above or below the head there is no heading, so keep the current one.
            if (target.x * target.x + target.z * target.z > 1e-6f && w.x * w.x + w.z * w.z > 1e-6f)
            {
                layer.Yaw = WrapDegrees((float)((Math.Atan2(target.x, target.z) - Math.Atan2(w.x, w.z)) / Rad));
            }
        }

        /// <summary>
        /// Direction from <paramref name="center"/> to where a ray meets the head. A ray that misses gives the
        /// nearest point on the silhouette, so a drag can leave the head without the item jumping.
        /// </summary>
        public static Vector3 HeadDirection(Vector3 origin, Vector3 direction, Vector3 center, float radius, out bool hit)
        {
            direction = Unit(direction);
            Vector3 offset = origin - center;
            float along = Dot(offset, direction);
            Vector3 closest = offset - direction * along;
            float inside = radius * radius - Dot(closest, closest);
            hit = inside >= 0f;
            return Unit(hit ? closest - direction * (float)Math.Sqrt(inside) : closest);
        }

        public static Quaternion Inverse(Quaternion q) { return new Quaternion(-q.x, -q.y, -q.z, q.w); }

        public static float WrapDegrees(float degrees)
        {
            if (float.IsNaN(degrees) || float.IsInfinity(degrees)) return 0f;
            degrees %= 360f;
            if (degrees > 180f) degrees -= 360f;
            else if (degrees < -180f) degrees += 360f;
            return degrees;
        }

        private static Quaternion Axis(float x, float y, float z, float degrees)
        {
            double half = degrees * Rad * 0.5;
            float s = (float)Math.Sin(half);
            return new Quaternion(x * s, y * s, z * s, (float)Math.Cos(half));
        }

        private static float Dot(Vector3 a, Vector3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }

        private static Vector3 Unit(Vector3 v) { return v * (1f / (float)Math.Sqrt(Math.Max(1e-12f, Dot(v, v)))); }
    }
}

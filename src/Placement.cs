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

        /// <summary>Radius used for dragging hats, which stick out from the head.</summary>
        public const float HatRadius = 1.6f;

        /// <summary>How far each vanilla eye is turned from straight ahead, in degrees.</summary>
        public const float EyeYaw = 20f;

        /// <summary>Rotation of a card that is upright and faces straight ahead, such as the vanilla accessory's.</summary>
        private static readonly Quaternion FrontCard = new Quaternion(-0.5f, 0.5f, 0.5f, 0.5f);

        private const float Rad = (float)(Math.PI / 180.0);

        public static Quaternion Rotation(Layer layer)
        {
            return Axis(0, 1, 0, layer.Yaw) * Axis(1, 0, 0, layer.Pitch) * Axis(0, 0, 1, layer.Roll);
        }

        /// <summary>Where the other half of a pair goes: the same placement seen in a mirror between the eyes.</summary>
        public static Quaternion MirroredRotation(Layer layer)
        {
            return Axis(0, 1, 0, -layer.Yaw) * Axis(1, 0, 0, layer.Pitch) * Axis(0, 0, 1, -layer.Roll);
        }

        public static Vector3 Mirror(Vector3 direction) { return new Vector3(-direction.x, direction.y, direction.z); }

        /// <summary>Whether a direction is on the side of the head where a pair's mirrored half is.</summary>
        public static bool IsMirroredSide(Layer pair, Vector3 direction)
        {
            Vector3 eye = Rotation(pair) * (Axis(0, 1, 0, EyeYaw) * new Vector3(0, 0, 1));
            return eye.x * direction.x < 0f;
        }

        /// <summary>Whether one card is turned further to the head's left (-X) than another.</summary>
        public static bool IsLeftOf(Quaternion card, Quaternion other)
        {
            Quaternion turn = card * Inverse(other);
            return turn.y * turn.w < 0f;
        }

        /// <summary>
        /// The game moves the pupils within the eye card: +x to the head's right, +y down. On a card that has been
        /// turned, that would turn the gaze as well. This gives the offset that looks the same way as the vanilla eyes.
        /// </summary>
        public static Vector2 Gaze(Quaternion cardRotation, Vector2 vanilla)
        {
            Quaternion card = cardRotation * Inverse(FrontCard);
            Vector3 at = Unit(card * new Vector3(0, 0, 1));
            // An upright eye in the same place: slid there from the front along the shortest way.
            float w = 1f + at.z;
            Quaternion upright = new Quaternion(0, 1, 0, 0); // Exactly at the back every way is as short.
            if (w > 1e-4f)
            {
                float scale = 1f / (float)Math.Sqrt(at.y * at.y + at.x * at.x + w * w);
                upright = new Quaternion(-at.y * scale, at.x * scale, 0, w * scale);
            }
            // What is left is a turn about the eye's own centre. Undo it, ignoring any tilt left by rounding.
            Quaternion turn = Inverse(upright) * card;
            double angle = -2.0 * Math.Atan2(turn.z, turn.w);
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            float right = vanilla.x, up = -vanilla.y;
            return new Vector2(right * cos - up * sin, -(right * sin + up * cos));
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
        /// Turns the layer the shortest way that takes <paramref name="from"/> to <paramref name="to"/> (directions in
        /// Face space), starting from <paramref name="start"/>. For hats: they sit on top of the head, where keeping an
        /// item upright as <see cref="MoveTo"/> does would make it spin at the slightest movement.
        /// </summary>
        public static void Tilt(Layer layer, Quaternion start, Vector3 from, Vector3 to)
        {
            from = Unit(from);
            to = Unit(to);
            float w = 1f + Dot(from, to);
            if (w < 1e-4f) return; // Exactly opposite: every way is as short, so wait for the next movement.
            float x = from.y * to.z - from.z * to.y, y = from.z * to.x - from.x * to.z, z = from.x * to.y - from.y * to.x;
            float scale = 1f / (float)Math.Sqrt(x * x + y * y + z * z + w * w);
            SetRotation(layer, new Quaternion(x * scale, y * scale, z * scale, w * scale) * start);
        }

        /// <summary>Turns the layer about its own upright axis, like a hat being turned on the head.</summary>
        public static void Twist(Layer layer, float degrees) { SetRotation(layer, Rotation(layer) * Axis(0, 1, 0, degrees)); }

        /// <summary>The opposite of <see cref="Rotation"/>.</summary>
        public static void SetRotation(Layer layer, Quaternion rotation)
        {
            Vector3 right = rotation * new Vector3(1, 0, 0), up = rotation * new Vector3(0, 1, 0), forward = rotation * new Vector3(0, 0, 1);
            double level = Math.Sqrt(forward.x * forward.x + forward.z * forward.z);
            layer.Pitch = (float)(Math.Atan2(-forward.y, level) / Rad);
            if (level > 1e-3)
            {
                layer.Yaw = (float)(Math.Atan2(forward.x, forward.z) / Rad);
                layer.Roll = (float)(Math.Atan2(right.y, up.y) / Rad);
            }
            else
            {
                // Facing straight up or down, yaw and roll turn about the same axis, so use only one.
                layer.Yaw = (float)(Math.Atan2(-right.z, right.x) / Rad);
                layer.Roll = 0f;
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

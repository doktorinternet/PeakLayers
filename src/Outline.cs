using UnityEngine;

namespace PeakLayers
{
    /// <summary>Draws a line around a shape in a square image: white, with a thin dark rim so it shows on any colour.</summary>
    public sealed class Outline
    {
        private const int Reach = 4;

        private static readonly Color32 Clear = new Color32(60, 45, 30, 0);

        private readonly int _size;
        private readonly bool[] _outside;
        private readonly int[] _distance; // Squared, to the nearest edge of the shape.
        private readonly int[] _stack;

        public Outline(int size)
        {
            _size = size;
            _outside = new bool[size * size];
            _distance = new int[size * size];
            _stack = new int[size * size];
        }

        /// <summary>
        /// Holes in the shape get no line. They are often parts that only happen to have the colour of what is behind.
        /// Returns whether there was any shape.
        /// </summary>
        public bool Draw(bool[] shape, Color32[] image)
        {
            FindOutside(shape);
            bool any = false;
            for (int i = 0; i < _distance.Length; i++) _distance[i] = int.MaxValue;
            for (int y = 0; y < _size; y++)
            {
                for (int x = 0; x < _size; x++)
                {
                    int i = y * _size + x;
                    if (!shape[i]) continue;
                    any = true;
                    bool edge = (x > 0 && _outside[i - 1]) || (x < _size - 1 && _outside[i + 1])
                        || (y > 0 && _outside[i - _size]) || (y < _size - 1 && _outside[i + _size]);
                    if (edge) Stamp(x, y);
                }
            }
            for (int i = 0; i < image.Length; i++) image[i] = _outside[i] ? ColorAt(_distance[i]) : Clear;
            return any;
        }

        private void FindOutside(bool[] shape)
        {
            System.Array.Clear(_outside, 0, _outside.Length);
            int count = 0;
            void Visit(int i)
            {
                if (_outside[i] || shape[i]) return;
                _outside[i] = true;
                _stack[count++] = i;
            }
            for (int i = 0; i < _size; i++)
            {
                Visit(i);
                Visit((_size - 1) * _size + i);
                Visit(i * _size);
                Visit(i * _size + _size - 1);
            }
            while (count > 0)
            {
                int i = _stack[--count];
                int x = i % _size;
                if (x > 0) Visit(i - 1);
                if (x < _size - 1) Visit(i + 1);
                if (i >= _size) Visit(i - _size);
                if (i < _size * (_size - 1)) Visit(i + _size);
            }
        }

        private void Stamp(int x, int y)
        {
            for (int dy = -Reach; dy <= Reach; dy++)
            {
                for (int dx = -Reach; dx <= Reach; dx++)
                {
                    int px = x + dx, py = y + dy;
                    if (px < 0 || py < 0 || px >= _size || py >= _size) continue;
                    int squared = dx * dx + dy * dy;
                    int i = py * _size + px;
                    if (squared < _distance[i]) _distance[i] = squared;
                }
            }
        }

        private static Color32 ColorAt(int squared)
        {
            if (squared <= 5) return new Color32(255, 255, 255, 255);
            if (squared <= 9) return new Color32(60, 45, 30, 200);
            if (squared <= 13) return new Color32(60, 45, 30, 80);
            return Clear;
        }
    }
}

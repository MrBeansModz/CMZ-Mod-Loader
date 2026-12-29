using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>Triangles on the graphics card. Corners that several triangles share are stored only once, which saves about half of the memory.</summary>
    sealed class ShapeBuffer
    {
        const int MostCorners = 65535;      // indexes have 16 bits

        VertexBuffer _corners;
        IndexBuffer _indexes;               // null = too many corners, so they are stored one by one
        int _triangles;

        internal bool IsDisposed { get { return _corners.IsDisposed || _indexes != null && _indexes.IsDisposed; } }
        internal int Triangles { get { return _triangles; } }

        /// <summary>Three corners for each triangle, at least one triangle.</summary>
        internal static ShapeBuffer Of(GraphicsDevice device, VertexPositionColorTexture[] v)
        {
            ushort[] indexes;
            return Make(device, typeof(VertexPositionColorTexture), Shared(v, Textured.Same, out indexes), indexes);
        }

        internal static ShapeBuffer Of(GraphicsDevice device, VertexPositionColor[] v)
        {
            ushort[] indexes;
            return Make(device, typeof(VertexPositionColor), Shared(v, Plain.Same, out indexes), indexes);
        }

        static ShapeBuffer Make<T>(GraphicsDevice device, Type type, T[] corners, ushort[] indexes) where T : struct
        {
            ShapeBuffer s = new ShapeBuffer();
            s._corners = new VertexBuffer(device, type, corners.Length, BufferUsage.WriteOnly);
            s._corners.SetData(corners);
            s._triangles = (indexes == null ? corners.Length : indexes.Length) / 3;
            if (indexes == null) return s;
            s._indexes = new IndexBuffer(device, IndexElementSize.SixteenBits, indexes.Length, BufferUsage.WriteOnly);
            s._indexes.SetData(indexes);
            return s;
        }

        /// <summary>The different corners in the order in which they come, and which one is where. Null and all corners if there are too many.</summary>
        internal static T[] Shared<T>(T[] all, IEqualityComparer<T> same, out ushort[] indexes) where T : struct
        {
            Dictionary<T, ushort> seen = new Dictionary<T, ushort>(all.Length / 2, same);
            List<T> corners = new List<T>(all.Length / 2);
            indexes = new ushort[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                ushort at;
                if (!seen.TryGetValue(all[i], out at))
                {
                    if (corners.Count == MostCorners) { indexes = null; return all; }
                    seen.Add(all[i], at = (ushort)corners.Count);
                    corners.Add(all[i]);
                }
                indexes[i] = at;
            }
            return corners.ToArray();
        }

        internal void Use(GraphicsDevice device)
        {
            device.SetVertexBuffer(_corners);
            if (_indexes != null) device.Indices = _indexes;
        }

        /// <summary>After Use.</summary>
        internal void Draw(GraphicsDevice device) { Draw(device, 0, _triangles); }

        internal void Draw(GraphicsDevice device, int first, int count)
        {
            if (count <= 0) return;
            if (_indexes == null) device.DrawPrimitives(PrimitiveType.TriangleList, first * 3, count);
            else device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _corners.VertexCount, first * 3, count);
        }

        static int Hash(Vector3 p, Color c) { return unchecked((p.X.GetHashCode() * 397 ^ p.Y.GetHashCode()) * 397 ^ p.Z.GetHashCode() ^ (int)(c.PackedValue * 2654435761u)); }

        internal sealed class Textured : IEqualityComparer<VertexPositionColorTexture>
        {
            internal static readonly Textured Same = new Textured();
            public bool Equals(VertexPositionColorTexture a, VertexPositionColorTexture b) { return a.Position == b.Position && a.Color == b.Color && a.TextureCoordinate == b.TextureCoordinate; }
            public int GetHashCode(VertexPositionColorTexture v) { return Hash(v.Position, v.Color); }
        }

        internal sealed class Plain : IEqualityComparer<VertexPositionColor>
        {
            internal static readonly Plain Same = new Plain();
            public bool Equals(VertexPositionColor a, VertexPositionColor b) { return a.Position == b.Position && a.Color == b.Color; }
            public int GetHashCode(VertexPositionColor v) { return Hash(v.Position, v.Color); }
        }
    }
}

using System;
using System.IO;
using System.IO.Compression;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MysticalFarming
{
    /// <summary>A model that was made in Blender and packed into the code, so that the mod needs no extra files. Light is part of its colors.
    /// It is unpacked each time it is asked for, which is only when a buffer or an icon is made from it.</summary>
    public sealed class Mesh
    {
        readonly string _text;
        readonly Func<ulong[]> _packed;
        WeakReference _corners;     // needed again only when a buffer is made again, so it need not stay in memory

        /// <summary>As export.py writes it. This works, but each text takes its space twice while the game runs: run models/pack.py before a release.</summary>
        public Mesh(string text) { _text = text; }

        /// <summary>As models/pack.py writes it. The numbers stay in the DLL until they are needed.</summary>
        public Mesh(Func<ulong[]> packed) { _packed = packed; }

        /// <summary>Three corners for each triangle. The caller must not change them.</summary>
        public VertexPositionColorTexture[] Corners
        {
            get
            {
                VertexPositionColorTexture[] v = _corners == null ? null : (VertexPositionColorTexture[])_corners.Target;
                if (v == null) _corners = new WeakReference(v = Unpack(Data(), Color.White));
                return v;
            }
        }

        /// <summary>A copy in which every color is multiplied, for one gray model in many tier colors.</summary>
        public VertexPositionColorTexture[] Tinted(Color tint) { return Unpack(Data(), tint); }

        /// <summary>The number of corners (2 bytes) and of indexes (4 bytes), 14 bytes for each corner, 2 for each index.</summary>
        internal byte[] Data()
        {
            if (_packed == null) return Convert.FromBase64String(_text);
            ulong[] numbers = _packed();
            byte[] small = new byte[numbers.Length * 8];
            Buffer.BlockCopy(numbers, 0, small, 0, small.Length);
            using (DeflateStream from = new DeflateStream(new MemoryStream(small), CompressionMode.Decompress))
            {
                byte[] head = Read(from, 6);
                int corners = BitConverter.ToUInt16(head, 0), indexes = BitConverter.ToInt32(head, 2);
                byte[] data = new byte[6 + corners * 14 + indexes * 2], planes = Read(from, corners * 13 + indexes * 2);
                head.CopyTo(data, 0);
                int at = 0;
                for (int k = 0; k < 5; k++) Column(planes, ref at, data, 6 + k * 2, 14, corners, true);
                for (int k = 0; k < 3; k++) Column(planes, ref at, data, 16 + k, 14, corners, false);
                Column(planes, ref at, data, 6 + corners * 14, 2, indexes, true);
                return data;
            }
        }

        /// <summary>Undoes what pack.py did to one column: differences to the row before, all low bytes first, then all high ones.</summary>
        static void Column(byte[] planes, ref int at, byte[] data, int to, int step, int count, bool two)
        {
            int value = 0;
            for (int i = 0; i < count; i++, to += step)
            {
                value += planes[at + i] + (two ? planes[at + count + i] << 8 : 0);
                data[to] = (byte)value;
                if (two) data[to + 1] = (byte)(value >> 8);
            }
            at += two ? 2 * count : count;
        }

        static byte[] Read(Stream from, int count)
        {
            byte[] all = new byte[count];
            for (int done = 0, n; done < count; done += n)
                if ((n = from.Read(all, done, count - done)) <= 0) throw new InvalidDataException("A model is damaged.");
            return all;
        }

        static VertexPositionColorTexture[] Unpack(byte[] data, Color tint)
        {
            BinaryReader r = new BinaryReader(new MemoryStream(data));
            VertexPositionColorTexture[] v = new VertexPositionColorTexture[r.ReadUInt16()];
            VertexPositionColorTexture[] all = new VertexPositionColorTexture[r.ReadInt32()];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 at = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 8192f;
                Vector2 uv = new Vector2(r.ReadUInt16(), r.ReadUInt16()) / 65535f;
                Color c = new Color(r.ReadByte() * tint.R / 255, r.ReadByte() * tint.G / 255, r.ReadByte() * tint.B / 255);
                r.ReadByte();
                v[i] = new VertexPositionColorTexture(at, c, uv);
            }
            for (int i = 0; i < all.Length; i++) all[i] = v[r.ReadUInt16()];
            return all;
        }
    }
}

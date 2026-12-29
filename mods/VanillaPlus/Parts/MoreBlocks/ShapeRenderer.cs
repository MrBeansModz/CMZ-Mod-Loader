using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using CMZLoader;
using DNA.CastleMinerZ;
using DNA.CastleMinerZ.Terrain;
using DNA.CastleMinerZ.Utils.Threading;
using DNA.Drawing;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MoreBlocks
{
    /// <summary>Draws slabs and stairs right after the game's own blocks, with the light and fog the game has just set.</summary>
    static class ShapeRenderer
    {
        const int MostCorners = 16384;      // what the game's list of triangles has room for

        static Effect _effect;
        static Texture2D _flat;
        static Effect _latest;      // the effect the land was last drawn with, so it holds the light of this moment
        static bool _failed;
        static int _failures;
        static readonly BoundingFrustum Frustum = new BoundingFrustum(Matrix.Identity);
        static readonly List<KeyValuePair<Vector3, ShapeMesh.Faces>> Seen = new List<KeyValuePair<Vector3, ShapeMesh.Faces>>();
        static readonly ConcurrentQueue<ShapeMesh.Faces> Old = new ConcurrentQueue<ShapeMesh.Faces>();

        static readonly string[] Vectors = { "SunLight", "TorchLight", "FogColor", "AmbientSun", "SunSpecular", "LightDirection" };
        static readonly string[] Pictures = { "DiffuseAlphaTexture", "NormalSpecTexture", "MipMapSpecularTexture", "MipMapDiffuseTexture" };

        public static void Start(GraphicsDevice device, BlockTerrain terrain)
        {
            Effect effect = new Effect(device, Unpack(ShapesShader.Code));
            _flat = new Texture2D(device, 1, 1, false, SurfaceFormat.Alpha8);
            _flat.SetData(new byte[] { 255 });
            _effect = effect;
        }

        static byte[] Unpack(string packed)
        {
            using (DeflateStream from = new DeflateStream(new MemoryStream(Convert.FromBase64String(packed)), CompressionMode.Decompress))
            using (MemoryStream to = new MemoryStream())
            {
                from.CopyTo(to);
                return to.ToArray();
            }
        }

        /// <summary>May be called on any thread. The buffer itself is freed while drawing.</summary>
        public static void Discard(ShapeMesh.Faces faces) { Old.Enqueue(faces); }

        /// <param name="game">The effect that the land is drawn with: the game's own, or that of Realistic Blocks.</param>
        static void TakeOver(BlockTerrain terrain, Effect game)
        {
            foreach (string name in Vectors) _effect.Parameters[name].SetValue(game.Parameters[name].GetValueVector3());
            _effect.Parameters[Pictures[0]].SetValue(terrain._diffuseAlpha);
            _effect.Parameters[Pictures[1]].SetValue(terrain._normalSpec);
            _effect.Parameters[Pictures[2]].SetValue(terrain._mipMapNormals);
            _effect.Parameters[Pictures[3]].SetValue(terrain._mipMapDiffuse);
            Texture2D heights = Sheet.Heights;
            _effect.Parameters["HeightTexture"].SetValue(heights ?? _flat);
            _effect.Parameters["Relief"].SetValue(heights == null ? 0f : Sheet.Relief);
        }

        static void DrawFaces(GraphicsDevice device, Vector3 corner, ShapeMesh.Faces faces, string pass)
        {
            if (faces.Buffer == null)
            {
                if (faces.Fresh == null) return;
                VertexBuffer buffer = new VertexBuffer(device, ShapeVertex.Declaration, faces.Count, BufferUsage.WriteOnly);
                try { buffer.SetData(faces.Fresh); }
                catch { buffer.Dispose(); throw; }
                faces.Buffer = buffer;
                faces.Fresh = null;     // the game has little memory to spare
            }
            _effect.Parameters["WorldBase"].SetValue(corner);
            _effect.CurrentTechnique.Passes[pass].Apply();
            device.SetVertexBuffer(faces.Buffer);
            for (int from = 0; from < faces.Count; from += MostCorners)
            {
                int corners = Math.Min(MostCorners, faces.Count - from);
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, from, 0, corners, 0, corners / 2);
            }
        }

        /// <summary>Writes the distance of every slab and stair near the eye into the picture that is being drawn.</summary>
        public static void DrawDistance(GraphicsDevice device, BlockTerrain terrain, Matrix toScreen, Vector3 eye, float reach)
        {
            if (!Marks.AnyShapes || _effect == null || _failed) return;
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;
            device.RasterizerState = RasterizerState.CullCounterClockwise;
            device.Indices = terrain._staticIB;
            _effect.Parameters["World"].SetValue(Matrix.Identity);
            _effect.Parameters["View"].SetValue(toScreen);
            _effect.Parameters["Projection"].SetValue(Matrix.Identity);
            Frustum.Matrix = toScreen;
            for (int i = 0; i < terrain._chunks.Length; i++)
            {
                RenderChunk chunk = terrain._chunks[i].GetChunk();
                try
                {
                    ShapeMesh.Faces faces = ShapeMesh.Of(chunk);
                    if (faces == null) continue;
                    Vector3 corner = chunk._basePosition;
                    float dx = Math.Max(Math.Max(corner.X - eye.X, eye.X - corner.X - 16), 0), dz = Math.Max(Math.Max(corner.Z - eye.Z, eye.Z - corner.Z - 16), 0);
                    if (dx * dx + dz * dz <= reach * reach && chunk.TouchesFrustum(Frustum)) DrawFaces(device, corner, faces, "Distance");
                }
                finally
                {
                    chunk.Release();
                }
            }
        }

        [HarmonyPatch(typeof(RenderChunk), "Draw")]
        static class ChunkPatch
        {
            static void Postfix(RenderChunk __instance, bool fancy)
            {
                if (fancy || !Marks.AnyShapes || _effect == null || _failed) return;
                ShapeMesh.Faces faces = ShapeMesh.Of(__instance);
                if (faces != null) Seen.Add(new KeyValuePair<Vector3, ShapeMesh.Faces>(__instance._basePosition, faces));
            }
        }

        [HarmonyPatch(typeof(BlockTerrain), "Draw")]
        static class LandPatch
        {
            static void Prefix()
            {
                Seen.Clear();
                ShapeMesh.Faces old;
                while (Old.TryDequeue(out old))
                {
                    if (old.Buffer != null) old.Buffer.Dispose();
                    old.Buffer = null;
                    old.Fresh = null;
                    old.Count = 0;
                }
            }

            static void Postfix(BlockTerrain __instance, GraphicsDevice device, Matrix view, Matrix projection)
            {
                _latest = __instance._effect;
                if (Seen.Count == 0 || _failed) return;
                BlendState blend = device.BlendState;
                try
                {
                    TakeOver(__instance, __instance._effect);
                    _effect.Parameters["World"].SetValue(Matrix.Identity);
                    _effect.Parameters["View"].SetValue(view);
                    _effect.Parameters["Projection"].SetValue(projection);
                    _effect.Parameters["EyePosition"].SetValue(__instance.EyePos);
                    _effect.Parameters["HeldLight"].SetValue(Vector2.One);
                    _effect.Parameters["Up"].SetValue(Vector3.Up);
                    device.BlendState = BlendState.Opaque;
                    device.Indices = __instance._staticIB;
                    foreach (KeyValuePair<Vector3, ShapeMesh.Faces> chunk in Seen) DrawFaces(device, chunk.Key, chunk.Value, "Plain");
                    _failures = 0;
                }
                catch (Exception ex)
                {
                    // One frame can fail when memory is short, so do not give up at once: these blocks stay solid when unseen.
                    _failed = ++_failures >= 100;
                    if (_failures == 1 || _failed) Log.Error(_failed ? "Slabs and stairs are not drawn from now on" : "Slabs and stairs could not be drawn; trying again", ex);
                }
                finally
                {
                    device.BlendState = blend;
                    Seen.Clear();
                }
            }
        }

        /// <summary>One block in the hand, or lying on the ground.</summary>
        public static void DrawSingle(GraphicsDevice device, VertexBuffer corners, Matrix world, Matrix view, Matrix projection, Vector2 light)
        {
            BlockTerrain terrain = BlockTerrain.Instance;
            if (_effect == null || _failed || terrain == null || _latest == null) return;
            TakeOver(terrain, _latest);
            // The light is worked out from the block's own point of view.
            Matrix inside = Matrix.Invert(world);
            Vector3 eye = Vector3.Transform(Matrix.Invert(view).Translation, inside), sun = Vector3.TransformNormal(_latest.Parameters["LightDirection"].GetValueVector3(), inside);
            if (sun.LengthSquared() > 0) sun.Normalize();
            _effect.Parameters["World"].SetValue(world);
            _effect.Parameters["View"].SetValue(view);
            _effect.Parameters["Projection"].SetValue(projection);
            _effect.Parameters["WorldBase"].SetValue(Vector3.Zero);
            _effect.Parameters["EyePosition"].SetValue(eye);
            _effect.Parameters["LightDirection"].SetValue(sun);
            _effect.Parameters["HeldLight"].SetValue(light);
            Vector3 up = Vector3.TransformNormal(Vector3.Up, inside);
            if (up.LengthSquared() > 0) up.Normalize();
            _effect.Parameters["Up"].SetValue(up);
            device.Indices = terrain._staticIB;
            _effect.CurrentTechnique.Passes[0].Apply();
            device.SetVertexBuffer(corners);
            device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, corners.VertexCount, 0, corners.VertexCount / 2);
        }
    }

    /// <summary>A block in the hand or on the ground, whole, slab or stairs.</summary>
    class SmallBlock : Entity
    {
        readonly BlockItemClass _item;
        readonly float _scale;
        readonly bool _mine;
        Vector2 _light = Vector2.One;

        public SmallBlock(BlockItemClass item, float scale, bool mine)
        {
            _item = item;
            _scale = scale;
            _mine = mine;
            DrawPriority = mine ? 602 : 600;        // as the game's own small blocks
        }

        protected override void OnUpdate(GameTime gameTime)
        {
            BlockTerrain terrain = BlockTerrain.Instance;
            if (terrain != null && terrain.IsReady)
            {
                Vector2 light = terrain.GetLightAtPoint(_mine ? CastleMinerZGame.Instance.LocalPlayer.FPSCamera.WorldPosition : WorldPosition);
                _light = new Vector2(light.X, Math.Max(0.5f, light.Y));
            }
            base.OnUpdate(gameTime);
        }

        public override void Draw(GraphicsDevice device, GameTime gameTime, Matrix view, Matrix projection)
        {
            ShapeRenderer.DrawSingle(device, _item.Corners(device), Matrix.CreateScale(_scale) * LocalToWorld, view, projection, _light);
        }
    }
}

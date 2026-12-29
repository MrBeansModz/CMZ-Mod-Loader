using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using CMZLoader;
using DNA;

namespace Meadow
{
    /// <summary>
    /// What other mods know about the land: farmland, where nothing else may grow, and the water of the lakes. They are found
    /// by name, because they may be missing, and an unknown version of one only means that plants do not notice it.
    /// </summary>
    class Neighbors
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const double FarmEvery = 0.08;
        static readonly string[] FarmLists = { "All", "AllFarmland", "AllBoosts" };

        /// <summary>One of the farm's lists. The type of its values belongs to the other mod.</summary>
        abstract class Soils
        {
            public abstract void Add(HashSet<long> places);
        }

        class Soils<T> : Soils
        {
            readonly Func<Dictionary<IntVector3, T>> _get;

            public Soils(MethodInfo get) { _get = (Func<Dictionary<IntVector3, T>>)Delegate.CreateDelegate(typeof(Func<Dictionary<IntVector3, T>>), get); }

            public override void Add(HashSet<long> places)
            {
                Dictionary<IntVector3, T> all = _get();
                if (all == null) return;
                foreach (KeyValuePair<IntVector3, T> kv in all) places.Add(Pack(kv.Key));
            }
        }

        readonly List<Soils> _farm = new List<Soils>();
        HashSet<long> _soils = new HashSet<long>(), _before = new HashSet<long>();
        double _nextFarm;

        FieldInfo _waterMod, _waterLakes;
        Func<object, int, int, ulong[]> _wet;       // lakes, a block's x and z -> the water in its chunk, or null
        Func<object, int> _lowestOf;                // the layer of a column's lowest bit. It can differ from world to world
        FieldInfo _shapes;
        readonly ulong[][] _around = new ulong[9][];

        public bool HasFarm { get { return _farm.Count > 0; } }
        public bool HasWater { get { return _wet != null; } }

        public Neighbors()
        {
            try { FindFarm(); }
            catch (Exception ex) { FarmFailed(ex); }
            try { FindWater(); }
            catch (Exception ex) { WaterFailed(ex); }
            // The loader hands on what the mod with slabs and stairs knows. Older loaders do not have this.
            Type looks = Find("CMZLoader.BlockLooks");
            _shapes = looks == null ? null : looks.GetField("Reader", Any);
            if (_shapes != null && _shapes.FieldType != typeof(Func<int, int, int, int>)) _shapes = null;
        }

        /// <summary>Null while there are no slabs and stairs. See BlockView.Reader.</summary>
        public Func<int, int, int, int> ShapeReader() { return _shapes == null ? null : (Func<int, int, int, int>)_shapes.GetValue(null); }

        static Type Find(string name)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = a.GetType(name, false);
                if (t != null) return t;
            }
            return null;
        }

        void FarmFailed(Exception ex)
        {
            _farm.Clear();
            Log.Error("Meadow cannot see the farmland of Mystical Farming, so grass may stand between the crops", ex);
        }

        void WaterFailed(Exception ex)
        {
            _wet = null;
            Log.Error("Meadow cannot see the lakes of New Worlds, so they have no reeds and lily pads", ex);
        }

        // ---- Mystical Farming ----

        void FindFarm()
        {
            Type field = Find("MysticalFarming.CropField");
            if (field == null) return;
            foreach (string name in FarmLists)
            {
                PropertyInfo list = field.GetProperty(name, Any);
                if (list == null) continue;         // older versions have no farmland
                Type[] of = list.PropertyType.GetGenericArguments();
                if (of.Length != 2 || of[0] != typeof(IntVector3)) throw new MissingMemberException(field.FullName, name);
                _farm.Add((Soils)Activator.CreateInstance(typeof(Soils<>).MakeGenericType(of[1]), list.GetGetMethod(true)));
            }
        }

        static long Pack(IntVector3 p) { return (long)(p.X & 0xFFFFFFF) << 36 | (long)(p.Z & 0xFFFFFFF) << 8 | (long)(p.Y + 64 & 0xFF); }
        static int X(long p) { return (int)(p >> 32) >> 4; }
        static int Z(long p) { return (int)(p << 28 >> 32) >> 4; }

        /// <summary>Tells about every soil that was planted or cleared since the last time.</summary>
        public void Follow(double now, Action<int, int> changed)
        {
            if (_farm.Count == 0 || now < _nextFarm) return;
            _nextFarm = now + FarmEvery;
            try
            {
                HashSet<long> old = _soils;
                _soils = _before;
                _before = old;
                _soils.Clear();
                foreach (Soils s in _farm) s.Add(_soils);
                foreach (long p in _soils) if (!old.Contains(p)) changed(X(p) >> 4, Z(p) >> 4);
                foreach (long p in old) if (!_soils.Contains(p)) changed(X(p) >> 4, Z(p) >> 4);
            }
            catch (Exception ex) { FarmFailed(ex); }
        }

        public void FillTaken(BlockView view)
        {
            view.Taken.Clear();
            int x0 = view.ChunkX * 16, z0 = view.ChunkZ * 16;
            foreach (long p in _soils)
            {
                int x = X(p) - x0, z = Z(p) - z0, y = (int)(p & 0xFF) - 64 - view.BottomY;
                if (x >= -1 && x <= 16 && z >= -1 && z <= 16 && y >= 0 && y < BlockView.Height) view.Taken.Add(BlockView.Key(x, y, z));
            }
        }

        // ---- New Worlds ----

        void FindWater()
        {
            Type mod = Find("NewWorlds.NewWorldsMod");
            if (mod == null) return;
            _waterMod = Need(mod.GetField("_me", Any), "_me");
            _waterLakes = Need(mod.GetField("_lakes", Any), "_lakes");
            Type lakes = _waterLakes.FieldType;
            MethodInfo find = Need(lakes.GetMethod("Find", Any, null, new[] { typeof(int), typeof(int) }, null), "Find");
            FieldInfo wet = Need(find.ReturnType.GetField("Wet", Any), "Wet");
            // Up to version 0.3 all worlds had the same sea, and Lowest was a constant.
            FieldInfo lowest = lakes.GetField("Lowest", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            int oldLowest = lowest != null ? 0 : (int)Need(Need(mod.Assembly.GetType("NewWorlds.Land"), "Land").GetField("Sea", Any), "Sea").GetRawConstantValue() - 63;

            // lakes.Find(x, z), and its Wet unless it is null. Made into a method, because plain reflection makes garbage on each call.
            ParameterExpression from = Expression.Parameter(typeof(object)), x = Expression.Parameter(typeof(int)), z = Expression.Parameter(typeof(int));
            _lowestOf = Expression.Lambda<Func<object, int>>(lowest != null
                ? (Expression)Expression.Field(Expression.Convert(from, lakes), lowest) : Expression.Constant(oldLowest), from).Compile();
            ParameterExpression pool = Expression.Variable(find.ReturnType);
            _wet = Expression.Lambda<Func<object, int, int, ulong[]>>(Expression.Block(typeof(ulong[]), new[] { pool },
                Expression.Assign(pool, Expression.Call(Expression.Convert(from, lakes), find, x, z)),
                Expression.Condition(Expression.ReferenceEqual(pool, Expression.Constant(null, find.ReturnType)),
                    Expression.Constant(null, typeof(ulong[])), Expression.Field(pool, wet))), from, x, z).Compile();
        }

        static T Need<T>(T member, string name) where T : class
        {
            if (member == null) throw new MissingMemberException("New Worlds", name);
            return member;
        }

        public void FillWater(BlockView view)
        {
            for (int i = 0; i < view.Water.Length; i++) view.Water[i] = -1;
            if (_wet == null) return;
            try
            {
                object mod = _waterMod.GetValue(null);
                object lakes = mod == null ? null : _waterLakes.GetValue(mod);
                if (lakes == null) return;         // this world has no lakes
                int lowest = _lowestOf(lakes);
                for (int i = 0; i < 9; i++) _around[i] = _wet(lakes, (view.ChunkX + i % 3 - 1) * 16, (view.ChunkZ + i / 3 - 1) * 16);
                for (int z = -1; z <= 16; z++)
                    for (int x = -1; x <= 16; x++)
                    {
                        ulong[] wet = _around[(x + 16 >> 4) + (z + 16 >> 4) * 3];
                        if (wet == null) continue;
                        ulong bits = wet[(x & 15) + (z & 15) * 16];
                        if (bits != 0) view.Water[BlockView.Column(x, z)] = lowest + Highest(bits);
                    }
            }
            catch (Exception ex) { WaterFailed(ex); }
        }

        static int Highest(ulong bits)
        {
            int n = 0;
            for (int half = 32; half > 0; half >>= 1) if (bits >> half != 0) { bits >>= half; n += half; }
            return n;
        }
    }
}

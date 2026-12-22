using Mafi.Base;
using Mafi.Core.Entities.Static;

namespace TallRetainingWalls
{
    /// <summary>One wall shape. Costs are those of the vanilla 5-high wall and get scaled by height.</summary>
    public sealed class WallShape
    {
        public readonly string Key;
        public readonly string Name;
        public readonly StaticEntityProto.ID VanillaId;
        public readonly string VanillaPrefab;
        public readonly int LengthTiles;
        public readonly int CollapseThreshold;
        public readonly int Iron;
        public readonly int Concrete;
        /// <summary>Terrain vertices around the wall, '#' marks the ones where terrain can't slide.</summary>
        public readonly string[] RetainedVertices;

        private WallShape(string key, string name, StaticEntityProto.ID vanillaId, string vanillaPrefab,
            int lengthTiles, int collapseThreshold, int iron, int concrete, params string[] retainedVertices)
        {
            Key = key;
            Name = name;
            VanillaId = vanillaId;
            VanillaPrefab = vanillaPrefab;
            LengthTiles = lengthTiles;
            CollapseThreshold = collapseThreshold;
            Iron = iron;
            Concrete = concrete;
            RetainedVertices = retainedVertices;
        }

        private const string DIR = "Assets/Base/Buildings/RetainingWalls/";

        public static readonly WallShape[] All =
        {
            new WallShape("Short", "short", Ids.Buildings.RetainingWallStraight1, DIR + "RetainingWall2m.prefab",
                1, 1, 2, 6, "..", "##", ".."),
            new WallShape("Long", "long", Ids.Buildings.RetainingWallStraight4, DIR + "RetainingWall8m.prefab",
                4, 3, 6, 24, ".....", "#####", "....."),
            new WallShape("Corner", "corner", Ids.Buildings.RetainingWallCorner, DIR + "RetainingWallCorner.prefab",
                2, 0, 3, 12, ".#.", ".##", "..."),
            new WallShape("Cross", "cross", Ids.Buildings.RetainingWallCross, DIR + "RetainingWallXing.prefab",
                2, 0, 3, 12, ".#.", "###", ".#."),
            new WallShape("Tee", "tee", Ids.Buildings.RetainingWallTee, DIR + "RetainingWallTee.prefab",
                2, 0, 3, 12, ".#.", "###", "..."),
        };
    }

    public sealed class WallHeight
    {
        public const int VANILLA_TILES = 5;

        public readonly int Tiles;
        /// <summary>Repeats of the shaft texture. Must be odd, picked to keep panels close to vanilla size.</summary>
        public readonly int TextureBands;

        private WallHeight(int tiles, int textureBands)
        {
            Tiles = tiles;
            TextureBands = textureBands;
        }

        public static readonly WallHeight[] All =
        {
            new WallHeight(10, 3),
            new WallHeight(15, 3),
            new WallHeight(20, 5),
        };

        // Neither path exists in any bundle, WallAssets registers them when a game starts.
        public string PrefabPath(WallShape shape) => $"Assets/TallRetainingWalls/{shape.Key}{Tiles}.prefab";
        public string IconPath(WallShape shape) => $"Assets/TallRetainingWalls/{shape.Key}{Tiles}.png";
        // No "TallRetainingWalls." prefix here: when the mod is missing, the game builds a placeholder from this ID and
        // rejects IDs with a period, which would make saves unloadable without the mod. Never change these IDs.
        public string ProtoId(WallShape shape) => $"TallRetainingWalls_{shape.Key}{Tiles}";
        /// <summary>ID used by version 1.0.0.</summary>
        public string OldProtoId(WallShape shape) => $"TallRetainingWalls.{shape.Key}{Tiles}";
    }
}

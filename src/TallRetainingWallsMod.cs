using Mafi;
using Mafi.Base;
using Mafi.Base.Prototypes.Buildings;
using Mafi.Collections.ImmutableCollections;
using Mafi.Core;
using Mafi.Core.Entities;
using Mafi.Core.Entities.Static;
using Mafi.Core.Entities.Static.Layout;
using Mafi.Core.Mods;
using Mafi.Core.Prototypes;
using Mafi.Core.Research;
using Mafi.Unity;

namespace TallRetainingWalls
{
    public sealed class TallRetainingWallsMod : DataOnlyMod, IMod
    {
        public TallRetainingWallsMod(ModManifest manifest) : base(manifest) { }

        public override void RegisterPrototypes(ProtoRegistrator registrator)
        {
            ProtosDb db = registrator.PrototypesDb;
            ImmutableArray<ToolbarEntryData> categories =
                registrator.GetCategoriesProtos(IdsCore.ToolbarCategories.Terraforming);
            // Saves with this research already done get the new walls too, the game re-checks unlocks on load.
            ResearchNodeProto research = db.GetOrThrow<ResearchNodeProto>(Ids.Research.RetainingWalls);

            foreach (WallHeight height in WallHeight.All)
            {
                RetainingWallProto previous = null;
                foreach (WallShape shape in WallShape.All)
                {
                    RetainingWallProto wall = db.Add(createWall(registrator, shape, height, categories));
                    research.AddProtoToUnlock(wall);
                    // Same as vanilla, shapes of one height share a single toolbar group.
                    previous?.SetNextTierIndirect(wall);
                    previous = wall;
                }
            }
        }

        // DataOnlyMod has an empty, non-virtual version of this, hence the explicit implementation.
        void IMod.RegisterDependencies(DependencyResolverBuilder depBuilder, ProtosDb protosDb, bool gameWasLoaded)
        {
            if (gameWasLoaded) OldSaveSupport.Register(protosDb);
        }

        public override void EarlyInit(DependencyResolver resolver)
        {
            if (resolver.TryResolve(out AssetsDb assetsDb))
            {
                WallAssets.Register(assetsDb);
            }
        }

        private static RetainingWallProto createWall(ProtoRegistrator registrator, WallShape shape, WallHeight height,
            ImmutableArray<ToolbarEntryData> categories)
        {
            var id = new StaticEntityProto.ID(height.ProtoId(shape));
            Proto.Str strings = Proto.CreateStr(id, $"Retaining wall {height.Tiles} ({shape.Name})",
                "Prevents terrain from collapsing. Can be placed below the surface before mining, or above it to dump "
                + $"against. The placement elevation is adjustable. Holds up to {height.Tiles} units of height and "
                + "collapses beyond that or if it is overfilled.");

            int scale = height.Tiles / WallHeight.VANILLA_TILES;
            EntityCostsTpl costs = new EntityCostsTpl.Builder()
                .Product(shape.Iron * scale, Ids.Products.Iron)
                .Product(shape.Concrete * scale, Ids.Products.ConcreteSlab);

            var graphics = new LayoutEntityProto.Gfx(
                height.PrefabPath(shape),
                customIconPath: height.IconPath(shape),
                categories: categories,
                useInstancedRendering: true);

            return new RetainingWallProto(id, strings, createLayout(registrator, shape, height.Tiles),
                costs.MapToEntityCosts(registrator), graphics);
        }

        private static EntityLayout createLayout(ProtoRegistrator registrator, WallShape shape, int tiles)
        {
            var token = new CustomLayoutToken("(W)", (p, h) => new LayoutTokenSpec(
                heightFrom: -tiles - 1,
                heightToExcl: 1,
                constraint: LayoutTileConstraint.Ground | LayoutTileConstraint.NoRubbleAfterCollapse,
                minTerrainHeight: -tiles,
                maxTerrainHeight: 0));

            var layoutParams = new EntityLayoutParams(
                customTokens: new[] { token },
                customVertexDataLayout: shape.RetainedVertices,
                customVertexTransformFn: (vertex, c) =>
                    c == '#' ? vertex.WithExtraConstraint(LayoutTileConstraint.DisableTerrainPhysics) : vertex,
                customCollapseVerticesThreshold: shape.CollapseThreshold);

            string row = "";
            for (int i = 0; i < shape.LengthTiles; i++) row += "(W)";
            return registrator.LayoutParser.ParseLayoutOrThrow(layoutParams, row, row);
        }
    }
}

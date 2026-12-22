using System;
using System.Collections.Generic;
using System.Reflection;
using Mafi;
using Mafi.Collections;
using Mafi.Core.Factory.Recipes;
using Mafi.Core.Prototypes;

namespace TallRetainingWalls
{
    /// <summary>
    /// Lets saves made with 1.0.0 load. That version had a period in its wall IDs, see <see cref="WallHeight.ProtoId"/>.
    ///
    /// The game can swap old IDs for new ones while reading a save and does so for any prototype, but its public way to
    /// register swaps only accepts recipes. So the walls are added to the finished table directly.
    /// </summary>
    internal static class OldSaveSupport
    {
        /// <summary>Must run after prototypes are registered and before the save is read.</summary>
        public static void Register(ProtosDb db)
        {
            var map = new Dict<RecipeProto.ID, RecipeProto.ID>();
            foreach (WallHeight height in WallHeight.All)
            {
                foreach (WallShape shape in WallShape.All)
                {
                    map.Add(new RecipeProto.ID(height.OldProtoId(shape)), new RecipeProto.ID(height.ProtoId(shape)));
                }
            }

            MethodInfo setter = typeof(ProtosDb).GetProperty(nameof(ProtosDb.RecipeMigrations))?.GetSetMethod(nonPublic: true);
            if (setter == null)
            {
                Log.Error("TallRetainingWalls: this game version does not support converting saves made with 1.0.0.");
                return;
            }
            // Entries apply to saves older than their version. 1.0.0 saves can come from the current game version, so
            // the entry always applies. It has to be last, the table is sorted by version.
            IReadOnlyDictionary<RecipeProto.ID, RecipeProto.ID> entry = map;
            setter.Invoke(db, new object[] { db.RecipeMigrations.Add((int.MaxValue, entry)) });
        }
    }
}

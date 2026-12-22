using System;
using System.Collections.Generic;
using Mafi;
using Mafi.Unity;
using UnityEngine;

namespace TallRetainingWalls
{
    /// <summary>
    /// Derives models and icons from the installed game's own walls when a game starts, so the mod ships no assets.
    /// </summary>
    internal static class WallAssets
    {
        private const float UNITS_PER_TILE = 2f;
        // Anywhere along the vanilla shaft, which spans -9 to about 0.75.
        private const float CUT_Y = -5f;

        private static readonly List<UnityEngine.Object> s_created = new List<UnityEngine.Object>();

        public static void Register(AssetsDb assetsDb)
        {
            // Each game start rebuilds everything, the previous game's materials may have been unloaded.
            foreach (UnityEngine.Object obj in s_created)
            {
                if (obj) UnityEngine.Object.Destroy(obj);
            }
            s_created.Clear();

            foreach (WallShape shape in WallShape.All)
            {
                GameObject vanilla = assetsDb.GetSharedPrefabOrThrow(shape.VanillaPrefab);
                string vanillaIconPath = $"Assets/Unity/Generated/Icons/LayoutEntity/{shape.VanillaId.Value}.png";
                bool hasIcon = assetsDb.TryGetSharedAsset(vanillaIconPath, out Texture2D vanillaIcon);

                foreach (WallHeight height in WallHeight.All)
                {
                    string name = shape.Key + height.Tiles;
                    // A cosmetic failure must not block a save with these walls from loading, use vanilla visuals then.
                    GameObject prefab = vanilla;
                    try
                    {
                        prefab = createPrefab(vanilla, name, height);
                    }
                    catch (Exception ex)
                    {
                        Log.Exception(ex, $"TallRetainingWalls: failed to build model '{name}', using vanilla model.");
                    }
                    assetsDb.SetRuntimeOverride(height.PrefabPath(shape), prefab);

                    if (!hasIcon) continue;
                    Texture2D icon = vanillaIcon;
                    try
                    {
                        icon = createIcon(vanillaIcon, name, height.Tiles);
                    }
                    catch (Exception ex)
                    {
                        Log.Exception(ex, $"TallRetainingWalls: failed to build icon '{name}', using vanilla icon.");
                    }
                    assetsDb.SetRuntimeOverride(height.IconPath(shape), icon);
                }
            }
            Log.Info($"TallRetainingWalls: registered {WallShape.All.Length * WallHeight.All.Length} walls.");
        }

        private static GameObject createPrefab(GameObject vanilla, string name, WallHeight height)
        {
            float extra = (height.Tiles - WallHeight.VANILLA_TILES) * UNITS_PER_TILE;

            GameObject go = UnityEngine.Object.Instantiate(vanilla);
            s_created.Add(go);
            go.name = "TallRetainingWall" + name;
            // Only a template to clone from, must not be visible and must survive scene changes.
            go.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(go);

            foreach (MeshFilter filter in go.GetComponentsInChildren<MeshFilter>(includeInactive: true))
            {
                filter.sharedMesh = extendMesh(filter.sharedMesh, extra, height.TextureBands);
            }
            foreach (BoxCollider box in go.GetComponentsInChildren<BoxCollider>(includeInactive: true))
            {
                box.size += new Vector3(0f, extra, 0f);
                box.center -= new Vector3(0f, extra / 2f, 0f);
            }
            return go;
        }

        private static Mesh extendMesh(Mesh source, float extra, int bands)
        {
            Vector3[] pos = source.vertices;
            Vector3[] nor = source.normals;
            Vector4[] tan = source.tangents;
            Vector2[] uv = source.uv;

            var verts = new Vtx[pos.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i] = new Vtx
                {
                    Px = pos[i].x, Py = pos[i].y, Pz = pos[i].z,
                    Nx = nor[i].x, Ny = nor[i].y, Nz = nor[i].z,
                    Tx = tan[i].x, Ty = tan[i].y, Tz = tan[i].z, Tw = tan[i].w,
                    U = uv[i].x, V = uv[i].y,
                };
            }

            var outVerts = new List<Vtx>();
            var outTris = new List<int>();
            ShaftExtender.Extend(verts, source.triangles, CUT_Y, extra, bands, outVerts, outTris);

            pos = new Vector3[outVerts.Count];
            nor = new Vector3[outVerts.Count];
            tan = new Vector4[outVerts.Count];
            uv = new Vector2[outVerts.Count];
            for (int i = 0; i < pos.Length; i++)
            {
                Vtx v = outVerts[i];
                pos[i] = new Vector3(v.Px, v.Py, v.Pz);
                nor[i] = new Vector3(v.Nx, v.Ny, v.Nz).normalized;
                Vector3 t = new Vector3(v.Tx, v.Ty, v.Tz).normalized;
                tan[i] = new Vector4(t.x, t.y, t.z, v.Tw);
                uv[i] = new Vector2(v.U, v.V);
            }

            // Stays readable, the game merges meshes on its own when setting up instanced rendering.
            var mesh = new Mesh { name = source.name + "+" + extra };
            s_created.Add(mesh);
            mesh.vertices = pos;
            mesh.normals = nor;
            mesh.tangents = tan;
            mesh.uv = uv;
            mesh.triangles = outTris.ToArray();
            mesh.RecalculateBounds();
            return mesh;
        }

        // 3x5 pixel digits, rows from the top, most significant bit on the left.
        private static readonly Dictionary<char, int[]> DIGITS = new Dictionary<char, int[]>
        {
            { '0', new[] { 7, 5, 5, 5, 7 } },
            { '1', new[] { 2, 6, 2, 2, 7 } },
            { '2', new[] { 7, 1, 7, 4, 7 } },
            { '5', new[] { 7, 4, 7, 1, 7 } },
        };

        /// <summary>Vanilla icon with the height stamped in a corner, all heights would look the same otherwise.</summary>
        private static Texture2D createIcon(Texture2D source, string name, int number)
        {
            int w = source.width, h = source.height;
            // Shipped icons aren't readable by the CPU, so take a copy through the GPU.
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            var icon = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = "TallRetainingWallIcon" + name,
                wrapMode = TextureWrapMode.Clamp,
            };
            s_created.Add(icon);
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                icon.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }

            Color32[] px = icon.GetPixels32();
            string text = number.ToString();
            int s = Math.Max(1, h / 16);
            int boxW = (text.Length * 4 + 1) * s, boxH = 7 * s;
            fill(px, w, h, w - boxW, 0, boxW, boxH, new Color32(20, 20, 20, 255));
            for (int c = 0; c < text.Length; c++)
            {
                int[] rows = DIGITS[text[c]];
                for (int y = 0; y < 5; y++)
                {
                    for (int x = 0; x < 3; x++)
                    {
                        if ((rows[y] >> (2 - x) & 1) == 0) continue;
                        fill(px, w, h, w - boxW + (1 + c * 4 + x) * s, (5 - y) * s, s, s,
                            new Color32(255, 200, 60, 255));
                    }
                }
            }
            icon.SetPixels32(px);
            icon.Apply();
            return icon;
        }

        private static void fill(Color32[] px, int w, int h, int x0, int y0, int fw, int fh, Color32 color)
        {
            for (int y = Math.Max(0, y0); y < Math.Min(h, y0 + fh); y++)
            {
                for (int x = Math.Max(0, x0); x < Math.Min(w, x0 + fw); x++) px[y * w + x] = color;
            }
        }
    }
}

using System;
using System.Collections.Generic;

namespace TallRetainingWalls
{
    public struct Vtx
    {
        public float Px, Py, Pz;
        public float Nx, Ny, Nz;
        public float Tx, Ty, Tz, Tw;
        public float U, V;

        public static Vtx Lerp(Vtx a, Vtx b, float t)
        {
            return new Vtx
            {
                Px = a.Px + (b.Px - a.Px) * t, Py = a.Py + (b.Py - a.Py) * t, Pz = a.Pz + (b.Pz - a.Pz) * t,
                Nx = a.Nx + (b.Nx - a.Nx) * t, Ny = a.Ny + (b.Ny - a.Ny) * t, Nz = a.Nz + (b.Nz - a.Nz) * t,
                Tx = a.Tx + (b.Tx - a.Tx) * t, Ty = a.Ty + (b.Ty - a.Ty) * t, Tz = a.Tz + (b.Tz - a.Tz) * t,
                Tw = a.Tw,
                U = a.U + (b.U - a.U) * t, V = a.V + (b.V - a.V) * t,
            };
        }
    }

    /// <summary>
    /// Lengthens a wall mesh made of a cap, a tapered shaft and a foot. Cap and foot keep their exact shape and
    /// texture (the foot carries the red/white depth marking), only faces crossing <c>cutY</c> are rebuilt.
    ///
    /// The texture is an atlas, so UVs can't run past their island to tile. Instead the shaft is split into bands that
    /// play the panel texture down, up, down... An odd band count makes both ends meet the cap and foot seamlessly.
    ///
    /// Kept free of Unity types so it can be tested outside of the game.
    /// </summary>
    public static class ShaftExtender
    {
        private struct Quad
        {
            // Left and right shaft edges, top and bottom vertex index of each.
            public int TopL, BotL, TopR, BotR;
            public bool Flip;
        }

        private struct Candidate
        {
            public int TriA, TriB;
            public float Slant;
            public Quad Quad;
        }

        /// <returns>Number of shaft triangles that did not pair up into quads.</returns>
        public static int Extend(Vtx[] verts, int[] tris, float cutY, float extra, int bands,
            List<Vtx> outVerts, List<int> outTris)
        {
            if (bands < 1 || bands % 2 == 0) throw new ArgumentException("Band count must be odd.", nameof(bands));

            var moved = (Vtx[])verts.Clone();
            for (int i = 0; i < moved.Length; i++)
            {
                if (moved[i].Py < cutY) moved[i].Py -= extra;
            }

            var remap = new Dictionary<int, int>();
            var twoTops = new List<int>();
            var twoBots = new List<int>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int below = 0;
                for (int k = 0; k < 3; k++)
                {
                    if (verts[tris[t + k]].Py < cutY) below++;
                }
                if (below == 1) twoTops.Add(t);
                else if (below == 2) twoBots.Add(t);
                else
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int src = tris[t + k];
                        if (!remap.TryGetValue(src, out int dst))
                        {
                            dst = outVerts.Count;
                            outVerts.Add(moved[src]);
                            remap.Add(src, dst);
                        }
                        outTris.Add(dst);
                    }
                }
            }

            // Adjacent faces also share edges, so a triangle can have several possible partners. The real quad is
            // the one with the most upright sides.
            var candidates = new List<Candidate>();
            foreach (int a in twoTops)
            {
                foreach (int b in twoBots)
                {
                    if (tryMakeQuad(verts, tris, a, b, cutY, out Quad quad, out float slant))
                    {
                        candidates.Add(new Candidate { TriA = a, TriB = b, Slant = slant, Quad = quad });
                    }
                }
            }
            candidates.Sort((x, y) => x.Slant.CompareTo(y.Slant));

            var used = new HashSet<int>();
            foreach (Candidate c in candidates)
            {
                if (used.Contains(c.TriA) || used.Contains(c.TriB)) continue;
                used.Add(c.TriA);
                used.Add(c.TriB);
                emitQuad(moved, c.Quad, bands, outVerts, outTris);
            }

            int unpaired = 0;
            foreach (List<int> list in new[] { twoTops, twoBots })
            {
                foreach (int t in list)
                {
                    if (used.Contains(t)) continue;
                    unpaired++;
                    emitTriangle(moved, verts, tris, t, cutY, bands, outVerts, outTris);
                }
            }
            return unpaired;
        }

        private static bool tryMakeQuad(Vtx[] v, int[] tris, int a, int b, float cutY, out Quad quad, out float slant)
        {
            quad = default;
            slant = 0;

            int botShared = -1, botPos = 0;
            for (int k = 0; k < 3; k++)
            {
                if (v[tris[a + k]].Py < cutY) { botShared = tris[a + k]; botPos = k; }
            }
            int topShared = -1;
            int botOther = -1;
            bool hasBotShared = false;
            for (int k = 0; k < 3; k++)
            {
                int i = tris[b + k];
                if (v[i].Py >= cutY) topShared = i;
                else if (i == botShared) hasBotShared = true;
                else botOther = i;
            }
            if (!hasBotShared) return false;

            // Starting after the bottom vertex, the two tops come in winding order.
            int t1 = tris[a + (botPos + 1) % 3];
            int t2 = tris[a + (botPos + 2) % 3];
            int topOther;
            bool flip;
            if (t2 == topShared) { topOther = t1; flip = false; }
            else if (t1 == topShared) { topOther = t2; flip = true; }
            else return false;

            normal(v, tris, a, out float ax, out float ay, out float az);
            normal(v, tris, b, out float bx, out float by, out float bz);
            if (ax * bx + ay * by + az * bz < 0.95f) return false;

            quad = new Quad { TopL = topOther, BotL = botShared, TopR = topShared, BotR = botOther, Flip = flip };
            slant = horizontal(v[topOther], v[botShared]) + horizontal(v[topShared], v[botOther]);
            return true;
        }

        private static void emitQuad(Vtx[] v, Quad q, int bands, List<Vtx> outVerts, List<int> outTris)
        {
            for (int k = 0; k < bands; k++)
            {
                int start = outVerts.Count;
                outVerts.Add(onEdge(v[q.TopL], v[q.BotL], k, k, bands, linearU: false));
                outVerts.Add(onEdge(v[q.TopR], v[q.BotR], k, k, bands, linearU: false));
                outVerts.Add(onEdge(v[q.TopR], v[q.BotR], k + 1, k, bands, linearU: false));
                outVerts.Add(onEdge(v[q.TopL], v[q.BotL], k + 1, k, bands, linearU: false));
                add(outTris, start, start + 1, start + 3, q.Flip);
                add(outTris, start + 1, start + 2, start + 3, q.Flip);
            }
        }

        /// <summary>
        /// Slivers where the arms of tee, cross and corner pieces meet. Their two sides converge, so repeating U would
        /// squash the texture to a line at every second band. U runs straight through instead.
        /// </summary>
        private static void emitTriangle(Vtx[] v, Vtx[] orig, int[] tris, int t, float cutY, int bands,
            List<Vtx> outVerts, List<int> outTris)
        {
            int below = 0;
            for (int k = 0; k < 3; k++)
            {
                if (orig[tris[t + k]].Py < cutY) below++;
            }
            bool apexIsBottom = below == 1;
            int apexPos = 0;
            for (int k = 0; k < 3; k++)
            {
                if (orig[tris[t + k]].Py < cutY == apexIsBottom) apexPos = k;
            }
            Vtx apex = v[tris[t + apexPos]];
            Vtx b1 = v[tris[t + (apexPos + 1) % 3]];
            Vtx b2 = v[tris[t + (apexPos + 2) % 3]];

            for (int k = 0; k < bands; k++)
            {
                int start = outVerts.Count;
                for (int step = k; step <= k + 1; step++)
                {
                    outVerts.Add(apexIsBottom ? onEdge(b1, apex, step, k, bands, true) : onEdge(apex, b1, step, k, bands, true));
                    outVerts.Add(apexIsBottom ? onEdge(b2, apex, step, k, bands, true) : onEdge(apex, b2, step, k, bands, true));
                }
                // Upper row is start, start + 1 and lower row start + 2, start + 3.
                bool upperIsPoint = !apexIsBottom && k == 0;
                bool lowerIsPoint = apexIsBottom && k == bands - 1;
                if (!upperIsPoint) add(outTris, start, start + 1, start + 2, !apexIsBottom);
                if (!lowerIsPoint) add(outTris, start + 1, start + 3, start + 2, !apexIsBottom);
            }
        }

        private static Vtx onEdge(Vtx top, Vtx bot, int step, int band, int bands, bool linearU)
        {
            float t = step / (float)bands;
            Vtx r = Vtx.Lerp(top, bot, t);
            // Even boundaries show the top of the panel texture, odd ones the bottom.
            float uvT = step % 2 == 0 ? 0f : 1f;
            r.V = top.V + (bot.V - top.V) * uvT;
            if (!linearU) r.U = top.U + (bot.U - top.U) * uvT;
            // V runs backwards in every second band, which would invert the normal map without this.
            if (band % 2 == 1) r.Tw = -r.Tw;
            return r;
        }

        private static void add(List<int> tris, int a, int b, int c, bool flip)
        {
            tris.Add(a);
            tris.Add(flip ? c : b);
            tris.Add(flip ? b : c);
        }

        private static float horizontal(Vtx a, Vtx b)
        {
            float x = a.Px - b.Px, z = a.Pz - b.Pz;
            return (float)Math.Sqrt(x * x + z * z);
        }

        private static void normal(Vtx[] v, int[] tris, int t, out float x, out float y, out float z)
        {
            Vtx a = v[tris[t]], b = v[tris[t + 1]], c = v[tris[t + 2]];
            float e1x = b.Px - a.Px, e1y = b.Py - a.Py, e1z = b.Pz - a.Pz;
            float e2x = c.Px - a.Px, e2y = c.Py - a.Py, e2z = c.Pz - a.Pz;
            x = e1y * e2z - e1z * e2y;
            y = e1z * e2x - e1x * e2z;
            z = e1x * e2y - e1y * e2x;
            float len = (float)Math.Sqrt(x * x + y * y + z * z);
            if (len > 0) { x /= len; y /= len; z /= len; }
        }
    }
}

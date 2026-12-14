using System.Collections.Generic;
using UnityEngine;

public sealed partial class FerryWalk
{
    // 一只水燕共用一套以毫米标定的截面，其余十只复用拓扑，按各自的时钟展翅。
    // 局部坐标向前为正 Z，向上为正 Y。拍翼时绕肩、腕两级转动，尾羽单独开合。
    sealed class RiverSwifts
    {
        const int Sides = 10;
        const byte Body = 0, Wing = 1, Tail = 2;
        readonly List<Vector3> rest = new List<Vector3>();
        readonly List<Color32> pigments = new List<Color32>();
        readonly List<byte> joints = new List<byte>();
        readonly List<int> faces = new List<int>();
        readonly Mesh mesh;
        readonly Vector3[] points;
        readonly int count;
        [System.Serializable]
        sealed class PathTable
        {
            public int count = 0, knots = 0;
            public int[] centimetres = null;
        }
        readonly PathTable path;
        static Color32 Ink(byte r, byte g, byte b) => new Color32(r, g, b, 0);

        int Point(byte part, Vector3 v, Color32 ink)
        {
            int at = rest.Count;
            rest.Add(v * .001f);
            pigments.Add(ink);
            joints.Add(part);
            return at;
        }

        void Tri(int a, int b, int c)
        {
            faces.Add(a); faces.Add(b); faces.Add(c);
        }

        // 沿身体或单侧翅膀的生长方向依次放截面，首尾封口。
        void Ring(byte part, int begin, Vector3 center, Vector3 across, float height,
                  Color32 upper, Color32 under, bool last = false)
        {
            int at = rest.Count;
            for (int j = 0; j < Sides; j++)
            {
                float a = j * (2 * Mathf.PI / Sides);
                float t = Mathf.Cos(a), h = Mathf.Sin(a);
                var p = center + across * t + Vector3.up * (height * h);
                if (part == Wing)
                {
                    float camber = Mathf.Min(1, across.magnitude / 11);
                    p.y += (1 - t * t) * 2.1f * camber + (p.z - center.z) * .057f;
                }
                Point(part, p, Color32.Lerp(under, upper, E(-.6f, .23f, h)));
            }
            for (int j = 0; j < Sides; j++)
            {
                int a = at + j, b = at + (j + 1) % Sides;
                if (at > begin)
                {
                    Tri(a - Sides, b - Sides, a);
                    Tri(a, b - Sides, b);
                }
                if (j > 0 && j < Sides - 1)
                {
                    if (at == begin) Tri(at, b, a);
                    if (last) Tri(at, a, b);
                }
            }
        }

        void Trunk()
        {
            var back = Ink(40, 54, 67);
            var belly = Ink(207, 195, 167);
            var throat = Ink(156, 88, 58);
            var head = Ink(35, 43, 51);
            var bill = Ink(51, 46, 40);
            void Section(float z, float y, float r, float h, Color32 top, Color32 bottom, bool end = false)
                => Ring(Body, 0, new Vector3(0, y, z), Vector3.right * r, h, top, bottom, end);
            Section(-58,  1, 6,  4, back, back);
            Section(-46,  1, 10, 7, back, Ink(113, 111, 106));
            Section(-27,  0, 14, 12, Ink(48, 65, 76), belly);
            Section(-10, -1, 17, 16, back, belly);
            Section(  8, -1, 18, 18, back, belly);
            Section( 20,  0, 16, 16, head, belly);
            Section( 26,  2, 14, 13, head, back);
            Section( 34,  6, 14, 14, head, throat);
            Section( 43,  7, 13, 12, head, throat);
            Section( 50,  7,  9,  8, head, throat);
            Section( 53,  5,  7,  3, bill, bill);
            Section( 65,  4, .4f, .35f, bill, bill, true);
            for (int s = -1; s <= 1; s += 2)
            {
                var socket = new Vector3(12.45f * s, 9.2f, 43.4f);
                int first = rest.Count;
                var pupil = Ink(13, 13, 15);
                Ring(Body, first, socket - Vector3.forward * 2, Vector3.right * 1.1f, 1, pupil, pupil);
                Ring(Body, first, socket, Vector3.right * 2.5f, 2.4f, pupil, pupil);
                Ring(Body, first, socket + Vector3.forward * 2, Vector3.right * 1.1f, 1, pupil, pupil, true);
            }
        }

        // 羽轴稍高于羽片，根部互相搭接，尖端分开。两侧羽片按各自的法线次序连面。
        void Feather(byte part, Vector3 root, Vector3 end, float width, Color32 baseInk, Color32 tipInk)
        {
            var axis = end - root;
            var side = Vector3.Cross(Vector3.up, axis).normalized * width;
            int a = Point(part, root, baseInk);
            for (int row = 0; row < 2; row++)
            {
                float f = row == 0 ? .52f : .87f;
                Vector3 mid = Vector3.Lerp(root, end, f) + Vector3.up * (row == 0 ? 1.1f : .51f);
                Vector3 spread = side * (row == 0 ? 1 : .55f);
                var c = Color32.Lerp(baseInk, tipInk, f);
                Point(part, mid - spread, c);
                Point(part, mid + Vector3.up * .52f, c);
                Point(part, mid + spread, c);
            }
            Point(part, end, tipInk);
            Tri(a, a + 1, a + 2); Tri(a, a + 2, a + 3);
            for (int j = a + 1; j <= a + 2; j++)
            {
                Tri(j, j + 3, j + 1);
                Tri(j + 1, j + 3, j + 4);
            }
            Tri(a + 4, a + 7, a + 5); Tri(a + 5, a + 7, a + 6);
        }

        void Plumes(float s)
        {
            int first = rest.Count;
            var dark = Ink(42, 52, 66);
            var tips = Ink(42, 42, 46);
            var lining = Ink(88, 92, 96);
            void Span(float x, float y, float front, float rear, float thickness, bool last = false)
                => Ring(Wing, first, new Vector3(s * x, y, (front + rear) * .5f),
                    Vector3.back * (s * (front - rear) * .5f), thickness, dark, lining, last);
            Span( 10, 4, 30, -36, 5.8f);
            Span( 28, 6, 32, -30, 5.3f);
            Span( 48, 7, 39, -24, 4.6f);
            Span( 71, 7, 46, -18, 4.1f);
            Span( 88, 7, 49, -15, 3.2f);
            Span(102, 7, 47, -14, 2.9f);
            Span(123, 7, 39, -17, 2.2f);
            Span(149, 6, 23, -23, 1.7f);
            Span(171, 5,  2, -28, 1.2f);
            Span(187, 4,-20, -31, .8f);
            Span(197, 3,-39, -40, .36f, true);
            for (int j = 0; j < 7; j++)
            {
                float t = j / 6f;
                Feather(Wing, new Vector3(s * (72 + 64 * t), 6 - t, 12 + 4 * t),
                    new Vector3(s * (92 + 97 * t), 3 - 1.8f * t, -20 - 23 * t),
                    9 - 3 * t, lining, tips);
            }
            for (int j = 0; j < 5; j++)
            {
                float t = j / 4f;
                Feather(Tail, new Vector3(s * (1 + 7 * t), 2 - t, -36),
                    new Vector3(s * (2 + 31 * t), 3 + t * 4, -86 - 55 * t * t * t),
                    5.7f - 1.1f * t, dark, tips);
            }
        }

        public RiverSwifts(Material feathers)
        {
            var curves = Resources.Load<TextAsset>("Scape/SwallowPath");
            path = curves ? JsonUtility.FromJson<PathTable>(curves.text) : null;
            if (path == null || path.count != BirdCount || path.knots < 4 ||
                path.centimetres == null || path.centimetres.Length != path.knots * BirdCount)
                throw new System.IO.InvalidDataException("水燕飞行曲线不完整，请按最新渡口网格重建。");
            Trunk();
            Plumes(-1); Plumes(1);
            count = rest.Count;
            points = new Vector3[BirdCount * count];
            var colors = new Color32[points.Length];
            for (int i = 0; i < BirdCount; i++) pigments.CopyTo(colors, count * i);
            mesh = Moving("水燕", BirdCount, count, faces.ToArray(), feathers, new Vector2[points.Length], colors);
        }

        // 与验燕.py 相同的闭合样条。以平滑的较大值合并自由起伏与飞行下界，同时合并两条曲线的斜率。
        void LiftOverRoofs(int bird, float phase, ref float altitude, ref float slope)
        {
            int n = path.knots;
            float scale = n / (2 * Mathf.PI);
            float f = Mathf.Repeat(phase * scale, n);
            int k = Mathf.FloorToInt(f);
            float u = f - k;
            float At(int offset) => path.centimetres[bird * n + (k + n + offset) % n] * .01f;
            float a = At(-1), b = At(0), c = At(1), d = At(2);
            float c1 = c - a, c2 = 2*a - 5*b + 4*c - d, c3 = 3*b - 3*c + d - a;
            float lower = b + .5f * u * (c1 + u * (c2 + u * c3));
            float gap = altitude - lower;
            if (gap >= 1.25f) return;
            float blend = Mathf.Clamp01((gap + 1.25f) * .4f);
            altitude = lower + 1.25f * blend * blend;
            slope = Mathf.Lerp(.5f * scale * (c1 + u * (2*c2 + 3*u*c3)), slope, blend);
        }

        public void Fly(float time)
        {
            for (int i = 0; i < BirdCount; i++)
            {
                float speed = i < 6 ? .15f : .1135f;
                float phase = time * speed + i * .184f + (i < 6 ? .473f : 3.17f);
                float sn = Mathf.Sin(phase), cs = Mathf.Cos(phase);
                float rx = 16 + 1.53f * i, rz = 19 + i;
                float rise = phase * 3.3f + i, tide = phase * .81f;
                float h = 11.32f + Mathf.Sin(rise) * 1.315f + 2.47f * Mathf.Cos(tide);
                float slope = 4.3395f * Mathf.Cos(rise) - 2.0007f * Mathf.Sin(tide);
                LiftOverRoofs(i, phase, ref h, ref slope);
                var center = new Vector3(7 + sn * rx, h, 38 + cs * rz);
                var forward = new Vector3(cs * rx, slope, -sn * rz);
                // 从椭圆轨迹的实际切向定朝向，按横向加速度向弯心压翼。
                float bank = Mathf.Atan2(rx * rz * speed * speed, 9.81f * Mathf.Sqrt(forward.x*forward.x + forward.z*forward.z));
                float beat = time * (26.1f + .73f * (i % 4)) + 4.71f * i;
                float effort = E(-.68f, .83f, Mathf.Cos(time * 1.36f + i));
                float lift = Mathf.Sin(beat), recover = Mathf.Max(0, Mathf.Cos(beat)) * effort;
                var rotation = Quaternion.LookRotation(forward) * Quaternion.AngleAxis(-bank * Mathf.Rad2Deg, Vector3.forward);
                center.y -= .0054f * effort * lift;
                var basis = Matrix4x4.TRS(center, rotation, Vector3.one * (.93f + .026f * (i % 5)));
                float arm = .105f + effort * .66f * lift;
                float hand = .022f + effort * (.95f * Mathf.Sin(beat - .57f) - .13f);
                float ca = Mathf.Cos(arm), sa = Mathf.Sin(arm);
                float ch = Mathf.Cos(hand), sh = Mathf.Sin(hand);
                float sweep = recover * .61f, cw = Mathf.Cos(sweep), sw = Mathf.Sin(sweep);
                float fan = 1.06f - .28f * recover + .086f * Mathf.Sin(2 * phase);
                for (int j = 0; j < count; j++)
                {
                    Vector3 v = rest[j];
                    if (joints[j] == Wing)
                    {
                        float distance = Mathf.Abs(v.x);
                        float inner = Mathf.Min(distance, .086f) - .012f;
                        float outer = Mathf.Max(0, distance - .086f);
                        float y = v.y - .007f;
                        // 收翼时腕外侧向后扫，翼展随角度缩短。腕点两边共用同一个支点。
                        float cross = outer * cw;
                        float heightSin = distance <= .086f ? sa : sh;
                        float heightCos = distance <= .086f ? ca : ch;
                        v.x = Mathf.Sign(v.x) * (.012f + inner * ca + cross * ch - y * heightSin);
                        v.y = .007f + inner * sa + cross * sh + y * heightCos;
                        v.z -= outer * sw;
                    }
                    else if (joints[j] == Tail)
                    {
                        float tail = Mathf.Max(0, -v.z - .045f);
                        v.x *= fan;
                        v.y += tail * (.056f - .143f * effort * lift);
                    }
                    points[i * count + j] = basis.MultiplyPoint3x4(v);
                }
            }
            mesh.vertices = points;
            mesh.RecalculateNormals();
        }
    }
}

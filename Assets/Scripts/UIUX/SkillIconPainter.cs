using System;
using System.Collections.Generic;
using UnityEngine;
using static SkillList;

// 스킬 아이콘을 코드로 그려 만드는 도구 (아이콘 그림 파일 없이 스킬을 대충 알아볼 수 있게)
//  - 좌표는 0~1 (왼쪽 아래가 0,0), 도형마다 가장자리를 부드럽게 칠함
//  - Get(skill)      : 컬러 아이콘
//  - GetGray(skill)  : 사용 불가일 때 쓰는 회색 아이콘
public static class SkillIconPainter
{
    const int Size = 128;

    static readonly Dictionary<string, Sprite> colorCache = new Dictionary<string, Sprite>();
    static readonly Dictionary<string, Sprite> grayCache = new Dictionary<string, Sprite>();

    public static Sprite Get(Skill skill) => Load(skill, false);
    public static Sprite GetGray(Skill skill) => Load(skill, true);

    static Sprite Load(Skill skill, bool gray)
    {
        if (skill == null) return null;
        var cache = gray ? grayCache : colorCache;
        if (cache.TryGetValue(skill.skillName, out var s) && s != null) return s;

        if (!colorCache.TryGetValue(skill.skillName, out var color) || color == null)
        {
            var px = Paint(skill);
            colorCache[skill.skillName] = color = ToSprite(px, skill.skillName);
            var g = new Color[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                float l = px[i].r * 0.3f + px[i].g * 0.59f + px[i].b * 0.11f;
                l = Mathf.Lerp(0.1f, 0.62f, l); // 어둡고 납작한 회색
                g[i] = new Color(l, l, l, px[i].a);
            }
            grayCache[skill.skillName] = ToSprite(g, skill.skillName + "_gray");
        }
        return cache[skill.skillName];
    }

    static Sprite ToSprite(Color[] px, string name)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.SetPixels(px);
        tex.Apply();
        var sp = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        sp.name = name;
        return sp;
    }

    // ───────────── 스킬별 그림 ─────────────

    static Color[] Paint(Skill skill)
    {
        var c = new Canvas(Size);
        Background(c, skill.SkillElement);

        switch (skill)
        {
            case FireBall _: FireBallIcon(c); break;
            case Meteor _: MeteorIcon(c); break;
            case RisingVine _: VineIcon(c); break;
            case LeafStorm _: LeafStormIcon(c); break;
            case IcicleShot _: IcicleIcon(c); break;
            case FireWallker _: WalkerIcon(c, SkillElement.Red); break;
            case NatureWalker _: WalkerIcon(c, SkillElement.Green); break;
            case FrozenWalker _: WalkerIcon(c, SkillElement.Blue); break;
            case FireField _: FieldIcon(c, SkillElement.Red); break;
            case PoisonField _: FieldIcon(c, SkillElement.Green); break;
            case FrozenField _: FieldIcon(c, SkillElement.Blue); break;
            case WeolyeomSword _: SwordIcon(c); break;
            default: c.Disc(0.5f, 0.5f, 0.25f, Light(skill.SkillElement)); break;
        }
        return c.px;
    }

    static Color Light(SkillElement e) => e switch
    {
        SkillElement.Red => new Color(1f, 0.45f, 0.25f),
        SkillElement.Green => new Color(0.45f, 1f, 0.35f),
        SkillElement.Blue => new Color(0.45f, 0.8f, 1f),
        _ => Color.white,
    };

    // 속성색 바탕: 위가 밝고 아래가 어두운 그라데이션 + 가운데 은은한 빛
    static void Background(Canvas c, SkillElement e)
    {
        Color top, bottom;
        switch (e)
        {
            case SkillElement.Red: top = new Color(0.42f, 0.09f, 0.06f); bottom = new Color(0.1f, 0.02f, 0.02f); break;
            case SkillElement.Green: top = new Color(0.08f, 0.3f, 0.1f); bottom = new Color(0.02f, 0.07f, 0.03f); break;
            case SkillElement.Blue: top = new Color(0.07f, 0.16f, 0.4f); bottom = new Color(0.02f, 0.03f, 0.11f); break;
            default: top = new Color(0.25f, 0.25f, 0.25f); bottom = new Color(0.05f, 0.05f, 0.05f); break;
        }
        Color glow = Light(e);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size, v = (y + 0.5f) / Size;
                var col = Color.Lerp(bottom, top, v);
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.55f));
                col = Color.Lerp(col, glow * 0.55f, Mathf.Clamp01(1f - d / 0.55f) * 0.35f);
                // 가장자리 어둡게
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                col *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(edge / 0.18f));
                col.a = 1f;
                c.px[y * Size + x] = col;
            }
    }

    static void FireBallIcon(Canvas c)
    {
        // 왼쪽 아래로 꼬리를 끌며 날아가는 불덩이
        c.Capsule(0.14f, 0.16f, 0.58f, 0.6f, 0.03f, 0.2f, new Color(0.9f, 0.18f, 0.05f, 0.85f));
        c.Capsule(0.22f, 0.24f, 0.6f, 0.62f, 0.02f, 0.15f, new Color(1f, 0.5f, 0.1f, 0.9f));
        c.Capsule(0.32f, 0.34f, 0.6f, 0.62f, 0.01f, 0.09f, new Color(1f, 0.85f, 0.3f, 0.9f));
        c.Disc(0.62f, 0.64f, 0.2f, new Color(1f, 0.35f, 0.08f));
        c.Disc(0.64f, 0.66f, 0.14f, new Color(1f, 0.72f, 0.2f));
        c.Disc(0.66f, 0.68f, 0.07f, new Color(1f, 0.97f, 0.75f));
    }

    static void MeteorIcon(Canvas c)
    {
        // 오른쪽 위에서 불꼬리를 달고 떨어지는 바위
        for (int i = 0; i < 3; i++)
        {
            float o = (i - 1) * 0.1f;
            c.Capsule(0.95f + o, 0.93f - o, 0.5f + o * 0.4f, 0.48f - o * 0.4f, 0.015f, 0.08f, new Color(1f, 0.45f + i * 0.12f, 0.1f, 0.8f));
        }
        c.Disc(0.4f, 0.38f, 0.25f, new Color(1f, 0.4f, 0.08f, 0.9f));
        c.Disc(0.4f, 0.38f, 0.21f, new Color(0.32f, 0.22f, 0.18f));
        c.Disc(0.33f, 0.43f, 0.05f, new Color(0.2f, 0.13f, 0.1f));
        c.Disc(0.46f, 0.3f, 0.06f, new Color(0.2f, 0.13f, 0.1f));
        c.Disc(0.47f, 0.45f, 0.03f, new Color(0.2f, 0.13f, 0.1f));
        c.Ring(0.4f, 0.38f, 0.22f, 0.025f, new Color(1f, 0.7f, 0.25f, 0.8f));
    }

    static void VineIcon(Canvas c)
    {
        // 땅에서 솟아오르는 덩굴 줄기 세 가닥
        c.Ellipse(0.5f, 0.12f, 0.42f, 0.08f, 0f, new Color(0.25f, 0.16f, 0.08f));
        float[] xs = { 0.28f, 0.52f, 0.74f };
        float[] hs = { 0.66f, 0.86f, 0.58f };
        for (int k = 0; k < 3; k++)
        {
            int n = 14;
            Vector2 prev = new Vector2(xs[k], 0.12f);
            for (int i = 1; i <= n; i++)
            {
                float t = (float)i / n;
                var p = new Vector2(xs[k] + Mathf.Sin(t * 7f + k) * 0.06f * t, 0.12f + hs[k] * t);
                float r = Mathf.Lerp(0.055f, 0.015f, t);
                c.Capsule(prev.x, prev.y, p.x, p.y, r, r, new Color(0.2f, 0.62f, 0.15f));
                if (i % 4 == 2)
                {
                    float side = (i / 4 % 2 == 0) ? 1f : -1f;
                    c.Ellipse(p.x + side * 0.07f, p.y, 0.065f, 0.03f, side * 25f, new Color(0.45f, 0.95f, 0.3f));
                }
                prev = p;
            }
        }
    }

    static void LeafStormIcon(Canvas c)
    {
        // 소용돌이 바람 + 휘날리는 나뭇잎
        for (int i = 0; i < 26; i++)
        {
            float t0 = i / 26f, t1 = (i + 1) / 26f;
            Vector2 a = Spiral(t0), b = Spiral(t1);
            c.Capsule(a.x, a.y, b.x, b.y, 0.012f + t0 * 0.012f, 0.012f + t1 * 0.012f, new Color(0.75f, 1f, 0.75f, 0.55f));
        }
        for (int i = 0; i < 6; i++)
        {
            float t = 0.15f + i * 0.15f;
            Vector2 p = Spiral(t);
            float ang = t * 720f + 40f;
            float s = 0.05f + t * 0.05f;
            c.Ellipse(p.x, p.y, s * 1.7f, s * 0.75f, ang, new Color(0.3f, 0.85f, 0.25f));
            c.Ellipse(p.x, p.y, s * 1.5f, s * 0.15f, ang, new Color(0.15f, 0.45f, 0.1f));
        }
    }

    static Vector2 Spiral(float t)
    {
        float ang = t * Mathf.PI * 3.2f;
        float r = 0.05f + t * 0.33f;
        return new Vector2(0.5f + Mathf.Cos(ang) * r, 0.5f + Mathf.Sin(ang) * r);
    }

    static void IcicleIcon(Canvas c)
    {
        // 오른쪽 위로 날아가는 고드름 세 개
        Icicle(c, 0.12f, 0.36f, 0.86f, 0.72f, 0.1f);
        Icicle(c, 0.16f, 0.62f, 0.62f, 0.86f, 0.065f);
        Icicle(c, 0.3f, 0.14f, 0.78f, 0.38f, 0.065f);
    }

    static void Icicle(Canvas c, float x0, float y0, float x1, float y1, float w)
    {
        var dir = new Vector2(x1 - x0, y1 - y0).normalized;
        var n = new Vector2(-dir.y, dir.x) * w;
        c.Tri(x0 + n.x, y0 + n.y, x0 - n.x, y0 - n.y, x1, y1, new Color(0.55f, 0.85f, 1f));
        c.Tri(x0 + n.x * 0.6f, y0 + n.y * 0.6f, x0, y0, x1, y1, new Color(0.92f, 0.98f, 1f));
        c.Disc(x0, y0, w * 0.9f, new Color(0.7f, 0.9f, 1f, 0.6f));
    }

    static void WalkerIcon(Canvas c, SkillElement e)
    {
        // 발자국 두 개 + 속성 기운
        Color foot = Light(e);
        Foot(c, 0.33f, 0.3f, -12f, foot);
        Foot(c, 0.64f, 0.6f, 8f, foot);
        switch (e)
        {
            case SkillElement.Red:
                Flame(c, 0.24f, 0.62f, 0.07f);
                Flame(c, 0.8f, 0.28f, 0.06f);
                Flame(c, 0.5f, 0.86f, 0.05f);
                break;
            case SkillElement.Green:
                c.Ellipse(0.22f, 0.66f, 0.08f, 0.035f, 30f, new Color(0.35f, 0.9f, 0.25f));
                c.Ellipse(0.82f, 0.3f, 0.07f, 0.03f, -40f, new Color(0.35f, 0.9f, 0.25f));
                c.Ellipse(0.5f, 0.86f, 0.06f, 0.026f, 70f, new Color(0.35f, 0.9f, 0.25f));
                break;
            case SkillElement.Blue:
                Snow(c, 0.22f, 0.66f, 0.07f);
                Snow(c, 0.82f, 0.28f, 0.06f);
                Snow(c, 0.5f, 0.86f, 0.05f);
                break;
        }
    }

    static void Foot(Canvas c, float x, float y, float ang, Color col)
    {
        c.Ellipse(x, y, 0.085f, 0.14f, ang, col);
        float rad = ang * Mathf.Deg2Rad;
        for (int i = 0; i < 4; i++)
        {
            float off = -0.06f + i * 0.04f;
            float tx = x + off * Mathf.Cos(rad) - 0.17f * Mathf.Sin(rad);
            float ty = y + off * Mathf.Sin(rad) + 0.17f * Mathf.Cos(rad) - Mathf.Abs(i - 1.5f) * 0.012f;
            c.Disc(tx, ty, 0.026f - Mathf.Abs(i - 1.2f) * 0.003f, col);
        }
    }

    static void Flame(Canvas c, float x, float y, float s)
    {
        c.Tri(x - s, y, x + s, y, x, y + s * 2.4f, new Color(1f, 0.35f, 0.08f));
        c.Disc(x, y, s, new Color(1f, 0.35f, 0.08f));
        c.Tri(x - s * 0.5f, y, x + s * 0.5f, y, x, y + s * 1.4f, new Color(1f, 0.85f, 0.3f));
        c.Disc(x, y, s * 0.5f, new Color(1f, 0.85f, 0.3f));
    }

    static void Snow(Canvas c, float x, float y, float s)
    {
        var col = new Color(0.85f, 0.95f, 1f);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.PI / 3f;
            float dx = Mathf.Cos(a) * s, dy = Mathf.Sin(a) * s;
            c.Capsule(x - dx, y - dy, x + dx, y + dy, 0.012f, 0.012f, col);
        }
    }

    static void FieldIcon(Canvas c, SkillElement e)
    {
        // 바닥에 깔린 장판 + 위로 피어오르는 속성 기운
        Color main = e == SkillElement.Green ? new Color(0.5f, 0.85f, 0.2f) : Light(e);
        c.Ellipse(0.5f, 0.24f, 0.42f, 0.14f, 0f, new Color(main.r, main.g, main.b, 0.45f));
        c.EllipseRing(0.5f, 0.24f, 0.42f, 0.14f, 0.025f, main);
        c.Ellipse(0.5f, 0.24f, 0.22f, 0.07f, 0f, new Color(main.r, main.g, main.b, 0.55f));
        switch (e)
        {
            case SkillElement.Red:
                Flame(c, 0.3f, 0.28f, 0.07f);
                Flame(c, 0.52f, 0.3f, 0.1f);
                Flame(c, 0.72f, 0.27f, 0.07f);
                break;
            case SkillElement.Green:
                var gas = new Color(0.55f, 0.95f, 0.3f, 0.75f);
                c.Disc(0.34f, 0.46f, 0.09f, new Color(0.35f, 0.65f, 0.2f, 0.6f));
                c.Disc(0.56f, 0.56f, 0.12f, new Color(0.35f, 0.65f, 0.2f, 0.6f));
                c.Disc(0.7f, 0.4f, 0.07f, new Color(0.35f, 0.65f, 0.2f, 0.6f));
                c.Ring(0.4f, 0.72f, 0.06f, 0.015f, gas);
                c.Ring(0.66f, 0.8f, 0.045f, 0.013f, gas);
                c.Ring(0.28f, 0.6f, 0.035f, 0.012f, gas);
                break;
            case SkillElement.Blue:
                Snow(c, 0.3f, 0.55f, 0.07f);
                Snow(c, 0.58f, 0.7f, 0.09f);
                Snow(c, 0.76f, 0.46f, 0.06f);
                Snow(c, 0.44f, 0.84f, 0.05f);
                break;
        }
    }

    static void SwordIcon(Canvas c)
    {
        // 만년설: 녹지 않는 커다란 눈 결정 + 주위를 도는 얼음 탄
        var glow = new Color(0.45f, 0.75f, 1f, 0.35f);
        c.Disc(0.5f, 0.52f, 0.3f, glow);
        var ice = new Color(0.88f, 0.96f, 1f);
        for (int i = 0; i < 3; i++)
        {
            float a = i * Mathf.PI / 3f + Mathf.PI / 2f;
            float dx = Mathf.Cos(a) * 0.32f, dy = Mathf.Sin(a) * 0.32f;
            c.Capsule(0.5f - dx, 0.52f - dy, 0.5f + dx, 0.52f + dy, 0.03f, 0.03f, ice);
        }
        // 가지 끝 작은 갈래
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f + Mathf.PI / 2f;
            float bx = 0.5f + Mathf.Cos(a) * 0.2f, by = 0.52f + Mathf.Sin(a) * 0.2f;
            for (int k = -1; k <= 1; k += 2)
            {
                float b2 = a + k * 0.75f;
                c.Capsule(bx, by, bx + Mathf.Cos(b2) * 0.09f, by + Mathf.Sin(b2) * 0.09f, 0.018f, 0.014f, ice);
            }
        }
        c.Disc(0.5f, 0.52f, 0.07f, new Color(0.6f, 0.85f, 1f));
        c.Disc(0.5f, 0.52f, 0.035f, Color.white);
        // 얼음 탄
        c.Disc(0.82f, 0.22f, 0.05f, new Color(0.45f, 0.8f, 1f, 0.95f));
        c.Disc(0.18f, 0.84f, 0.04f, new Color(0.45f, 0.8f, 1f, 0.95f));
        c.Disc(0.86f, 0.8f, 0.035f, new Color(0.45f, 0.8f, 1f, 0.95f));
    }

    // ───────────── 간단한 그리기 (부드러운 가장자리) ─────────────

    class Canvas
    {
        public readonly Color[] px;
        readonly int n;
        public Canvas(int size) { n = size; px = new Color[size * size]; }

        // sdf: 픽셀 좌표(0~1) → 도형까지의 거리(안쪽 음수). 영역(bounds)만 훑음
        void Fill(float minX, float minY, float maxX, float maxY, Func<float, float, float> sdf, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(minX * n) - 2), x1 = Mathf.Min(n - 1, Mathf.CeilToInt(maxX * n) + 2);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(minY * n) - 2), y1 = Mathf.Min(n - 1, Mathf.CeilToInt(maxY * n) + 2);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float cover = Mathf.Clamp01(0.5f - sdf(u, v) * n);
                    if (cover <= 0f) continue;
                    float a = col.a * cover;
                    int i = y * n + x;
                    var d = px[i];
                    float outA = a + d.a * (1f - a);
                    if (outA <= 0f) continue;
                    var rgb = (new Color(col.r, col.g, col.b) * a + new Color(d.r, d.g, d.b) * d.a * (1f - a)) / outA;
                    px[i] = new Color(rgb.r, rgb.g, rgb.b, outA);
                }
        }

        public void Disc(float cx, float cy, float r, Color col) =>
            Fill(cx - r, cy - r, cx + r, cy + r, (u, v) => Vector2.Distance(new Vector2(u, v), new Vector2(cx, cy)) - r, col);

        public void Ring(float cx, float cy, float r, float w, Color col) =>
            Fill(cx - r - w, cy - r - w, cx + r + w, cy + r + w,
                 (u, v) => Mathf.Abs(Vector2.Distance(new Vector2(u, v), new Vector2(cx, cy)) - r) - w * 0.5f, col);

        public void Ellipse(float cx, float cy, float rx, float ry, float angDeg, Color col)
        {
            float a = angDeg * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            float m = Mathf.Max(rx, ry);
            Fill(cx - m, cy - m, cx + m, cy + m, (u, v) =>
            {
                float dx = u - cx, dy = v - cy;
                float lx = dx * cs + dy * sn, ly = -dx * sn + dy * cs;
                float k = Mathf.Sqrt((lx * lx) / (rx * rx) + (ly * ly) / (ry * ry));
                return (k - 1f) * Mathf.Min(rx, ry);
            }, col);
        }

        public void EllipseRing(float cx, float cy, float rx, float ry, float w, Color col) =>
            Fill(cx - rx - w, cy - ry - w, cx + rx + w, cy + ry + w, (u, v) =>
            {
                float dx = (u - cx) / rx, dy = (v - cy) / ry;
                float k = Mathf.Sqrt(dx * dx + dy * dy);
                return Mathf.Abs(k - 1f) * Mathf.Min(rx, ry) - w * 0.5f;
            }, col);

        // 양 끝 굵기가 다른 둥근 막대
        public void Capsule(float x0, float y0, float x1, float y1, float r0, float r1, Color col)
        {
            var a = new Vector2(x0, y0);
            var b = new Vector2(x1, y1);
            float m = Mathf.Max(r0, r1);
            Fill(Mathf.Min(x0, x1) - m, Mathf.Min(y0, y1) - m, Mathf.Max(x0, x1) + m, Mathf.Max(y0, y1) + m, (u, v) =>
            {
                var p = new Vector2(u, v);
                var ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                return Vector2.Distance(p, a + ab * t) - Mathf.Lerp(r0, r1, t);
            }, col);
        }

        public void Tri(float ax, float ay, float bx, float by, float cx, float cy, Color col)
        {
            var A = new Vector2(ax, ay);
            var B = new Vector2(bx, by);
            var C = new Vector2(cx, cy);
            Fill(Mathf.Min(ax, Mathf.Min(bx, cx)), Mathf.Min(ay, Mathf.Min(by, cy)),
                 Mathf.Max(ax, Mathf.Max(bx, cx)), Mathf.Max(ay, Mathf.Max(by, cy)), (u, v) =>
            {
                var p = new Vector2(u, v);
                float d = Mathf.Min(SegDist(p, A, B), Mathf.Min(SegDist(p, B, C), SegDist(p, C, A)));
                return Inside(p, A, B, C) ? -d : d;
            }, col);
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
    }
}

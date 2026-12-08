using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Media;

namespace ChristmasCard;

// Анимирана коледна и новогодишна картичка (Windows Forms + GDI+)
// Сцената се чертае във виртуални координати 1000x650 и се мащабира към прозореца.
public class Form1 : Form
{
    const float W = 1000f, H = 650f, GY = 560f;   // ширина, височина, ниво на земята

    class Particle { public float X, Y, Vx, Vy, Life, Max, Size, Grav; public Color C; }
    class Flake { public float X, Y, R, Speed, Phase; }
    class Rocket { public float X, Y, Vy, TargetY; public Color C; }

    readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    readonly Stopwatch sw = Stopwatch.StartNew();
    readonly Random rnd = new();
    readonly List<Particle> fire = new(), sparks = new(), burst = new();
    readonly List<Rocket> rockets = new();
    readonly Flake[] flakes = new Flake[260];
    readonly PointF[] stars = new PointF[110];
    readonly (float x, float y, Color c, float ph)[] treeLights = new (float, float, Color, float)[46];
    readonly Color[] palette = { Color.Red, Color.Gold, Color.DeepSkyBlue, Color.LimeGreen, Color.HotPink, Color.Orange, Color.MediumPurple };

    float t, dt, lastTime, nextRocket = 1.5f, sleighStart = 6f;
    float scale = 1f, offX, offY;

    SoundPlayer player;
    bool musicOn = true;

    readonly Font fTitle = new("Georgia", 58, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel);
    readonly Font fSub = new("Georgia", 32, FontStyle.Italic, GraphicsUnit.Pixel);
    readonly Font fHint = new("Segoe UI", 12, FontStyle.Regular, GraphicsUnit.Pixel);

    public Form1()
    {
        Text = "Весела Коледа и Щастлива Нова Година!";
        ClientSize = new Size(1000, 650);
        MinimumSize = new Size(640, 440);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.Black;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

        for (int i = 0; i < flakes.Length; i++)
            flakes[i] = new Flake { X = rnd.Next(1000), Y = rnd.Next(650), R = 1 + (float)rnd.NextDouble() * 3.2f, Phase = (float)rnd.NextDouble() * 6.28f, Speed = 0 };
        foreach (var f in flakes) f.Speed = 25 + f.R * 18;
        for (int i = 0; i < stars.Length; i++) stars[i] = new PointF(rnd.Next(1000), rnd.Next(60, 420));

        // Позиции на светлинките по елхата
        (float y0, float y1, float hw)[] tiers = { (200, 320, 70), (260, 400, 100), (330, 480, 130), (400, 545, 155) };
        for (int i = 0; i < treeLights.Length; i++)
        {
            var ti = tiers[rnd.Next(tiers.Length)];
            float y = ti.y0 + 25 + (float)rnd.NextDouble() * (ti.y1 - ti.y0 - 30);
            float half = ti.hw * (y - ti.y0) / (ti.y1 - ti.y0) * 0.82f;
            float x = 600 + ((float)rnd.NextDouble() * 2 - 1) * half;
            treeLights[i] = (x, y, palette[rnd.Next(palette.Length)], (float)rnd.NextDouble() * 6.28f);
        }

        // Музика: music.wav трябва да е до .exe файла (проектът я копира автоматично)
        try
        {
            player = new SoundPlayer(Path.Combine(AppContext.BaseDirectory, "music.wav"));
            player.PlayLooping();
        }
        catch { player = null; }
        FormClosing += (s, e) => player?.Stop();

        timer.Tick += (s, e) => { Step(); Invalidate(); };
        timer.Start();
        MouseDown += (s, e) =>
        {
            float vx = (e.X - offX) / scale, vy = (e.Y - offY) / scale;
            rockets.Add(new Rocket { X = vx, Y = GY, Vy = -420, TargetY = Math.Clamp(vy, 60, 400), C = palette[rnd.Next(palette.Length)] });
        };
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
            if (e.KeyCode == Keys.M && player != null)
            {
                musicOn = !musicOn;
                if (musicOn) player.PlayLooping(); else player.Stop();
            }
            if (e.KeyCode == Keys.F11)
            {
                bool fs = FormBorderStyle != FormBorderStyle.None;
                FormBorderStyle = fs ? FormBorderStyle.None : FormBorderStyle.Sizable;
                WindowState = fs ? FormWindowState.Maximized : FormWindowState.Normal;
            }
        };
    }

    // ================= ЛОГИКА / АНИМАЦИЯ =================
    void Step()
    {
        t = (float)sw.Elapsed.TotalSeconds;
        dt = Math.Min(0.05f, t - lastTime);
        lastTime = t;

        // Сняг
        foreach (var f in flakes)
        {
            f.Y += f.Speed * dt;
            f.X += (float)Math.Sin(t * 0.8f + f.Phase) * 22 * dt + 6 * dt;
            if (f.Y > H + 5) { f.Y = -5; f.X = rnd.Next(1000); }
            if (f.X > W + 5) f.X = -5;
        }

        // Огън в камината
        for (int i = 0; i < 4; i++)
            fire.Add(new Particle
            {
                X = 110 + (float)rnd.NextDouble() * 90, Y = 545,
                Vx = ((float)rnd.NextDouble() - 0.5f) * 25, Vy = -60 - (float)rnd.NextDouble() * 80,
                Max = 0.7f + (float)rnd.NextDouble() * 0.7f, Size = 14 + (float)rnd.NextDouble() * 16
            });
        if (rnd.NextDouble() < 0.15)
            sparks.Add(new Particle
            {
                X = 120 + (float)rnd.NextDouble() * 70, Y = 520,
                Vx = ((float)rnd.NextDouble() - 0.5f) * 60, Vy = -90 - (float)rnd.NextDouble() * 90,
                Max = 1.2f + (float)rnd.NextDouble(), Size = 2.5f, Grav = 20, C = Color.Orange
            });
        Update(fire); Update(sparks); Update(burst);

        // Ракети / фойерверки (Нова година)
        nextRocket -= dt;
        if (nextRocket <= 0)
        {
            nextRocket = 1.2f + (float)rnd.NextDouble() * 1.8f;
            rockets.Add(new Rocket { X = 100 + rnd.Next(800), Y = GY, Vy = -380 - rnd.Next(80), TargetY = 110 + rnd.Next(200), C = palette[rnd.Next(palette.Length)] });
        }
        for (int i = rockets.Count - 1; i >= 0; i--)
        {
            var r = rockets[i];
            r.Y += r.Vy * dt;
            burst.Add(new Particle { X = r.X, Y = r.Y, Vx = 0, Vy = 20, Max = 0.5f, Size = 2, Grav = 0, C = Color.Gold });
            if (r.Y <= r.TargetY)
            {
                int n = 70;
                float sp = 90 + rnd.Next(80);
                for (int k = 0; k < n; k++)
                {
                    double a = k * 2 * Math.PI / n; float v = sp * (0.6f + (float)rnd.NextDouble() * 0.4f);
                    burst.Add(new Particle { X = r.X, Y = r.Y, Vx = (float)Math.Cos(a) * v, Vy = (float)Math.Sin(a) * v, Max = 1.4f + (float)rnd.NextDouble() * 0.6f, Size = 3, Grav = 70, C = r.C });
                }
                rockets.RemoveAt(i);
            }
        }
    }

    void Update(List<Particle> list)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var p = list[i];
            p.Life += dt;
            if (p.Life >= p.Max) { list.RemoveAt(i); continue; }
            p.Vy += p.Grav * dt;
            p.X += p.Vx * dt; p.Y += p.Vy * dt;
        }
    }

    // ================= ПОМОЩНИ МЕТОДИ =================
    static Color A(Color c, float a) => Color.FromArgb((int)Math.Clamp(a * 255, 0, 255), c);

    static void FillE(Graphics g, Color c, float x, float y, float w, float h) { using var b = new SolidBrush(c); g.FillEllipse(b, x, y, w, h); }
    static void FillR(Graphics g, Color c, float x, float y, float w, float h) { using var b = new SolidBrush(c); g.FillRectangle(b, x, y, w, h); }
    static void FillP(Graphics g, Color c, params PointF[] p) { using var b = new SolidBrush(c); g.FillPolygon(b, p); }

    static void Glow(Graphics g, float x, float y, float r, Color c, float alpha)
    {
        using var path = new GraphicsPath();
        path.AddEllipse(x - r, y - r, r * 2, r * 2);
        using var pb = new PathGradientBrush(path)
        {
            CenterColor = A(c, alpha),
            SurroundColors = new[] { Color.FromArgb(0, c) }
        };
        g.FillPath(pb, path);
    }

    // ================= ЧЕРТАНЕ =================
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.Black);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

        scale = Math.Min(ClientSize.Width / W, ClientSize.Height / H);
        offX = (ClientSize.Width - W * scale) / 2;
        offY = (ClientSize.Height - H * scale) / 2;
        g.TranslateTransform(offX, offY);
        g.ScaleTransform(scale, scale);
        g.SetClip(new RectangleF(0, 0, W, H));

        DrawStars(g);
        DrawMoon(g);
        DrawFireworks(g);
        DrawSleigh(g);
        DrawGround(g);
        DrawFireplace(g);
        DrawTree(g);
        DrawSanta(g);
        DrawText(g);
        DrawLightString(g);
        DrawSnow(g);

        float ha = Math.Clamp((t - 4) / 2, 0, 1) * 0.6f;
        using var hb = new SolidBrush(A(Color.White, ha));
        g.DrawString("Кликни с мишката за фойерверки  |  M - музика  |  F11 - цял екран  |  Esc - изход", fHint, hb, 12, H - 22);
    }

    void DrawStars(Graphics g)
    {
        for (int i = 0; i < stars.Length; i++)
        {
            float tw = 0.35f + 0.65f * (0.5f + 0.5f * (float)Math.Sin(t * (1.5f + i % 5 * 0.4f) + i));
            float s = 1.2f + (i % 3) * 0.7f;
            FillE(g, A(Color.White, tw), stars[i].X, stars[i].Y, s, s);
        }
    }

    void DrawMoon(Graphics g)
    {
        Glow(g, 900, 130, 90, Color.LightYellow, 0.25f);
        FillE(g, Color.FromArgb(250, 245, 215), 870, 100, 60, 60);
        FillE(g, Color.FromArgb(225, 220, 190), 885, 118, 12, 12);
        FillE(g, Color.FromArgb(225, 220, 190), 905, 132, 8, 8);
    }

    void DrawFireworks(Graphics g)
    {
        foreach (var p in burst)
        {
            float k = 1 - p.Life / p.Max;
            Glow(g, p.X, p.Y, p.Size * 3, p.C, 0.35f * k);
            FillE(g, A(p.C, k), p.X - p.Size / 2, p.Y - p.Size / 2, p.Size, p.Size);
        }
    }

    void DrawSleigh(Graphics g)
    {
        // Шейната на Дядо Коледа прелита периодично
        float cycle = 22f;
        float lt = (t - sleighStart) % cycle;
        if (t < sleighStart || lt > 10f) return;
        float x = -260 + lt / 10f * 1500f;
        float y = 235 + (float)Math.Sin(lt * 2.2f) * 22;
        var st = g.Save();
        g.TranslateTransform(x, y);
        g.RotateTransform(-6 + (float)Math.Sin(lt * 2.2f) * 4);
        // следа от искри
        for (int i = 0; i < 18; i++)
        {
            float k = i / 18f;
            Glow(g, -k * 160 - 30, 10 + (float)Math.Sin(t * 8 + i) * 6, 7 * (1 - k) + 2, Color.Gold, 0.6f * (1 - k));
        }
        Color dark = Color.FromArgb(235, 40, 30, 30);
        // шейна
        using (var pen = new Pen(Color.Goldenrod, 3)) g.DrawArc(pen, -40, 38, 100, 24, 0, 180);
        FillP(g, Color.Firebrick, new PointF(-35, 0), new PointF(55, 0), new PointF(60, 25), new PointF(40, 42), new PointF(-30, 42), new PointF(-45, 20));
        FillR(g, Color.Gold, -40, 28, 100, 4);
        // Дядо Коледа в шейната
        FillE(g, Color.Red, -10, -22, 34, 30);
        FillE(g, Color.FromArgb(255, 220, 190), 2, -34, 18, 18);
        FillE(g, Color.White, 0, -22, 22, 12);
        FillP(g, Color.Red, new PointF(0, -32), new PointF(22, -32), new PointF(14, -48));
        FillE(g, Color.White, 10, -52, 8, 8);
        // впряг и еленчета
        float leg = (float)Math.Sin(lt * 14) * 10;
        for (int d = 0; d < 2; d++)
        {
            float rx = 80 + d * 70;
            using (var pen = new Pen(Color.FromArgb(150, 255, 220, 150), 1.5f)) g.DrawLine(pen, 50, 15, rx + 4, 8);
            FillE(g, Color.SaddleBrown, rx, 0, 44, 22);                      // тяло
            FillE(g, Color.SaddleBrown, rx + 36, -14, 18, 16);               // глава
            FillE(g, d == 0 ? Color.Red : Color.SaddleBrown, rx + 51, -8, 6, 6); // нос
            using (var pen = new Pen(Color.SaddleBrown, 3))
            {
                g.DrawLine(pen, rx + 8, 18, rx + 8 + leg * (d == 0 ? 1 : -1), 36);
                g.DrawLine(pen, rx + 34, 18, rx + 34 - leg * (d == 0 ? 1 : -1), 36);
                g.DrawLine(pen, rx + 44, -12, rx + 40, -28);                 // рога
                g.DrawLine(pen, rx + 40, -28, rx + 34, -32);
                g.DrawLine(pen, rx + 40, -28, rx + 44, -34);
            }
        }
        g.Restore(st);
    }

    void DrawGround(Graphics g)
    {
        var pts = new List<PointF>();
        for (int x = 0; x <= 1000; x += 20) pts.Add(new PointF(x, GY + 4 + (float)Math.Sin(x * 0.025f) * 5));
        pts.Add(new PointF(1000, H)); pts.Add(new PointF(0, H));
        using var br = new LinearGradientBrush(new RectangleF(0, GY - 10, W, H - GY + 20), Color.White, Color.FromArgb(185, 205, 235), 90f);
        g.FillPolygon(br, pts.ToArray());
    }

    void DrawFireplace(Graphics g)
    {
        float flick = 0.75f + 0.25f * (float)Math.Sin(t * 17) * (float)Math.Sin(t * 5.3f);
        Glow(g, 165, 560, 230, Color.OrangeRed, 0.35f * flick);

        // корпус
        FillR(g, Color.FromArgb(120, 52, 40), 40, 345, 250, 215);
        using (var pen = new Pen(Color.FromArgb(70, 25, 20), 2))
        {
            for (int r = 0; r < 9; r++)
            {
                float y = 345 + r * 24;
                g.DrawLine(pen, 40, y, 290, y);
                for (float x = 40 + (r % 2) * 25; x < 290; x += 50) g.DrawLine(pen, x, y, x, y + 24);
            }
        }
        // отвор
        using (var path = new GraphicsPath())
        {
            path.AddLine(95, 560, 95, 440);
            path.AddArc(95, 395, 140, 90, 180, 180);
            path.AddLine(235, 440, 235, 560);
            path.CloseFigure();
            using var b = new SolidBrush(Color.FromArgb(18, 8, 6));
            g.FillPath(b, path);
            using var pen = new Pen(Color.FromArgb(60, 30, 25), 4);
            g.DrawPath(pen, path);
            // блясък вътре
            var st = g.Save();
            g.SetClip(path);
            Glow(g, 165, 545, 120, Color.OrangeRed, 0.7f * flick);
            g.Restore(st);
        }
        // дърва
        var sav = g.Save();
        g.TranslateTransform(165, 548);
        g.RotateTransform(12); FillR(g, Color.FromArgb(90, 55, 30), -60, -8, 120, 16);
        g.RotateTransform(-24); FillR(g, Color.FromArgb(110, 65, 35), -60, -8, 120, 16);
        g.Restore(sav);

        // пламъци
        foreach (var p in fire)
        {
            float k = p.Life / p.Max;
            Color c = k < 0.35f ? Color.FromArgb(255, 245, 140) : k < 0.7f ? Color.FromArgb(255, 150, 30) : Color.FromArgb(200, 40, 10);
            float s = p.Size * (1 - k * 0.8f);
            using var b = new SolidBrush(A(c, (1 - k) * 0.75f));
            g.FillEllipse(b, p.X - s / 2, p.Y - s, s, s * 1.6f);
        }
        foreach (var p in sparks)
        {
            float k = 1 - p.Life / p.Max;
            FillE(g, A(Color.Gold, k), p.X, p.Y, p.Size, p.Size);
        }

        // полица
        FillR(g, Color.FromArgb(70, 40, 25), 20, 322, 290, 24);
        FillR(g, Color.FromArgb(95, 58, 35), 20, 322, 290, 6);
        // чорапи, свещи и венец
        for (int i = 0; i < 3; i++)
        {
            float sx = 70 + i * 70;
            float sway = (float)Math.Sin(t * 1.6f + i) * 4;
            Color[] cols = { Color.Crimson, Color.ForestGreen, Color.Crimson };
            FillP(g, cols[i], new PointF(sx, 346), new PointF(sx + 22, 346), new PointF(sx + 22 + sway, 385), new PointF(sx + 36 + sway, 398), new PointF(sx + 20 + sway, 410), new PointF(sx + 2 + sway, 390));
            FillR(g, Color.White, sx - 2, 346, 26, 9);
        }
        for (int i = 0; i < 2; i++)
        {
            float cx = 255 + i * 22;
            FillR(g, Color.WhiteSmoke, cx, 292, 9, 30);
            float fl = 0.8f + 0.2f * (float)Math.Sin(t * 14 + i * 3);
            Glow(g, cx + 4.5f, 286, 22, Color.Orange, 0.5f * fl);
            FillE(g, Color.Gold, cx + 1.5f, 278, 6, 14 * fl);
        }
        FillE(g, Color.ForestGreen, 130, 300, 70, 26);
        for (int i = 0; i < 6; i++) FillE(g, Color.Red, 134 + i * 11, 304 + (i % 2) * 8, 6, 6);
    }

    void DrawTree(Graphics g)
    {
        const float cx = 600;
        FillR(g, Color.FromArgb(90, 55, 30), cx - 18, 540, 36, 25);
        (float y0, float y1, float hw)[] tiers = { (400, 545, 155), (330, 480, 130), (260, 400, 100), (200, 320, 70) };
        foreach (var ti in tiers)
        {
            FillP(g, Color.FromArgb(14, 100, 45), new PointF(cx, ti.y0), new PointF(cx + ti.hw, ti.y1), new PointF(cx - ti.hw, ti.y1));
            FillP(g, Color.FromArgb(20, 125, 60), new PointF(cx, ti.y0), new PointF(cx + ti.hw * 0.35f, ti.y1 - 8), new PointF(cx - ti.hw * 0.6f, ti.y1 - 6));
        }
        // гирлянд
        using (var pen = new Pen(Color.Gold, 3))
        {
            g.DrawCurve(pen, new[] { new PointF(cx - 55, 310), new PointF(cx, 325), new PointF(cx + 55, 305) });
            g.DrawCurve(pen, new[] { new PointF(cx - 85, 390), new PointF(cx, 412), new PointF(cx + 85, 385) });
            g.DrawCurve(pen, new[] { new PointF(cx - 120, 470), new PointF(cx, 495), new PointF(cx + 120, 465) });
        }
        // светещи лампички
        foreach (var l in treeLights)
        {
            float b = 0.35f + 0.65f * (0.5f + 0.5f * (float)Math.Sin(t * 3 + l.ph));
            Glow(g, l.x, l.y, 14, l.c, 0.55f * b);
            FillE(g, A(l.c, 0.4f + 0.6f * b), l.x - 4, l.y - 4, 8, 8);
        }
        // звезда
        float pulse = 0.8f + 0.2f * (float)Math.Sin(t * 3);
        Glow(g, cx, 192, 60 * pulse, Color.Gold, 0.6f);
        var star = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            double a = -Math.PI / 2 + i * Math.PI / 5 + t * 0.3;
            float r = i % 2 == 0 ? 22 * pulse : 9;
            star[i] = new PointF(cx + (float)Math.Cos(a) * r, 192 + (float)Math.Sin(a) * r);
        }
        FillP(g, Color.Gold, star);
        // подаръци
        Color[] pc = { Color.Crimson, Color.RoyalBlue, Color.Goldenrod, Color.MediumVioletRed };
        float[] px = { 470, 520, 665, 710 };
        float[] pw = { 55, 45, 50, 40 };
        for (int i = 0; i < 4; i++)
        {
            float h = 40 + (i % 2) * 12, y = GY + 6 - h;
            FillR(g, pc[i], px[i], y, pw[i], h);
            FillR(g, Color.Gold, px[i] + pw[i] / 2 - 4, y, 8, h);
            FillR(g, Color.Gold, px[i], y + h / 2 - 4, pw[i], 8);
            FillE(g, Color.Gold, px[i] + pw[i] / 2 - 12, y - 10, 12, 12);
            FillE(g, Color.Gold, px[i] + pw[i] / 2, y - 10, 12, 12);
        }
    }

    void DrawSanta(Graphics g)
    {
        const float cx = 880, gy = GY + 4;
        float bob = (float)Math.Sin(t * 2) * 1.5f;
        Color red = Color.FromArgb(205, 25, 30), skin = Color.FromArgb(255, 218, 185);

        FillE(g, Color.FromArgb(60, 0, 0, 0), cx - 55, gy - 6, 110, 14);          // сянка
        FillE(g, Color.Black, cx - 42, gy - 22, 40, 22);                          // ботуши
        FillE(g, Color.Black, cx + 2, gy - 22, 40, 22);
        FillR(g, red, cx - 36, gy - 70, 72, 52);                                   // панталон
        // лява ръка (виси)
        var st = g.Save();
        g.TranslateTransform(cx - 46, gy - 160 + bob); g.RotateTransform(14);
        FillR(g, red, -8, 0, 16, 58); FillE(g, Color.White, -10, 50, 20, 20);
        g.Restore(st);
        // тяло
        FillE(g, red, cx - 56, gy - 185 + bob, 112, 135);
        FillR(g, Color.White, cx - 2, gy - 180 + bob, 4, 110);                     // цепка
        FillR(g, Color.Black, cx - 54, gy - 108, 108, 14);                         // колан
        FillR(g, Color.Gold, cx - 11, gy - 111, 22, 20);
        FillR(g, Color.FromArgb(40, 30, 20), cx - 6, gy - 106, 12, 10);
        // дясна ръка маха
        st = g.Save();
        g.TranslateTransform(cx + 46, gy - 160 + bob);
        g.RotateTransform(-140 + 16 * (float)Math.Sin(t * 7));
        FillR(g, red, -8, 0, 16, 58); FillE(g, Color.White, -10, 50, 20, 20);
        g.Restore(st);
        // глава
        float hy = gy - 207 + bob;
        FillE(g, skin, cx - 27, hy - 27, 54, 54);
        FillE(g, Color.FromArgb(255, 150, 150), cx - 22, hy + 2, 12, 8);          // бузи
        FillE(g, Color.FromArgb(255, 150, 150), cx + 10, hy + 2, 12, 8);
        FillE(g, Color.White, cx - 32, hy + 4, 64, 46);                            // брада
        FillE(g, Color.White, cx - 24, hy - 3, 26, 14);                            // мустаци
        FillE(g, Color.White, cx - 2, hy - 3, 26, 14);
        FillE(g, Color.FromArgb(240, 140, 130), cx - 6, hy - 8, 12, 11);           // нос
        bool blink = (t % 4f) < 0.15f;
        FillE(g, Color.Black, cx - 14, hy - 16, 7, blink ? 1.5f : 7);              // очи
        FillE(g, Color.Black, cx + 7, hy - 16, 7, blink ? 1.5f : 7);
        // шапка
        float sway = (float)Math.Sin(t * 2.5f) * 4;
        FillP(g, red, new PointF(cx - 30, hy - 18), new PointF(cx + 30, hy - 18), new PointF(cx + 38, hy - 40), new PointF(cx + 55 + sway, hy - 42), new PointF(cx + 5, hy - 62));
        FillE(g, Color.White, cx - 34, hy - 28, 68, 16);
        FillE(g, Color.White, cx + 47 + sway, hy - 50, 16, 16);
    }

    void DrawText(Graphics g)
    {
        float a = Math.Clamp(t / 2.5f, 0, 1);
        float pulse = 1 + 0.015f * (float)Math.Sin(t * 2);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        var st = g.Save();
        g.TranslateTransform(500, 85);
        g.ScaleTransform(pulse, pulse);
        const string title = "Весела Коледа!";
        for (int i = 4; i >= 1; i--)
        {
            using var gb = new SolidBrush(A(Color.OrangeRed, 0.08f * a));
            g.DrawString(title, fTitle, gb, new PointF(i * 2, i * 2), sf);
            g.DrawString(title, fTitle, gb, new PointF(-i * 2, -i * 2), sf);
        }
        var rect = new RectangleF(-300, -45, 600, 90);
        using (var lg = new LinearGradientBrush(rect, A(Color.Gold, a), A(Color.White, a), 90f))
            g.DrawString(title, fTitle, lg, 0, 0, sf);
        g.Restore(st);

        float a2 = Math.Clamp((t - 1.5f) / 2.5f, 0, 1);
        using var b2 = new SolidBrush(A(Color.FromArgb(255, 120, 120), a2));
        g.DrawString("и Щастлива Нова 2027 година!", fSub, b2, 500, 148, sf);
    }

    void DrawLightString(Graphics g)
    {
        // Две гирлянди с мигащи лампички по горния край
        for (int row = 0; row < 2; row++)
        {
            float baseY = 10 + row * 22;
            int n = 26 + row * 2;
            float prevX = 0, prevY = 0;
            for (int i = 0; i <= n; i++)
            {
                float x = i * W / n;
                float y = baseY + (float)Math.Abs(Math.Sin(i * Math.PI / 4 + row)) * 16;
                if (i > 0) { using var pen = new Pen(Color.FromArgb(40, 60, 40), 2); g.DrawLine(pen, prevX, prevY, x, y); }
                prevX = x; prevY = y;
                if (i == n) break;
                var c = palette[(i + row * 3) % palette.Length];
                float on = 0.5f + 0.5f * (float)Math.Sin(t * 3 + i * 0.9f + row * 2);
                // последователно "тичане" на светлината
                float chase = ((i + row * 5 + (int)(t * 4)) % 6 == 0) ? 1f : 0.55f;
                float b = Math.Clamp(on * 0.6f + chase * 0.5f, 0.15f, 1f);
                Glow(g, x, y + 10, 20, c, 0.55f * b);
                FillR(g, Color.FromArgb(40, 60, 40), x - 3, y - 1, 6, 6);
                FillE(g, A(c, 0.35f + 0.65f * b), x - 5, y + 4, 10, 14);
            }
        }
    }

    void DrawSnow(Graphics g)
    {
        foreach (var f in flakes)
        {
            float al = 0.55f + f.R / 8f;
            FillE(g, A(Color.White, al), f.X, f.Y, f.R * 2, f.R * 2);
            if (f.R > 3)
                using (var pen = new Pen(A(Color.White, 0.5f), 1))
                {
                    g.DrawLine(pen, f.X - 2, f.Y + f.R, f.X + f.R * 2 + 2, f.Y + f.R);
                    g.DrawLine(pen, f.X + f.R, f.Y - 2, f.X + f.R, f.Y + f.R * 2 + 2);
                }
        }
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }
}

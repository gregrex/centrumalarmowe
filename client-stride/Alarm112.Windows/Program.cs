using System.Drawing.Drawing2D;
using System.Runtime.Versioning;

namespace Alarm112.Windows;

[SupportedOSPlatform("windows7.0")]
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (!args.Any(arg => string.Equals(arg, "--fallback", StringComparison.OrdinalIgnoreCase)))
        {
            using var strideGame = new StrideLocalGame();
            strideGame.Run();
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new AlarmDemoForm());
    }
}

[SupportedOSPlatform("windows7.0")]
internal sealed class AlarmDemoForm : Form
{
    private readonly Image _operationsCenter;
    private readonly Image _cityMap;
    private DemoScreen _screen = DemoScreen.ActiveShift;
    private bool _showSettings;
    private static float UiFontScale = 1f;
    private static float UiPanelScale = 1f;

    private static readonly Color Navy = Color.FromArgb(10, 22, 38);
    private static readonly Color Panel = Color.FromArgb(224, 17, 38, 61);
    private static readonly Color StrongPanel = Color.FromArgb(235, 24, 56, 87);
    private static readonly Color Red = Color.FromArgb(237, 48, 42);
    private static readonly Color White = Color.FromArgb(241, 247, 255);
    private static readonly Color Muted = Color.FromArgb(168, 193, 212);

    public AlarmDemoForm()
    {
        Text = "112: Centrum Alarmowe";
        ClientSize = new Size(430, 760);
        MinimumSize = new Size(360, 640);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.None;
        WindowState = FormWindowState.Maximized;
        BackColor = Navy;
        KeyPreview = true;
        DoubleBuffered = true;
        KeyDown += OnKeyDown;
        MouseDown += (_, _) =>
        {
            if (_screen != DemoScreen.ActiveShift && !_showSettings)
            {
                Advance();
            }
        };

        var assets = Path.Combine(AppContext.BaseDirectory, "Assets", "Generated");
        _operationsCenter = Image.FromFile(Path.Combine(assets, "operations-center-background.png"));
        _cityMap = Image.FromFile(Path.Combine(assets, "city-map-background.png"));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;

        var rawViewport = e.Graphics.VisibleClipBounds;
        // The local desktop can expose a DPI-virtualized drawing surface. Work
        // in its physical dimensions so side and action panels stay on screen.
        var dpiScale = DeviceDpi / 96f;
        var viewport = new RectangleF(
            rawViewport.Left,
            rawViewport.Top,
            rawViewport.Width / dpiScale,
            rawViewport.Height / dpiScale);
        if (_screen == DemoScreen.ActiveShift)
        {
            e.Graphics.DrawImage(_cityMap, viewport);
            using var dashboardShade = new SolidBrush(Color.FromArgb(28, Navy));
            e.Graphics.FillRectangle(dashboardShade, viewport);
            DrawActiveShift(e.Graphics, viewport);
            if (_showSettings)
            {
                DrawSettings(e.Graphics, viewport);
            }
            return;
        }

        var design = new RectangleF(0, 0, 540, 960);
        // Use the actual graphics surface so the portrait layout remains intact
        // when Windows applies DPI virtualization to the preview launcher.
        var scale = Math.Min(viewport.Width / design.Width, viewport.Height / design.Height);
        var offset = new PointF((viewport.Width - design.Width * scale) / 2, (viewport.Height - design.Height * scale) / 2);
        e.Graphics.TranslateTransform(offset.X, offset.Y);
        e.Graphics.ScaleTransform(scale, scale);

        e.Graphics.DrawImage(_operationsCenter, design);
        using var shade = new SolidBrush(Color.FromArgb(90, Navy));
        e.Graphics.FillRectangle(shade, design);

        switch (_screen)
        {
            case DemoScreen.Home:
                DrawHome(e.Graphics);
                break;
            case DemoScreen.Briefing:
                DrawBriefing(e.Graphics);
                break;
            case DemoScreen.Report:
                DrawReport(e.Graphics);
                break;
        }
    }

    private static void DrawHome(Graphics g)
    {
        TopBar(g, "112", "CENTRUM ALARMOWE");
        Card(g, new RectangleF(36, 145, 468, 214));
        Label(g, "CENTRUM OPERACYJNE", 62, 180, 18, White, FontStyle.Bold);
        Label(g, "DYZUR TESTOWY", 62, 226, 24, Red, FontStyle.Bold);
        Label(g, "JEDNO MIASTO  •  CZTERY ROLE", 62, 276, 13, Muted);
        Card(g, new RectangleF(36, 384, 468, 110));
        Label(g, "SYSTEM GOTOWY", 62, 414, 19, White, FontStyle.Bold);
        Label(g, "BACKEND  •  TRYB OFFLINE", 62, 452, 13, Muted);
        Button(g, new RectangleF(36, 534, 468, 78), "ROZPOCZNIJ DYZUR");
        Card(g, new RectangleF(36, 652, 222, 130));
        Card(g, new RectangleF(282, 652, 222, 130));
        Label(g, "112", 62, 681, 32, Red, FontStyle.Bold);
        Label(g, "CENTRUM", 62, 734, 14, White, FontStyle.Bold);
        Label(g, "COOP", 308, 686, 25, Red, FontStyle.Bold);
        Label(g, "BOTY GOTOWE", 308, 738, 14, White, FontStyle.Bold);
        Footer(g, "KLIKNIJ LUB ENTER, ABY ROZPOCZĄĆ");
    }

    private static void DrawBriefing(Graphics g)
    {
        TopBar(g, "MISJA 01", "BRIEFING");
        Card(g, new RectangleF(36, 160, 468, 330));
        Label(g, "WIECZÓR • DWA ZGŁOSZENIA", 63, 205, 20, White, FontStyle.Bold);
        Label(g, "Jeden dyspozytor oraz trzy", 63, 258, 15, Muted);
        Label(g, "role wspierane przez AI boty.", 63, 284, 15, Muted);
        Label(g, "CEL: WYŚLIJ POMOC", 63, 350, 17, White, FontStyle.Bold);
        Button(g, new RectangleF(36, 535, 468, 78), "START MISJI");
        Footer(g, "ESC — MENU GŁÓWNE");
    }

    private static void DrawActiveShift(Graphics g, RectangleF canvas)
    {
        var topHeight = Math.Clamp(canvas.Height * 0.09f, 62f, 88f);
        var sideWidth = Math.Clamp(canvas.Width * 0.20f * UiPanelScale, 220f, 330f);
        var rightWidth = Math.Clamp(canvas.Width * 0.22f * UiPanelScale, 240f, 350f);
        var bottomHeight = Math.Clamp(canvas.Height * 0.15f * UiPanelScale, 114f, 156f);
        var gap = 14f;
        var map = new RectangleF(canvas.Left + sideWidth + gap, canvas.Top + topHeight + gap, canvas.Width - sideWidth - rightWidth - (gap * 4), canvas.Height - topHeight - bottomHeight - (gap * 3));
        var incidents = new RectangleF(canvas.Left + gap, canvas.Top + topHeight + gap, sideWidth, canvas.Height - topHeight - bottomHeight - (gap * 3));
        var units = new RectangleF(canvas.Right - rightWidth - gap, canvas.Top + topHeight + gap, rightWidth, canvas.Height - topHeight - bottomHeight - (gap * 3));
        var actions = new RectangleF(canvas.Left + gap, canvas.Bottom - bottomHeight - gap, canvas.Width - gap * 2, bottomHeight);

        DrawDashboardTopBar(g, canvas, topHeight);
        DashboardPanel(g, incidents, "KOLEJKA ZGŁOSZEŃ", "03 AKTYWNE");
        IncidentRow(g, new RectangleF(incidents.Left + 12, incidents.Top + 56, incidents.Width - 24, 76), Red, "01", "UL. RZECZNA", "WYPAD. DROGOWY", "PRIORYTET 1");
        IncidentRow(g, new RectangleF(incidents.Left + 12, incidents.Top + 142, incidents.Width - 24, 76), Color.FromArgb(255, 172, 45), "02", "OS. PÓŁNOC", "ZADYMIENIE", "PRIORYTET 2");
        IncidentRow(g, new RectangleF(incidents.Left + 12, incidents.Top + 228, incidents.Width - 24, 76), Color.FromArgb(91, 145, 255), "03", "PARK MIEJSKI", "POMOC PATROLU", "PRIORYTET 3");
        Label(g, "WYBIERZ ZGŁOSZENIE", incidents.Left + 16, incidents.Bottom - 40, 11, Muted, FontStyle.Bold);

        DashboardPanel(g, units, "JEDNOSTKI", "3 W DRODZE");
        UnitRow(g, new RectangleF(units.Left + 12, units.Top + 56, units.Width - 24, 72), Color.FromArgb(45, 210, 235), "M", "ZRM-02", "MEDYCZNA", "1 MIN");
        UnitRow(g, new RectangleF(units.Left + 12, units.Top + 138, units.Width - 24, 72), Color.FromArgb(255, 172, 45), "S", "JRG-1", "STRAŻ", "2 MIN");
        UnitRow(g, new RectangleF(units.Left + 12, units.Top + 220, units.Width - 24, 72), Color.FromArgb(91, 145, 255), "P", "PATROL-4", "POLICJA", "3 MIN");
        UnitRow(g, new RectangleF(units.Left + 12, units.Top + 302, units.Width - 24, 72), Color.FromArgb(112, 224, 142), "B", "BOT-OPS", "WSPARCIE AI", "GOTOWY");

        DrawMapOverlay(g, map);
        DrawActionBar(g, actions);
    }

    private static void DrawDashboardTopBar(Graphics g, RectangleF canvas, float height)
    {
        using var panel = new SolidBrush(Color.FromArgb(244, 10, 28, 46));
        g.FillRectangle(panel, canvas.Left, canvas.Top, canvas.Width, height);
        using var line = new SolidBrush(Red);
        g.FillRectangle(line, canvas.Left, canvas.Bottom - canvas.Height + height - 4, canvas.Width, 4);
        Label(g, "112", canvas.Left + 24, canvas.Top + 14, 30, White, FontStyle.Bold);
        Label(g, "CENTRUM ALARMOWE  /  DYZUR AKTYWNY", canvas.Left + 92, canvas.Top + 20, 16, White, FontStyle.Bold);
        Label(g, "MIASTO: NOWOGRÓD   •   09:42   •   SIEĆ STABILNA", canvas.Left + 92, canvas.Top + 45, 11, Muted, FontStyle.Bold);
        Label(g, "01 PILNE", canvas.Right - 290, canvas.Top + 20, 15, Red, FontStyle.Bold);
        Label(g, "03 JEDNOSTKI  •  AI ONLINE", canvas.Right - 290, canvas.Top + 43, 11, White, FontStyle.Bold);
        Label(g, "O  USTAWIENIA  •  F11  EKRAN", canvas.Right - 290, canvas.Top + 62, 9, Muted, FontStyle.Bold);
    }

    private static void DashboardPanel(Graphics g, RectangleF bounds, string title, string status)
    {
        using var backdrop = new SolidBrush(Color.FromArgb(236, 8, 24, 42));
        using var path = RoundedPath(bounds, 14);
        g.FillPath(backdrop, path);
        using var border = new Pen(Color.FromArgb(130, 96, 133, 162), 1);
        g.DrawPath(border, path);
        Label(g, title, bounds.Left + 14, bounds.Top + 16, 13, White, FontStyle.Bold);
        Label(g, status, bounds.Left + 14, bounds.Top + 35, 10, Muted, FontStyle.Bold);
        using var line = new SolidBrush(Color.FromArgb(120, 96, 133, 162));
        g.FillRectangle(line, bounds.Left + 14, bounds.Top + 50, bounds.Width - 28, 1);
    }

    private static void IncidentRow(Graphics g, RectangleF bounds, Color color, string number, string location, string type, string priority)
    {
        using var card = new SolidBrush(Color.FromArgb(205, 18, 42, 63));
        using var path = RoundedPath(bounds, 10);
        g.FillPath(card, path);
        using var accent = new SolidBrush(color);
        g.FillRectangle(accent, bounds.Left, bounds.Top + 8, 5, bounds.Height - 16);
        Label(g, number, bounds.Left + 14, bounds.Top + 14, 20, color, FontStyle.Bold);
        Label(g, location, bounds.Left + 48, bounds.Top + 12, 12, White, FontStyle.Bold);
        Label(g, type, bounds.Left + 48, bounds.Top + 31, 10, Muted, FontStyle.Bold);
        Label(g, priority, bounds.Left + 14, bounds.Top + 56, 9, color, FontStyle.Bold);
    }

    private static void UnitRow(Graphics g, RectangleF bounds, Color color, string symbol, string name, string role, string eta)
    {
        using var card = new SolidBrush(Color.FromArgb(190, 18, 42, 63));
        using var path = RoundedPath(bounds, 10);
        g.FillPath(card, path);
        using var icon = new SolidBrush(color);
        g.FillEllipse(icon, bounds.Left + 12, bounds.Top + 18, 34, 34);
        Label(g, symbol, bounds.Left + 12, bounds.Top + 23, 15, Navy, FontStyle.Bold, 34, StringAlignment.Center);
        Label(g, name, bounds.Left + 56, bounds.Top + 14, 13, White, FontStyle.Bold);
        Label(g, role, bounds.Left + 56, bounds.Top + 34, 10, Muted, FontStyle.Bold);
        Label(g, eta, bounds.Right - 58, bounds.Top + 26, 11, color, FontStyle.Bold);
    }

    private static void DrawMapOverlay(Graphics g, RectangleF map)
    {
        using var edge = new Pen(Color.FromArgb(155, 125, 168, 190), 1);
        g.DrawRectangle(edge, map.X, map.Y, map.Width, map.Height);
        Label(g, "MAPA OPERACYJNA  •  WARSTWY: RUCH / RYZYKO / JEDNOSTKI", map.Left + 14, map.Top + 12, 11, White, FontStyle.Bold);
        LegendItem(g, map.Right - 210, map.Top + 11, Red, "ZGŁ.");
        LegendItem(g, map.Right - 142, map.Top + 11, Color.FromArgb(45, 210, 235), "MED");
        LegendItem(g, map.Right - 70, map.Top + 11, Color.FromArgb(255, 172, 45), "S");

        var incident = new PointF(map.Left + map.Width * .50f, map.Top + map.Height * .52f);
        var medical = new PointF(map.Left + map.Width * .27f, map.Top + map.Height * .73f);
        var fire = new PointF(map.Left + map.Width * .69f, map.Top + map.Height * .69f);
        var police = new PointF(map.Left + map.Width * .80f, map.Top + map.Height * .34f);
        DrawRoute(g, medical, incident, Color.FromArgb(45, 210, 235));
        DrawRoute(g, fire, incident, Color.FromArgb(255, 172, 45));
        DrawRoute(g, police, incident, Color.FromArgb(91, 145, 255));
        IncidentMarker(g, incident.X, incident.Y, "ZGŁ. 01", "UL. RZECZNA");
        UnitMarker(g, medical.X, medical.Y, Color.FromArgb(45, 210, 235), "M", "ZRM-02", "1 MIN");
        UnitMarker(g, fire.X, fire.Y, Color.FromArgb(255, 172, 45), "S", "JRG-1", "2 MIN");
        UnitMarker(g, police.X, police.Y, Color.FromArgb(91, 145, 255), "P", "PATROL-4", "3 MIN");
    }

    private static void DrawActionBar(Graphics g, RectangleF bounds)
    {
        using var panel = new SolidBrush(Color.FromArgb(244, 8, 24, 42));
        using var path = RoundedPath(bounds, 14);
        g.FillPath(panel, path);
        Label(g, "ZGŁ. 01", bounds.Left + 18, bounds.Top + 18, 16, Red, FontStyle.Bold);
        Label(g, "UL. RZECZNA  •  WYPAD. DROGOWY", bounds.Left + 18, bounds.Top + 42, 11, White, FontStyle.Bold);
        var buttonWidth = (bounds.Width - 270) / 4;
        ActionButton(g, new RectangleF(bounds.Left + 220, bounds.Top + 22, buttonWidth - 10, 54), "MEDYCY", Color.FromArgb(45, 210, 235));
        ActionButton(g, new RectangleF(bounds.Left + 220 + buttonWidth, bounds.Top + 22, buttonWidth - 10, 54), "STRAŻ", Color.FromArgb(255, 172, 45));
        ActionButton(g, new RectangleF(bounds.Left + 220 + buttonWidth * 2, bounds.Top + 22, buttonWidth - 10, 54), "POLICJA", Color.FromArgb(91, 145, 255));
        ActionButton(g, new RectangleF(bounds.Left + 220 + buttonWidth * 3, bounds.Top + 22, buttonWidth - 10, 54), "ESKALUJ", Red);
        Label(g, "F11 — OKNO   •   ESC — MENU", bounds.Right - 230, bounds.Bottom - 25, 10, Muted, FontStyle.Bold);
    }

    private static void ActionButton(Graphics g, RectangleF bounds, string text, Color color)
    {
        using var brush = new SolidBrush(Color.FromArgb(218, color));
        using var path = RoundedPath(bounds, 9);
        g.FillPath(brush, path);
        Label(g, text, bounds.Left, bounds.Top + 18, 11, Navy, FontStyle.Bold, bounds.Width, StringAlignment.Center);
    }

    private static void DrawSettings(Graphics g, RectangleF canvas)
    {
        using var veil = new SolidBrush(Color.FromArgb(180, 2, 10, 20));
        g.FillRectangle(veil, canvas);
        var width = Math.Min(570f, canvas.Width - 48);
        var height = 372f;
        var bounds = new RectangleF(canvas.Left + (canvas.Width - width) / 2, canvas.Top + (canvas.Height - height) / 2, width, height);
        using var panel = new SolidBrush(Color.FromArgb(250, 14, 36, 59));
        using var path = RoundedPath(bounds, 18);
        g.FillPath(panel, path);
        using var border = new Pen(Color.FromArgb(175, 125, 180, 210), 1);
        g.DrawPath(border, path);

        Label(g, "USTAWIENIA WIDOKU", bounds.Left + 28, bounds.Top + 30, 22, White, FontStyle.Bold);
        Label(g, "Dostępność i dopasowanie stanowiska dyspozytora", bounds.Left + 28, bounds.Top + 64, 12, Muted);
        SettingsRow(g, new RectangleF(bounds.Left + 28, bounds.Top + 112, bounds.Width - 56, 52), "WIELKOŚĆ FONTÓW", $"{UiFontScale * 100:0}%", "- / +");
        SettingsRow(g, new RectangleF(bounds.Left + 28, bounds.Top + 177, bounds.Width - 56, 52), "GĘSTOŚĆ PANELI", $"{UiPanelScale * 100:0}%", "PgDown / PgUp");
        SettingsRow(g, new RectangleF(bounds.Left + 28, bounds.Top + 242, bounds.Width - 56, 52), "TRYB EKRANU", "PEŁNY EKRAN", "F11");
        Label(g, "O  —  zamknij ustawienia", bounds.Left + 28, bounds.Bottom - 43, 12, White, FontStyle.Bold);
        Label(g, "ESC  —  menu główne", bounds.Right - 190, bounds.Bottom - 43, 11, Muted, FontStyle.Bold);
    }

    private static void SettingsRow(Graphics g, RectangleF bounds, string label, string value, string shortcut)
    {
        using var row = new SolidBrush(Color.FromArgb(190, 25, 55, 80));
        using var path = RoundedPath(bounds, 10);
        g.FillPath(row, path);
        Label(g, label, bounds.Left + 16, bounds.Top + 16, 13, White, FontStyle.Bold);
        Label(g, value, bounds.Right - 190, bounds.Top + 14, 15, Red, FontStyle.Bold, 88, StringAlignment.Center);
        Label(g, shortcut, bounds.Right - 86, bounds.Top + 18, 10, Muted, FontStyle.Bold, 70, StringAlignment.Center);
    }

    private static void DrawRoute(Graphics g, PointF from, PointF to, Color color)
    {
        using var pen = new Pen(Color.FromArgb(220, color), 3) { DashStyle = DashStyle.Dash };
        g.DrawLine(pen, from, to);
    }

    private static void LegendItem(Graphics g, float x, float y, Color color, string text)
    {
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, x, y + 2, 12, 12);
        Label(g, text, x + 18, y, 11, White, FontStyle.Bold);
    }

    private static void IncidentMarker(Graphics g, float x, float y, string title, string place)
    {
        using var pulse = new SolidBrush(Color.FromArgb(80, Red));
        g.FillEllipse(pulse, x - 25, y - 25, 50, 50);
        using var core = new SolidBrush(Red);
        g.FillEllipse(core, x - 11, y - 11, 22, 22);
        using var border = new Pen(White, 2);
        g.DrawEllipse(border, x - 11, y - 11, 22, 22);
        MapLabel(g, x + 16, y - 39, title, place, Red);
    }

    private static void UnitMarker(Graphics g, float x, float y, Color color, string symbol, string title, string eta)
    {
        using var ring = new SolidBrush(Color.FromArgb(90, color));
        g.FillEllipse(ring, x - 23, y - 23, 46, 46);
        using var core = new SolidBrush(color);
        g.FillEllipse(core, x - 15, y - 15, 30, 30);
        Label(g, symbol, x - 7, y - 10, 16, Navy, FontStyle.Bold, 16, StringAlignment.Center);
        MapLabel(g, x + 19, y - 20, title, eta, color);
    }

    private static void MapLabel(Graphics g, float x, float y, string title, string subtitle, Color accent)
    {
        using var backdrop = new SolidBrush(Color.FromArgb(220, 7, 19, 34));
        using var path = RoundedPath(new RectangleF(x - 5, y - 3, 103, 38), 7);
        g.FillPath(backdrop, path);
        Label(g, title, x, y, 10, White, FontStyle.Bold);
        Label(g, subtitle, x, y + 16, 9, accent, FontStyle.Bold);
    }

    private static void DrawReport(Graphics g)
    {
        TopBar(g, "112", "RAPORT DYZURU");
        Card(g, new RectangleF(36, 178, 468, 330));
        Label(g, "RAPORT DYZURU", 62, 224, 20, White, FontStyle.Bold);
        Label(g, "SUKCES", 170, 306, 50, Red, FontStyle.Bold);
        Label(g, "KPI 03  •  ETA 02", 155, 398, 17, Muted, FontStyle.Bold);
        Button(g, new RectangleF(36, 553, 468, 78), "R  —  POWRÓT DO MENU");
        Footer(g, "ESC — MENU GŁÓWNE");
    }

    private static void TopBar(Graphics g, string title, string subtitle)
    {
        using var panel = new SolidBrush(StrongPanel);
        g.FillRectangle(panel, 0, 0, 540, 100);
        using var line = new SolidBrush(Red);
        g.FillRectangle(line, 0, 100, 540, 5);
        Label(g, title, 36, 20, 30, White, FontStyle.Bold);
        Label(g, subtitle, 38, 62, 13, White, FontStyle.Bold);
    }

    private static void Card(Graphics g, RectangleF bounds)
    {
        using var panel = new SolidBrush(Panel);
        using var path = RoundedPath(bounds, 18);
        g.FillPath(panel, path);
        using var border = new Pen(Color.FromArgb(105, 133, 160), 1);
        g.DrawPath(border, path);
    }

    private static void Button(Graphics g, RectangleF bounds, string text)
    {
        using var brush = new SolidBrush(Red);
        using var path = RoundedPath(bounds, 16);
        g.FillPath(brush, path);
        Label(g, text, bounds.Left, bounds.Top + 23, 17, White, FontStyle.Bold, bounds.Width, StringAlignment.Center);
    }

    private static GraphicsPath RoundedPath(RectangleF bounds, float radius)
    {
        var diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void Footer(Graphics g, string text) =>
        Label(g, text, 0, 904, 12, Muted, FontStyle.Bold, 540, StringAlignment.Center);

    private static void Label(Graphics g, string text, float x, float y, float size, Color color, FontStyle style = FontStyle.Regular, float width = 0, StringAlignment alignment = StringAlignment.Near)
    {
        using var font = new Font("Bahnschrift", size * UiFontScale, style, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var format = new StringFormat { Alignment = alignment, LineAlignment = StringAlignment.Near };
        g.DrawString(text, font, brush, new RectangleF(x, y, width == 0 ? 500 : width, 80), format);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.O)
        {
            _showSettings = !_showSettings;
        }
        else if (_showSettings && (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add))
        {
            UiFontScale = Math.Clamp(UiFontScale + .1f, .8f, 1.5f);
        }
        else if (_showSettings && (e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract))
        {
            UiFontScale = Math.Clamp(UiFontScale - .1f, .8f, 1.5f);
        }
        else if (_showSettings && e.KeyCode == Keys.PageUp)
        {
            UiPanelScale = Math.Clamp(UiPanelScale + .1f, .8f, 1.25f);
        }
        else if (_showSettings && e.KeyCode == Keys.PageDown)
        {
            UiPanelScale = Math.Clamp(UiPanelScale - .1f, .8f, 1.25f);
        }
        else if (e.KeyCode == Keys.F11)
        {
            if (WindowState == FormWindowState.Maximized)
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowState = FormWindowState.Normal;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
            }
        }
        else if (e.KeyCode == Keys.Escape) _screen = DemoScreen.Home;
        else if (_screen == DemoScreen.ActiveShift && e.KeyCode == Keys.D) _screen = DemoScreen.Report;
        else if (_screen == DemoScreen.Report && (e.KeyCode == Keys.R || e.KeyCode == Keys.Enter)) _screen = DemoScreen.Home;
        else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) Advance();
        Invalidate();
    }

    private void Advance()
    {
        _screen = _screen switch
        {
            DemoScreen.Home => DemoScreen.Briefing,
            DemoScreen.Briefing => DemoScreen.ActiveShift,
            DemoScreen.ActiveShift => DemoScreen.Report,
            _ => DemoScreen.Home,
        };
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _operationsCenter.Dispose();
            _cityMap.Dispose();
        }
        base.Dispose(disposing);
    }

    private enum DemoScreen { Home, Briefing, ActiveShift, Report }
}

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;
using DrawingIcon = System.Drawing.Icon;

namespace BatteryDesk;

/// <summary>
/// Shows the last user-authorized Delux battery state in the Windows notification area.
/// The icon is display-only: this service never communicates with the mouse.
/// </summary>
internal sealed class BatteryTrayIconService : IDisposable
{
    public const int LowBatteryThreshold = 20;
    private static readonly TimeSpan FreshReadingWindow = TimeSpan.FromHours(6);

    private readonly Forms.ContextMenuStrip _contextMenu = new();
    private Forms.NotifyIcon? _notifyIcon;
    private DrawingIcon? _currentIcon;
    private string? _stateKey;
    private bool _disposed;

    public event Action? ShowRequested;
    public event Action? ExitRequested;

    public BatteryTrayIconService()
    {
        var openItem = new Forms.ToolStripMenuItem("Abrir BatteryDesk");
        openItem.Click += (_, _) => ShowRequested?.Invoke();

        var exitItem = new Forms.ToolStripMenuItem("Sair");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _contextMenu.Items.Add(openItem);
        _contextMenu.Items.Add(new Forms.ToolStripSeparator());
        _contextMenu.Items.Add(exitItem);
    }

    public void Update(bool visible, int? percent, DateTimeOffset? updatedAt)
    {
        if (_disposed)
            return;

        if (!visible)
        {
            if (_notifyIcon is not null)
                _notifyIcon.Visible = false;
            return;
        }

        EnsureNotifyIcon();

        var age = updatedAt.HasValue
            ? DateTimeOffset.Now - updatedAt.Value
            : TimeSpan.MaxValue;
        var isFresh = updatedAt.HasValue &&
                      age >= TimeSpan.Zero &&
                      age <= FreshReadingWindow;
        var isOld = updatedAt.HasValue && !isFresh;
        var showLowBatteryAlert = percent.HasValue &&
                                  percent.Value < LowBatteryThreshold &&
                                  isFresh;

        var updated = updatedAt.HasValue
            ? updatedAt.Value.ToLocalTime().ToString("dd/MM HH:mm")
            : "horário indisponível";

        var tooltip = !percent.HasValue
            ? "Delux M800 Pro: sem leitura. Abra o BatteryDesk para consultar."
            : isOld
                ? $"Delux M800 Pro: {percent.Value}% · leitura antiga ({updated})."
                : showLowBatteryAlert
                    ? $"BATERIA BAIXA: {percent.Value}% · Delux M800 Pro · {updated}"
                    : $"Delux M800 Pro: {percent.Value}% · leitura {updated}.";

        var visualState = !isFresh || !percent.HasValue
            ? "stale"
            : showLowBatteryAlert
                ? "low"
                : "normal";

        var stateKey = $"delux|{percent?.ToString() ?? "unknown"}|{updatedAt?.ToUnixTimeSeconds().ToString() ?? "none"}|{visualState}";
        if (_stateKey != stateKey)
        {
            ReplaceIcon(visualState, tooltip);
            _stateKey = stateKey;
        }

        _notifyIcon!.Text = LimitTooltip(tooltip);
        _notifyIcon.Visible = true;
    }

    private void EnsureNotifyIcon()
    {
        if (_notifyIcon is not null)
            return;

        _notifyIcon = new Forms.NotifyIcon
        {
            ContextMenuStrip = _contextMenu,
            Visible = false
        };
        _notifyIcon.DoubleClick += (_, _) => ShowRequested?.Invoke();
    }

    private void ReplaceIcon(string visualState, string tooltip)
    {
        var replacement = CreateMouseIcon(visualState);
        var previous = _currentIcon;

        _currentIcon = replacement;
        _notifyIcon!.Icon = replacement;
        _notifyIcon.Text = LimitTooltip(tooltip);

        previous?.Dispose();
    }

    private static DrawingIcon CreateMouseIcon(string visualState)
    {
        using var bitmap = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);

            var outlineColor = visualState switch
            {
                "low" => Color.FromArgb(255, 82, 96),
                "normal" => Color.FromArgb(92, 231, 157),
                _ => Color.FromArgb(145, 158, 171)
            };

            using var mousePen = new Pen(outlineColor, 2.3f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };

            using var mousePath = RoundedRectangle(new Rectangle(8, 3, 16, 25), 7);
            graphics.DrawPath(mousePen, mousePath);

            // Divisão superior do mouse e roda de rolagem.
            graphics.DrawLine(mousePen, 16, 4, 16, 12);
            using var wheelBrush = new SolidBrush(outlineColor);
            graphics.FillRoundedRectangle(wheelBrush, new RectangleF(14.5f, 7f, 3f, 5f), 1.5f);

            if (visualState == "low")
            {
                // Indicador visual persistente no próprio ícone, sem balão ou notificação.
                using var badgeBrush = new SolidBrush(Color.FromArgb(239, 68, 78));
                using var badgeOutline = new Pen(Color.FromArgb(18, 27, 39), 1.1f);
                graphics.FillEllipse(badgeBrush, 21, 19, 11, 11);
                graphics.DrawEllipse(badgeOutline, 21, 19, 11, 11);

                using var alertFont = new Font("Segoe UI", 8.5f, FontStyle.Bold, GraphicsUnit.Pixel);
                using var alertTextBrush = new SolidBrush(Color.White);
                using var alertFormat = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap
                };
                graphics.DrawString("!", alertFont, alertTextBrush, new RectangleF(21, 19, 11, 11), alertFormat);
            }
        }

        var nativeHandle = bitmap.GetHicon();
        try
        {
            var borrowedIcon = DrawingIcon.FromHandle(nativeHandle);
            return (DrawingIcon)borrowedIcon.Clone();
        }
        finally
        {
            _ = DestroyIcon(nativeHandle);
        }
    }

    private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static string LimitTooltip(string text) =>
        text.Length <= 63 ? text : text[..60] + "...";

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }

        _currentIcon?.Dispose();
        _contextMenu.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}

internal static class GraphicsExtensions
{
    public static void FillRoundedRectangle(this Graphics graphics, Brush brush, RectangleF bounds, float radius)
    {
        using var path = new GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        graphics.FillPath(brush, path);
    }
}
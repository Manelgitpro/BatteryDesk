using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;
using DrawingIcon = System.Drawing.Icon;

namespace BatteryDesk;

/// <summary>
/// Shows the last user-authorized Delux battery reading in the Windows notification area.
/// It never communicates with the mouse and never displays balloon or toast notifications.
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
        if (_disposed) return;
        if (!visible)
        {
            if (_notifyIcon is not null) _notifyIcon.Visible = false;
            return;
        }

        EnsureNotifyIcon();
        var age = updatedAt.HasValue ? DateTimeOffset.Now - updatedAt.Value : TimeSpan.MaxValue;
        var isFresh = updatedAt.HasValue && age >= TimeSpan.Zero && age <= FreshReadingWindow;
        var isOld = updatedAt.HasValue && !isFresh;
        var alert = percent.HasValue && percent.Value < LowBatteryThreshold && isFresh;

        var updated = updatedAt.HasValue ? updatedAt.Value.ToLocalTime().ToString("dd/MM HH:mm") : "horário indisponível";
        var tooltip = !percent.HasValue
            ? "Delux M800 Pro: sem leitura. Consulte a bateria no BatteryDesk."
            : isOld ? $"Delux M800 Pro: {percent.Value}% · leitura antiga ({updated})."
            : alert ? $"ALERTA: bateria do Delux abaixo de 20% ({percent.Value}%)."
            : $"Delux M800 Pro: {percent.Value}% · leitura {updated}.";

        var key = $"delux|{percent?.ToString() ?? "unknown"}|{updatedAt?.ToUnixTimeSeconds().ToString() ?? "none"}|{isOld}|{alert}";
        if (_stateKey != key)
        {
            ReplaceIcon(alert, percent, tooltip);
            _stateKey = key;
        }
        _notifyIcon!.Text = LimitTooltip(tooltip);
        _notifyIcon.Visible = true;
    }

    private void EnsureNotifyIcon()
    {
        if (_notifyIcon is not null) return;
        _notifyIcon = new Forms.NotifyIcon { ContextMenuStrip = _contextMenu, Visible = false };
        _notifyIcon.DoubleClick += (_, _) => ShowRequested?.Invoke();
    }

    private void ReplaceIcon(bool alert, int? percent, string tooltip)
    {
        var replacement = CreateMouseIcon(percent, alert);
        var previous = _currentIcon;
        _currentIcon = replacement;
        _notifyIcon!.Icon = replacement;
        _notifyIcon.Text = LimitTooltip(tooltip);
        previous?.Dispose();
    }

    private static DrawingIcon CreateMouseIcon(int? percent, bool alert)
    {
        using var bitmap = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
            graphics.Clear(Color.Transparent);

            using var devicePen = new Pen(Color.FromArgb(238, 245, 248), 2.4f)
            { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            using var accentBrush = new SolidBrush(Color.FromArgb(112, 169, 235));
            using (var mousePath = RoundedRectangle(new Rectangle(8, 2, 16, 25), 7))
                graphics.DrawPath(devicePen, mousePath);
            graphics.DrawLine(devicePen, 16, 4, 16, 12);
            graphics.DrawLine(devicePen, 12, 12, 20, 12);
            graphics.FillEllipse(accentBrush, 14, 6, 4, 4);

            using var badgeBrush = new SolidBrush(Color.FromArgb(18, 27, 39));
            using var badgePath = RoundedRectangle(new Rectangle(4, 21, 28, 11), 4);
            graphics.FillPath(badgeBrush, badgePath);
            using var labelFont = new Font("Segoe UI", 8.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var labelBrush = new SolidBrush(Color.White);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
            graphics.DrawString(percent.HasValue ? percent.Value.ToString() : "--", labelFont, labelBrush,
                new RectangleF(4, 20, 28, 12), format);

            if (alert)
            {
                using var alertBrush = new SolidBrush(Color.FromArgb(225, 45, 55));
                using var alertOutline = new Pen(Color.FromArgb(18, 27, 39), 1f);
                graphics.FillEllipse(alertBrush, 21, 0, 11, 11);
                graphics.DrawEllipse(alertOutline, 21, 0, 11, 11);
                using var alertFont = new Font("Segoe UI", 8f, FontStyle.Bold, GraphicsUnit.Pixel);
                using var alertTextBrush = new SolidBrush(Color.White);
                using var alertFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
                graphics.DrawString("!", alertFont, alertTextBrush, new RectangleF(21, 0, 11, 11), alertFormat);
            }
        }

        var hIcon = bitmap.GetHicon();
        try
        {
            var borrowed = DrawingIcon.FromHandle(hIcon);
            return (DrawingIcon)borrowed.Clone();
        }
        finally { _ = DestroyIcon(hIcon); }
    }

    private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var d = radius * 2;
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static string LimitTooltip(string text) => text.Length <= 63 ? text : text[..60] + "...";

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_notifyIcon is not null) { _notifyIcon.Visible = false; _notifyIcon.Dispose(); }
        _currentIcon?.Dispose();
        _contextMenu.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
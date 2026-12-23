using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var instance = new Mutex(true, @"Local\WebImmortalGuards-PC", out var isFirstInstance);
        if (!isFirstInstance)
        {
            MessageBox.Show("Web Immortal Guards PC is already in the system tray.", TrayApp.Title);
            return;
        }

        ApplicationConfiguration.Initialize();
        var startupPort = args.Length == 1 && int.TryParse(args[0], out var port) && port is >= 1 and <= 65535
            ? (int?)port
            : null;
        using var app = new TrayApp(startupPort);
        Application.Run(app);
    }
}

internal sealed class TrayApp : ApplicationContext
{
    internal const string Title = "Web Immortal Guards PC";
    private const int DefaultPort = 4525;
    private const string Address = "127.0.0.1";

    private readonly string settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WebImmortalGuards-PC", "port.txt");

    private readonly NotifyIcon icon;
    private readonly Icon? appIcon;
    private readonly ContextMenuStrip menu = new();
    private readonly ToolStripMenuItem status = new() { Enabled = false };
    private readonly ToolStripMenuItem toggle = new();
    private ProxyServer? proxy;
    private int port;

    public TrayApp(int? startupPort)
    {
        port = startupPort ?? LoadPort();
        toggle.Click += (_, _) => ToggleProxy();
        menu.Items.AddRange([
            status, toggle,
            new ToolStripMenuItem("Set port…", null, (_, _) => ShowPortDialog()),
            new ToolStripSeparator(),
            new ToolStripMenuItem("Copy v2rayN config", null, (_, _) => CopyV2rayN()),
            new ToolStripMenuItem("Copy Xray outbound JSON", null, (_, _) =>
                Copy(JsonSerializer.Serialize(XrayOutbound()), "Copied. Import the JSON from the clipboard in v2rayN.")),
            new ToolStripMenuItem("Save Xray config…", null, (_, _) => SaveXrayConfig()),
            new ToolStripMenuItem("Copy HTTP proxy URL", null, (_, _) =>
                Copy($"http://{Address}:{port}", "HTTP proxy address copied.")),
            new ToolStripSeparator(),
            new ToolStripMenuItem("Exit", null, (_, _) => ExitThread())
        ]);

        appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        icon = new NotifyIcon { Icon = appIcon ?? SystemIcons.Application, ContextMenuStrip = menu, Visible = true };
        icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                ShowPortDialog();
        };
        ToggleProxy();
    }

    private int LoadPort()
    {
        try
        {
            return int.TryParse(File.ReadAllText(settingsPath), out var saved) && saved is >= 1 and <= 65535
                ? saved : DefaultPort;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return DefaultPort;
        }
    }

    private void ToggleProxy()
    {
        if (proxy is not null)
        {
            proxy.Dispose();
            proxy = null;
        }
        else
        {
            try
            {
                proxy = new ProxyServer(port);
            }
            catch (SocketException)
            {
                icon.ShowBalloonTip(4000, Title, $"Could not open port {port}. Choose another port or close the other proxy.", ToolTipIcon.Warning);
            }
        }
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var state = proxy is null ? "Stopped" : "Running";
        status.Text = $"{state}   {Address}:{port}";
        toggle.Text = proxy is null ? "Start proxy" : "Stop proxy";
        icon.Text = $"{Title} · {status.Text}";
    }

    private void ShowPortDialog()
    {
        using var dialog = new Form
        {
            Text = "Proxy port",
            ClientSize = new Size(304, 106),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            TopMost = true,
            AutoScaleMode = AutoScaleMode.Dpi,
        };
        var label = new Label { Text = "Local HTTP proxy port", Location = new Point(12, 17), AutoSize = true };
        var input = new NumericUpDown
        {
            Name = "ProxyPort", Minimum = 1, Maximum = 65535, Value = port,
            Location = new Point(181, 14), Width = 108, ThousandsSeparator = false
        };
        var save = new Button { Text = "Save", Location = new Point(128, 62), Width = 77 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(213, 62), Width = 77 };
        save.Click += (_, _) =>
        {
            try
            {
                ChangePort((int)input.Value);
                dialog.DialogResult = DialogResult.OK;
            }
            catch (SocketException)
            {
                MessageBox.Show(dialog, $"Port {input.Value} is unavailable. Choose a different port.", Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(dialog, $"Could not save the port. {error.Message}", Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        dialog.Controls.AddRange([label, input, save, cancel]);
        dialog.AcceptButton = save;
        dialog.CancelButton = cancel;
        dialog.ActiveControl = input;
        dialog.Shown += (_, _) => input.Select(0, input.Text.Length);
        dialog.ShowDialog();
    }

    private void ChangePort(int newPort)
    {
        if (newPort == port)
            return;

        var replacement = proxy is null ? null : new ProxyServer(newPort);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
            var pending = settingsPath + ".tmp";
            File.WriteAllText(pending, newPort.ToString());
            File.Move(pending, settingsPath, overwrite: true);
        }
        catch
        {
            replacement?.Dispose();
            throw;
        }

        proxy?.Dispose();
        proxy = replacement;
        port = newPort;
        UpdateStatus();
    }

    private void CopyV2rayN()
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            ConfigType = 10,
            ConfigVersion = 4,
            Remarks = $"{Title} ({port})",
            Address,
            Port = port
        });
        var payload = Convert.ToBase64String(json).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        Copy($"v2rayn://http/{payload}", "Copied. Press Ctrl+V in v2rayN to import.");
    }

    private object XrayOutbound() => new
    {
        tag = $"Immortal-PC-{port}",
        protocol = "http",
        settings = new { servers = new[] { new { address = Address, port } } }
    };

    private void SaveXrayConfig()
    {
        using var dialog = new SaveFileDialog
        {
            FileName = $"Immortal-PC-{port}.json",
            Filter = "Xray configuration (*.json)|*.json"
        };
        if (dialog.ShowDialog() != DialogResult.OK)
            return;

        var config = new
        {
            remarks = $"{Title} ({port})",
            inbounds = new[] { new { listen = Address, port = port == 10808 ? 10809 : 10808, protocol = "http" } },
            outbounds = new[] { XrayOutbound() }
        };
        try
        {
            File.WriteAllText(dialog.FileName, JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"Could not save the Xray config. {error.Message}", Title);
        }
    }

    private void Copy(string value, string confirmation)
    {
        try
        {
            Clipboard.SetText(value);
            icon.ShowBalloonTip(2500, Title, confirmation, ToolTipIcon.Info);
        }
        catch (ExternalException)
        {
            icon.ShowBalloonTip(3500, Title, "Clipboard is busy. Try copying again.", ToolTipIcon.Warning);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            proxy?.Dispose();
            icon.Dispose();
            appIcon?.Dispose();
            menu.Dispose();
        }
        base.Dispose(disposing);
    }
}

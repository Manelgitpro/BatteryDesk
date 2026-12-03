using BatteryDesk.Devices.HID;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using MessageBox = System.Windows.MessageBox;

namespace BatteryDesk;

public partial class MainWindow : Window
{
    private const ushort DeluxVendorId = 0x248A;
    private const ushort DeluxReceiverProductId = 0x5B2F;

    private readonly HidEnumerator _enumerator = new();
    private readonly DeluxM800BatteryReader _deluxReader = new();
    private readonly ObservableCollection<DeviceRow> _devices = new();
    private readonly TrayPreferencesStore _trayPreferencesStore = new();
    private readonly BatteryTrayIconService _trayIconService = new();
    private readonly TrayPreferences _trayPreferences;
    private bool _initializingTrayOptions = true;
    private bool _allowExit;

    public MainWindow()
    {
        _trayPreferences = _trayPreferencesStore.Load();
        InitializeComponent();
        DevicesList.ItemsSource = _devices;
        ShowDeluxInTrayCheckBox.IsChecked = _trayPreferences.ShowDeluxMouse;
        _initializingTrayOptions = false;

        _trayIconService.ShowRequested += Tray_ShowRequested;
        _trayIconService.ExitRequested += Tray_ExitRequested;
        Closing += MainWindow_Closing;
        StateChanged += MainWindow_StateChanged;
        UpdateTrayIcon();
    }

    protected override void OnClosed(EventArgs e)
    {
        _trayIconService.Dispose();
        base.OnClosed(e);
    }

    private bool HasSelectedTrayIcon => _trayPreferences.ShowDeluxMouse;

    private void TraySelection_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializingTrayOptions)
            return;

        _trayPreferences.ShowDeluxMouse = ShowDeluxInTrayCheckBox.IsChecked == true;
        _trayPreferencesStore.Save(_trayPreferences);
        UpdateTrayIcon();
    }

    private void UpdateTrayIcon()
    {
        _trayIconService.Update(_trayPreferences.ShowDeluxMouse,
            _trayPreferences.LastDeluxBatteryPercent, _trayPreferences.LastDeluxReadingAt);
    }

    private void Tray_ShowRequested()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }));
    }

    private void Tray_ExitRequested()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _allowExit = true;
            Close();
        }));
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (_allowExit) return;
        if (HasSelectedTrayIcon)
        {
            e.Cancel = true;
            Hide();
        }
        else _allowExit = true;
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && HasSelectedTrayIcon)
            Hide();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        RefreshButton.IsEnabled = false;
        StatusText.Text = "Procurando o receptor Delux...";
        StatusDetailText.Text = "Identificando o receptor por seus IDs USB/HID. Nenhuma consulta de bateria será feita sem sua confirmação.";

        try
        {
            var found = await Task.Run(_enumerator.Enumerate);
            var deluxInterfaces = found.Where(device =>
                device.VendorId == DeluxVendorId && device.ProductId == DeluxReceiverProductId).ToArray();

            _devices.Clear();
            LastScanText.Text = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");

            if (deluxInterfaces.Length == 0)
            {
                DeviceCountText.Text = "Nenhum receptor encontrado";
                StatusText.Text = "Delux M800 Pro não encontrado";
                StatusDetailText.Text = "O receptor esperado (VID:PID 248A:5B2F) não foi identificado. Confira a conexão USB do receptor e tente novamente.";
                UpdateTrayIcon();
                return;
            }

            DeviceCountText.Text = $"1 receptor Delux · {deluxInterfaces.Length} interface(s) HID";
            var consent = MessageBox.Show(this,
                "O BatteryDesk encontrou o receptor Delux M800 Pro. Para consultar a bateria, será enviada uma solicitação HID de telemetria (Feature Report 0C 01 20) e lida a resposta.\n\n" +
                "A solicitação é específica para obter o estado da bateria; não é um comando de configuração e não grava firmware, memória ou preferências do mouse.\n\n" +
                "Autoriza esta consulta agora? Se escolher Não, nenhum pacote será enviado ao receptor.",
                "Autorizar consulta de bateria do Delux", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No);

            bool queryAuthorized = consent == MessageBoxResult.Yes;
            DeluxM800BatteryResult? reading = null;
            string? readError = null;

            if (queryAuthorized)
            {
                try
                {
                    reading = await Task.Run(() =>
                        _deluxReader.Read(deluxInterfaces, explicitlyAuthorizedByUser: true));
                }
                catch (Exception exception) { readError = exception.Message; }
            }

            _devices.Add(DeviceRow.FromDelux(deluxInterfaces[0], deluxInterfaces.Length, reading, queryAuthorized));

            if (reading?.Percent is int latestPercent)
            {
                _trayPreferences.LastDeluxBatteryPercent = latestPercent;
                _trayPreferences.LastDeluxReadingAt = DateTimeOffset.Now;
                _trayPreferencesStore.Save(_trayPreferences);
            }
            else if (reading is { IsConnected: false })
            {
                _trayPreferences.LastDeluxBatteryPercent = null;
                _trayPreferences.LastDeluxReadingAt = DateTimeOffset.Now;
                _trayPreferencesStore.Save(_trayPreferences);
            }

            UpdateTrayIcon();

            if (!queryAuthorized)
            {
                StatusText.Text = "Consulta não autorizada";
                StatusDetailText.Text = "O receptor foi identificado por leitura de descritores, mas nenhum pacote de telemetria foi enviado.";
            }
            else if (readError is not null)
            {
                StatusText.Text = "Falha na consulta de bateria";
                StatusDetailText.Text = readError;
            }
            else if (reading?.Percent is int percent)
            {
                var chargeState = reading.IsFullyCharged ? "carga completa" : reading.IsCharging ? "carregando" : "descarregando";
                StatusText.Text = percent < BatteryTrayIconService.LowBatteryThreshold
                    ? $"Bateria baixa: {percent}%" : $"Bateria: {percent}%";
                StatusDetailText.Text = percent < BatteryTrayIconService.LowBatteryThreshold
                    ? $"Leitura real recebida pelo receptor 2,4 GHz ({chargeState}). O ícone da bandeja exibirá o alerta vermelho; sem notificações pop-up."
                    : $"Leitura real recebida pelo receptor 2,4 GHz ({chargeState}).";
            }
            else if (reading is { IsConnected: false })
            {
                StatusText.Text = "Mouse não conectado ao receptor";
                StatusDetailText.Text = "O receptor respondeu, mas informou que o mouse não está conectado ou não forneceu um nível de bateria válido.";
            }
            else
            {
                StatusText.Text = "Receptor identificado";
                StatusDetailText.Text = "A consulta foi autorizada, mas o receptor não retornou uma porcentagem de bateria válida.";
            }
        }
        catch (Exception exception)
        {
            StatusText.Text = "Falha na consulta";
            StatusDetailText.Text = exception.Message;
            LastScanText.Text = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
        }
        finally { RefreshButton.IsEnabled = true; }
    }
}
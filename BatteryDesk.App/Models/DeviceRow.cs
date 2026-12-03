using BatteryDesk.Devices.HID;

namespace BatteryDesk;

public sealed class DeviceRow
{
    public string Name { get; init; } = "";
    public string Manufacturer { get; init; } = "";
    public string HardwareId { get; init; } = "";
    public string Serial { get; init; } = "";
    public string Status { get; init; } = "";
    public string BatteryText { get; init; } = "";
    public string InterfaceText { get; init; } = "";
    public string TechnicalDetails { get; init; } = "";

    public static DeviceRow FromDelux(
        HidDeviceInfo device, int interfaceCount, DeluxM800BatteryResult? reading, bool queryAuthorized)
    {
        string batteryText;
        string status;
        if (reading?.Percent is int percent)
        {
            batteryText = $"{percent}% · {(reading.IsFullyCharged ? "Carga completa" : reading.IsCharging ? "Carregando" : "Descarregando")}";
            status = "Leitura real recebida pelo receptor 2,4 GHz";
        }
        else if (reading is { IsConnected: false })
        {
            batteryText = "Mouse não conectado ao receptor";
            status = "Receptor localizado · mouse não conectado";
        }
        else if (!queryAuthorized)
        {
            batteryText = "Consulta não autorizada";
            status = "Nenhum pacote de telemetria foi enviado";
        }
        else
        {
            batteryText = "Sem porcentagem válida";
            status = "Consulta autorizada · receptor sem resposta válida";
        }

        return new DeviceRow
        {
            Name = "Delux M800 Pro",
            Manufacturer = "Receptor Delux · conexão 2,4 GHz",
            HardwareId = device.HardwareId,
            Serial = string.IsNullOrWhiteSpace(device.SerialNumber) ? "Número de série não informado" : $"S/N: {device.SerialNumber}",
            Status = status,
            BatteryText = batteryText,
            InterfaceText = interfaceCount > 1 ? $"{interfaceCount} interfaces HID agrupadas" : device.InterfaceLabel,
            TechnicalDetails = $"{device.InterfaceLabel} · {device.CollectionType} · Uso {device.UsagePage:X4}:{device.Usage:X4} · {device.ReportSummary}"
        };
    }
}
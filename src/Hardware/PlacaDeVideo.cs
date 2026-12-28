using System;
using System.Runtime.InteropServices;

// Placa NVIDIA, pela biblioteca do próprio driver.
static class PlacaDeVideo
{
    public struct Estado
    {
        public bool Existe;
        public uint Temperatura, Mhz, Uso; // Uso em %
        public double Watts;               // 0 = sem leitura
        public double MemoriaUsada, Memoria; // em GB
    }

    static IntPtr placa;
    static bool tentou;

    public static Estado Ler()
    {
        var e = new Estado();
        try
        {
            if (!tentou)
            {
                tentou = true;
                if (nvmlInit_v2() != 0 || nvmlDeviceGetHandleByIndex_v2(0, out placa) != 0) placa = IntPtr.Zero;
            }
            if (placa == IntPtr.Zero || nvmlDeviceGetTemperature(placa, 0, out e.Temperatura) != 0
                || nvmlDeviceGetClockInfo(placa, 0, out e.Mhz) != 0) return default;
            e.Existe = true;
            if (nvmlDeviceGetUtilizationRates(placa, out var uso) == 0) e.Uso = uso.Gpu;
            if (nvmlDeviceGetPowerUsage(placa, out uint mw) == 0) e.Watts = mw / 1000.0;
            const double GB = 1024.0 * 1024 * 1024;
            if (nvmlDeviceGetMemoryInfo(placa, out var m) == 0) { e.Memoria = m.Total / GB; e.MemoriaUsada = m.Usada / GB; }
            return e;
        }
        catch (DllNotFoundException) { return default; } // sem placa NVIDIA
    }

    struct Utilizacao { public uint Gpu, Memoria; }
    struct MemoriaDeVideo { public ulong Total, Livre, Usada; }

    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr placa);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr placa, int sensor, out uint valor);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr placa, int tipo, out uint valor);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr placa, out Utilizacao uso);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr placa, out uint miliwatts);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr placa, out MemoriaDeVideo memoria);
}

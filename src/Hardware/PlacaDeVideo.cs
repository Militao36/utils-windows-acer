using System;
using System.Runtime.InteropServices;

static class PlacaDeVideo
{
    static IntPtr placa;
    static bool tentou;

    public static bool Ler(out uint temperatura, out uint mhz)
    {
        temperatura = mhz = 0;
        try
        {
            if (!tentou)
            {
                tentou = true;
                if (nvmlInit_v2() != 0 || nvmlDeviceGetHandleByIndex_v2(0, out placa) != 0) placa = IntPtr.Zero;
            }
            return placa != IntPtr.Zero && nvmlDeviceGetTemperature(placa, 0, out temperatura) == 0
                && nvmlDeviceGetClockInfo(placa, 0, out mhz) == 0;
        }
        catch (DllNotFoundException) { return false; } // sem placa NVIDIA
    }

    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr placa);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr placa, int sensor, out uint valor);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr placa, int tipo, out uint valor);
}

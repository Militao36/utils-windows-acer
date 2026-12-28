using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Bateria
{
    // true = fora da tomada.
    public static bool EmUso()
    {
        return System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline;
    }

    // Exemplo: "Bateria 81%  ·  gastando 22.4 W  ·  cerca de 3 h 05 min"
    public static string Resumo()
    {
        var b = new int[8]; // SYSTEM_BATTERY_STATE
        if (CallNtPowerInformation(5, IntPtr.Zero, 0, b, 32) != 0 || (b[0] >> 8 & 0xFF) == 0 || b[2] <= 0) return "";
        bool tomada = (b[0] & 0xFF) != 0;
        double carga = b[3], watts = Math.Abs((double)b[4]) / 1000; // b[4] em mW, negativo ao gastar
        string t = "Bateria " + Math.Min(100, Math.Round(carga * 100 / b[2])) + "%";
        if (b[4] == int.MinValue || watts < 0.1) return t + (tomada ? "  ·  na tomada" : "");
        if (tomada) return t + "  ·  na tomada, " + (b[4] > 0 ? "carregando a " : "gastando ") + watts.ToString("0.0") + " W";
        int minutos = (int)(carga / 1000 / watts * 60);
        return t + "  ·  gastando " + watts.ToString("0.0") + " W  ·  cerca de " + minutos / 60 + " h " + (minutos % 60).ToString("00") + " min";
    }

    [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int nivel, IntPtr entrada, int tamanhoEntrada, [Out] int[] saida, int tamanhoSaida);
}

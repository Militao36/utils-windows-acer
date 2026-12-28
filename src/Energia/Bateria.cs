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
        string t = $"Bateria {Math.Min(100, Math.Round(carga * 100 / b[2]))}%";
        if (b[4] == int.MinValue || watts < 0.1) return t + (tomada ? "  ·  na tomada" : "");
        if (tomada) return $"{t}  ·  na tomada, {(b[4] > 0 ? "carregando a" : "gastando")} {watts:0.0} W";
        int minutos = (int)(carga / 1000 / watts * 60);
        return $"{t}  ·  gastando {watts:0.0} W  ·  cerca de {minutos / 60} h {minutos % 60:00} min";
    }

    // Watts que o PC inteiro está tirando da bateria. 0 = na tomada ou sem leitura: na tomada o
    // notebook não informa o consumo total.
    public static double Gasto()
    {
        var b = new int[8];
        if (!EmUso() || CallNtPowerInformation(5, IntPtr.Zero, 0, b, 32) != 0 || b[4] == int.MinValue || b[4] >= 0) return 0;
        return -b[4] / 1000.0;
    }

    [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int nivel, IntPtr entrada, int tamanhoEntrada, [Out] int[] saida, int tamanhoSaida);
}

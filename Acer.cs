// Acesso ao firmware da Acer: temperaturas e ventoinhas. Exige administrador.
// Os comandos são os mesmos do driver acer-wmi do Linux, que suporta o Predator PHN16-72.
using System;
using System.Management;

class Acer : IDisposable
{
    public const uint TempCpu = 1, RpmCpu = 2, RpmGpu = 6, TempGpu = 10;
    const ulong AsDuasVentoinhas = 1 | 1 << 3, ModoAcer = 1, ModoManual = 3;
    readonly ManagementObject acer;

    public Acer()
    {
        using (var busca = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM AcerGamingFunction"))
            foreach (ManagementObject o in busca.Get()) { acer = o; return; }
        throw new InvalidOperationException("Sensor da Acer não encontrado.");
    }

    // 0 = sem leitura.
    public int Ler(uint sensor)
    {
        ulong v = Chamar("GetGamingSysInfo", 1u | sensor << 8);
        return (v & 0xFF) == 0 ? (int)(v >> 8 & 0xFFFF) : 0; // o 1º byte é o código de erro
    }

    // Só mexe em ventoinha no modelo em que os comandos foram conferidos.
    public static bool ModeloSuportado()
    {
        using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"))
            return k != null && Convert.ToString(k.GetValue("SystemProductName")).Trim() == "Predator PHN16-72";
    }

    public bool VoltarAoAutomatico() { return Modo(ModoAcer); }

    // Velocidade das duas ventoinhas, de 0 a 100%.
    public bool Velocidade(int porcento)
    {
        ulong v = (ulong)Math.Max(0, Math.Min(100, porcento)) << 8;
        return Modo(ModoManual) && (Chamar("SetGamingFanSpeed", 1 | v) & 0xFF) == 0 && (Chamar("SetGamingFanSpeed", 4 | v) & 0xFF) == 0;
    }

    bool Modo(ulong modo)
    {
        return (Chamar("SetGamingFanBehavior", AsDuasVentoinhas | modo << 16 | modo << 22) & 0xFF) == 0;
    }

    ulong Chamar(string metodo, ulong valor)
    {
        using (var entrada = acer.GetMethodParameters(metodo))
        {
            if (metodo.StartsWith("Get")) entrada["gmInput"] = (uint)valor;
            else entrada["gmInput"] = valor;
            using (var saida = acer.InvokeMethod(metodo, entrada, null))
                return Convert.ToUInt64(saida["gmOutput"]);
        }
    }

    public void Dispose() { acer.Dispose(); }
}

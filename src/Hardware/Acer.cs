// Acesso ao firmware da Acer: temperaturas, ventoinhas, modo de energia e limite de carga. Exige administrador.
// Os comandos são os mesmos do driver acer-wmi do Linux, que suporta vários Predator e Nitro. O da bateria
// vem do projeto acer-wmi-battery (https://github.com/frederik-h/acer-wmi-battery).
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

    // Modos de energia, os mesmos da tecla do PredatorSense. -1 = sem leitura.
    const uint ModoDeEnergia = 0x0B;

    public int LerModo()
    {
        try
        {
            ulong v = Chamar("GetGamingMiscSetting", ModoDeEnergia);
            return (v & 0xFF) == 0 ? (int)(v >> 8 & 0xFF) : -1;
        }
        catch (ManagementException) { return -1; }
    }

    public void MudarModo(int modo)
    {
        try { Chamar("SetGamingMiscSetting", ModoDeEnergia | (ulong)modo << 8); }
        catch (ManagementException) { } // a tela mostra o modo lido, então a recusa aparece
    }

    // Parar a carga em 80%: 1 = ligado, 0 = desligado, -1 = este notebook não tem.
    public int LerLimiteDaBateria()
    {
        try
        {
            using var b = Bateria();
            if (b == null) return -1;
            using var entrada = b.GetMethodParameters("GetBatteryHealthControlStatus");
            entrada["uBatteryNo"] = (byte)1;
            entrada["uFunctionQuery"] = (byte)1;
            entrada["uReserved"] = new byte[2];
            using var saida = b.InvokeMethod("GetBatteryHealthControlStatus", entrada, null);
            if ((Convert.ToByte(saida["uFunctionList"]) & 1) == 0) return -1;
            return saida["uFunctionStatus"] is byte[] { Length: > 0 } s ? (s[0] > 0 ? 1 : 0) : -1;
        }
        catch (ManagementException) { return -1; }
    }

    public void LimitarBateria(bool ligar)
    {
        try
        {
            using var b = Bateria();
            if (b == null) return;
            using var entrada = b.GetMethodParameters("SetBatteryHealthControl");
            entrada["uBatteryNo"] = (byte)1;
            entrada["uFunctionMask"] = (byte)1;
            entrada["uFunctionStatus"] = (byte)(ligar ? 1 : 0);
            entrada["uReservedIn"] = new byte[5];
            using (b.InvokeMethod("SetBatteryHealthControl", entrada, null)) { }
        }
        catch (ManagementException) { }
    }

    static ManagementObject Bateria()
    {
        using var busca = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM BatteryControl");
        foreach (ManagementObject o in busca.Get()) return o;
        return null;
    }

    ulong Chamar(string metodo, ulong valor)
    {
        using var entrada = acer.GetMethodParameters(metodo);
        if (metodo.StartsWith("Get")) entrada["gmInput"] = (uint)valor;
        else entrada["gmInput"] = valor;
        using var saida = acer.InvokeMethod(metodo, entrada, null);
        return Convert.ToUInt64(saida["gmOutput"]);
    }

    public void Dispose() { acer.Dispose(); }
}

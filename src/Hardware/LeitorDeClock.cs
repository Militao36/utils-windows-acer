using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

// Usa os contadores de desempenho do Windows (PDH), que não exigem administrador.
class LeitorDeClock : IDisposable
{
    public readonly List<Nucleo> Nucleos = [];
    public bool Hibrido => Nucleos.Exists(n => !n.Desempenho); // tem P-cores e E-cores
    const int IntervaloMinimo = 700; // ms
    readonly System.Diagnostics.Stopwatch desdeLeitura = new();
    double baseP, baseE;
    IntPtr consulta, desempenho, uso, energia;
    public double Watts { get; private set; } // do processador inteiro; 0 = o Windows não informa

    public LeitorDeClock()
    {
        LerNucleos();
        LerFrequenciaBase();
        Verificar(PdhOpenQuery(null, IntPtr.Zero, out consulta));
        Verificar(PdhAddEnglishCounter(consulta, @"\Processor Information(*)\% Processor Performance", IntPtr.Zero, out desempenho));
        Verificar(PdhAddEnglishCounter(consulta, @"\Processor Information(*)\% Processor Time", IntPtr.Zero, out uso));
        // Nem todo processador ou versão do Windows tem este contador.
        if (PdhAddEnglishCounter(consulta, @"\Energy Meter(*)\Power", IntPtr.Zero, out energia) != 0) energia = IntPtr.Zero;
        desdeLeitura.Start();
        PdhCollectQueryData(consulta); // a primeira leitura só serve de referência
    }

    // Os valores são a média desde a leitura anterior. Se a tela engasga, o relógio dela
    // dispara duas vezes seguidas, e um intervalo de poucos ms dá clocks absurdos (8 GHz ou
    // mais) e uso zerado. Por isso, leitura cedo demais é ignorada.
    public bool Atualizar()
    {
        if (desdeLeitura.ElapsedMilliseconds < IntervaloMinimo) return false;
        desdeLeitura.Restart();
        if (PdhCollectQueryData(consulta) != 0) return false;
        var d = Valores(desempenho);
        var u = Valores(uso);
        if (d.Count == 0) return false;
        foreach (var n in Nucleos)
        {
            string nome = $"0,{n.Indice}";
            n.Mhz = d.TryGetValue(nome, out double v) ? v * (n.Desempenho ? baseP : baseE) / 100 : 0;
            n.Uso = u.TryGetValue(nome, out v) ? Math.Max(0, Math.Min(100, v)) : 0;
        }
        Watts = 0;
        if (energia != IntPtr.Zero)
            foreach (var e in Valores(energia))
                if (e.Key.EndsWith("_PKG")) Watts += e.Value / 1000; // vem em mW
        return true;
    }

    // O contador é uma porcentagem da frequência base, que é menor nos E-cores.
    // O Windows só informa a dos P-cores; a dos E-cores vem da ficha de cada processador. A do
    // i9-14900HX foi conferida medindo o clock real. Fora desta lista, os E-cores são aproximados.
    static readonly Dictionary<string, int> BaseDosECores = new()
    {
        ["14900HX"] = 1600,
        ["12450H"] = 1500, ["12500H"] = 1800, ["12650H"] = 1700, ["12700H"] = 1700, // Nitro 5
        ["13420H"] = 1500, ["13620H"] = 1800                                       // Nitro V 15
    };

    void LerFrequenciaBase()
    {
        var info = new uint[Nucleos.Count * 6];
        if (CallNtPowerInformation(11, IntPtr.Zero, 0, info, info.Length * 4) != 0)
            throw new InvalidOperationException("O Windows não informou a frequência base.");
        baseP = baseE = info[1];
        using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        string nome = Convert.ToString(k.GetValue("ProcessorNameString"));
        foreach (var b in BaseDosECores)
            if (nome.EndsWith(b.Key) || nome.Contains(b.Key + " ")) baseE = b.Value;
    }

    void LerNucleos()
    {
        GetSystemCpuSetInformation(IntPtr.Zero, 0, out int tamanho, IntPtr.Zero, 0);
        IntPtr p = Marshal.AllocHGlobal(tamanho);
        try
        {
            if (!GetSystemCpuSetInformation(p, tamanho, out tamanho, IntPtr.Zero, 0)) throw new Win32Exception();
            int maior = 0;
            var classes = new List<int>();
            for (int o = 0; o < tamanho; o += Marshal.ReadInt32(p, o))
            {
                int classe = Marshal.ReadByte(p, o + 18);
                maior = Math.Max(maior, classe);
                classes.Add(classe);
                Nucleos.Add(new Nucleo { Indice = Marshal.ReadByte(p, o + 14), Fisico = Marshal.ReadByte(p, o + 15) });
            }
            for (int i = 0; i < Nucleos.Count; i++) Nucleos[i].Desempenho = classes[i] == maior;
        }
        finally { Marshal.FreeHGlobal(p); }
    }

    static Dictionary<string, double> Valores(IntPtr contador)
    {
        const uint DOUBLE = 0x200, SEM_LIMITE_100 = 0x8000;
        var r = new Dictionary<string, double>();
        int bytes = 0;
        PdhGetFormattedCounterArray(contador, DOUBLE | SEM_LIMITE_100, ref bytes, out int itens, IntPtr.Zero);
        if (bytes == 0) return r;
        IntPtr p = Marshal.AllocHGlobal(bytes);
        try
        {
            if (PdhGetFormattedCounterArray(contador, DOUBLE | SEM_LIMITE_100, ref bytes, out itens, p) != 0) return r;
            for (int i = 0; i < itens; i++)
            {
                IntPtr item = IntPtr.Add(p, i * 24);
                if ((uint)Marshal.ReadInt32(item, 8) > 1) continue; // valor inválido
                r[Marshal.PtrToStringUni(Marshal.ReadIntPtr(item))] =
                    BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, 16));
            }
        }
        finally { Marshal.FreeHGlobal(p); }
        return r;
    }

    static void Verificar(uint erro)
    {
        if (erro != 0) throw new InvalidOperationException("Contador de desempenho indisponível (0x" + erro.ToString("X") + ").");
    }

    public void Dispose()
    {
        if (consulta != IntPtr.Zero) PdhCloseQuery(consulta);
        consulta = IntPtr.Zero;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhOpenQueryW")] static extern uint PdhOpenQuery(string fonte, IntPtr dados, out IntPtr consulta);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")] static extern uint PdhAddEnglishCounter(IntPtr consulta, string caminho, IntPtr dados, out IntPtr contador);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr consulta);
    [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")] static extern uint PdhGetFormattedCounterArray(IntPtr contador, uint formato, ref int bytes, out int itens, IntPtr dados);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr consulta);
    [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int nivel, IntPtr entrada, int tamanhoEntrada, [Out] uint[] saida, int tamanhoSaida);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetSystemCpuSetInformation(IntPtr dados, int tamanho, out int usado, IntPtr processo, uint flags);
}

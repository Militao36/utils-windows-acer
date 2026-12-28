// Leitura de clock e uso por núcleo, e o limite de clock do plano de energia do Windows.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

class Nucleo
{
    public int Indice;         // número do processador lógico no Windows
    public int Fisico;         // processadores lógicos com o mesmo valor dividem um núcleo
    public bool Desempenho;    // true = P-core, false = E-core
    public double Mhz, Uso;
}

// Usa os contadores de desempenho do Windows (PDH), que não exigem administrador.
class LeitorDeClock : IDisposable
{
    public readonly List<Nucleo> Nucleos = new List<Nucleo>();
    const int IntervaloMinimo = 700; // ms
    readonly System.Diagnostics.Stopwatch desdeLeitura = new System.Diagnostics.Stopwatch();
    double baseP, baseE;
    IntPtr consulta, desempenho, uso;

    public LeitorDeClock()
    {
        LerNucleos();
        LerFrequenciaBase();
        Verificar(PdhOpenQuery(null, IntPtr.Zero, out consulta));
        Verificar(PdhAddEnglishCounter(consulta, @"\Processor Information(*)\% Processor Performance", IntPtr.Zero, out desempenho));
        Verificar(PdhAddEnglishCounter(consulta, @"\Processor Information(*)\% Processor Time", IntPtr.Zero, out uso));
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
            double v;
            string nome = "0," + n.Indice;
            n.Mhz = d.TryGetValue(nome, out v) ? v * (n.Desempenho ? baseP : baseE) / 100 : 0;
            n.Uso = u.TryGetValue(nome, out v) ? Math.Max(0, Math.Min(100, v)) : 0;
        }
        return true;
    }

    // O contador é uma porcentagem da frequência base, que é menor nos E-cores.
    // O Windows só informa a dos P-cores; a dos E-cores do i9-14900HX vem da ficha da Intel
    // e foi conferida medindo o clock real. Em outro processador, os E-cores são aproximados.
    void LerFrequenciaBase()
    {
        var info = new uint[Nucleos.Count * 6];
        if (CallNtPowerInformation(11, IntPtr.Zero, 0, info, info.Length * 4) != 0)
            throw new InvalidOperationException("O Windows não informou a frequência base.");
        baseP = baseE = info[1];
        using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
            if (Convert.ToString(k.GetValue("ProcessorNameString")).Contains("14900HX")) baseE = 1600;
    }

    void LerNucleos()
    {
        int tamanho;
        GetSystemCpuSetInformation(IntPtr.Zero, 0, out tamanho, IntPtr.Zero, 0);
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
        int bytes = 0, itens;
        PdhGetFormattedCounterArray(contador, DOUBLE | SEM_LIMITE_100, ref bytes, out itens, IntPtr.Zero);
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

// Limite de clock do plano de energia ativo, na tomada e na bateria. 0 = sem limite.
static class LimiteDeClock
{
    static Guid processador = new Guid("54533251-82be-4824-96c1-47b60b740d00");
    static Guid maximoE = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100"); // PROCFREQMAX
    static Guid maximoP = new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e101"); // PROCFREQMAX1

    public static uint Ler()
    {
        Guid plano = PlanoDeEnergia.Ativo();
        uint valor;
        Verificar(PowerReadACValueIndex(IntPtr.Zero, ref plano, ref processador, ref maximoP, out valor));
        return valor;
    }

    public static void Definir(uint mhz)
    {
        Guid plano = PlanoDeEnergia.Ativo();
        Gravar(plano, maximoE, mhz);
        Gravar(plano, maximoP, mhz);
        Verificar(PowerSetActiveScheme(IntPtr.Zero, ref plano)); // aplica na hora
    }

    static void Gravar(Guid plano, Guid ajuste, uint mhz)
    {
        Verificar(PowerWriteACValueIndex(IntPtr.Zero, ref plano, ref processador, ref ajuste, mhz));
        Verificar(PowerWriteDCValueIndex(IntPtr.Zero, ref plano, ref processador, ref ajuste, mhz));
    }

    static void Verificar(uint erro) { PlanoDeEnergia.Verificar(erro); }

    [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr raiz, ref Guid plano);
    [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr raiz, ref Guid plano, ref Guid grupo, ref Guid ajuste, out uint valor);
    [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr raiz, ref Guid plano, ref Guid grupo, ref Guid ajuste, uint valor);
    [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr raiz, ref Guid plano, ref Guid grupo, ref Guid ajuste, uint valor);
}

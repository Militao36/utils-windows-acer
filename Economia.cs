// Economia de bateria: preferência por E-cores, taxa de atualização da tela e consumo.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

// Vale só na bateria: na tomada o Windows continua escolhendo os núcleos sozinho.
static class PreferenciaECores
{
    const uint PreferirECores = 4, Automatico = 5;
    static Guid processador = new Guid("54533251-82be-4824-96c1-47b60b740d00");
    static Guid politica = new Guid("93b8b6dc-0698-4d1c-9ee4-0644e900c85d");      // SCHEDPOLICY
    static Guid politicaCurta = new Guid("bae08b81-2d5e-4688-ad6a-13243356654b"); // SHORTSCHEDPOLICY

    public static bool Ligada()
    {
        Guid plano = PlanoDeEnergia.Ativo();
        uint valor;
        PlanoDeEnergia.Verificar(PowerReadDCValueIndex(IntPtr.Zero, ref plano, ref processador, ref politica, out valor));
        return valor == PreferirECores;
    }

    public static void Definir(bool ligar)
    {
        Guid plano = PlanoDeEnergia.Ativo();
        uint valor = ligar ? PreferirECores : Automatico;
        PlanoDeEnergia.Verificar(PowerWriteDCValueIndex(IntPtr.Zero, ref plano, ref processador, ref politica, valor));
        PlanoDeEnergia.Verificar(PowerWriteDCValueIndex(IntPtr.Zero, ref plano, ref processador, ref politicaCurta, valor));
        PlanoDeEnergia.Verificar(PowerSetActiveScheme(IntPtr.Zero, ref plano));
    }

    [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr raiz, ref Guid plano);
    [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr raiz, ref Guid plano, ref Guid grupo, ref Guid ajuste, out uint valor);
    [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr raiz, ref Guid plano, ref Guid grupo, ref Guid ajuste, uint valor);
}

static class PlanoDeEnergia
{
    public static Guid Ativo()
    {
        IntPtr p;
        Verificar(PowerGetActiveScheme(IntPtr.Zero, out p));
        try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); }
        finally { LocalFree(p); }
    }

    public static void Verificar(uint erro) { if (erro != 0) throw new Win32Exception((int)erro); }

    [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr raiz, out IntPtr plano);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
}

// Taxa de atualização de uma tela (nome no formato \\.\DISPLAY1), sem mudar a resolução.
static class TaxaDaTela
{
    // Posições dos campos na estrutura DEVMODEW do Windows.
    const int Tamanho = 220, oTamanho = 68, oCampos = 72, oCores = 168, oLargura = 172, oAltura = 176, oModo = 180, oHz = 184;
    const int Atual = -1;

    public static int Ler(string tela)
    {
        var m = Modo(tela, Atual);
        return m == null ? 0 : BitConverter.ToInt32(m, oHz);
    }

    // Taxas disponíveis na resolução atual, da menor para a maior.
    public static List<int> Disponiveis(string tela)
    {
        var taxas = new SortedSet<int>();
        var atual = Modo(tela, Atual);
        byte[] m;
        for (int i = 0; atual != null && (m = Modo(tela, i)) != null; i++)
            if (Igual(m, atual)) taxas.Add(BitConverter.ToInt32(m, oHz));
        return new List<int>(taxas);
    }

    public static int Maior(string tela)
    {
        var taxas = Disponiveis(tela);
        return taxas.Count > 0 ? taxas[taxas.Count - 1] : 0;
    }

    // 60 Hz, ou a taxa mais próxima que a tela oferecer.
    public static int Menor(string tela)
    {
        int melhor = 0;
        foreach (int t in Disponiveis(tela))
            if (melhor == 0 || Math.Abs(t - 60) < Math.Abs(melhor - 60)) melhor = t;
        return melhor;
    }

    public static void Definir(string tela, int hz)
    {
        const int CampoHz = 0x400000, GravarEscolha = 1, SoTestar = 2;
        if (Ler(tela) == hz) return;
        var m = Modo(tela, Atual);
        if (m == null) throw new InvalidOperationException("Tela não encontrada.");
        BitConverter.GetBytes(hz).CopyTo(m, oHz);
        BitConverter.GetBytes(BitConverter.ToInt32(m, oCampos) | CampoHz).CopyTo(m, oCampos);
        if (ChangeDisplaySettingsEx(tela, m, IntPtr.Zero, SoTestar, IntPtr.Zero) != 0
            || ChangeDisplaySettingsEx(tela, m, IntPtr.Zero, GravarEscolha, IntPtr.Zero) != 0)
            throw new InvalidOperationException("O Windows não aceitou " + hz + " Hz nesta tela.");
    }

    static bool Igual(byte[] a, byte[] b)
    {
        foreach (int o in new[] { oCores, oLargura, oAltura, oModo })
            if (BitConverter.ToInt32(a, o) != BitConverter.ToInt32(b, o)) return false;
        return true;
    }

    static byte[] Modo(string tela, int i)
    {
        var m = new byte[Tamanho];
        BitConverter.GetBytes((short)Tamanho).CopyTo(m, oTamanho);
        return EnumDisplaySettings(tela, i, m) ? m : null;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplaySettingsW")] static extern bool EnumDisplaySettings(string tela, int i, [In, Out] byte[] modo);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsExW")] static extern int ChangeDisplaySettingsEx(string tela, byte[] modo, IntPtr h, int flags, IntPtr p);
}

// Liga o modo Economia ao sair da tomada e desfaz ao voltar.
static class EconomiaAutomatica
{
    public static bool Ligada
    {
        get { return Preferencias.Ler("EconomiaAutomatica", 1) != 0; }
        set { Preferencias.Gravar("EconomiaAutomatica", value ? 1 : 0); }
    }

    // Taxa da tela antes da troca automática. 0 = o modo atual foi escolha do usuário, então
    // não é desfeito. Fica no registro para valer mesmo se o PC for desligado na bateria.
    static int HzAnterior
    {
        get { return Preferencias.Ler("HzAnterior", 0); }
        set { Preferencias.Gravar("HzAnterior", value); }
    }

    public static void EsquecerTroca() { HzAnterior = 0; }

    // Devolve o aviso para mostrar ao usuário, ou null se não mudou nada.
    public static string Ajustar(bool naBateria, string tela)
    {
        int anterior = HzAnterior;
        if (naBateria)
        {
            if (!Ligada || anterior != 0 || PreferenciaECores.Ligada()) return null;
            int menor = TaxaDaTela.Menor(tela);
            HzAnterior = Math.Max(1, TaxaDaTela.Ler(tela));
            PreferenciaECores.Definir(true);
            TaxaDaTela.Definir(tela, menor);
            return "Fora da tomada: modo Economia ligado (" + menor + " Hz e E-cores).";
        }
        if (anterior == 0) return null;
        HzAnterior = 0;
        PreferenciaECores.Definir(false);
        if (TaxaDaTela.Disponiveis(tela).Contains(anterior)) TaxaDaTela.Definir(tela, anterior);
        return "Na tomada: modo Normal de volta (" + TaxaDaTela.Ler(tela) + " Hz).";
    }
}

// Escolhas guardadas no registro do usuário.
static class Preferencias
{
    const string Chave = @"Software\UtilsWindowsAcer";

    public static int Ler(string nome, int padrao)
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Chave))
            return k == null ? padrao : Convert.ToInt32(k.GetValue(nome, padrao));
    }

    public static void Gravar(string nome, int valor)
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Chave)) k.SetValue(nome, valor);
    }
}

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

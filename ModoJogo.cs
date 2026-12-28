// Troca o limite de clock enquanto um jogo está aberto e desfaz quando ele fecha.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

static class ModoJogo
{
    static readonly string[] PastasDeJogos = { @"\steamapps\common\", @"\Epic Games\", @"\Riot Games\", @"\XboxGames\" };
    // Ficam nessas pastas, mas não são jogos.
    static readonly string[] NaoSaoJogos = { "EpicGamesLauncher.exe", "RiotClientServices.exe", "Riot Client.exe", "wallpaper32.exe", "wallpaper64.exe" };

    static int pid, ultimoPid;
    static bool mudouNaMao;
    public static string Jogo { get; private set; } // nome do jogo aberto, ou null

    public static bool Ligado
    {
        get { return Preferencias.Ler("ModoJogo", 1) != 0; }
        set { Preferencias.Gravar("ModoJogo", value ? 1 : 0); }
    }

    public static uint Mhz
    {
        get { return (uint)Preferencias.Ler("MhzEmJogo", 4000); }
        set { Preferencias.Gravar("MhzEmJogo", (int)value); }
    }

    // Limite de antes do jogo, mais 1 (0 = nada para desfazer). No registro para poder
    // desfazer mesmo se o programa for encerrado no meio do jogo.
    static uint Anterior
    {
        get { return (uint)Preferencias.Ler("LimiteAntesDoJogo", 0); }
        set { Preferencias.Gravar("LimiteAntesDoJogo", (int)value); }
    }

    static uint Aplicado
    {
        get { return (uint)Preferencias.Ler("LimiteDoJogo", 0); }
        set { Preferencias.Gravar("LimiteDoJogo", (int)value); }
    }

    // Chamar a cada poucos segundos. Devolve o aviso para o usuário, ou null se nada mudou.
    public static string Verificar(bool naTomada)
    {
        ProcurarJogo(PidDaFrente());
        return Ajustar(Ligado && naTomada && Jogo != null);
    }

    public static void Encerrar() { Ajustar(false); }

    internal static string Ajustar(bool jogando)
    {
        uint anterior = Anterior;
        if (jogando && !mudouNaMao)
        {
            uint atual = LimiteDeClock.Ler(), desejado = Mhz;
            if (anterior != 0 && atual != Aplicado)
            {
                // O limite foi trocado durante o jogo: respeita a escolha até o jogo fechar.
                mudouNaMao = true;
                Anterior = 0;
                return null;
            }
            if (atual == desejado) return null;
            if (anterior == 0) Anterior = atual + 1;
            Aplicado = desejado;
            LimiteDeClock.Definir(desejado);
            return "Jogo aberto (" + Jogo + "): limite de clock em " + desejado + " MHz.";
        }
        if (jogando || anterior == 0) return null;
        Anterior = 0;
        if (LimiteDeClock.Ler() != Aplicado) return null; // já mudou por outro motivo
        LimiteDeClock.Definir(anterior - 1);
        return "Jogo fechado: limite de clock de volta em " + (anterior == 1 ? "sem limite" : anterior - 1 + " MHz") + ".";
    }

    // Depois de achado, o jogo vale até fechar, mesmo com Alt+Tab.
    internal static void ProcurarJogo(int daFrente)
    {
        if (pid != 0 && !Aberto(pid)) { pid = ultimoPid = 0; Jogo = null; mudouNaMao = false; }
        if (pid != 0 || daFrente == 0 || daFrente == ultimoPid) return;
        ultimoPid = daFrente;
        string exe = Caminho(daFrente);
        if (exe == null || !EhJogo(exe)) return;
        pid = daFrente;
        Jogo = Path.GetFileNameWithoutExtension(exe);
    }

    internal static bool EhJogo(string exe)
    {
        string arquivo = Path.GetFileName(exe);
        foreach (string n in NaoSaoJogos) if (n.Equals(arquivo, StringComparison.OrdinalIgnoreCase)) return false;
        foreach (string p in PastasDeJogos) if (exe.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0) return true;

        // Jogos que o próprio Windows reconheceu (os mesmos da Game Bar).
        using (var lista = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children"))
        {
            if (lista == null) return false;
            foreach (string nome in lista.GetSubKeyNames())
                using (var k = lista.OpenSubKey(nome))
                    if (exe.Equals(k.GetValue("MatchedExeFullPath") as string, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    static bool Aberto(int id)
    {
        try { using (var p = Process.GetProcessById(id)) return true; }
        catch (ArgumentException) { return false; }
    }

    static int PidDaFrente()
    {
        int id;
        GetWindowThreadProcessId(GetForegroundWindow(), out id);
        return id;
    }

    static string Caminho(int id)
    {
        const int SoConsultaBasica = 0x1000;
        IntPtr h = OpenProcess(SoConsultaBasica, false, id);
        if (h == IntPtr.Zero) return null;
        try
        {
            var texto = new StringBuilder(1024);
            int tamanho = texto.Capacity;
            return QueryFullProcessImageName(h, 0, texto, ref tamanho) ? texto.ToString() : null;
        }
        finally { CloseHandle(h); }
    }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int acesso, bool herdar, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder nome, ref int tamanho);
}

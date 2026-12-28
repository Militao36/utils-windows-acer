// Utils Windows Acer: Alt+1 .. Alt+4 trocam de área de trabalho, e uma tela monitora e ajusta
// clock, ventoinha e economia de bateria.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Todas as DLLs usadas são do Windows ou do driver de vídeo: procurar só no System32 impede que
// uma DLL falsa ao lado do .exe, ou numa pasta do PATH, seja carregada.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

static class Programa
{
    [STAThread]
    static int Main(string[] args)
    {
        string modo = args.Length == 1 ? args[0] : "";
        if (modo == SensorAcer.Argumento) { SensorAcer.Atender(); return 0; }
        if (modo is Instalacao.ArgumentoInstalar or Instalacao.ArgumentoRemover) return Instalacao.Executar(modo);

        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Mutex unico;
        bool primeiro;
        try { unico = new Mutex(true, "UtilsWindowsAcer_InstanciaUnica", out primeiro); }
        catch (UnauthorizedAccessException) { OutraVersao(); return 0; } // até a 1.2.0, rodava como administrador
        using (unico)
        {
            if (!primeiro)
            {
                if (modo == Instalacao.ArgumentoDesinstalar) MessageBox.Show("O programa está aberto. Clique com o botão direito no ícone perto do relógio e escolha Desinstalar.", "Utils Windows Acer");
                else JaAberto();
                return 0;
            }
            if (modo == Instalacao.ArgumentoDesinstalar) { Instalacao.Desinstalar(); return 0; }
            if (!FecharNomeAntigo()) return 0;
            bool mostrar = modo != Inicio.Argumento;
            try
            {
                Inicio.MigrarDoNomeAntigo();
                if (mostrar) Preparar();
            }
            catch (Exception e) { MessageBox.Show($"Não foi possível preparar o programa: {e.Message}", "Utils Windows Acer"); }
            using (new Bandeja(mostrar)) Application.Run();
        }
        return 0;
    }

    // Instala ou atualiza o leitor do sensor. Se o usuário recusar, o resto funciona sem ele.
    static void Preparar()
    {
        if (Instalacao.EmDia) return;
        bool iniciava = Instalacao.TemInicioAntigo;
        if (Instalacao.Pedir(Instalacao.ArgumentoInstalar) && (iniciava || Inicio.Ativo)) Inicio.Ligar();
    }

    // Abrir de novo mostra a tela do que já está rodando.
    static void JaAberto()
    {
        if (Instalacao.Existe && !Instalacao.EmDia) OutraVersao();
        else PostMessage((IntPtr)0xFFFF, Bandeja.MsgAbrir, IntPtr.Zero, IntPtr.Zero);
    }

    static void OutraVersao()
    {
        MessageBox.Show("Outra versão está aberta. Clique com o botão direito no ícone perto do relógio, escolha Sair e abra esta de novo.", "Utils Windows Acer");
    }

    // Os dois juntos disputariam os atalhos e a ventoinha.
    static bool FecharNomeAntigo()
    {
        if (Process.GetProcessesByName("AtalhosDesktop").Length == 0) return true;
        if (MessageBox.Show("A versão antiga (AtalhosDesktop) está aberta. Fechar para continuar?", "Utils Windows Acer", MessageBoxButtons.OKCancel) != DialogResult.OK) return false;
        foreach (var p in Process.GetProcessesByName("AtalhosDesktop"))
        {
            // Um é o programa; o outro é o leitor do sensor, que devolve a ventoinha à Acer e
            // fecha sozinho. Ele é administrador, então este programa não consegue encerrá-lo.
            try
            {
                if (p.WaitForExit(4000)) continue;
                p.Kill();
                p.WaitForExit(5000);
            }
            catch (Win32Exception) { }
        }
        return true;
    }

    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
}

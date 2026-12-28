// Utils Windows Acer: Alt+1 .. Alt+4 trocam de área de trabalho, e uma tela monitora e ajusta
// clock, ventoinha e economia de bateria.
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Utils Windows Acer")]
[assembly: System.Reflection.AssemblyProduct("Utils Windows Acer")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]

static class Programa
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == SensorAcer.Argumento) { SensorAcer.Enviar(args[1]); return; }

        SetProcessDPIAware();
        bool primeiro;
        using (new Mutex(true, "UtilsWindowsAcer_InstanciaUnica", out primeiro))
        {
            Application.EnableVisualStyles();
            if (!primeiro) { JaAberto(); return; }
            if (!FecharNomeAntigo()) return;
            try
            {
                Inicio.MigrarDoNomeAntigo();
                Inicio.AtualizarCopia();
            }
            catch (Exception e) { MessageBox.Show("Não foi possível atualizar a inicialização com o Windows: " + e.Message, "Utils Windows Acer"); }
            bool mostrar = args.Length == 0 || args[0] != Inicio.Argumento;
            using (new Bandeja(mostrar)) Application.Run();
        }
    }

    // Abrir de novo mostra a tela do que já está rodando.
    static void JaAberto()
    {
        if (Inicio.Ativo && !Inicio.CopiaEmDia)
            MessageBox.Show("Outra versão está aberta. Clique com o botão direito no ícone perto do relógio, escolha Sair e abra esta de novo.", "Utils Windows Acer");
        else PostMessage((IntPtr)0xFFFF, Bandeja.MsgAbrir, IntPtr.Zero, IntPtr.Zero);
    }

    // Os dois juntos disputariam os atalhos e a ventoinha.
    static bool FecharNomeAntigo()
    {
        if (Process.GetProcessesByName("AtalhosDesktop").Length == 0) return true;
        if (MessageBox.Show("A versão antiga (AtalhosDesktop) está aberta. Fechar para continuar?", "Utils Windows Acer", MessageBoxButtons.OKCancel) != DialogResult.OK) return false;
        foreach (var p in Process.GetProcessesByName("AtalhosDesktop").OrderBy(p => p.StartTime))
        {
            // O primeiro é o programa; o outro é o leitor do sensor, que devolve a ventoinha
            // à Acer e fecha sozinho.
            if (p.WaitForExit(4000)) continue;
            p.Kill();
            p.WaitForExit(5000);
        }
        return true;
    }

    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
}

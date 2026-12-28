// Instala o programa em Arquivos de Programas. O .exe vem dentro deste, então não há um arquivo
// solto que outro programa possa trocar no meio da instalação.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

static class Instalador
{
    const string Titulo = "Utils Windows Acer";

    [STAThread]
    static int Main()
    {
        Application.EnableVisualStyles();
        if (MessageBox.Show($"Instalar o Utils Windows Acer {new Version(Application.ProductVersion).ToString(3)}?\n\nEle fica em {Path.GetDirectoryName(Instalacao.Copia)}. Para remover, use os aplicativos instalados do Windows.",
            Titulo, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return 1;
        while (Aberto())
            if (MessageBox.Show("O programa está aberto. Clique com o botão direito no ícone perto do relógio, escolha Sair e tente de novo.",
                Titulo, MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning) != DialogResult.Retry) return 1;
        try
        {
            bool iniciava = Instalacao.TemInicioAntigo || Inicio.Ativo;
            using (var programa = typeof(Instalador).Assembly.GetManifestResourceStream("programa.exe")) Instalacao.Instalar(programa);
            if (iniciava) Inicio.Ligar();
        }
        catch (Exception e)
        {
            MessageBox.Show($"Não foi possível instalar: {e.Message}", Titulo, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        if (MessageBox.Show("Instalado. Abrir agora?", Titulo, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            // Pelo Explorer, o programa abre sem o privilégio de administrador deste instalador.
            Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"\"{Instalacao.Copia}\"").Dispose();
        return 0;
    }

    static bool Aberto()
    {
        try
        {
            if (!Mutex.TryOpenExisting("UtilsWindowsAcer_InstanciaUnica", out var unico)) return false;
            unico.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException) { return true; }
    }
}

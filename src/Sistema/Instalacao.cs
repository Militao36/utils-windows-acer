// A parte que exige administrador. A tela roda como um programa comum; só o leitor do sensor
// (SensorAcer.Atender) tem privilégio, porque o firmware da Acer exige.
//
// O leitor é uma tarefa agendada da conta SYSTEM que aponta para uma cópia em Arquivos de Programas:
// - só administradores trocam o .exe ou mexem na tarefa;
// - o SYSTEM não usa as variáveis de ambiente nem o registro do usuário, por onde outro programa
//   poderia fazer o .NET carregar uma DLL dele com privilégio (COR_PROFILER).
// Não troque a conta da tarefa pela do usuário.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Instalacao
{
    public const string ArgumentoInstalar = "/instalar", ArgumentoRemover = "/remover", ArgumentoDesinstalar = "/desinstalar";
    const string ChaveDesinstalar = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\UtilsWindowsAcer";
    const string Tarefa = "UtilsWindowsAcer Sensor";
    const string TarefaAntiga = "UtilsWindowsAcer"; // até a 1.2.0, abria o programa todo como administrador

    static string Pasta(string nome) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), nome);
    public static string Copia => Path.Combine(Pasta("UtilsWindowsAcer"), "UtilsWindowsAcer.exe");

    static string Atalho => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Utils Windows Acer.lnk");

    public static bool Existe => File.Exists(Copia) && TarefaExiste(Tarefa);
    public static bool TemInicioAntigo => TarefaExiste(TarefaAntiga);
    public static bool EmDia => Existe && !TemInicioAntigo && File.ReadAllBytes(Copia).SequenceEqual(File.ReadAllBytes(Application.ExecutablePath));

    // Pede permissão ao usuário e espera. false = recusou ou falhou.
    public static bool Pedir(string argumento)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, argumento) { UseShellExecute = true, Verb = "runas" });
            p.WaitForExit();
            return p.ExitCode == 0;
        }
        catch (Win32Exception) { return false; } // recusou o pedido
    }

    // true = removido.
    public static bool Desinstalar()
    {
        if (MessageBox.Show("Remover o Utils Windows Acer deste PC? A ventoinha volta para o automático da Acer. O limite de carga e o modo da Acer ficam como estão.",
            "Utils Windows Acer", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return false;
        if (!Pedir(ArgumentoRemover)) return false;
        Inicio.Desligar();
        return true;
    }

    // Daqui para baixo roda como administrador, depois do pedido acima.
    public static int Executar(string argumento)
    {
        try
        {
            if (argumento == ArgumentoInstalar) Instalar(); else Remover();
            return 0;
        }
        catch (Exception e)
        {
            MessageBox.Show($"Não foi possível concluir: {e.Message}", "Utils Windows Acer", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    static void Instalar()
    {
        // Sem FileShare.Delete ninguém troca nem renomeia o .exe até a cópia terminar.
        using var atual = new FileStream(Application.ExecutablePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        Instalar(atual);
    }

    // Também é chamado pelo instalador, que traz o programa dentro dele.
    public static void Instalar(Stream programa)
    {
        PararLeitor();
        ApagarTarefa(TarefaAntiga);
        ApagarTarefa("AtalhosDesktop Sensor");
        ApagarPasta(Pasta("AtalhosDesktop"));
        if (!string.Equals(Application.ExecutablePath, Copia, StringComparison.OrdinalIgnoreCase)) Copiar(programa);

        // O usuário só enxerga a tarefa: não a inicia, encerra nem altera.
        const string Permissoes = "D:P(A;;FA;;;BA)(A;;FA;;;SY)(A;;FR;;;IU)";
        const int CriarOuTrocar = 6, ContaDeServico = 5;
        Raiz().RegisterTask(Tarefa, Xml(Copia), CriarOuTrocar, "S-1-5-18", null, ContaDeServico, Permissoes).Run(null);
        Registrar();
    }

    // Menu Iniciar e lista de aplicativos instalados do Windows.
    static void Registrar()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic atalho = shell.CreateShortcut(Atalho);
        atalho.TargetPath = Copia;
        atalho.Save();

        using var k = Registry.LocalMachine.CreateSubKey(ChaveDesinstalar);
        k.SetValue("DisplayName", "Utils Windows Acer");
        k.SetValue("DisplayVersion", new Version(FileVersionInfo.GetVersionInfo(Copia).FileVersion).ToString(3));
        k.SetValue("DisplayIcon", Copia);
        k.SetValue("Publisher", "Militao36");
        k.SetValue("InstallLocation", Path.GetDirectoryName(Copia));
        k.SetValue("UninstallString", $"\"{Copia}\" {ArgumentoDesinstalar}");
        k.SetValue("NoModify", 1);
        k.SetValue("NoRepair", 1);
    }

    static void Remover()
    {
        PararLeitor();
        ApagarTarefa(Tarefa);
        ApagarTarefa(TarefaAntiga);
        File.Delete(Atalho);
        Registry.LocalMachine.DeleteSubKeyTree(ChaveDesinstalar, false);
        string pasta = Path.GetDirectoryName(Copia);
        if (ApagarPasta(pasta) || !File.Exists(Copia)) return;

        // Em uso, talvez por este mesmo processo: o Windows apaga ao reiniciar. Com outro nome, para
        // não apagar uma instalação nova feita antes disso.
        const int AoReiniciar = 4;
        string velho = Path.Combine(pasta, Guid.NewGuid().ToString("N") + ".tmp");
        File.Move(Copia, velho);
        MoveFileEx(velho, null, AoReiniciar);
        MoveFileEx(pasta, null, AoReiniciar);
    }

    // Encerrar a tarefa mata o leitor sem aviso; por isso a ventoinha é devolvida à Acer aqui.
    static void PararLeitor()
    {
        if (!TarefaExiste(Tarefa)) return;
        Raiz().GetTask(Tarefa).Stop(0);
        if (!Modelo.ControlaVentoinha) return;
        Thread.Sleep(1000);
        try { using var acer = new Acer(); acer.VoltarAoAutomatico(); }
        catch (Exception) { } // sem sensor neste notebook: não há o que devolver
    }

    static void Copiar(Stream atual)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Copia));
        for (int i = 0; ; i++)
        {
            try
            {
                using var destino = new FileStream(Copia, FileMode.Create, FileAccess.Write, FileShare.None);
                atual.Position = 0;
                atual.CopyTo(destino);
                return;
            }
            catch (Exception e) when (i < 10 && (e is IOException or UnauthorizedAccessException)) { } // a versão anterior ainda está fechando
            Thread.Sleep(500);
        }
    }

    static bool TarefaExiste(string nome)
    {
        try { return Raiz().GetTask(nome) != null; }
        catch (Exception) { return false; }
    }

    static void ApagarTarefa(string nome) { if (TarefaExiste(nome)) Raiz().DeleteTask(nome, 0); }

    static bool ApagarPasta(string pasta)
    {
        try { if (Directory.Exists(pasta)) Directory.Delete(pasta, true); return true; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal static string Xml(string exe) =>
        "<Task version=\"1.3\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">"
        + "<RegistrationInfo><Description>Lê o sensor da Acer e controla a ventoinha para o Utils Windows Acer.</Description></RegistrationInfo>"
        + "<Triggers><BootTrigger/></Triggers>"
        + "<Principals><Principal id=\"Sistema\"><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
        + "<Settings><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>"
        + "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority><RestartOnFailure><Interval>PT1M</Interval><Count>10</Count></RestartOnFailure></Settings>"
        + "<Actions Context=\"Sistema\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>" + SensorAcer.Argumento + "</Arguments></Exec></Actions></Task>";

    static dynamic Raiz()
    {
        dynamic servico = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        servico.Connect();
        return servico.GetFolder("\\");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "MoveFileExW")] static extern bool MoveFileEx(string de, string para, int quando);
}

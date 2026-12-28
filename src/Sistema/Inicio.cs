// Iniciar com o Windows. O programa roda como administrador, e o Windows não abre programas assim
// pela lista comum de inicialização; por isso usa uma tarefa agendada, que também não pede permissão.
//
// A tarefa aponta para uma cópia em Arquivos de Programas, onde só administradores gravam. Se
// apontasse para a pasta do usuário, qualquer programa poderia trocar o .exe e virar administrador.
using System;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Inicio
{
    public const string Argumento = "/inicio"; // abre só o ícone, sem a tela
    const string Tarefa = "UtilsWindowsAcer";

    static string Pasta(string nome) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), nome); }
    static string Copia { get { return Path.Combine(Pasta("UtilsWindowsAcer"), "UtilsWindowsAcer.exe"); } }

    public static bool Ativo
    {
        get
        {
            if (!File.Exists(Copia)) return false;
            try { return Raiz().GetTask(Tarefa) != null; }
            catch (Exception) { return false; } // tarefa não existe
        }
    }

    public static bool CopiaEmDia
    {
        get { return File.ReadAllBytes(Copia).SequenceEqual(File.ReadAllBytes(Application.ExecutablePath)); }
    }

    public static void Ligar()
    {
        Copiar();
        const int CriarOuTrocar = 6, UsuarioConectado = 3;
        Raiz().RegisterTask(Tarefa, Xml(Copia), CriarOuTrocar, null, null, UsuarioConectado);
    }

    public static void Desligar()
    {
        Raiz().DeleteTask(Tarefa, 0);
        Apagar(Path.GetDirectoryName(Copia));
    }

    // Depois de baixar ou compilar uma versão nova, a cópia que inicia com o Windows acompanha.
    public static void AtualizarCopia() { if (Ativo && !CopiaEmDia) Copiar(); }

    static void Copiar()
    {
        string origem = Application.ExecutablePath;
        if (string.Equals(origem, Copia, StringComparison.OrdinalIgnoreCase)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(Copia));
        for (int i = 0; ; i++)
        {
            try { File.Copy(origem, Copia, true); return; }
            catch (IOException) { if (i == 10) throw; } // a versão anterior ainda está fechando
            Thread.Sleep(500);
        }
    }

    // O programa já se chamou AtalhosDesktop: traz as escolhas e remove a inicialização antiga.
    public static void MigrarDoNomeAntigo()
    {
        const string Antigo = "AtalhosDesktop", ChaveInicio = @"Software\Microsoft\Windows\CurrentVersion\Run";
        using (var velha = Registry.CurrentUser.OpenSubKey(@"Software\" + Antigo))
            if (velha != null)
                foreach (string nome in velha.GetValueNames()) Preferencias.Gravar(nome, Convert.ToInt32(velha.GetValue(nome)));
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + Antigo, false);

        using (var k = Registry.CurrentUser.OpenSubKey(ChaveInicio, true))
            if (k != null && k.GetValue(Antigo) != null)
            {
                Ligar();
                k.DeleteValue(Antigo, false);
            }
        try { Raiz().DeleteTask("AtalhosDesktop Sensor", 0); } catch (Exception) { } // não existia
        Apagar(Pasta(Antigo));
    }

    static void Apagar(string pasta)
    {
        try { if (Directory.Exists(pasta)) Directory.Delete(pasta, true); }
        catch (IOException) { } // em uso: sem a tarefa, a cópia é inofensiva
        catch (UnauthorizedAccessException) { }
    }

    internal static string Xml(string exe)
    {
        string usuario = "<UserId>" + WindowsIdentity.GetCurrent().User.Value + "</UserId>";
        return "<Task version=\"1.3\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">"
            + "<RegistrationInfo><Description>Inicia o Utils Windows Acer com o Windows.</Description></RegistrationInfo>"
            + "<Triggers><LogonTrigger>" + usuario + "</LogonTrigger></Triggers>"
            + "<Principals><Principal id=\"Usuario\">" + usuario + "<LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
            + "<Settings><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>"
            + "<ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>"
            + "<Actions Context=\"Usuario\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>" + Argumento + "</Arguments></Exec></Actions></Task>";
    }

    internal static dynamic Raiz()
    {
        dynamic servico = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        servico.Connect();
        return servico.GetFolder("\\");
    }
}

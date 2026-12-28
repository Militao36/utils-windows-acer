// Iniciar com o Windows, pela lista comum do usuário: a tela não precisa de administrador.
using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

static class Inicio
{
    public const string Argumento = "/inicio"; // abre só o ícone, sem a tela
    const string Chave = @"Software\Microsoft\Windows\CurrentVersion\Run", Nome = "UtilsWindowsAcer";

    public static bool Ativo
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(Chave);
            return k?.GetValue(Nome) != null;
        }
    }

    public static void Ligar()
    {
        string exe = File.Exists(Instalacao.Copia) ? Instalacao.Copia : Application.ExecutablePath;
        using var k = Registry.CurrentUser.CreateSubKey(Chave);
        k.SetValue(Nome, $"\"{exe}\" {Argumento}");
    }

    public static void Desligar()
    {
        using var k = Registry.CurrentUser.CreateSubKey(Chave);
        k.DeleteValue(Nome, false);
    }

    // O programa já se chamou AtalhosDesktop: traz as escolhas e a inicialização.
    public static void MigrarDoNomeAntigo()
    {
        const string Antigo = "AtalhosDesktop";
        using (var velha = Registry.CurrentUser.OpenSubKey(@"Software\" + Antigo))
            if (velha != null)
                foreach (string nome in velha.GetValueNames())
                    if (velha.GetValue(nome) is int valor) Preferencias.Gravar(nome, valor);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + Antigo, false);

        using var k = Registry.CurrentUser.CreateSubKey(Chave);
        if (k.GetValue(Antigo) == null) return;
        Ligar();
        k.DeleteValue(Antigo, false);
    }
}

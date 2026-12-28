using System;

// Escolhas guardadas no registro do usuário.
static class Preferencias
{
    const string Chave = @"Software\UtilsWindowsAcer";

    public static int Ler(string nome, int padrao)
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Chave);
        return k == null ? padrao : Convert.ToInt32(k.GetValue(nome, padrao));
    }

    public static void Gravar(string nome, int valor)
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Chave);
        k.SetValue(nome, valor);
    }
}

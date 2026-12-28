using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

// Diz se um programa é um jogo: pelos adicionados pelo usuário, por recursos\jogos.txt (que vai
// dentro do .exe) e pelos que o próprio Windows reconheceu.
static class ListaDeJogos
{
    const string ChaveDoUsuario = @"Software\UtilsWindowsAcer\Jogos";
    static readonly ILookup<string, string> regras = Carregar();

    public static bool EhJogo(string exe)
    {
        if (DoUsuario().Contains(exe, StringComparer.OrdinalIgnoreCase)) return true;
        string arquivo = Path.GetFileName(exe), pasta = Path.GetDirectoryName(exe);
        if (regras["ignorar"].Any(r => r.EndsWith(@"\") ? Contem(exe, r) : Combina(arquivo, r))) return false;
        return regras["pasta"].Any(r => Contem(exe, r))
            || regras["jogo"].Any(r => Combina(arquivo, r))
            || regras["vizinho"].Any(r => File.Exists(Path.Combine(pasta, r)))
            || ReconhecidoPeloWindows(exe);
    }

    public static string[] DoUsuario()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(ChaveDoUsuario))
            return k == null ? new string[0] : k.GetValueNames().Select(n => (string)k.GetValue(n)).OrderBy(c => c).ToArray();
    }

    public static void Adicionar(string exe)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(ChaveDoUsuario)) k.SetValue(exe.ToLowerInvariant(), exe);
    }

    public static void Remover(string exe)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(ChaveDoUsuario)) k.DeleteValue(exe.ToLowerInvariant(), false);
    }

    static bool Contem(string exe, string trecho) { return exe.IndexOf(trecho, StringComparison.OrdinalIgnoreCase) >= 0; }

    static bool Combina(string arquivo, string regra)
    {
        return Regex.IsMatch(arquivo, "^" + Regex.Escape(regra).Replace(@"\*", ".*") + "$", RegexOptions.IgnoreCase);
    }

    static ILookup<string, string> Carregar()
    {
        var lidas = new List<string[]>();
        using (var leitor = new StreamReader(typeof(ListaDeJogos).Assembly.GetManifestResourceStream("jogos.txt")))
        {
            string linha;
            while ((linha = leitor.ReadLine()) != null)
            {
                var partes = linha.Split(new[] { ':' }, 2);
                if (!linha.StartsWith("#") && partes.Length == 2) lidas.Add(partes);
            }
        }
        return lidas.ToLookup(p => p[0].Trim().ToLowerInvariant(), p => p[1].Trim());
    }

    // Os mesmos jogos da Game Bar.
    static bool ReconhecidoPeloWindows(string exe)
    {
        using (var lista = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children"))
        {
            if (lista == null) return false;
            foreach (string nome in lista.GetSubKeyNames())
                using (var k = lista.OpenSubKey(nome))
                    if (exe.Equals(k.GetValue("MatchedExeFullPath") as string, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}

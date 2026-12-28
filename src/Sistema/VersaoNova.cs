using System;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

// Pergunta ao GitHub qual é a última versão publicada. Só avisa: não baixa nem instala nada.
static class VersaoNova
{
    public static bool Ligada
    {
        get { return Preferencias.Ler("AvisarVersao", 1) != 0; }
        set { Preferencias.Gravar("AvisarVersao", value ? 1 : 0); }
    }

    // Devolve a versão publicada, se for mais nova que esta, ou null.
    public static async Task<Version> Procurar()
    {
        using var web = new WebClient();
        web.Headers[HttpRequestHeader.UserAgent] = "UtilsWindowsAcer"; // o GitHub exige algum nome
        return Comparar(await web.DownloadStringTaskAsync(Projeto.UltimaVersao), new Version(Application.ProductVersion));
    }

    internal static Version Comparar(string resposta, Version atual)
    {
        var m = Regex.Match(resposta, "\"tag_name\"\\s*:\\s*\"v?(\\d+\\.\\d+\\.\\d+)\"");
        if (!m.Success || !Version.TryParse(m.Groups[1].Value, out var publicada)) return null;
        return publicada > new Version(atual.Major, atual.Minor, Math.Max(0, atual.Build)) ? publicada : null;
    }
}
